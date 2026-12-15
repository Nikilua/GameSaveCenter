using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Services;

/// <summary>Coordinates safe Ludusavi backups, validation, history indexing and optional upload.</summary>
public sealed class BackupOrchestrator : IBackupHistoryRebuilder
{
    private const int PreviewPathLimit = 120;
    private readonly GameCatalogService _catalog;
    private readonly SqliteStateStore _store;
    private readonly LudusaviClient _ludusavi;
    private readonly RcloneClient _rclone;
    private readonly CloudTransferCoordinator _cloudTransfers;
    private readonly CloudTransferStateService _cloudState;
    private readonly TaskCoordinator _tasks;
    private readonly WorkerOptions _options;
    private readonly GameOperationLock _gameLock;
    private readonly BackupValidationService _validator = new();
    private readonly ILogger<BackupOrchestrator> _logger;
    private readonly IHostApplicationLifetime? _lifetime;
    private int _backupAllInFlight;

    public BackupOrchestrator(
        GameCatalogService catalog,
        SqliteStateStore store,
        LudusaviClient ludusavi,
        RcloneClient rclone,
        CloudTransferCoordinator cloudTransfers,
        CloudTransferStateService cloudState,
        TaskCoordinator tasks,
        WorkerOptions options,
        GameOperationLock gameLock,
        ILogger<BackupOrchestrator> logger,
        IHostApplicationLifetime? lifetime = null)
    {
        _catalog = catalog;
        _store = store;
        _ludusavi = ludusavi;
        _rclone = rclone;
        _cloudTransfers = cloudTransfers;
        _cloudState = cloudState;
        _tasks = tasks;
        _options = options;
        _gameLock = gameLock;
        _logger = logger;
        _lifetime = lifetime;
    }

    public Task<List<TaskStatusDto>> BackupAsync(BackupRequestDto request, CancellationToken token)
        => BackupAsync(request, token, null, null);

    /// <summary>Runs Ludusavi's non-destructive backup preview without creating an archive or task.</summary>
    public async Task<BackupPreviewDto> PreviewAsync(BackupRequestDto request, CancellationToken token)
    {
        var requestedId = request.PlayniteIds.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(requestedId))
            return new BackupPreviewDto { State = "Unavailable", Summary = "请先选择一个游戏，再预览本次备份范围。" };
        var games = await _catalog.GetGamesAsync(token).ConfigureAwait(false);
        var game = games.FirstOrDefault(x => string.Equals(x.PlayniteId, requestedId, StringComparison.OrdinalIgnoreCase));
        if (game == null)
            return new BackupPreviewDto { PlayniteId = requestedId, State = "Unavailable", Summary = "当前游戏已不在 Playnite 清单中，无法预览备份范围。" };
        var pending = _store.BeginProtectionEvidence(requestedId);
        try
        {
            var result = await PreviewCoreAsync(request, game, token).ConfigureAwait(false);
            var state = result.HasData ? ProtectionRuleState.Ready
                : result.State == "NoData" ? ProtectionRuleState.NoData : ProtectionRuleState.Failed;
            if (!_store.CompleteProtectionEvidence(requestedId, pending, state, result.Summary))
                return new BackupPreviewDto { PlayniteId = requestedId, State = "Unavailable", Summary = "备份范围已变化，请重新预览。" };
            return result;
        }
        catch
        {
            _store.CompleteProtectionEvidence(requestedId, pending, ProtectionRuleState.Failed, "预览已取消或失败，请重试。");
            throw;
        }
    }

    private async Task<BackupPreviewDto> PreviewCoreAsync(BackupRequestDto request, GameDescriptorDto game, CancellationToken token)
    {
        var preview = new BackupPreviewDto { PlayniteId = game.PlayniteId, GameName = game.Name };
        if (!_ludusavi.IsAvailable)
        {
            preview.State = "Unavailable";
            preview.Summary = "Ludusavi 尚未配置或可执行文件不可用，暂时无法扫描备份路径。";
            return preview;
        }

        var matches = await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
        if (!matches.TryGetValue(game.PlayniteId, out var match) || string.IsNullOrWhiteSpace(match.Name))
        {
            preview.State = "Unavailable";
            preview.Summary = "当前游戏尚未匹配 Ludusavi 存档规则，无法识别本次备份路径。";
            return preview;
        }

        var operation = await _ludusavi.BackupGameAsync(_store, game.PlayniteId, match.Name, request.Force, true, token).ConfigureAwait(false);
        if (!operation.Success)
        {
            preview.State = "Error";
            preview.Summary = "备份范围预览失败，未创建归档。";
            preview.Detail = operation.ErrorMessage;
            return preview;
        }
        if (!operation.Json.HasValue)
        {
            preview.State = "Error";
            preview.Summary = "Ludusavi 没有返回可解析的预览数据，未创建归档。";
            return preview;
        }
        if (LudusaviResultParser.SomeGamesFailed(operation.Json.Value))
        {
            preview.State = "Error";
            preview.Summary = "Ludusavi 未能完成本次范围扫描，未创建归档。";
            preview.Detail = operation.RawOutput;
            return preview;
        }

        var snapshot = LudusaviResultParser.ParseOperationSnapshot(
            operation.Json.Value,
            match.Name,
            "preview",
            DateTime.UtcNow);
        preview.GeneratedUtc = DateTime.UtcNow;
        preview.PathCount = snapshot.FileCount;
        preview.TotalBytes = snapshot.TotalBytes;
        preview.Paths = snapshot.Files
            .Take(PreviewPathLimit)
            .Select(file => new BackupPreviewPathDto { Path = file.RelativePath, SizeBytes = file.SizeBytes })
            .ToList();
        preview.State = preview.PathCount > 0 ? "Ready" : "NoData";
        preview.Summary = preview.PathCount > 0
            ? $"本次备份将扫描 {preview.PathCount} 个路径，预计纳入 {FormatBytes(preview.TotalBytes)}。"
            : "扫描已完成，但当前没有识别到可纳入备份的路径。";
        preview.Detail = operation.WarningText;
        return preview;
    }

    private async Task<List<TaskStatusDto>> BackupAsync(
        BackupRequestDto request,
        CancellationToken token,
        ISet<string>? completedGameIds,
        Func<int, int, GameDescriptorDto, bool, Task>? progressCallback,
        Func<GameDescriptorDto, string>? notificationIssueIdSelector = null)
    {
        var games = await _catalog.GetGamesAsync(token).ConfigureAwait(false);
        var matches = await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
        if (request.PlayniteIds.Count > 0)
        {
            games = games
                .Where(x => request.PlayniteIds.Contains(x.PlayniteId, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }

        var totalGames = games.Count;
        var processedGames = completedGameIds == null
            ? 0
            : games.Count(x => completedGameIds.Contains(x.PlayniteId));
        async Task ReportProcessedAsync(GameDescriptorDto game, bool completed)
        {
            if (completed && completedGameIds != null)
                completedGameIds.Add(game.PlayniteId);
            processedGames++;
            if (progressCallback != null)
                await progressCallback(processedGames, totalGames, game, completed).ConfigureAwait(false);
        }

        var results = new List<TaskStatusDto>();
        var requestLabel = GetRequestLabel(request.Reason);
        foreach (var game in games)
        {
            if (completedGameIds?.Contains(game.PlayniteId) == true)
                continue;

            if (!_ludusavi.IsAvailable)
            {
                var task = await _tasks.RunAsync(
                    "Backup",
                    game.PlayniteId,
                    game.Name,
                    (_, _) => Task.FromException(new WorkerOperationException(
                        "LUDUSAVI_NOT_CONFIGURED",
                        "Ludusavi 尚未配置或可执行文件不存在。",
                        _options.LudusaviExecutable)),
                    token, request.NotificationSessionId, requestId: request.RequestId,
                    notificationIssueId: notificationIssueIdSelector?.Invoke(game) ?? request.NotificationIssueId).ConfigureAwait(false);
                results.Add(task);
                await ReportProcessedAsync(game, task.State == TaskState.Succeeded).ConfigureAwait(false);
                continue;
            }

            if (!matches.TryGetValue(game.PlayniteId, out var match) || string.IsNullOrWhiteSpace(match.Name))
            {
                if (request.PlayniteIds.Count > 0)
                {
                    var task = await _tasks.RunAsync(
                        "Backup",
                        game.PlayniteId,
                        game.Name,
                        (_, _) => Task.FromException(new WorkerOperationException(
                            "LUDUSAVI_GAME_UNMATCHED",
                            "该游戏尚未匹配到 Ludusavi 存档规则。",
                            game.Name)),
                        token, request.NotificationSessionId, requestId: request.RequestId,
                        notificationIssueId: notificationIssueIdSelector?.Invoke(game) ?? request.NotificationIssueId).ConfigureAwait(false);
                    results.Add(task);
                    await ReportProcessedAsync(game, task.State == TaskState.Succeeded).ConfigureAwait(false);
                }
                else
                    await ReportProcessedAsync(game, false).ConfigureAwait(false);
                continue;
            }

            using var lease = await _gameLock.AcquireAsync(game.PlayniteId, GameOperationKind.Backup, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
            if (lease == null)
            {
                var task = await _tasks.RunAsync(
                    "Backup",
                    game.PlayniteId,
                    game.Name,
                    (_, _) => Task.FromException(new WorkerOperationException(
                        "GAME_OPERATION_BUSY",
                        "该游戏已有备份、恢复或媒体操作正在执行，已跳过本次备份。",
                        game.PlayniteId)),
                    token, request.NotificationSessionId, requestId: request.RequestId,
                    notificationIssueId: notificationIssueIdSelector?.Invoke(game) ?? request.NotificationIssueId).ConfigureAwait(false);
                results.Add(task);
                await ReportProcessedAsync(game, task.State == TaskState.Succeeded).ConfigureAwait(false);
                continue;
            }

            var evidence = _store.BeginProtectionEvidence(game.PlayniteId);
            var completedTask = await _tasks.RunAsync(
                "Backup",
                game.PlayniteId,
                game.Name,
                async (progress, ct) =>
                {
                    await progress.ReportAsync(10, $"{requestLabel}：正在扫描存档").ConfigureAwait(false);
                    var previousVersions = await _store.GetBackupVersionsAsync(game.PlayniteId, ct).ConfigureAwait(false);
                    // SQLite can lag a completed CLI write (e.g. after a Worker crash).
                    // Inventory this title only, without reconciling or deleting any rows yet.
                    var priorIds = previousVersions.Select(version => version.BackupId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var root = _options.LudusaviBackupDirectory;
                    string? parentId = null;
                    if (priorIds.Count != 0 || (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()))
                    {
                        var (live, _, _) = await ReadHistoryAsync(game.PlayniteId, match.Name, ct).ConfigureAwait(false);
                        priorIds.UnionWith(live.Select(version => version.BackupId));
                        parentId = live.MaxBy(version => version.CreatedUtc)?.BackupId;
                    }
                    // Adjacent manual, exit and timer requests can share a Ludusavi ZIP name.
                    // Hold the existing per-game lease until the occupied second has passed.
                    await PreRestoreRetention.WaitForAvailableTimestampAsync(priorIds, ct).ConfigureAwait(false);
                    var operation = await _ludusavi
                        .BackupGameAsync(_store, game.PlayniteId, match.Name, request.Force, false, ct)
                        .ConfigureAwait(false);

                    if (!operation.Success)
                    {
                        throw new WorkerOperationException(
                            operation.ErrorCode,
                            operation.ErrorMessage,
                            BuildDiagnostic(operation));
                    }

                    if (!operation.Json.HasValue)
                    {
                        throw new WorkerOperationException(
                            "LUDUSAVI_EMPTY_RESULT",
                            "Ludusavi 没有返回可解析的备份结果。",
                            operation.RawOutput);
                    }

                    if (LudusaviResultParser.SomeGamesFailed(operation.Json.Value))
                    {
                        throw new WorkerOperationException(
                            "LUDUSAVI_GAME_FAILED",
                            "Ludusavi 报告该游戏备份失败。",
                            operation.RawOutput);
                    }

                    var change = LudusaviResultParser.ParseGameChange(operation.Json.Value, match.Name);
                    await _store.AppendAuditAsync(
                        "Backup",
                        $"Ludusavi 备份结果：{game.Name} / {change}",
                        JsonSerializer.Serialize(new
                        {
                            game.PlayniteId,
                            ludusaviName = match.Name,
                            change,
                            operation.ExitCode,
                            operation.WarningText,
                            output = operation.RawOutput
                        }),
                        ct).ConfigureAwait(false);

                    await progress.ReportAsync(55, $"{requestLabel}：正在校验备份摘要").ConfigureAwait(false);
                    var now = DateTime.UtcNow;
                    var snapshot = LudusaviResultParser.ParseOperationSnapshot(
                        operation.Json.Value,
                        match.Name,
                        $"pending-{now:yyyyMMddHHmmss}",
                        now);

                    _store.CompleteProtectionEvidence(game.PlayniteId, evidence,
                        snapshot.FileCount > 0 ? ProtectionRuleState.Ready : ProtectionRuleState.NoData,
                        snapshot.FileCount > 0 ? "最近扫描发现可备份文件。" : "最近扫描未发现可备份文件。");

                    var previous = previousVersions.FirstOrDefault();
                    var policy = await _store.GetPolicyAsync(game.PlayniteId, ct).ConfigureAwait(false);
                    var previousDomain = previous == null
                        ? null
                        : new GameSaveCenter.Core.Models.BackupSnapshot
                        {
                            BackupId = previous.BackupId,
                            CreatedUtc = previous.CreatedUtc,
                            FileCount = previous.FileCount,
                            TotalBytes = previous.TotalBytes,
                            Files = DeserializeManifest(await _store.GetBackupManifestAsync(game.PlayniteId, previous.BackupId, ct).ConfigureAwait(false))
                        };

                    foreach (var finding in _validator.Validate(snapshot, previousDomain, null, true, policy.AnomalyProtectionLevel))
                    {
                        await _store.AddFindingAsync(
                            game.PlayniteId,
                            new ValidationFindingDto
                            {
                                Severity = finding.Severity,
                                Code = finding.Code,
                                Title = finding.Title,
                                Detail = finding.Detail,
                                SuggestedAction = finding.SuggestedAction
                            },
                            ct).ConfigureAwait(false);
                    }

                    await progress.ReportAsync(70, $"{requestLabel}：正在索引历史版本").ConfigureAwait(false);
                    await RefreshBackupHistoryAsync(game.PlayniteId, match.Name, ct).ConfigureAwait(false);

                    var indexedVersions = await _store.GetBackupVersionsAsync(game.PlayniteId, ct).ConfigureAwait(false);
                    var indexed = indexedVersions.FirstOrDefault(); // newest first, like previousVersions
                    if (indexed == null)
                    {
                        throw new WorkerOperationException(
                            "BACKUP_HISTORY_EMPTY",
                            "本地备份已执行，但没有从 Ludusavi 读取到历史版本。",
                            operation.RawOutput);
                    }

                    if (snapshot.FileCount == 0 && indexed.FileCount > 0)
                        throw new WorkerOperationException("BACKUP_NO_CURRENT_FILES",
                            "未读取到本次存档文件，已保留原有历史记录，未触发上传。");

                    // The operation describes live files, not necessarily a newly written archive.
                    // Even an unchanged scan has fresh timestamps and must not rewrite a manifest.
                    if (change != "Same")
                    {
                        if (!IsConfirmedSnapshotTarget(change, _options.BackupFormat, priorIds, indexedVersions))
                        {
                            const string reason = "无法确认本次存档对应的新版本，未将扫描结果写入历史版本，未触发上传。";
                            const string next = "请刷新历史并核对完整和差异版本，再重试备份。";
                            progress.SetBackupResult(new BackupResultDto { LocalState = "Failed", Summary = reason, Remediation = next });
                            throw new WorkerOperationException("BACKUP_VERSION_UNCONFIRMED", reason + next, operation.RawOutput);
                        }

                        indexed.TotalBytes = snapshot.TotalBytes;
                        indexed.FileCount = snapshot.FileCount;
                        var newVersion = !priorIds.Contains(indexed.BackupId);
                        if (parentId != null && newVersion)
                            indexed.ParentBackupId = parentId;
                        await _store.AddBackupVersionAsync(indexed, JsonSerializer.Serialize(snapshot.Files), ct)
                            .ConfigureAwait(false);
                        if (newVersion)
                            progress.AddSourceReference(new TaskSourceReferenceDto
                            {
                                Kind = TaskSourceReferenceKind.BackupVersion,
                                StableId = indexed.BackupId,
                                PlayniteId = game.PlayniteId,
                                DisplayName = indexed.BackupId
                            });
                    }

                    var backupResult = new BackupResultDto
                    {
                        LocalState = "Succeeded",
                        CloudState = "Disabled",
                        Summary = change == "Same" ? "存档无变化，历史未新增。" : "本地备份已完成，历史版本已保留。"
                    };
                    progress.SetBackupResult(backupResult);

                    if (!_options.SafeModeEnabled && _options.EnableCloudUpload && policy.UploadAfterBackup && _rclone.IsConfigured)
                    {
                        // A fresh local backup starts a new cloud-copy attempt. Do not reuse an old
                        // legacy retry counter from a previous backup, but keep the local backup intact.
                        await _store.RemoveCloudRetryAsync(game.PlayniteId, ct).ConfigureAwait(false);
                        await _cloudState.StartNewAsync(CloudTransferKind.Backup, game.PlayniteId, ct).ConfigureAwait(false);
                        await _store.UpdateGameCloudStateAsync(game.PlayniteId,"Pending",ct).ConfigureAwait(false);
                        await _cloudState.MarkTransferringAsync(CloudTransferKind.Backup, game.PlayniteId, ct).ConfigureAwait(false);
                        backupResult.CloudState = "Transferring";
                        backupResult.Summary = "本地备份已完成，正在复制到云端。";
                        await progress.ReportAsync(82, $"{requestLabel}：正在复制到云端").ConfigureAwait(false);
                        var cloud = await TransferBackupAsync(game.PlayniteId, "backup", backupResult, progress, ct)
                            .ConfigureAwait(false);
                        if (!cloud.Success)
                        {
                            var failure = RcloneFailureClassifier.Classify(cloud.StandardError);
                            var errorCode = RcloneFailureClassifier.GetErrorCode(failure);
                            var cloudState = await ScheduleCloudRetryAsync(game.PlayniteId, errorCode, cloud.StandardError, ct).ConfigureAwait(false);
                            backupResult.CloudState = cloudState;
                            backupResult.Summary = cloudState == "RetryScheduled"
                                ? "本地备份已成功；云端上传已排队等待重试。"
                                : cloudState == "AuthenticationRequired"
                                    ? "本地备份已成功；云端上传需要处理认证。"
                                    : "本地备份已成功；云端镜像失败，本地历史版本仍已保留。";
                            progress.SetBackupResult(backupResult);
                            throw new WorkerOperationException(
                                errorCode,
                                $"本地备份成功，但云端复制失败：{RcloneFailureClassifier.GetUserMessage(failure)}",
                                cloud.StandardError);
                        }
                        await _store.RemoveCloudRetryAsync(game.PlayniteId,ct).ConfigureAwait(false);
                        await _store.UpdateGameCloudStateAsync(game.PlayniteId,"Uploaded",ct).ConfigureAwait(false);
                        await _cloudState.MarkUploadedAsync(CloudTransferKind.Backup, game.PlayniteId, ct).ConfigureAwait(false);
                        backupResult.CloudState = "Uploaded";
                        backupResult.Summary = "本地备份已完成；云端上传成功，尚未进行远端校验。";
                        progress.SetBackupResult(backupResult);
                    }

                    var completion = change switch
                    {
                        "New" => "已创建首个备份版本",
                        "Different" => _options.BackupFormat == BackupStorageFormat.Zip
                            ? "已创建新的历史版本"
                            : "已更新 Simple 当前副本",
                        "Same" => "存档无变化，历史未新增",
                        _ => "备份完成"
                    };
                    await progress.ReportAsync(100, $"{requestLabel}：{completion}").ConfigureAwait(false);
                },
                token, request.NotificationSessionId, requestId: request.RequestId,
                notificationIssueId: notificationIssueIdSelector?.Invoke(game) ?? request.NotificationIssueId).ConfigureAwait(false);
            if (completedTask.State != TaskState.Succeeded)
                _store.CompleteProtectionEvidence(game.PlayniteId, evidence, ProtectionRuleState.Failed, completedTask.Message);
            results.Add(completedTask);
            await ReportProcessedAsync(game, completedTask.State == TaskState.Succeeded).ConfigureAwait(false);
        }

        if (request.PlayniteIds.Count > 0 && results.Count == 0)
        {
            throw new WorkerOperationException(
                "BACKUP_GAME_NOT_FOUND",
                "没有找到需要备份的游戏。",
                string.Join(",", request.PlayniteIds));
        }

        return results;
    }

    internal static bool IsConfirmedSnapshotTarget(string change, BackupStorageFormat format,
        IReadOnlySet<string> priorIds, IReadOnlyList<BackupVersionDto> newestFirst)
    {
        if (change is not ("New" or "Different") || newestFirst.Count == 0) return false;
        var latest = newestFirst[0];
        // Ludusavi may report Different without creating a ZIP when returning to the
        // full version after a locked differential. A named archive is immutable.
        if (priorIds.Contains(latest.BackupId))
            return format == BackupStorageFormat.Simple && latest.BackupId == "."
                && !latest.IsLocked && newestFirst.Count == 1;
        return newestFirst.Skip(1).All(version => priorIds.Contains(version.BackupId));
    }

    private static string FormatBytes(long bytes) => ByteSizeFormatter.Format(bytes);

    /// <summary>Creates a durable full-library backup job and returns its queued status immediately.
    /// The request is stored before the background operation starts, so an unexpected Worker exit
    /// leaves enough information for the next Worker instance to resume the unfinished job.</summary>
    public async Task<List<TaskStatusDto>> SubmitAllAsync(BackupRequestDto request, CancellationToken token)
    {
        if (Interlocked.CompareExchange(ref _backupAllInFlight, 1, 0) != 0)
        {
            _logger.LogInformation("Backup-all submission ignored: a full-library backup is already running.");
            var current = await _store.GetActiveBackupAllJobAsync(token).ConfigureAwait(false);
            return current == null ? new List<TaskStatusDto>() : new List<TaskStatusDto> { current.ToTaskStatus() };
        }

        try
        {
            var current = await _store.GetActiveBackupAllJobAsync(token).ConfigureAwait(false);
            if (current != null)
            {
                _logger.LogInformation("Resuming the existing durable backup-all job {JobId}.", current.JobId);
                _ = RunAllBackgroundAsync(current, _lifetime?.ApplicationStopping ?? token);
                return new List<TaskStatusDto> { current.ToTaskStatus() };
            }

            var job = new BackupAllJobRecord
            {
                JobId = Guid.NewGuid().ToString("N"),
                RequestJson = JsonSerializer.Serialize(request),
                CreatedUtc = DateTime.UtcNow,
                WorkerSessionId = _options.WorkerSessionId,
                Message = "等待执行"
            };
            await _store.CreateBackupAllJobAsync(job, token).ConfigureAwait(false);
            _ = RunAllBackgroundAsync(job, _lifetime?.ApplicationStopping ?? token);
            return new List<TaskStatusDto> { job.ToTaskStatus() };
        }
        catch
        {
            Interlocked.Exchange(ref _backupAllInFlight, 0);
            throw;
        }
    }

    /// <summary>Starts an unfinished durable full-library job after storage reconciliation.</summary>
    public async Task ResumePendingAsync(CancellationToken token)
    {
        var job = await _store.GetActiveBackupAllJobAsync(token).ConfigureAwait(false);
        if (job == null || Interlocked.CompareExchange(ref _backupAllInFlight, 1, 0) != 0)
            return;

        _logger.LogInformation("Resuming unfinished backup-all job {JobId} from durable state.", job.JobId);
        _ = RunAllBackgroundAsync(job, token);
    }

    private async Task RunAllBackgroundAsync(BackupAllJobRecord job, CancellationToken token)
    {
        try
        {
            var request = JsonSerializer.Deserialize<BackupRequestDto>(job.RequestJson)
                ?? throw new WorkerOperationException("BACKUP_ALL_REQUEST_INVALID", "整库备份任务请求已损坏，无法恢复。", job.JobId);
            request.PlayniteIds ??= new List<string>();
            request.PlayniteIds.Clear();

            job.State = TaskState.Running;
            job.StartedUtc ??= DateTime.UtcNow;
            job.WorkerSessionId = _options.WorkerSessionId;
            job.Message = "正在准备整库备份";
            await _store.UpdateBackupAllJobAsync(job, CancellationToken.None).ConfigureAwait(false);

            var completedGameIds = DeserializeGameIds(job.CompletedGameIdsJson);
            var result = await _tasks.RunAsync(
                "BackupAll",
                string.Empty,
                "全部游戏",
                async (progress, operationToken) =>
                {
                    var results = await BackupAsync(
                        request,
                        operationToken,
                        completedGameIds,
                        async (processed, total, game, completed) =>
                        {
                            job.ProgressPercent = total <= 0 ? 100 : Math.Clamp(processed * 100 / total, 0, 99);
                            job.CurrentGameId = game.PlayniteId;
                            job.Message = completed
                                ? $"正在处理整库备份：{processed}/{total} · {game.Name}"
                                : $"已记录结果：{processed}/{total} · {game.Name}";
                            job.CompletedGameIdsJson = JsonSerializer.Serialize(completedGameIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
                            await _store.UpdateBackupAllJobAsync(job, CancellationToken.None).ConfigureAwait(false);
                            await progress.ReportWorkAsync(
                                processed,
                                total,
                                "游戏",
                                job.Message,
                                job.ProgressPercent).ConfigureAwait(false);
                        }, game => CreateBackupAllGameIssueId(
                            string.IsNullOrWhiteSpace(request.NotificationIssueId) ? job.JobId : request.NotificationIssueId,
                            game.PlayniteId)).ConfigureAwait(false);

                    operationToken.ThrowIfCancellationRequested();
                    var failed = results.Count(x => x.State == TaskState.Failed);
                    var cancelled = results.Count(x => x.State == TaskState.Cancelled);
                    if (failed > 0 || cancelled > 0)
                    {
                        throw new WorkerOperationException(
                            "BACKUP_ALL_PARTIAL_FAILURE",
                            $"整库备份已处理，但有 {failed} 个游戏失败、{cancelled} 个游戏取消。",
                            string.Join("；", results.Where(x => x.State is TaskState.Failed or TaskState.Cancelled)
                                .Take(8)
                                .Select(x => $"游戏：{x.GameName}；{x.DetailMessage}")));
                    }

                    await progress.ReportAsync(100, results.Count == 0 ? "整库备份没有发现可执行的匹配游戏" : "整库备份已完成").ConfigureAwait(false);
                },
                token,
                request.NotificationSessionId,
                job.JobId,
                job.CreatedUtc,
                request.RequestId,
                notificationIssueId: request.NotificationIssueId).ConfigureAwait(false);

            job.State = result.State;
            job.ProgressPercent = result.ProgressPercent;
            job.Message = result.Message;
            job.FinishedUtc = result.FinishedUtc ?? DateTime.UtcNow;
            job.ErrorCode = result.ErrorCode;
            job.ErrorMessage = result.ErrorMessage;
            job.CompletedGameIdsJson = JsonSerializer.Serialize(completedGameIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            await _store.UpdateBackupAllJobAsync(job, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Background backup-all failed for job {JobId}.", job.JobId);
            job.State = ex is OperationCanceledException ? TaskState.Cancelled : TaskState.Failed;
            job.ProgressPercent = Math.Clamp(job.ProgressPercent, 0, 99);
            job.Message = job.State == TaskState.Cancelled ? "已取消" : "整库备份失败";
            job.FinishedUtc = DateTime.UtcNow;
            if (ex is WorkerOperationException workerError)
            {
                job.ErrorCode = workerError.Code;
                job.ErrorMessage = string.IsNullOrWhiteSpace(workerError.DiagnosticDetail)
                    ? workerError.Message
                    : $"{workerError.Message} | {workerError.DiagnosticDetail}";
            }
            else
            {
                job.ErrorCode = ex.GetType().Name;
                job.ErrorMessage = ex.Message;
            }
            try { await _store.UpdateBackupAllJobAsync(job, CancellationToken.None).ConfigureAwait(false); }
            catch (Exception persistError) { _logger.LogError(persistError, "Could not persist backup-all failure for job {JobId}.", job.JobId); }
        }
        finally
        {
            Interlocked.Exchange(ref _backupAllInFlight, 0);
        }
    }

    private static string CreateBackupAllGameIssueId(string rootIssueId, string gameId)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            (rootIssueId ?? string.Empty) + "\n" + (gameId ?? string.Empty)));
        return "backupall-game:" + Convert.ToHexString(bytes);
    }

    private static HashSet<string> DeserializeGameIds(string json)
    {
        try
        {
            var ids = JsonSerializer.Deserialize<List<string>>(json);
            return new HashSet<string>(ids?.Where(x => !string.IsNullOrWhiteSpace(x)) ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static List<GameSaveCenter.Core.Models.FileManifestEntry> DeserializeManifest(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<GameSaveCenter.Core.Models.FileManifestEntry>>(json)
                ?? new List<GameSaveCenter.Core.Models.FileManifestEntry>();
        }
        catch (JsonException)
        {
            return new List<GameSaveCenter.Core.Models.FileManifestEntry>();
        }
    }

    /// <summary>
    /// Repeats only the safe one-way cloud copy after a local backup already succeeded.
    /// It deliberately does not create another Ludusavi version.
    /// </summary>
    public async Task<TaskStatusDto> RetryCloudUploadAsync(string playniteId,CancellationToken token,string notificationIssueId = "", bool background = false)
    {
        var game=await _catalog.GetGameAsync(playniteId,token).ConfigureAwait(false)
                 ??throw new WorkerOperationException("CLOUD_GAME_NOT_FOUND","找不到需要重试云端上传的游戏。",playniteId);
        using var lease = await _gameLock.AcquireAsync(playniteId, GameOperationKind.CloudUpload, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (lease == null)
            throw new WorkerOperationException("GAME_OPERATION_BUSY","该游戏已有操作正在执行，已跳过云端上传重试。",playniteId);
        var result = await _tasks.RunAsync("CloudUpload",game.PlayniteId,game.Name,async(progress,ct)=>
        {
            var backupResult = new BackupResultDto
            {
                LocalState = "Succeeded",
                CloudState = "Transferring",
                Summary = "本地历史版本已保留，正在重试云端上传。"
            };
            progress.SetBackupResult(backupResult);
            await _store.UpdateGameCloudStateAsync(game.PlayniteId,"Pending",ct).ConfigureAwait(false);
            await _cloudState.MarkTransferringAsync(CloudTransferKind.Backup, game.PlayniteId, ct).ConfigureAwait(false);
            await progress.ReportAsync(10,"正在重新复制本地备份到云端").ConfigureAwait(false);
            var cloud = await TransferBackupAsync(game.PlayniteId, "backup retry", backupResult, progress, ct, background)
                .ConfigureAwait(false);
            if(!cloud.Success)
            {
                var failure = RcloneFailureClassifier.Classify(cloud.StandardError);
                var errorCode = RcloneFailureClassifier.GetErrorCode(failure);
                var cloudState = await ScheduleCloudRetryAsync(game.PlayniteId,errorCode,cloud.StandardError,ct).ConfigureAwait(false);
                backupResult.CloudState = cloudState;
                backupResult.Summary = cloudState == "RetryScheduled"
                    ? "本地历史版本已保留；云端上传重试仍在排队。"
                    : cloudState == "AuthenticationRequired"
                        ? "本地历史版本已保留；云端上传仍需要处理认证。"
                        : "本地历史版本已保留；云端镜像重试失败。";
                progress.SetBackupResult(backupResult);
                throw new WorkerOperationException(errorCode,$"云端复制重试失败：{RcloneFailureClassifier.GetUserMessage(failure)}",cloud.StandardError);
            }
            await _store.RemoveCloudRetryAsync(game.PlayniteId,ct).ConfigureAwait(false);
            await _store.UpdateGameCloudStateAsync(game.PlayniteId,"Uploaded",ct).ConfigureAwait(false);
            await _cloudState.MarkUploadedAsync(CloudTransferKind.Backup, game.PlayniteId, ct).ConfigureAwait(false);
            backupResult.CloudState = "Uploaded";
            backupResult.Summary = "本地历史版本已保留；云端上传成功，尚未进行远端校验。";
            progress.SetBackupResult(backupResult);
            await progress.ReportAsync(100,"云端复制重试完成").ConfigureAwait(false);
        },token,sourceReferences: new[]
        {
            new TaskSourceReferenceDto
            {
                Kind = TaskSourceReferenceKind.CloudTransfer,
                StableId = CloudTransferStateService.GetTransferKey(CloudTransferKind.Backup, game.PlayniteId),
                PlayniteId = game.PlayniteId,
                DisplayName = "备份云队列",
                Detail = "仅重试已保留的本地备份副本"
            }
        },notificationIssueId: notificationIssueId).ConfigureAwait(false);
        return result;
    }

    private async Task<ProcessResult> TransferBackupAsync(string id, string operation,
        BackupResultDto backupResult, TaskProgress progress, CancellationToken token, bool background = false)
    {
        try
        {
            return await _cloudTransfers.RunUploadAsync(operation,
                ct => BackupCloudScope.TransferAsync(_store, _options, _rclone, id, false, ct, background: background), token,
                CloudTransferStateService.GetTransferKey(CloudTransferKind.Backup, id)).ConfigureAwait(false);
        }
        catch (WorkerOperationException ex) when (ex.Code is BackupCloudScope.Invalid or BackupCloudScope.Paused or BackupCloudScope.OutsideWindow or BackupCloudScope.QueuePaused)
        {
            // A policy denial must not be reclassified as a transient provider failure.
            // Retire the legacy row as well, otherwise it resurrects the durable queue.
            if (ex.Code is BackupCloudScope.OutsideWindow or BackupCloudScope.QueuePaused)
            {
                var next = ex.Code == BackupCloudScope.QueuePaused ? DateTime.UtcNow :
                    CloudUploadWindowPolicy.GetNextAllowedStartUtc(DateTime.UtcNow,
                    _options.CloudUploadAllowedStartMinute, _options.CloudUploadAllowedEndMinute);
                var existing = await _store.GetCloudTransferAsync(
                    CloudTransferStateService.GetTransferKey(CloudTransferKind.Backup, id), token).ConfigureAwait(false);
                await _store.DeferCloudRetryAsync(id, next, ex.Message, token).ConfigureAwait(false);
                await _cloudState.RecordRetryScheduledAsync(CloudTransferKind.Backup, id,
                    existing?.AttemptCount ?? 0, next, ex.Code, ex.Message, token).ConfigureAwait(false);
                backupResult.CloudState = "RetryScheduled";
            }
            else
            {
                await _store.RemoveCloudRetryAsync(id, token).ConfigureAwait(false);
                await _cloudState.MarkPausedAsync(CloudTransferKind.Backup, id, ex.Message, token).ConfigureAwait(false);
                backupResult.CloudState = "Paused";
            }
            await _store.UpdateGameCloudStateAsync(id, backupResult.CloudState, token).ConfigureAwait(false);
            backupResult.Summary = "本地备份已保留；" + ex.Message;
            progress.SetBackupResult(backupResult);
            throw;
        }
    }

    private async Task<string> ScheduleCloudRetryAsync(string playniteId, string errorCode, string error, CancellationToken token)
    {
        var now = DateTime.UtcNow;
        if (!RcloneFailureClassifier.IsRetryable(errorCode))
        {
            await _store.RemoveCloudRetryAsync(playniteId, token).ConfigureAwait(false);
            await _store.UpdateGameCloudStateAsync(playniteId,
                string.Equals(errorCode, "RCLONE_AUTH_FAILED", StringComparison.OrdinalIgnoreCase) ? "AuthenticationRequired" : "Failed", token).ConfigureAwait(false);
            await _store.AppendAuditAsync("CloudRetry", $"云端复制失败（{errorCode}），未安排自动重试", error, token).ConfigureAwait(false);
            if (string.Equals(errorCode, "RCLONE_AUTH_FAILED", StringComparison.OrdinalIgnoreCase))
                await _cloudState.MarkAuthenticationRequiredAsync(CloudTransferKind.Backup, playniteId, errorCode, error, token).ConfigureAwait(false);
            else
                await _cloudState.MarkFailedAsync(CloudTransferKind.Backup, playniteId, errorCode, error, token).ConfigureAwait(false);
            return string.Equals(errorCode, "RCLONE_AUTH_FAILED", StringComparison.OrdinalIgnoreCase)
                ? "AuthenticationRequired"
                : "Failed";
        }
        var existing = await _store.GetCloudRetryAsync(playniteId, token).ConfigureAwait(false);
        var completedAutomaticRetries = existing?.RetryCount ?? 0;
        if (CloudRetryPolicy.IsAutomaticRetryLimitReached(completedAutomaticRetries))
        {
            await _store.RemoveCloudRetryAsync(playniteId, token).ConfigureAwait(false);
            await _store.UpdateGameCloudStateAsync(playniteId, "Failed", token).ConfigureAwait(false);
            await _store.AppendAuditAsync("CloudRetry", $"云端复制的 {CloudRetryPolicy.MaximumAutomaticRetries} 次自动重试均失败，已停止自动重试", error, token).ConfigureAwait(false);
            await _cloudState.MarkFailedAsync(CloudTransferKind.Backup, playniteId, errorCode, error, token).ConfigureAwait(false);
            return "Failed";
        }

        var retryCount = completedAutomaticRetries + 1;
        var entry = new CloudRetryQueueEntry
        {
            PlayniteId = playniteId, RetryCount = retryCount,
            NextAttemptUtc = CloudRetryPolicy.GetNextAttemptUtc(retryCount, now),
            LastError = error, CreatedUtc = existing?.CreatedUtc ?? now, UpdatedUtc = now
        };
        await _store.UpsertCloudRetryAsync(entry, token).ConfigureAwait(false);
        await _cloudState.RecordRetryScheduledAsync(CloudTransferKind.Backup, playniteId, retryCount, entry.NextAttemptUtc, errorCode, error, token).ConfigureAwait(false);
        await _store.UpdateGameCloudStateAsync(playniteId, "RetryScheduled", token).ConfigureAwait(false);
        await _store.AppendAuditAsync("CloudRetry", $"云端复制失败，已排程第 {retryCount} 次自动重试", error, token).ConfigureAwait(false);
        return "RetryScheduled";
    }

    public async Task RefreshBackupHistoryAsync(string playniteId, string ludusaviName, CancellationToken token)
    {
        // Ludusavi reports "unknownGames" for a named archive that has never been created.
        // A newly enabled synthetic title is not a failed reconciliation or a fake version.
        if (ludusaviName.StartsWith("GameSaveCenter-", StringComparison.Ordinal)
            && await _store.GetManagedRulesAsync(playniteId, token).ConfigureAwait(false) is { Synthetic: true } owner
            && owner.Title == ludusaviName
            && !Directory.Exists(Path.Combine(_options.LudusaviBackupDirectory, ludusaviName))
            && (await _store.GetBackupVersionsAsync(playniteId, token).ConfigureAwait(false)).Count == 0) return;
        var (versions, raw, missing) = await ReadHistoryAsync(playniteId, ludusaviName, token).ConfigureAwait(false);
        if (missing) return; // No named inventory: never authorize removal of cached rows.
        await _store.AppendAuditAsync(
            "BackupHistory",
            $"已同步 {ludusaviName} 的 {versions.Count} 个历史版本",
            raw,
            token).ConfigureAwait(false);

        await _store.RemoveMissingBackupVersionsAsync(
            playniteId,
            versions.Select(x => x.BackupId).ToArray(),
            token).ConfigureAwait(false);
        foreach (var version in versions)
        {
            await _store.AddBackupVersionAsync(version, "{}", token).ConfigureAwait(false);
        }
    }

    private async Task<(List<BackupVersionDto> Versions, string Raw, bool Missing)> ReadHistoryAsync(
        string playniteId, string ludusaviName, CancellationToken token)
    {
        var listed = await _ludusavi.ListBackupsAsync(new[] { ludusaviName }, token).ConfigureAwait(false);
        if (IsMissingTitle(listed, ludusaviName)
            && (await _store.GetBackupVersionsAsync(playniteId, token).ConfigureAwait(false)).Count == 0)
            return (new(), listed.RawOutput, true);
        if (!listed.Success)
        {
            throw new WorkerOperationException(
                listed.ErrorCode,
                "读取 Ludusavi 历史版本失败：" + listed.ErrorMessage,
                BuildDiagnostic(listed));
        }
        if (!listed.Json.HasValue)
        {
            throw new WorkerOperationException(
                "LUDUSAVI_BACKUPS_EMPTY_RESULT",
                "Ludusavi 没有返回历史版本 JSON。",
                listed.RawOutput);
        }

        var versions = LudusaviResultParser.ParseBackupList(listed.Json.Value, playniteId, ludusaviName);
        var reportedCount = LudusaviResultParser.GetReportedBackupCount(listed.Json.Value, ludusaviName);
        if (LudusaviResultParser.SomeGamesFailed(listed.Json.Value) || reportedCount != versions.Count
            || versions.Select(version => version.BackupId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != versions.Count)
        {
            throw new WorkerOperationException(
                "LUDUSAVI_BACKUP_LIST_PARSE_FAILED",
                "无法完整核对 Ludusavi 历史版本，请检查备份目录并刷新历史。",
                listed.RawOutput);
        }

        return (versions, listed.RawOutput, false);
    }

    // 0.31.0 returns an empty games object for a known title without archives,
    // or an explicit unknownGames error for a title outside the current profile.
    internal static bool IsMissingTitle(LudusaviCommandResult result, string title)
    {
        static bool EmptyGames(JsonElement root) => root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("games", out var games) && games.ValueKind == JsonValueKind.Object && !games.EnumerateObject().Any();
        if (result.Success)
            return result.Json is { } json && EmptyGames(json) && !json.TryGetProperty("errors", out _);
        if (result.ErrorCode != "LUDUSAVI_EXIT" || result.ExitCode != 1) return false;
        try
        {
            using var document = JsonDocument.Parse(result.RawOutput);
            var root = document.RootElement;
            return EmptyGames(root)
                && root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object && errors.EnumerateObject().Count() == 1
                && errors.TryGetProperty("unknownGames", out var missing) && missing.ValueKind == JsonValueKind.Array
                && missing.GetArrayLength() == 1 && missing[0].ValueKind == JsonValueKind.String && missing[0].GetString() == title;
        }
        catch (JsonException) { return false; }
    }

    private static string BuildDiagnostic(LudusaviCommandResult result)
    {
        return JsonSerializer.Serialize(new
        {
            result.ExitCode,
            result.WarningText,
            result.RawOutput
        });
    }

    private static string GetRequestLabel(string? reason) => reason switch
    {
        "DuringPlay" => "游玩中定时备份",
        "GameStopped" => "退出后自动备份",
        "ManualAll" => "全部手动备份",
        "Manual" => "手动备份",
        _ => "备份"
    };
}
