using System.Collections.Concurrent;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Models;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// Global retention simulation across every game. Preview is read-only; apply requires a
/// second confirmation and only deletes ZIP archives below the configured backup root.
/// Locked, PreRestore and healthy restore points are never deleted.
/// </summary>
public sealed class RetentionSimulationService
{
    private static readonly TimeSpan MaximumPreviewAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaximumFutureClockSkew = TimeSpan.FromMinutes(1);
    private const string QuarantineDirectoryName = ".gsc-retention-quarantine";

    private readonly WorkerOptions _options;
    private readonly SqliteStateStore _store;
    private readonly GameOperationLock _gameLock;
    private readonly ILogger<RetentionSimulationService> _logger;
    private readonly ConcurrentDictionary<string, RetentionPreviewSnapshot> _previews = new(StringComparer.OrdinalIgnoreCase);
    private const int MaximumStoredPreviews = 8;
    internal const int MaximumScenarioVersionCount = 10_000;
    private readonly TimeSpan _gameLockTimeout;
    private readonly int _maximumScenarioVersionCount;
    private readonly Func<CancellationToken, Task>? _beforeScenarioRevalidation;

    public RetentionSimulationService(WorkerOptions options, SqliteStateStore store, ILogger<RetentionSimulationService> logger, GameOperationLock? gameLock = null, TimeSpan? gameLockTimeout = null)
        : this(options, store, logger, gameLock, gameLockTimeout, MaximumScenarioVersionCount, null)
    {
    }

    internal RetentionSimulationService(
        WorkerOptions options,
        SqliteStateStore store,
        ILogger<RetentionSimulationService> logger,
        GameOperationLock? gameLock,
        TimeSpan? gameLockTimeout,
        int maximumScenarioVersionCount,
        Func<CancellationToken, Task>? beforeScenarioRevalidation)
    {
        if (maximumScenarioVersionCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumScenarioVersionCount));

        _options = options;
        _store = store;
        _gameLock = gameLock ?? new GameOperationLock();
        _logger = logger;
        _gameLockTimeout = gameLockTimeout ?? TimeSpan.FromSeconds(10);
        _maximumScenarioVersionCount = maximumScenarioVersionCount;
        _beforeScenarioRevalidation = beforeScenarioRevalidation;
    }

    public async Task<RetentionSimulationPreviewDto> PreviewAsync(CancellationToken token)
    {
        var (versions, policies) = await LoadAsync(token).ConfigureAwait(false);
        var generatedUtc = DateTime.UtcNow;
        var plans = BuildPlans(versions, policies, generatedUtc);
        var previewId = Guid.NewGuid().ToString("N");
        var candidates = plans
            .SelectMany(x => x.Plan.DeleteCandidates.Select(candidate => ToFingerprint(x.PlayniteId, x.Policy, x.Versions, candidate)))
            .ToList();
        StorePreview(new RetentionPreviewSnapshot(previewId, generatedUtc, candidates));
        var quarantine = await GetQuarantineStatusAsync(token).ConfigureAwait(false);
        var preview = new RetentionSimulationPreviewDto
        {
            PreviewId = previewId,
            GeneratedUtc = generatedUtc,
            ExistingVersionCount = versions.Count,
            KeepVersionCount = plans.Sum(x => x.Plan.Keep.Count),
            DeleteCandidateCount = plans.Sum(x => x.Plan.DeleteCandidates.Count),
            HealthProtectedCount = plans.Sum(x => x.Plan.HealthProtected.Count),
            UserLockedCount = versions.Count(x => x.IsLocked),
            PreRestoreCount = versions.Count(x => x.IsPreRestore),
            EstimatedReleaseBytes = plans.Sum(x => x.Plan.DeleteCandidates.Sum(y => Math.Max(0, y.TotalBytes))),
            PendingQuarantineCount = quarantine.PendingCount,
            PendingQuarantineBytes = quarantine.OccupancyBytes,
            RecoveryRequiredCount = quarantine.RecoveryRequiredCount,
            QuarantineOccupancyBytes = quarantine.OccupancyBytes
        };
        preview.Items = plans
            .SelectMany(x => x.Plan.DeleteCandidates.Select(candidate => ToItem(x.PlayniteId, x.GameName, x.Versions, candidate)))
            .OrderByDescending(x => x.TotalBytes)
            .Take(200)
            .ToList();
        var itemHint = preview.DeleteCandidateCount > preview.Items.Count
            ? $"明细按体积展示前 {preview.Items.Count} 条"
            : "已展示全部候选明细";
        preview.Summary = $"现有 {preview.ExistingVersionCount} 个版本，建议保留 {preview.KeepVersionCount} 个，候选清理 {preview.DeleteCandidateCount} 个（预计释放 {preview.EstimatedReleaseDisplay}）；用户锁定 {preview.UserLockedCount}，健康恢复点保护 {preview.HealthProtectedCount}，PreRestore {preview.PreRestoreCount}。{itemHint}。{QuarantineSummaryText(quarantine)}预览只读，清理不会自动执行。";
        return preview;
    }

    public async Task<RetentionScenarioComparisonDto> CompareScenarioAsync(RetentionScenarioComparisonRequestDto request, CancellationToken token)
    {
        ValidateScenarioRequest(request);
        var (versions, policies) = await _store.GetRetentionScenarioSnapshotAsync(token, _maximumScenarioVersionCount).ConfigureAwait(false);
        if (versions.Count > _maximumScenarioVersionCount)
        {
            throw new WorkerOperationException(
                "RETENTION_SCENARIO_VERSION_LIMIT",
                $"情景比较最多支持 {_maximumScenarioVersionCount:N0} 个已索引版本；当前数据超过上限。请缩小库规模后重试。未执行清理。");
        }

        token.ThrowIfCancellationRequested();
        var generatedUtc = DateTime.UtcNow;
        var currentPlans = BuildPlans(versions, policies, generatedUtc);
        token.ThrowIfCancellationRequested();
        var candidatePolicy = new BackupPolicyDto
        {
            KeepRecentAllHours = request.KeepAllForHours,
            KeepDailyDays = request.KeepDailyDays,
            KeepWeeklyWeeks = request.KeepWeeklyWeeks,
            KeepMonthlyMonths = request.KeepMonthlyMonths
        };
        var candidatePlans = BuildPlans(versions, candidatePolicy, generatedUtc);
        token.ThrowIfCancellationRequested();
        var current = SummarizePlans(currentPlans);
        var candidate = SummarizePlans(candidatePlans);
        var gameSummaries = BuildScenarioGameSummaries(currentPlans, candidatePlans, token);
        token.ThrowIfCancellationRequested();

        if (_beforeScenarioRevalidation != null)
            await _beforeScenarioRevalidation(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();

        var (latestVersions, latestPolicies) = await _store.GetRetentionScenarioSnapshotAsync(token, _maximumScenarioVersionCount).ConfigureAwait(false);
        if (latestVersions.Count > _maximumScenarioVersionCount || !ScenarioSnapshotsMatch(versions, policies, latestVersions, latestPolicies))
        {
            return new RetentionScenarioComparisonDto
            {
                GeneratedUtc = default,
                BaselineVersionCount = 0,
                IsExpired = true,
                CandidatePolicyDisplay = RetentionScenarioComparisonDto.FormatPolicy(
                    request.KeepAllForHours,
                    request.KeepDailyDays,
                    request.KeepWeeklyWeeks,
                    request.KeepMonthlyMonths),
                GrowthMinimumMiBPer30Days = request.GrowthMinimumMiBPer30Days,
                GrowthMaximumMiBPer30Days = request.GrowthMaximumMiBPer30Days,
                Summary = "比较期间版本或有效保留策略发生变化，本次结果已过期。请重新生成对比；未执行清理。",
                Assumptions = "情景统计只读；数据快照发生变化时不展示旧明细，也不会产生清理授权。"
            };
        }

        var policyDisplay = RetentionScenarioComparisonDto.FormatPolicy(
            request.KeepAllForHours,
            request.KeepDailyDays,
            request.KeepWeeklyWeeks,
            request.KeepMonthlyMonths);

        return new RetentionScenarioComparisonDto
        {
            GeneratedUtc = generatedUtc,
            BaselineVersionCount = versions.Count,
            CandidatePolicyDisplay = policyDisplay,
            GrowthMinimumMiBPer30Days = request.GrowthMinimumMiBPer30Days,
            GrowthMaximumMiBPer30Days = request.GrowthMaximumMiBPer30Days,
            Current = current,
            Candidate = candidate,
            Games = gameSummaries,
            Summary = $"同一基线 {versions.Count} 个版本：当前策略保留 {current.KeepVersionCount} 个、策略淘汰候选 {current.DeleteCandidateCount} 个；候选策略保留 {candidate.KeepVersionCount} 个、策略淘汰候选 {candidate.DeleteCandidateCount} 个。逐版本差异只读展示，不会执行清理。",
            Assumptions = $"当前侧按每个游戏已生效的保留策略规划；候选侧将“{policyDisplay}”统一应用到所有游戏。锁定、PreRestore 与健康恢复点属于保护计数（去重），不会进入策略淘汰候选。候选体积按索引逻辑大小求和；缺失、不可访问或未通过安全路径检查的归档会在逐版本明细中单独说明，不计作现存归档候选。该逻辑大小不代表磁盘实占或最终可释放空间。增长范围 {request.GrowthMinimumMiBPer30Days}–{request.GrowthMaximumMiBPer30Days} MiB/30 天是用户假设，仅供后续分析，本次不参与保留数量或候选体积计算。"
        };
    }

    private static bool ScenarioSnapshotsMatch(
        IReadOnlyList<BackupVersionDto> baselineVersions,
        IReadOnlyDictionary<string, BackupPolicyDto> baselinePolicies,
        IReadOnlyList<BackupVersionDto> currentVersions,
        IReadOnlyDictionary<string, BackupPolicyDto> currentPolicies)
    {
        if (baselineVersions.Count != currentVersions.Count || baselinePolicies.Count != currentPolicies.Count)
            return false;

        var currentByKey = currentVersions.ToDictionary(ScenarioVersionKey, StringComparer.OrdinalIgnoreCase);
        foreach (var baseline in baselineVersions)
        {
            if (!currentByKey.TryGetValue(ScenarioVersionKey(baseline), out var current)
                || !ScenarioVersionMatches(baseline, current))
            {
                return false;
            }
        }

        foreach (var baseline in baselinePolicies)
        {
            if (!currentPolicies.TryGetValue(baseline.Key, out var current)
                || baseline.Value.KeepRecentAllHours != current.KeepRecentAllHours
                || baseline.Value.KeepDailyDays != current.KeepDailyDays
                || baseline.Value.KeepWeeklyWeeks != current.KeepWeeklyWeeks
                || baseline.Value.KeepMonthlyMonths != current.KeepMonthlyMonths)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ScenarioVersionMatches(BackupVersionDto baseline, BackupVersionDto current)
    {
        var left = baseline.RestoreReadiness;
        var right = current.RestoreReadiness;
        return string.Equals(baseline.PlayniteId, current.PlayniteId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(baseline.BackupId, current.BackupId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(baseline.ParentBackupId, current.ParentBackupId, StringComparison.Ordinal)
            && string.Equals(baseline.ContentFingerprint, current.ContentFingerprint, StringComparison.Ordinal)
            && string.Equals(baseline.LudusaviName, current.LudusaviName, StringComparison.Ordinal)
            && baseline.CreatedUtc == current.CreatedUtc
            && baseline.TotalBytes == current.TotalBytes
            && baseline.FileCount == current.FileCount
            && baseline.IsLocked == current.IsLocked
            && baseline.IsPreRestore == current.IsPreRestore
            && string.Equals(baseline.ArchivePath, current.ArchivePath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(baseline.Comment, current.Comment, StringComparison.Ordinal)
            && string.Equals(baseline.SourceDevice, current.SourceDevice, StringComparison.Ordinal)
            && string.Equals(baseline.OperatingSystem, current.OperatingSystem, StringComparison.Ordinal)
            && (left == null) == (right == null)
            && (left == null || RestoreReadinessMatches(left, right!));
    }

    private static bool RestoreReadinessMatches(RestoreReadinessDto baseline, RestoreReadinessDto current)
        => baseline.Status == current.Status
            && baseline.CheckedUtc == current.CheckedUtc
            && string.Equals(baseline.BackupVersionId, current.BackupVersionId, StringComparison.OrdinalIgnoreCase)
            && baseline.ArchiveReadable == current.ArchiveReadable
            && baseline.ExtractSucceeded == current.ExtractSucceeded
            && baseline.ExpectedFileCount == current.ExpectedFileCount
            && baseline.ActualFileCount == current.ActualFileCount
            && baseline.ExpectedTotalSize == current.ExpectedTotalSize
            && baseline.ActualTotalSize == current.ActualTotalSize
            && string.Equals(baseline.HashValidation, current.HashValidation, StringComparison.Ordinal)
            && baseline.HashCoveredFileCount == current.HashCoveredFileCount
            && baseline.HashEligibleFileCount == current.HashEligibleFileCount
            && baseline.WarningCount == current.WarningCount
            && baseline.ErrorCount == current.ErrorCount
            && string.Equals(baseline.StagingCleanupStatus, current.StagingCleanupStatus, StringComparison.Ordinal)
            && string.Equals(baseline.Summary, current.Summary, StringComparison.Ordinal);

    private static string ScenarioVersionKey(BackupVersionDto version)
        => $"{version.PlayniteId.Length}:{version.PlayniteId}{version.BackupId.Length}:{version.BackupId}";

    public async Task<RetentionSimulationResultDto> ApplyAsync(RetentionSimulationApplyRequestDto request, CancellationToken token)
    {
        if (request == null || !request.Confirmed)
            throw new WorkerOperationException("RETENTION_APPLY_NOT_CONFIRMED", "全局清理需要二次确认；预览只读不会删除任何文件。");
        token.ThrowIfCancellationRequested();
        ValidatePreviewRequest(request);

        if (!_previews.TryRemove(request.PreviewId, out var previewSnapshot))
            throw new WorkerOperationException("RETENTION_PREVIEW_STALE", "全局预览不存在、已被使用或已在 Worker 重启后失效，请刷新预览后再清理。");
        if (DateTime.UtcNow - previewSnapshot.GeneratedUtc > MaximumPreviewAge)
            throw new WorkerOperationException("RETENTION_PREVIEW_STALE", "全局预览已过期，请刷新预览后再清理。");
        if (request.PreviewGeneratedUtc.ToUniversalTime() != previewSnapshot.GeneratedUtc)
            throw new WorkerOperationException("RETENTION_PREVIEW_STALE", "确认的预览不是当前 Worker 保存的预览，请刷新后再清理。");

        var (versions, policies) = await LoadAsync(token).ConfigureAwait(false);
        var applyCutoffUtc = DateTime.UtcNow;
        var plans = BuildPlans(versions, policies, applyCutoffUtc);
        if (!MatchesSnapshot(plans, previewSnapshot.Candidates))
            throw new WorkerOperationException("RETENTION_PREVIEW_STALE", "备份状态在确认前已变化，请刷新全局预览后再清理。");

        var result = new RetentionSimulationResultDto();
        var failures = new List<string>();
        var batchId = Guid.NewGuid().ToString("N");
        await _store.CreateRetentionQuarantineBatchAsync(batchId, previewSnapshot.PreviewId, token).ConfigureAwait(false);
        var batchNeedsRecovery = false;
        var backupRoot = string.IsNullOrWhiteSpace(_options.LudusaviBackupDirectory)
            ? string.Empty
            : Path.GetFullPath(_options.LudusaviBackupDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        foreach (var group in plans)
        {
            token.ThrowIfCancellationRequested();
            using var lease = await _gameLock.AcquireAsync(group.PlayniteId, GameOperationKind.Retention, _gameLockTimeout, token).ConfigureAwait(false);
            if (lease == null)
            {
                result.SkippedBusyCount++;
                failures.Add($"{group.PlayniteId}: 游戏正在执行备份、恢复或媒体操作，已跳过清理候选；请刷新预览后重试。");
                continue;
            }

            // Re-read while holding the same per-game lock used by backup, restore and
            // metadata updates. A preview is a safety handle, not a substitute for this
            // final identity check.
            var liveVersions = await _store.GetBackupVersionsAsync(group.PlayniteId, token).ConfigureAwait(false);
            var livePolicy = await _store.GetPolicyAsync(group.PlayniteId, token).ConfigureAwait(false);
            var liveGroup = BuildPlan(group.PlayniteId, group.GameName, liveVersions, livePolicy, applyCutoffUtc);
            var expectedCandidates = previewSnapshot.Candidates
                .Where(x => string.Equals(x.PlayniteId, group.PlayniteId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!MatchesGroupSnapshot(liveGroup, expectedCandidates))
            {
                result.SkippedChangedCount += Math.Max(expectedCandidates.Count, liveGroup.Plan.DeleteCandidates.Count);
                failures.Add($"{group.PlayniteId}: 候选版本或保留策略在执行前发生变化，已跳过该游戏；请刷新预览后重试。");
                continue;
            }

            foreach (var candidate in liveGroup.Plan.DeleteCandidates)
            {
                token.ThrowIfCancellationRequested();
                var current = liveGroup.Versions.FirstOrDefault(x => string.Equals(x.BackupId, candidate.BackupId, StringComparison.OrdinalIgnoreCase));
                if (current == null) continue;
                var expectedFingerprint = previewSnapshot.Candidates.FirstOrDefault(x =>
                    string.Equals(x.PlayniteId, group.PlayniteId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.BackupId, candidate.BackupId, StringComparison.OrdinalIgnoreCase));
                var snapshot = ToSnapshot(current);
                if (current.IsReusedRestoreProtection || snapshot.IsLocked || snapshot.IsPreRestore || snapshot.IsHealthyRestorePoint)
                {
                    result.SkippedProtectedCount++;
                    continue;
                }
                if (string.IsNullOrWhiteSpace(current.ArchivePath) || !File.Exists(current.ArchivePath))
                {
                    result.SkippedMissingCount++;
                    continue;
                }

                string fullPath;
                try
                {
                    fullPath = Path.GetFullPath(current.ArchivePath);
                }
                catch
                {
                    result.SkippedUnsupportedCount++;
                    continue;
                }
                if (!fullPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                    backupRoot.Length == 0 ||
                    !fullPath.StartsWith(backupRoot, StringComparison.OrdinalIgnoreCase) ||
                    HasReparsePointBoundary(backupRoot, fullPath))
                {
                    result.SkippedUnsupportedCount++;
                    continue;
                }

                if (expectedFingerprint == null || !MatchesArchiveMetadata(expectedFingerprint, fullPath))
                {
                    result.SkippedChangedCount++;
                    failures.Add($"{current.PlayniteId}/{current.BackupId}: 归档文件身份在执行前发生变化，已跳过；请刷新预览后重试。");
                    continue;
                }

                long fileBytes;
                try
                {
                    fileBytes = new FileInfo(fullPath).Length;
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    failures.Add($"{current.PlayniteId}/{current.BackupId}: {ex.Message}");
                    continue;
                }

                try
                {
                    // Recheck immediately before moving. The preview and the initial
                    // identity check are not enough if a path is replaced by a junction
                    // or reparse point while the Worker is processing another game.
                    if (HasReparsePointBoundary(backupRoot, fullPath))
                    {
                        result.SkippedUnsupportedCount++;
                        continue;
                    }
                    if (!MatchesArchiveMetadata(expectedFingerprint, fullPath))
                    {
                        result.SkippedChangedCount++;
                        failures.Add($"{current.PlayniteId}/{current.BackupId}: 归档文件在移动前发生变化，已跳过；请刷新预览后重试。");
                        continue;
                    }

                    // Quarantine first so a database failure can put the archive back. The
                    // quarantine is inside the configured root but has no .zip suffix, so it
                    // cannot be mistaken for a Ludusavi archive during a later scan.
                    var quarantinePath = CreateQuarantinePath(backupRoot, batchId, current.BackupId);
                    Directory.CreateDirectory(Path.GetDirectoryName(quarantinePath)!);
                    var entry = new RetentionQuarantineEntryDto
                    {
                        EntryId = Guid.NewGuid().ToString("N"),
                        BatchId = batchId,
                        PlayniteId = current.PlayniteId,
                        BackupId = current.BackupId,
                        OriginalPath = fullPath,
                        QuarantinePath = quarantinePath,
                        FileBytes = fileBytes,
                        State = RetentionQuarantineState.Planned,
                        CreatedUtc = DateTime.UtcNow,
                        UpdatedUtc = DateTime.UtcNow
                    };
                    await _store.CreateRetentionQuarantineEntryAsync(entry, token).ConfigureAwait(false);
                    File.Move(fullPath, quarantinePath);
                    await _store.UpdateRetentionQuarantineEntryAsync(entry.EntryId, RetentionQuarantineState.Moved, null, token).ConfigureAwait(false);
                    result.MovedCount++;
                    result.MovedBytes += fileBytes;
                    try
                    {
                        await _store.DeleteBackupVersionAsync(current.PlayniteId, current.BackupId, token).ConfigureAwait(false);
                    }
                    catch (Exception indexException)
                    {
                        var restored = TryRestoreFromQuarantine(quarantinePath, fullPath);
                        batchNeedsRecovery = true;
                        await TryMarkQuarantineStateAsync(
                            entry.EntryId,
                            RetentionQuarantineState.RecoveryRequired,
                            restored
                                ? $"SQLite 索引删除失败，归档已恢复到原路径：{indexException.Message}"
                                : $"SQLite 索引删除失败，隔离文件仍需恢复：{indexException.Message}",
                            token).ConfigureAwait(false);
                        failures.Add($"{current.PlayniteId}/{current.BackupId}: SQLite 索引删除失败，隔离路径 {quarantinePath}；{(restored ? "归档已恢复到原路径" : "归档仍保留在隔离区待恢复")}");
                        if (restored)
                        {
                            result.MovedCount--;
                            result.MovedBytes -= fileBytes;
                        }
                        throw;
                    }
                    await _store.UpdateRetentionQuarantineEntryAsync(entry.EntryId, RetentionQuarantineState.IndexRemoved, null, token).ConfigureAwait(false);
                    result.DeletedCount++;

                    try
                    {
                        File.Delete(quarantinePath);
                        await _store.UpdateRetentionQuarantineEntryAsync(entry.EntryId, RetentionQuarantineState.Deleted, null, token).ConfigureAwait(false);
                        result.FreedBytes += fileBytes;
                    }
                    catch (Exception cleanupException)
                    {
                        batchNeedsRecovery = true;
                        await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.IndexRemoved, cleanupException.Message, token).ConfigureAwait(false);
                        failures.Add($"{current.PlayniteId}/{current.BackupId}: 归档已安全移出但隔离文件清理失败，隔离路径 {quarantinePath}，{cleanupException.Message}");
                    }
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    if (!failures.Any(x => x.StartsWith($"{current.PlayniteId}/{current.BackupId}:", StringComparison.Ordinal)))
                        failures.Add($"{current.PlayniteId}/{current.BackupId}: 清理失败 {ex.Message}");
                    continue;
                }
            }
        }

        var quarantineAfterApply = await GetQuarantineStatusAsync(token).ConfigureAwait(false);
        result.PendingQuarantineCount = quarantineAfterApply.PendingCount;
        result.PendingQuarantineBytes = quarantineAfterApply.OccupancyBytes;
        result.RecoveryRequiredCount = quarantineAfterApply.RecoveryRequiredCount;
        result.QuarantineOccupancyBytes = quarantineAfterApply.OccupancyBytes;
        await _store.UpdateRetentionQuarantineBatchAsync(
            batchId,
            batchNeedsRecovery || result.PendingQuarantineCount > 0 ? "RecoveryRequired" : "Completed",
            batchNeedsRecovery || result.PendingQuarantineCount > 0 ? "一个或多个隔离账本条目仍需恢复或重试。" : null,
            token).ConfigureAwait(false);

        await _store.AppendAuditAsync(
            "RetentionSimulation",
            "全局保留策略清理已应用",
            JsonSerializer.Serialize(new
            {
                result.DeletedCount,
                result.SkippedProtectedCount,
                result.SkippedMissingCount,
                result.SkippedUnsupportedCount,
                result.SkippedBusyCount,
                result.SkippedChangedCount,
                result.FailedCount,
                result.PendingQuarantineCount,
                result.PendingQuarantineBytes,
                result.RecoveryRequiredCount,
                result.MovedCount,
                result.MovedBytes,
                result.QuarantineOccupancyBytes,
                result.FreedBytes,
                Failures = failures.Take(20)
            }),
            token).ConfigureAwait(false);

        result.Summary = $"清理完成：索引删除 {result.DeletedCount} 个版本，移入隔离 {FormatBytes(result.MovedBytes)}，真正释放 {FormatBytes(result.FreedBytes)}；跳过保护 {result.SkippedProtectedCount}、缺失 {result.SkippedMissingCount}、不支持 {result.SkippedUnsupportedCount}、忙碌 {result.SkippedBusyCount}、状态变化 {result.SkippedChangedCount}，失败 {result.FailedCount}。";
        if (result.PendingQuarantineCount > 0)
            result.Summary += $"隔离区当前占用 {FormatBytes(result.QuarantineOccupancyBytes)}，有 {result.PendingQuarantineCount} 个条目待恢复或重试清理。";
        if (failures.Count > 0)
            result.Summary += " 失败明细已写入审计日志。";
        return result;
    }

    /// <summary>
    /// Reconciles unfinished quarantine entries after a Worker restart. Only an entry whose
    /// index-removal state was durably recorded may be completed by deleting its exact pending
    /// file. Earlier states are restored to their original path when possible; unknown files
    /// and path conflicts are left untouched and marked for manual recovery.
    /// </summary>
    public async Task<RetentionQuarantineRecoverySummary> RecoverPendingQuarantineAsync(
        CancellationToken token,
        string? entryId = null)
    {
        var entries = await _store.GetRetentionQuarantineEntriesAsync(token).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(entryId))
        {
            var requested = entries.FirstOrDefault(x => string.Equals(x.EntryId, entryId, StringComparison.OrdinalIgnoreCase));
            if (requested == null)
                throw new WorkerOperationException("RETENTION_ENTRY_NOT_FOUND", "找不到要协调的隔离账本条目。", entryId);

            entries = new List<RetentionQuarantineEntryDto> { requested };
        }

        var summary = new RetentionQuarantineRecoverySummary();
        foreach (var entry in entries.Where(x => x.State != RetentionQuarantineState.Deleted))
        {
            token.ThrowIfCancellationRequested();
            var safeQuarantinePath = IsSafeQuarantinePath(entry.QuarantinePath);
            var safeOriginalPath = IsSafeArchivePath(entry.OriginalPath);
            if (!safeQuarantinePath || !safeOriginalPath)
            {
                await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired, $"账本路径不在当前备份根目录内，已停止自动处理（隔离路径安全={safeQuarantinePath}，原路径安全={safeOriginalPath}）。", token).ConfigureAwait(false);
                summary.RecoveryRequiredCount++;
                continue;
            }

            var quarantineExists = File.Exists(entry.QuarantinePath);
            var originalExists = File.Exists(entry.OriginalPath);
            if (entry.State == RetentionQuarantineState.IndexRemoved)
            {
                if (!quarantineExists)
                {
                    await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired,
                        originalExists ? "隔离文件已不存在但原路径仍存在，请确认索引与文件状态。" : "索引已删除但隔离文件不存在，无法确认文件最终状态。", token).ConfigureAwait(false);
                    summary.RecoveryRequiredCount++;
                    continue;
                }
                if (originalExists || !MatchesQuarantineLength(entry))
                {
                    await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired,
                        originalExists ? "原路径已有文件，未覆盖；隔离文件保留待人工确认。" : "隔离文件大小与账本不一致，未删除。", token).ConfigureAwait(false);
                    summary.RecoveryRequiredCount++;
                    continue;
                }

                try
                {
                    File.Delete(entry.QuarantinePath);
                    await _store.UpdateRetentionQuarantineEntryAsync(entry.EntryId, RetentionQuarantineState.Deleted, null, token).ConfigureAwait(false);
                    summary.DeletedCount++;
                }
                catch (Exception ex)
                {
                    await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired, ex.Message, token).ConfigureAwait(false);
                    summary.RecoveryRequiredCount++;
                }
                continue;
            }

            if ((entry.State == RetentionQuarantineState.Planned || entry.State == RetentionQuarantineState.Moved)
                && quarantineExists && !originalExists && MatchesQuarantineLength(entry))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(entry.OriginalPath)!);
                    File.Move(entry.QuarantinePath, entry.OriginalPath);
                    await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired,
                        "Worker 中断后已将归档恢复到原路径；请重新执行仓库索引检查。", token).ConfigureAwait(false);
                    summary.RestoredCount++;
                    summary.RecoveryRequiredCount++;
                }
                catch (Exception ex)
                {
                    await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired, ex.Message, token).ConfigureAwait(false);
                    summary.RecoveryRequiredCount++;
                }
                continue;
            }

            await TryMarkQuarantineStateAsync(entry.EntryId, RetentionQuarantineState.RecoveryRequired,
                quarantineExists && originalExists ? "原路径与隔离路径同时存在，未覆盖任何文件。" : "账本与文件状态不一致，未自动处理。", token).ConfigureAwait(false);
            summary.RecoveryRequiredCount++;
        }

        return summary;
    }

    private static void ValidatePreviewRequest(RetentionSimulationApplyRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.PreviewId) || request.PreviewGeneratedUtc == default)
            throw new WorkerOperationException("RETENTION_PREVIEW_REQUIRED", "请先刷新全局预览，再确认清理候选版本。");

        var age = DateTime.UtcNow - request.PreviewGeneratedUtc.ToUniversalTime();
        if (age > MaximumPreviewAge || age < -MaximumFutureClockSkew)
            throw new WorkerOperationException("RETENTION_PREVIEW_STALE", "全局预览已过期，请刷新预览后再清理。");
    }

    private void StorePreview(RetentionPreviewSnapshot snapshot)
    {
        _previews[snapshot.PreviewId] = snapshot;
        var cutoff = DateTime.UtcNow - MaximumPreviewAge;
        foreach (var item in _previews)
        {
            if (item.Value.GeneratedUtc < cutoff || (_previews.Count > MaximumStoredPreviews && item.Key != snapshot.PreviewId))
                _previews.TryRemove(item.Key, out _);
        }
    }

    private static bool MatchesSnapshot(IEnumerable<RetentionPlanGroup> plans, IReadOnlyList<RetentionCandidateFingerprint> expected)
    {
        var current = plans
            .SelectMany(x => x.Plan.DeleteCandidates.Select(candidate => ToFingerprint(x.PlayniteId, x.Policy, x.Versions, candidate)))
            .ToDictionary(x => CandidateKey(x.PlayniteId, x.BackupId), StringComparer.OrdinalIgnoreCase);
        if (current.Count != expected.Count) return false;
        return expected.All(item => current.TryGetValue(CandidateKey(item.PlayniteId, item.BackupId), out var actual)
                                    && actual.Equals(item));
    }

    private static bool MatchesArchiveMetadata(RetentionCandidateFingerprint expected, string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists
                && file.Length == expected.ArchiveLength
                && file.LastWriteTimeUtc == expected.ArchiveLastWriteUtc;
        }
        catch
        {
            return false;
        }
    }

    private static bool MatchesGroupSnapshot(RetentionPlanGroup group, IReadOnlyList<RetentionCandidateFingerprint> expected)
    {
        var current = group.Plan.DeleteCandidates
            .Select(candidate => ToFingerprint(group.PlayniteId, group.Policy, group.Versions, candidate))
            .ToDictionary(x => CandidateKey(x.PlayniteId, x.BackupId), StringComparer.OrdinalIgnoreCase);
        if (current.Count != expected.Count) return false;
        return expected.All(item => current.TryGetValue(CandidateKey(item.PlayniteId, item.BackupId), out var actual)
                                    && actual.Equals(item));
    }

    private static RetentionCandidateFingerprint ToFingerprint(
        string playniteId,
        BackupPolicyDto policy,
        IReadOnlyList<BackupVersionDto> versions,
        BackupSnapshot candidate)
    {
        var version = versions.FirstOrDefault(x => string.Equals(x.BackupId, candidate.BackupId, StringComparison.OrdinalIgnoreCase));
        var archiveMetadata = ReadArchiveMetadata(version?.ArchivePath ?? string.Empty);
        return new RetentionCandidateFingerprint(
            playniteId,
            candidate.BackupId,
            NormalizeArchivePath(version?.ArchivePath ?? string.Empty),
            candidate.CreatedUtc,
            candidate.TotalBytes,
            candidate.FileCount,
            candidate.IsLocked,
            candidate.IsPreRestore,
            candidate.IsHealthyRestorePoint,
            GetPolicyFingerprint(policy),
            archiveMetadata.Length,
            archiveMetadata.LastWriteUtc);
    }

    private static string CandidateKey(string playniteId, string backupId)
        => (playniteId ?? string.Empty).Trim().ToUpperInvariant() + "\0" + (backupId ?? string.Empty).Trim().ToUpperInvariant();

    private static string NormalizeArchivePath(string path)
    {
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(path ?? string.Empty);
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded));
        }
        catch
        {
            return (path ?? string.Empty).Trim();
        }
    }

    private static (long Length, DateTime LastWriteUtc) ReadArchiveMetadata(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? (file.Length, file.LastWriteTimeUtc) : (-1, DateTime.MinValue);
        }
        catch
        {
            return (-1, DateTime.MinValue);
        }
    }

    private static bool HasReparsePointBoundary(string backupRoot, string fullPath)
    {
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(backupRoot));
            var file = new FileInfo(fullPath);
            if (file.Exists && (file.Attributes & FileAttributes.ReparsePoint) != 0) return true;

            var rootInfo = new DirectoryInfo(root);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0) return true;

            var current = file.Directory;
            while (current != null)
            {
                if ((current.Attributes & FileAttributes.ReparsePoint) != 0) return true;
                if (string.Equals(Path.TrimEndingDirectorySeparator(current.FullName), root, StringComparison.OrdinalIgnoreCase))
                    return false;
                current = current.Parent;
            }
        }
        catch
        {
            // An unreadable path cannot be proven to stay below the configured root.
            return true;
        }

        return true;
    }

    private static string GetPolicyFingerprint(BackupPolicyDto policy)
        => string.Join("|", "v1",
            policy.Enabled ? 1 : 0,
            policy.BackupOnGameStop ? 1 : 0,
            policy.BackupDuringPlay ? 1 : 0,
            policy.DuringPlayIntervalMinutes,
            policy.UploadAfterBackup ? 1 : 0,
            policy.SyncMediaDuringPlay ? 1 : 0,
            policy.SyncMediaOnGameStop ? 1 : 0,
            policy.AllowAutomaticRestore ? 1 : 0,
            (int)policy.AnomalyProtectionLevel,
            policy.KeepRecentAllHours,
            policy.KeepDailyDays,
            policy.KeepWeeklyWeeks,
            policy.KeepMonthlyMonths);

    private string CreateQuarantinePath(string backupRoot, string batchId, string backupId)
    {
        var root = backupRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var safeId = string.IsNullOrWhiteSpace(backupId) ? "archive" : backupId;
        foreach (var invalid in Path.GetInvalidFileNameChars()) safeId = safeId.Replace(invalid, '_');
        return Path.Combine(root, QuarantineDirectoryName, batchId, safeId + ".pending");
    }

    private static bool TryRestoreFromQuarantine(string quarantinePath, string originalPath)
    {
        try
        {
            if (!File.Exists(quarantinePath)) return File.Exists(originalPath);
            if (!File.Exists(originalPath))
            {
                File.Move(quarantinePath, originalPath);
                return true;
            }
        }
        catch
        {
            return false;
        }
        return false;
    }

    private async Task TryMarkQuarantineStateAsync(
        string entryId,
        RetentionQuarantineState state,
        string error,
        CancellationToken token)
    {
        try
        {
            await _store.UpdateRetentionQuarantineEntryAsync(entryId, state, error, token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Retention quarantine ledger update failed for entry {EntryId}; requested state {State}.", entryId, state);
        }
    }

    public async Task<RetentionQuarantineStatusDto> GetQuarantineStatusAsync(CancellationToken token)
    {
        var entries = await _store.GetRetentionQuarantineEntriesAsync(token).ConfigureAwait(false);
        var active = entries.Where(x => x.State != RetentionQuarantineState.Deleted).ToList();
        var occupancy = active
            .Where(x => IsSafeQuarantinePath(x.QuarantinePath) && File.Exists(x.QuarantinePath))
            .Sum(x => ReadFileLength(x.QuarantinePath, x.FileBytes));
        return new RetentionQuarantineStatusDto
        {
            PendingCount = active.Count,
            OccupancyBytes = occupancy,
            RecoveryRequiredCount = active.Count(x => x.State == RetentionQuarantineState.RecoveryRequired)
        };
    }

    private string GetBackupRootWithSeparator()
    {
        if (string.IsNullOrWhiteSpace(_options.LudusaviBackupDirectory)) return string.Empty;
        try
        {
            return Path.GetFullPath(_options.LudusaviBackupDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }
        catch
        {
            return string.Empty;
        }
    }

    private bool IsSafeArchivePath(string path)
    {
        var root = GetBackupRootWithSeparator();
        if (root.Length == 0) return false;
        try
        {
            var fullPath = Path.GetFullPath(path);
            return fullPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                && fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && !HasReparsePointBoundary(root, fullPath);
        }
        catch
        {
            return false;
        }
    }

    private bool IsSafeQuarantinePath(string path)
    {
        var root = GetBackupRootWithSeparator();
        if (root.Length == 0) return false;
        try
        {
            var quarantineRoot = Path.Combine(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), QuarantineDirectoryName) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path);
            return fullPath.EndsWith(".pending", StringComparison.OrdinalIgnoreCase)
                && fullPath.StartsWith(quarantineRoot, StringComparison.OrdinalIgnoreCase)
                && !HasReparsePointBoundary(root, fullPath);
        }
        catch
        {
            return false;
        }
    }

    private static bool MatchesQuarantineLength(RetentionQuarantineEntryDto entry)
        => ReadFileLength(entry.QuarantinePath, -1) == entry.FileBytes;

    private static long ReadFileLength(string path, long fallback)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? file.Length : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private async Task<(List<BackupVersionDto> Versions, Dictionary<string, BackupPolicyDto> Policies)> LoadAsync(CancellationToken token)
    {
        return await _store.GetRetentionScenarioSnapshotAsync(token).ConfigureAwait(false);
    }

    private static List<RetentionPlanGroup> BuildPlans(
        List<BackupVersionDto> versions,
        Dictionary<string, BackupPolicyDto> policies,
        DateTime cutoffUtc)
    {
        return BuildPlans(versions, playniteId => policies.TryGetValue(playniteId, out var value) ? value : new BackupPolicyDto(), cutoffUtc);
    }

    private static List<RetentionPlanGroup> BuildPlans(
        List<BackupVersionDto> versions,
        BackupPolicyDto policy,
        DateTime cutoffUtc)
    {
        return BuildPlans(versions, _ => policy, cutoffUtc);
    }

    private static List<RetentionPlanGroup> BuildPlans(
        List<BackupVersionDto> versions,
        Func<string, BackupPolicyDto> policyForGame,
        DateTime cutoffUtc)
    {
        return versions
            .GroupBy(x => x.PlayniteId, StringComparer.OrdinalIgnoreCase)
            .Select(group => BuildPlan(group.Key, group.First().LudusaviName, group.ToList(), policyForGame(group.Key), cutoffUtc))
            .ToList();
    }

    private static RetentionPlanGroup BuildPlan(
        string playniteId,
        string gameName,
        List<BackupVersionDto> versions,
        BackupPolicyDto policy,
        DateTime cutoffUtc)
    {
        var snapshots = versions.Select(ToSnapshot).ToList();
        var plan = new RetentionPlanner().CreatePlan(
            snapshots,
            new RetentionPolicy
            {
                KeepAllFor = TimeSpan.FromHours(policy.KeepRecentAllHours),
                KeepDailyDays = policy.KeepDailyDays,
                KeepWeeklyWeeks = policy.KeepWeeklyWeeks,
                KeepMonthlyMonths = policy.KeepMonthlyMonths
            },
            cutoffUtc);
        return new RetentionPlanGroup(playniteId, gameName, versions, policy, plan);
    }

    private static RetentionScenarioPlanSummaryDto SummarizePlans(IEnumerable<RetentionPlanGroup> plans)
    {
        var groups = plans.ToList();
        return new RetentionScenarioPlanSummaryDto
        {
            ExistingVersionCount = groups.Sum(x => x.Versions.Count),
            KeepVersionCount = groups.Sum(x => x.Plan.Keep.Count),
            ProtectedVersionCount = groups.Sum(x => x.Plan.Keep.Count(version => version.IsLocked || version.IsPreRestore || version.IsHealthyRestorePoint)),
            UserLockedCount = groups.Sum(x => x.Versions.Count(version => version.IsLocked)),
            PreRestoreCount = groups.Sum(x => x.Versions.Count(version => version.IsPreRestore)),
            HealthProtectedCount = groups.Sum(x => x.Plan.HealthProtected.Count),
            DeleteCandidateCount = groups.Sum(x => x.Plan.DeleteCandidates.Count),
            CandidateLogicalBytes = groups.Sum(x => x.Plan.DeleteCandidates.Sum(version => Math.Max(0, version.TotalBytes)))
        };
    }

    private List<RetentionScenarioGameSummaryDto> BuildScenarioGameSummaries(
        IReadOnlyList<RetentionPlanGroup> currentPlans,
        IReadOnlyList<RetentionPlanGroup> candidatePlans,
        CancellationToken token)
    {
        var candidateByGame = candidatePlans.ToDictionary(x => x.PlayniteId, StringComparer.OrdinalIgnoreCase);
        var result = new List<RetentionScenarioGameSummaryDto>(currentPlans.Count);
        foreach (var current in currentPlans)
        {
            token.ThrowIfCancellationRequested();
            if (!candidateByGame.TryGetValue(current.PlayniteId, out var candidate))
                continue;

            var currentCandidates = current.Plan.DeleteCandidates.ToDictionary(x => x.BackupId, StringComparer.OrdinalIgnoreCase);
            var candidateCandidates = candidate.Plan.DeleteCandidates.ToDictionary(x => x.BackupId, StringComparer.OrdinalIgnoreCase);
            var changedVersionCount = current.Versions.Count(version =>
                currentCandidates.ContainsKey(version.BackupId) != candidateCandidates.ContainsKey(version.BackupId));
            var protectedVersionCount = current.Versions.Count(IsRetentionProtected);
            var details = new List<RetentionScenarioVersionDetailDto>();
            foreach (var version in current.Versions)
            {
                token.ThrowIfCancellationRequested();
                var isCurrentCandidate = currentCandidates.ContainsKey(version.BackupId);
                var isCandidateCandidate = candidateCandidates.ContainsKey(version.BackupId);
                var isProtected = IsRetentionProtected(version);
                if (isCurrentCandidate == isCandidateCandidate && !isProtected)
                    continue;

                var hasPlanCandidate = isCurrentCandidate || isCandidateCandidate;
                details.Add(new RetentionScenarioVersionDetailDto
                {
                    PlayniteId = current.PlayniteId,
                    GameName = current.GameName,
                    BackupId = version.BackupId,
                    CreatedUtc = version.CreatedUtc,
                    TotalBytes = Math.Max(0, version.TotalBytes),
                    IsProtected = isProtected,
                    IsCurrentDeleteCandidate = isCurrentCandidate,
                    IsCandidateDeleteCandidate = isCandidateCandidate,
                    CurrentDispositionDisplay = isProtected
                        ? "保护保留"
                        : isCurrentCandidate ? "策略淘汰候选" : "策略保留",
                    CandidateDispositionDisplay = isProtected
                        ? "保护保留"
                        : isCandidateCandidate ? "策略淘汰候选" : "策略保留",
                    ProtectionReasonDisplay = GetProtectionReason(version),
                    ArchiveAvailabilityDisplay = isProtected
                        ? "不适用：保护项不进入淘汰候选"
                        : hasPlanCandidate ? GetArchiveAvailability(version.ArchivePath) : "不适用：两侧均按策略保留"
                });
            }

            result.Add(new RetentionScenarioGameSummaryDto
            {
                PlayniteId = current.PlayniteId,
                GameName = current.GameName,
                ExistingVersionCount = current.Versions.Count,
                CurrentKeepVersionCount = current.Plan.Keep.Count,
                CurrentProtectedVersionCount = protectedVersionCount,
                CurrentDeleteCandidateCount = current.Plan.DeleteCandidates.Count,
                CurrentDeleteCandidateLogicalBytes = SumLogicalBytes(current.Plan.DeleteCandidates),
                CandidateKeepVersionCount = candidate.Plan.Keep.Count,
                CandidateProtectedVersionCount = candidate.Versions.Count(IsRetentionProtected),
                CandidateDeleteCandidateCount = candidate.Plan.DeleteCandidates.Count,
                CandidateDeleteCandidateLogicalBytes = SumLogicalBytes(candidate.Plan.DeleteCandidates),
                ChangedVersionCount = changedVersionCount,
                VersionDetails = details
                    .OrderByDescending(x => x.IsCurrentDeleteCandidate != x.IsCandidateDeleteCandidate)
                    .ThenByDescending(x => x.CreatedUtc)
                    .ToList()
            });
        }

        return result
            .OrderByDescending(x => x.ChangedVersionCount)
            .ThenBy(x => x.GameName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static long SumLogicalBytes(IEnumerable<BackupSnapshot> versions)
        => versions.Sum(x => Math.Max(0, x.TotalBytes));

    private static bool IsRetentionProtected(BackupVersionDto version)
        => version.IsRetentionProtected;

    private static string GetProtectionReason(BackupVersionDto version)
    {
        var reasons = new List<string>();
        if (version.IsReusedRestoreProtection) reasons.Add("已验证并复用的恢复保护版本");
        else if (version.IsLocked) reasons.Add("用户锁定");
        if (version.IsPreRestore) reasons.Add("PreRestore 恢复前快照");
        if (version.IsHealthProtected) reasons.Add("健康恢复点安全底线");
        return reasons.Count == 0 ? "无额外保护标记" : string.Join("、", reasons);
    }

    private string GetArchiveAvailability(string path)
    {
        if (!IsSafeArchivePath(path))
            return string.IsNullOrWhiteSpace(path)
                ? "缺少归档路径；不计入现存归档候选"
                : "路径未通过归档安全检查；不计入现存归档候选";

        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.Directory) != 0
                ? "目标不是归档文件；不计入现存归档候选"
                : "归档存在（只读检查；执行时仍会复核）";
        }
        catch (FileNotFoundException)
        {
            return "归档缺失；不计入现存归档候选";
        }
        catch (DirectoryNotFoundException)
        {
            return "归档目录缺失；不计入现存归档候选";
        }
        catch (UnauthorizedAccessException)
        {
            return "归档不可访问；不计入现存归档候选";
        }
        catch (IOException)
        {
            return "归档读取状态未知；不计入现存归档候选";
        }
    }

    private static void ValidateScenarioRequest(RetentionScenarioComparisonRequestDto request)
    {
        if (request == null
            || request.KeepAllForHours < 0 || request.KeepAllForHours > 876000
            || request.KeepDailyDays < 0 || request.KeepDailyDays > 36500
            || request.KeepWeeklyWeeks < 0 || request.KeepWeeklyWeeks > 5200
            || request.KeepMonthlyMonths < 0 || request.KeepMonthlyMonths > 1200
            || !request.GrowthMinimumMiBPer30Days.HasValue || request.GrowthMinimumMiBPer30Days.Value < 0 || request.GrowthMinimumMiBPer30Days.Value > 1000000
            || !request.GrowthMaximumMiBPer30Days.HasValue || request.GrowthMaximumMiBPer30Days.Value < 0 || request.GrowthMaximumMiBPer30Days.Value > 1000000
            || request.GrowthMinimumMiBPer30Days.Value > request.GrowthMaximumMiBPer30Days.Value)
        {
            throw new WorkerOperationException("RETENTION_SCENARIO_INVALID", "情景输入无效；请检查保留范围及增长上下限后重新比较。");
        }
    }

    private static BackupSnapshot ToSnapshot(BackupVersionDto version) => new BackupSnapshot
    {
        BackupId = version.BackupId,
        ParentBackupId = version.ParentBackupId,
        CreatedUtc = version.CreatedUtc,
        TotalBytes = version.TotalBytes,
        FileCount = version.FileCount,
        IsLocked = version.IsLocked || version.IsReusedRestoreProtection,
        IsPreRestore = version.IsPreRestore,
        Comment = version.Comment,
        SourceDevice = version.SourceDevice,
        ReadinessStatus = version.RestoreReadiness?.Status,
        HasSevereAnomaly = version.FileCount == 0 || version.TotalBytes <= 0 ||
                           version.RestoreReadiness?.Status is RestoreReadinessStatus.Corrupted or RestoreReadinessStatus.Failed
    };

    private static RetentionSimulationItemDto ToItem(string playniteId, string gameName, List<BackupVersionDto> versions, BackupSnapshot candidate)
    {
        var version = versions.FirstOrDefault(x => string.Equals(x.BackupId, candidate.BackupId, StringComparison.OrdinalIgnoreCase));
        return new RetentionSimulationItemDto
        {
            PlayniteId = playniteId,
            GameName = gameName,
            BackupId = candidate.BackupId,
            CreatedUtc = candidate.CreatedUtc,
            TotalBytes = candidate.TotalBytes,
            ArchivePath = version?.ArchivePath ?? string.Empty,
            Reason = "超出保留窗口或桶位",
            IsLocked = candidate.IsLocked,
            IsPreRestore = candidate.IsPreRestore,
            IsHealthProtected = candidate.IsHealthyRestorePoint
        };
    }

    private static string FormatBytes(long bytes) => ByteSizeFormatter.Format(bytes);

    private static string QuarantineSummaryText(RetentionQuarantineStatusDto summary)
        => summary.PendingCount == 0
            ? string.Empty
            : $"隔离区当前占用 {FormatBytes(summary.OccupancyBytes)}，有 {summary.PendingCount} 个条目待恢复或重试清理{(summary.RecoveryRequiredCount > 0 ? $"，其中 {summary.RecoveryRequiredCount} 个需人工确认" : string.Empty)}。";

    private sealed record RetentionPreviewSnapshot(
        string PreviewId,
        DateTime GeneratedUtc,
        IReadOnlyList<RetentionCandidateFingerprint> Candidates);

    private sealed record RetentionCandidateFingerprint(
        string PlayniteId,
        string BackupId,
        string ArchivePath,
        DateTime CreatedUtc,
        long TotalBytes,
        int FileCount,
        bool IsLocked,
        bool IsPreRestore,
        bool IsHealthProtected,
        string PolicyFingerprint,
        long ArchiveLength,
        DateTime ArchiveLastWriteUtc);

    private sealed record RetentionPlanGroup(
        string PlayniteId,
        string GameName,
        List<BackupVersionDto> Versions,
        BackupPolicyDto Policy,
        RetentionPlan Plan);

}

public sealed class RetentionQuarantineRecoverySummary
{
    public int RestoredCount { get; set; }
    public int DeletedCount { get; set; }
    public int RecoveryRequiredCount { get; set; }
}
