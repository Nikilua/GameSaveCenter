using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Services;

/// <summary>Implements an explicit, auditable restore state machine with a mandatory PreRestore backup.</summary>
public sealed class RestoreOrchestrator
{
    private readonly IRestoreCatalog _catalog;
    private readonly SqliteStateStore _store;
    private readonly IRestoreClient _ludusavi;
    private readonly TaskCoordinator _tasks;
    private readonly IRestoreSessionState _sessions;
    private readonly CloudTransferCoordinator _cloudTransfers;
    private readonly IRemoteBackupStageProvider _remoteBackups;
    private readonly GameOperationLock _gameLock;

    public RestoreOrchestrator(IRestoreCatalog catalog,SqliteStateStore store,IRestoreClient ludusavi,TaskCoordinator tasks,
        IRestoreSessionState sessions,CloudTransferCoordinator cloudTransfers,IRemoteBackupStageProvider remoteBackups,GameOperationLock gameLock)
    { _catalog=catalog;_store=store;_ludusavi=ludusavi;_tasks=tasks;_sessions=sessions;_cloudTransfers=cloudTransfers;_remoteBackups=remoteBackups;_gameLock=gameLock; }

    public async Task<RestoreMappingPreviewDto> PreviewMappingAsync(RestoreMappingPreviewRequestDto request,CancellationToken token)
    {
        var (result, match) = await ReadLocalRestorePreviewAsync(request.PlayniteId, request.BackupId, token).ConfigureAwait(false);
        return RestoreMappingPreviewBuilder.Build(
            result,
            request.PlayniteId,
            request.BackupId,
            match,
            DateTime.UtcNow,
            request.MappingFingerprintKeyBase64,
            request.MappingFingerprintKeyId);
    }

    public async Task<RestoreConfirmationPreviewDto> PreviewConfirmationAsync(RestoreConfirmationPreviewQueryDto request, CancellationToken token)
    {
        var (result, match) = await ReadLocalRestorePreviewAsync(request.PlayniteId, request.BackupId, token).ConfigureAwait(false);
        return RestoreConfirmationPreviewBuilder.Build(result, match);
    }

    private async Task<(LudusaviCommandResult Result, string Match)> ReadLocalRestorePreviewAsync(
        string playniteId, string backupId, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(playniteId) || string.IsNullOrWhiteSpace(backupId))
            throw new ArgumentException("A game and backup version are required for restore mapping preview.");
        var match = await ResolveAsync(playniteId, token).ConfigureAwait(false);
        using var lease = await _gameLock.AcquireAsync(playniteId, GameOperationKind.Restore, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (lease == null)
            throw new WorkerOperationException("GAME_OPERATION_BUSY", "该游戏已有备份、恢复或媒体操作正在执行，已跳过恢复预览。", playniteId);
        var result = await _ludusavi.RestoreAsync(match, backupId, true, token).ConfigureAwait(false);
        return (result, match);
    }

    public async Task<TaskStatusDto> ExecuteAsync(RestoreRequestDto request,CancellationToken token)
        =>await ExecuteCoreAsync(request,null,token).ConfigureAwait(false);

    public async Task<TaskStatusDto> ExecuteRemoteAsync(RemoteRestoreRequestDto request,CancellationToken token)
    {
        var stage=await _remoteBackups.RevalidateAsync(request.StagingId,token).ConfigureAwait(false);
        return await ExecuteCoreAsync(new RestoreRequestDto
        {
            PlayniteId=stage.Manifest.PlayniteId,BackupId=stage.Manifest.BackupId,
            RequestId=request.RequestId,
            ConfirmedCurrentSnapshot=request.ConfirmedCurrentSnapshot,ConfirmedGameClosed=request.ConfirmedGameClosed,
            UserComment=$"Remote device {stage.Manifest.RemoteDevice}: {request.UserComment}".Trim()
        },stage.VaultPath,token).ConfigureAwait(false);
    }

    private async Task<TaskStatusDto> ExecuteCoreAsync(RestoreRequestDto request,string? targetBackupPath,CancellationToken token)
    {
        if(!request.ConfirmedCurrentSnapshot||!request.ConfirmedGameClosed)
            throw new InvalidOperationException("Restore requires explicit confirmation that the game is closed and the current state may be snapshotted.");
        var game=await _catalog.GetGameAsync(request.PlayniteId,token).ConfigureAwait(false)??throw new InvalidOperationException("Game not found.");
        var match=await ResolveAsync(request.PlayniteId,token).ConfigureAwait(false);
        using var lease = await _gameLock.AcquireAsync(request.PlayniteId, GameOperationKind.Restore, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (lease == null)
            throw new WorkerOperationException("GAME_OPERATION_BUSY","该游戏已有备份、恢复或媒体操作正在执行，已阻止恢复。",request.PlayniteId);
        var indexedTarget = (await _store.GetBackupVersionsAsync(request.PlayniteId, token).ConfigureAwait(false))
            .FirstOrDefault(x => string.Equals(x.BackupId, request.BackupId, StringComparison.OrdinalIgnoreCase));
        if (indexedTarget?.RestoreReadiness?.Status is RestoreReadinessStatus.Corrupted or RestoreReadinessStatus.Failed)
            throw new WorkerOperationException(
                "RESTORE_READINESS_FAILED",
                "目标备份最近一次隔离恢复校验未通过，已阻止真实恢复。请先重新验证该版本并处理归档问题。",
                request.PlayniteId);
        var report = new RestoreReportDto
        {
            PlayniteId = game.PlayniteId,
            GameName = game.Name,
            BackupId = request.BackupId,
            FileCount = indexedTarget?.RestoreReadiness?.ExpectedFileCount > 0
                ? indexedTarget.RestoreReadiness.ExpectedFileCount
                : indexedTarget?.FileCount ?? 0,
            TotalBytes = indexedTarget?.RestoreReadiness?.ExpectedTotalSize > 0
                ? indexedTarget.RestoreReadiness.ExpectedTotalSize
                : indexedTarget?.TotalBytes ?? 0,
            Stage = "目标核对"
        };
        return await _tasks.RunAsync("Restore",game.PlayniteId,game.Name,async(progress,ct)=>
        {
            report.WriteState = TaskState.Queued;
            report.VerificationState = TaskState.Queued;
            progress.SetRestoreReport(report);
            var state=RestoreState.Requested;
            await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
            report.Stage="目标核对";progress.SetRestoreReport(report);
            await progress.ReportAsync(5,"正在确认游戏已关闭").ConfigureAwait(false);
            await EnsureGameClosedAsync(game.PlayniteId,ct).ConfigureAwait(false);
            state=RestoreState.GameClosedVerified;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);

            var before=await _ludusavi.ListBackupsAsync(new[]{match},ct).ConfigureAwait(false);
            if (!before.Success || !before.Json.HasValue || LudusaviResultParser.SomeGamesFailed(before.Json.Value))
                throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED",
                    "无法核对保护快照创建前的版本清单，已停止恢复。", before.ErrorMessage);
            var prior = LudusaviResultParser.ParseBackupList(before.Json.Value, game.PlayniteId, match);
            var beforeIds = prior.Select(version => version.BackupId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (_ludusavi is LudusaviClient && LudusaviResultParser.GetReportedBackupCount(before.Json.Value, match) != beforeIds.Count)
                throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED", "保护快照前的版本清单无法完整识别。");
            report.Stage="保护备份";progress.SetRestoreReport(report);
            await progress.ReportAsync(15,"正在创建 PreRestore 安全快照").ConfigureAwait(false);
            var pre = _ludusavi is LudusaviClient client
                ? await client.BackupGameAsync(_store, game.PlayniteId, match, true, false, ct, request.BackupId, targetBackupPath, beforeIds).ConfigureAwait(false)
                : await _ludusavi.BackupAsync(new[]{match},true,false,ct).ConfigureAwait(false);
            if(!pre.Success||!pre.Json.HasValue||LudusaviResultParser.SomeGamesFailed(pre.Json.Value))
                throw new WorkerOperationException(
                    "RESTORE_PRERESTORE_FAILED",
                    "恢复前保护快照失败，已中止危险恢复；当前存档尚未进入写入阶段。",
                    pre.ErrorMessage);
            var after=await _ludusavi.ListBackupsAsync(new[]{match},ct).ConfigureAwait(false);
            var versions = after.Success && after.Json.HasValue && !LudusaviResultParser.SomeGamesFailed(after.Json.Value)
                ? LudusaviResultParser.ParseBackupList(after.Json.Value, game.PlayniteId, match)
                : new List<BackupVersionDto>();
            var created = versions.Where(version => !beforeIds.Contains(version.BackupId)).ToArray();
            // The CLI's --force answers the prompt; it does not create an identical version.
            // Report the deduplication only for a complete and unchanged inventory. It is
            // not proof of an independently verified, locked rollback point.
            if (created.Length == 0 && beforeIds.Count > 0 && after.Success && after.Json.HasValue
                && !LudusaviResultParser.SomeGamesFailed(after.Json.Value)
                && LudusaviResultParser.GetReportedBackupCount(after.Json.Value, match) == beforeIds.Count
                && versions.Count == beforeIds.Count && beforeIds.SetEquals(versions.Select(version => version.BackupId))
                && string.Equals(LudusaviResultParser.ParseGameChange(pre.Json.Value, match), "Same", StringComparison.Ordinal))
                throw new WorkerOperationException(
                    "RESTORE_PRERESTORE_FAILED",
                    "备份工具判定当前存档未变化，没有生成独立保护快照；恢复已停止，未写入当前存档。");
            if (created.Length != 1 || !beforeIds.IsSubsetOf(versions.Select(version => version.BackupId)))
                throw new WorkerOperationException(
                    "RESTORE_PRERESTORE_FAILED",
                    "恢复前保护快照已返回，但无法确认其版本，已中止危险恢复；当前存档尚未进入写入阶段。",
                    "PreRestore version was not identified after the backup operation.");
            var preVersion = created[0];
            preVersion.Comment=$"PreRestore {DateTime.Now:yyyy-MM-dd HH:mm:ss} {request.UserComment}".Trim();
            var edit=await _ludusavi.EditBackupAsync(match,preVersion.BackupId,preVersion.Comment,true,ct).ConfigureAwait(false);
            if(!edit.Success)
                throw new WorkerOperationException(
                    "RESTORE_PRERESTORE_FAILED",
                    "恢复前保护快照已创建，但锁定失败，已中止危险恢复；当前存档尚未进入写入阶段。",
                    edit.ErrorMessage);
            // A successful CLI exit is not proof that the edit took effect. Never
            // manufacture a locked row in SQLite or write live files on that basis.
            preVersion = await VerifyProtectionLockAsync(game.PlayniteId, match, prior, preVersion.BackupId, ct).ConfigureAwait(false);
            preVersion.IsPreRestore = true;
            try
            {
                // Relisting is authoritative for version identity and lock state, but contains no file sizes.
                // Attach the successful operation manifest only to this proven new protection version.
                var snapshot = LudusaviResultParser.ParseOperationSnapshot(
                    pre.Json.Value, match, preVersion.BackupId, preVersion.CreatedUtc, isPreRestore: true);
                preVersion.FileCount = snapshot.FileCount;
                preVersion.TotalBytes = snapshot.TotalBytes;
                var manifest = snapshot.FileCount > 0 ? JsonSerializer.Serialize(snapshot.Files) : "{}";
                await _store.AddBackupVersionAsync(preVersion, manifest, ct).ConfigureAwait(false);
            }
            catch(Exception ex) when(ex is not OperationCanceledException)
            {
                throw new WorkerOperationException(
                    "RESTORE_PRERESTORE_FAILED",
                    "恢复前保护快照已创建并锁定，但本地保护索引保存失败，已中止危险恢复。",
                    ex.Message,
                    ex);
            }
            state=RestoreState.PreRestoreBackupCreated;await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId},ct).ConfigureAwait(false);
            report.PreRestoreCreated=true;report.PreRestoreBackupId=preVersion.BackupId;report.Stage="目标预览";progress.SetRestoreReport(report);

            await progress.ReportAsync(40,"正在预览目标版本").ConfigureAwait(false);
            var preview=await RestoreTargetAsync(targetBackupPath,match,request.BackupId,true,ct).ConfigureAwait(false);
            if(!preview.Success||!preview.Json.HasValue||LudusaviResultParser.SomeGamesFailed(preview.Json.Value)) throw new InvalidOperationException("Restore preview failed; live files were not changed.");

            report.Stage="传输协调";progress.SetRestoreReport(report);
            await progress.ReportAsync(55,"正在等待现有云端传输安全结束").ConfigureAwait(false);
            using var cloudPause=await _cloudTransfers.PauseForRestoreAsync(ct).ConfigureAwait(false);
            state=RestoreState.CloudJobsPaused;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
            report.Stage="写入目标";progress.SetRestoreReport(report);
            await progress.ReportAsync(60,"正在恢复指定版本").ConfigureAwait(false);
            if (_ludusavi is LudusaviClient real)
                await real.RecheckManagedRestoreAsync(_store, game.PlayniteId, match, request.BackupId,
                    preview.Json.Value, pre.Json.Value, ct).ConfigureAwait(false);
            try
            {
                // From this point onward the restore client may have changed a subset of live
                // files even when it throws or reports failure. Every failure path therefore
                // goes through the same mandatory PreRestore rollback below.
                report.WriteState = TaskState.Running;
                progress.SetRestoreReport(report);
                var restored=await RestoreTargetAsync(targetBackupPath,match,request.BackupId,false,ct).ConfigureAwait(false);
                if(!restored.Success||!restored.Json.HasValue||LudusaviResultParser.SomeGamesFailed(restored.Json.Value))
                {
                    report.WriteState = TaskState.Failed;
                    throw new WorkerOperationException("RESTORE_WRITE_FAILED","恢复未完整写入目标存档。",restored.ErrorMessage);
                }
                report.WriteState = TaskState.Succeeded;
                progress.SetRestoreReport(report);
                state=RestoreState.RestoreExecuted;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
                report.Stage="恢复后校验";progress.SetRestoreReport(report);
                await progress.ReportAsync(88,"正在执行恢复后校验").ConfigureAwait(false);
                report.VerificationState = TaskState.Running;
                progress.SetRestoreReport(report);
                var post=await RestoreTargetAsync(targetBackupPath,match,request.BackupId,true,ct).ConfigureAwait(false);
                if(!post.Success||!post.Json.HasValue||LudusaviResultParser.SomeGamesFailed(post.Json.Value))
                {
                    report.VerificationState = TaskState.Failed;
                    throw new WorkerOperationException("RESTORE_POST_VALIDATION_FAILED","恢复后校验未通过。",post.ErrorMessage);
                }
                report.VerificationState = TaskState.Succeeded;
                progress.SetRestoreReport(report);
                state=RestoreState.PostRestoreValidated;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
            }
            catch(Exception restoreError)
            {
                if (report.WriteState == TaskState.Running) report.WriteState = TaskState.Cancelled;
                if (report.VerificationState == TaskState.Running) report.VerificationState = TaskState.Cancelled;
                progress.SetRestoreReport(report);
                // Safety rollback must not inherit a user cancellation token: once live files
                // may have changed, restoring the locked snapshot is mandatory best effort.
                state=RestoreState.RollbackAttempted;
                await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message},CancellationToken.None).ConfigureAwait(false);
                try
                {
                    var rollback=await _ludusavi.RestoreAsync(match,preVersion.BackupId,false,CancellationToken.None).ConfigureAwait(false);
                    if(!rollback.Success||!rollback.Json.HasValue||LudusaviResultParser.SomeGamesFailed(rollback.Json.Value))
                    {
                        state=RestoreState.ManualInterventionRequired;
                        report.Stage="回滚";report.OutcomeKind="ManualIntervention";report.RequiresManualIntervention=true;report.FailureCode="RESTORE_ROLLBACK_FAILED";progress.SetRestoreReport(report);
                        await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message,rollback=rollback.ErrorMessage},CancellationToken.None).ConfigureAwait(false);
                        throw new WorkerOperationException("RESTORE_ROLLBACK_FAILED","恢复失败，自动回滚也失败，需要人工检查存档目录。",rollback.ErrorMessage,restoreError);
                    }
                    state=RestoreState.RolledBack;
                    report.Stage="回滚";report.OutcomeKind="RolledBack";report.WasRolledBack=true;report.FailureCode="RESTORE_FAILED_ROLLED_BACK";progress.SetRestoreReport(report);
                    await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message},CancellationToken.None).ConfigureAwait(false);
                    throw new WorkerOperationException("RESTORE_FAILED_ROLLED_BACK","恢复未完成，已自动恢复到操作前的 PreRestore 快照。",restoreError.Message,restoreError);
                }
                catch(WorkerOperationException ex) when(ex.Code is "RESTORE_ROLLBACK_FAILED" or "RESTORE_FAILED_ROLLED_BACK")
                {
                    throw;
                }
                catch(Exception rollbackError)
                {
                    state=RestoreState.ManualInterventionRequired;
                    report.Stage="回滚";report.OutcomeKind="ManualIntervention";report.RequiresManualIntervention=true;report.FailureCode="RESTORE_ROLLBACK_FAILED";progress.SetRestoreReport(report);
                    await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message,rollback=rollbackError.Message},CancellationToken.None).ConfigureAwait(false);
                    throw new WorkerOperationException("RESTORE_ROLLBACK_FAILED","恢复失败，自动回滚也发生异常，需要人工检查存档目录。",rollbackError.Message,restoreError);
                }
            }
            state=RestoreState.Completed;report.Stage="已完成";report.OutcomeKind="Completed";report.FailureCode=string.Empty;progress.SetRestoreReport(report);await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId},ct).ConfigureAwait(false);
            await progress.ReportAsync(100,"安全恢复完成；执行前保护快照已创建并锁定").ConfigureAwait(false);
        },token, requestId: request.RequestId, sourceReferences: new[]
        {
            new TaskSourceReferenceDto
            {
                Kind = TaskSourceReferenceKind.BackupVersion,
                StableId = request.BackupId,
                PlayniteId = game.PlayniteId,
                DisplayName = request.BackupId,
                Detail = "恢复目标版本；版本消失时保留任务诊断，不跳转其他版本"
            }
        }).ConfigureAwait(false);
    }

    private async Task<BackupVersionDto> VerifyProtectionLockAsync(string gameId, string title,
        IReadOnlyList<BackupVersionDto> prior, string newId, CancellationToken token)
    {
        try
        {
            var result = await _ludusavi.ListBackupsAsync(new[] { title }, token).ConfigureAwait(false);
            if (!result.Success || !result.Json.HasValue || LudusaviResultParser.SomeGamesFailed(result.Json.Value))
                throw new InvalidDataException("无法重新读取备份清单。" + result.ErrorMessage);
            var json = result.Json.Value;
            var versions = LudusaviResultParser.ParseBackupList(json, gameId, title)
                .ToDictionary(x => x.BackupId, StringComparer.Ordinal);
            if (LudusaviResultParser.GetReportedBackupCount(json, title) != versions.Count ||
                versions.Count != prior.Count + 1 || !versions.TryGetValue(newId, out var current) || !current.IsLocked ||
                prior.Any(x => !versions.TryGetValue(x.BackupId, out var old) || x.IsLocked != old.IsLocked))
                throw new InvalidDataException("新保护版本未锁定，或旧版本及锁定状态已变化。");
            return current;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED",
                "无法复核保护快照的实际锁定状态和原有版本，已停止写入。", ex.Message, ex);
        }
    }

    private Task<LudusaviCommandResult> RestoreTargetAsync(string? backupPath,string game,string backupId,bool preview,CancellationToken token)
        =>string.IsNullOrWhiteSpace(backupPath)
            ?_ludusavi.RestoreAsync(game,backupId,preview,token)
            :_ludusavi.RestoreFromPathAsync(backupPath,game,backupId,preview,token);

    public async Task<TaskStatusDto> UndoAsync(string playniteId,CancellationToken token,string requestId = "")
    {
        var version=(await _store.GetBackupVersionsAsync(playniteId,token).ConfigureAwait(false)).FirstOrDefault(x=>x.IsPreRestore)
            ??throw new InvalidOperationException("No PreRestore snapshot is indexed for this game.");
        return await ExecuteAsync(new RestoreRequestDto{RequestId=requestId,PlayniteId=playniteId,BackupId=version.BackupId,ConfirmedCurrentSnapshot=true,ConfirmedGameClosed=true,UserComment="Undo previous restore"},token).ConfigureAwait(false);
    }

    private async Task<string> ResolveAsync(string playniteId,CancellationToken token)
    {
        var matches=await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
        return matches.TryGetValue(playniteId,out var match)&&!string.IsNullOrWhiteSpace(match.Name)?match.Name:throw new InvalidOperationException("Game is not matched to Ludusavi.");
    }

    private async Task EnsureGameClosedAsync(string playniteId,CancellationToken token)
    {
        if(_sessions.ActiveSessions.Any(x=>string.Equals(x.PlayniteId,playniteId,StringComparison.OrdinalIgnoreCase)))
            throw new WorkerOperationException("RESTORE_GAME_RUNNING","Worker 仍检测到该游戏会话正在运行，已阻止恢复。请退出游戏并稍后重试。",playniteId);

        var persisted=await _store.GetOpenSessionsAsync(token).ConfigureAwait(false);
        foreach(var session in persisted.Where(x=>string.Equals(x.PlayniteId,playniteId,StringComparison.OrdinalIgnoreCase)))
        {
            if(session.ProcessId is not int processId)continue;
            try
            {
                using var process=System.Diagnostics.Process.GetProcessById(processId);
                if(!process.HasExited)
                    throw new WorkerOperationException("RESTORE_GAME_PROCESS_RUNNING","Worker 仍检测到该游戏的已记录进程，已阻止恢复。请退出游戏、启动器及相关 MOD 工具后重试。",$"PID={processId}; Name={process.ProcessName}");
            }
            catch(ArgumentException)
            {
                // A stale persisted session cannot prove that a game is still running. The explicit
                // confirmation remains the safe fallback if no live process is known to the Worker.
            }
        }
    }

    private Task AuditAsync(string gameId,RestoreState state,object detail,CancellationToken token)=>_store.AppendAuditAsync("Restore",state.ToString(),JsonSerializer.Serialize(new{gameId,state,detail}),token);
}
