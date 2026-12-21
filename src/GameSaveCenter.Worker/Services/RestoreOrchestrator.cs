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

    private async Task<TaskStatusDto> ExecuteCoreAsync(RestoreRequestDto request,string? targetBackupPath,CancellationToken token, bool undo = false)
    {
        if(!request.ConfirmedCurrentSnapshot||!request.ConfirmedGameClosed)
            throw new InvalidOperationException("Restore requires explicit confirmation that the game is closed and the current state may be snapshotted.");
        var game=await _catalog.GetGameAsync(request.PlayniteId,token).ConfigureAwait(false)??throw new InvalidOperationException("Game not found.");
        var match=await ResolveAsync(request.PlayniteId,token).ConfigureAwait(false);
        using var lease = await _gameLock.AcquireAsync(request.PlayniteId, GameOperationKind.Restore, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (lease == null)
            throw new WorkerOperationException("GAME_OPERATION_BUSY","该游戏已有备份、恢复或媒体操作正在执行，已阻止恢复。",request.PlayniteId);
        var indexed = await _store.GetBackupVersionsAsync(request.PlayniteId, token).ConfigureAwait(false);
        if (undo)
        {
            var newest = indexed.FirstOrDefault(x => x.IsPreRestore);
            var priorReuse = await _store.GetLatestRestoreReuseAsync(request.PlayniteId, null, token).ConfigureAwait(false);
            request.BackupId = (priorReuse != null && (newest == null || priorReuse.StartedUtc > newest.CreatedUtc)
                ? priorReuse.BackupId : newest?.BackupId)
                ?? throw new InvalidOperationException("No PreRestore snapshot is indexed for this game.");
        }
        var indexedTarget = indexed.FirstOrDefault(x => string.Equals(x.BackupId, request.BackupId, StringComparison.OrdinalIgnoreCase));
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

            var existingTarget = targetBackupPath == null
                ? await _store.GetLatestRestoreReuseAsync(game.PlayniteId, request.BackupId, ct).ConfigureAwait(false) : null;
            (string Path, Dictionary<string, RestoreProtectionBytes.FileIdentity> Files)? targetProtection =
                existingTarget != null && _ludusavi is LudusaviClient pinnedClient
                ? await ValidatePinnedTargetAsync(pinnedClient, game.PlayniteId, match, existingTarget, ct).ConfigureAwait(false) : null;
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
            // The CLI's --force skips the prompt, not identically backed up bytes.
            var unchangedNativeInventory = created.Length == 0 && beforeIds.Count > 0 && after.Success && after.Json.HasValue
                && !LudusaviResultParser.SomeGamesFailed(after.Json.Value)
                && LudusaviResultParser.GetReportedBackupCount(after.Json.Value, match) == beforeIds.Count
                && versions.Count == beforeIds.Count && beforeIds.SetEquals(versions.Select(version => version.BackupId))
                && string.Equals(LudusaviResultParser.ParseGameChange(pre.Json.Value, match), "Same", StringComparison.Ordinal);
            using var earlyCloudPause = unchangedNativeInventory
                ? await _cloudTransfers.PauseForRestoreAsync(ct).ConfigureAwait(false) : null;
            VerifiedExistingRestoreProtection? reuse = null;
            LudusaviCommandResult? earlyPreview = null;
            BackupVersionDto preVersion;
            if (unchangedNativeInventory)
            {
                try
                {
                    if (_ludusavi is not LudusaviClient verifier || targetBackupPath != null)
                        throw new InvalidOperationException("只允许在同一已核实的本地仓库复用保护版本。");
                    earlyPreview = await RestoreTargetAsync(null, match, request.BackupId, true, ct).ConfigureAwait(false);
                    if (!earlyPreview.Success || !earlyPreview.Json.HasValue || LudusaviResultParser.SomeGamesFailed(earlyPreview.Json.Value))
                        throw new InvalidDataException("恢复目标预览无法完整核对。");
                    reuse = await VerifiedExistingRestoreProtection.ProveAsync(verifier, _store, game.PlayniteId, match,
                        request.BackupId, prior, pre.Json.Value, earlyPreview.Json.Value, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    if (!reuse.Version.IsLocked)
                    {
                        var pin = await _ludusavi.EditBackupAsync(match, reuse.Version.BackupId, null, true, ct).ConfigureAwait(false);
                        if (!pin.Success) throw new InvalidDataException("未能锁定已验证的现有版本。", new InvalidOperationException(pin.ErrorMessage));
                    }
                    preVersion = await VerifyProtectionLockAsync(game.PlayniteId, match, prior, reuse.Version.BackupId, ct, reused: true).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED",
                        "备份工具判定当前存档未变化，没有生成独立保护快照；无法确认可复用的现有保护档，未写入当前存档。",
                        ex.Message, ex);
                }
            }
            else
            {
                if (created.Length != 1 || !beforeIds.IsSubsetOf(versions.Select(version => version.BackupId)))
                    throw new WorkerOperationException(
                        "RESTORE_PRERESTORE_FAILED",
                        "恢复前保护快照已返回，但无法确认其版本，已中止危险恢复；当前存档尚未进入写入阶段。",
                        "PreRestore version was not identified after the backup operation.");
                preVersion = created[0];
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
            }

            state = reuse == null ? RestoreState.PreRestoreBackupCreated : RestoreState.ExistingProtectionVerified;
            await AuditAsync(game.PlayniteId, state, new { request, preVersion.BackupId }, ct).ConfigureAwait(false);
            report.PreRestoreCreated=reuse==null;report.PreRestoreBackupId=preVersion.BackupId;report.Stage="目标预览";progress.SetRestoreReport(report);

            await progress.ReportAsync(40,"正在预览目标版本").ConfigureAwait(false);
            var preview=earlyPreview ?? await RestoreTargetAsync(targetBackupPath,match,request.BackupId,true,ct).ConfigureAwait(false);
            if(!preview.Success||!preview.Json.HasValue||LudusaviResultParser.SomeGamesFailed(preview.Json.Value)) throw new InvalidOperationException("Restore preview failed; live files were not changed.");

            report.Stage="传输协调";progress.SetRestoreReport(report);
            await progress.ReportAsync(55,"正在等待现有云端传输安全结束").ConfigureAwait(false);
            using var cloudPause=earlyCloudPause == null ? await _cloudTransfers.PauseForRestoreAsync(ct).ConfigureAwait(false) : null;
            state=RestoreState.CloudJobsPaused;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
            report.Stage="写入目标";progress.SetRestoreReport(report);
            await progress.ReportAsync(60,"正在恢复指定版本").ConfigureAwait(false);
            if (_ludusavi is LudusaviClient real)
                await real.RecheckManagedRestoreAsync(_store, game.PlayniteId, match, request.BackupId,
                    preview.Json.Value, pre.Json.Value, ct).ConfigureAwait(false);
            using var protectGuard = reuse != null ? VerifiedExistingRestoreProtection.OpenArchiveReadGuard(reuse.ProtectedZip) : null;
            using var targetGuard = reuse != null || targetProtection != null
                ? VerifiedExistingRestoreProtection.OpenArchiveReadGuard(reuse?.TargetZip ?? targetProtection!.Value.Path) : null;
            using var mappingGuard = reuse != null || targetProtection != null
                ? VerifiedExistingRestoreProtection.OpenArchiveReadGuard(Path.Combine(Path.GetDirectoryName(reuse?.TargetZip ?? targetProtection!.Value.Path)!, "mapping.yaml")) : null;
            SqliteStateStore.RestoreReuseEvent? active = null;
            if (reuse != null && _ludusavi is LudusaviClient finalClient)
            {
                await EnsureGameClosedAsync(game.PlayniteId, ct).ConfigureAwait(false);
                var finalRoot = finalClient.Options.LudusaviBackupDirectory;
                var finalScope = await BackupCloudScope.ResolveLocalAsync(_store, game.PlayniteId, finalRoot, ct).ConfigureAwait(false);
                if (finalScope.Game != match || !finalScope.Versions.SetEquals(beforeIds)
                    || !reuse.Files.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(finalScope.GetFileOnlyFullZipPaths(preVersion.BackupId).Values)
                    || !reuse.TargetFiles.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(finalScope.GetFileOnlyFullZipPaths(request.BackupId).Values)
                    || !VerifiedExistingRestoreProtection.MatchesArchivePath(BackupCloudScope.SafeFile(finalRoot, finalScope.Folder + "/" + preVersion.BackupId), reuse.ProtectedZip)
                    || !VerifiedExistingRestoreProtection.MatchesArchivePath(reuse.ProtectedZip, preVersion.ArchivePath)
                    || !VerifiedExistingRestoreProtection.MatchesArchivePath(BackupCloudScope.SafeFile(finalRoot, finalScope.Folder + "/" + request.BackupId), reuse.TargetZip))
                    throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED", "执行前归档索引或版本归属发生变化，未写入存档。");
                var finalPreview = await RestoreTargetAsync(null, match, request.BackupId, true, ct).ConfigureAwait(false);
                var protectionPreview = await RestoreTargetAsync(null, match, preVersion.BackupId, true, ct).ConfigureAwait(false);
                if (!IsExactFilePreview(finalClient, finalPreview, match, reuse.TargetFiles.Keys)
                    || !IsExactFilePreview(finalClient, protectionPreview, match, reuse.Files.Keys)
                    || await VerifiedExistingRestoreProtection.ArchiveDigestAsync(reuse.ProtectedZip, ct).ConfigureAwait(false) != reuse.ArchiveSha256
                    || await VerifiedExistingRestoreProtection.ArchiveDigestAsync(reuse.TargetZip, ct).ConfigureAwait(false) != reuse.TargetSha256
                    || !RestoreProtectionBytes.Match(reuse.Files,
                        await VerifiedExistingRestoreProtection.ReadLiveAsync(finalClient.Options, reuse.Files.Keys, ct).ConfigureAwait(false)))
                    throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED", "执行前保护档或当前存档发生变化，未写入存档。");
                preVersion = await VerifyProtectionLockAsync(game.PlayniteId, match, prior, preVersion.BackupId, ct, reused: true).ConfigureAwait(false);
                active = await _store.ArmRestoreReuseAsync(game.PlayniteId, preVersion.BackupId, reuse.ArchiveSha256, ct).ConfigureAwait(false);
                report.PreRestoreReused = true;
                progress.SetRestoreReport(report);
            }
            if (targetProtection != null && _ludusavi is LudusaviClient lastTargetClient)
            {
                if (!VerifiedExistingRestoreProtection.GetFilePaths(lastTargetClient.Options, preview.Json.Value, match).SetEquals(targetProtection.Value.Files.Keys))
                    throw new WorkerOperationException("RESTORE_REUSED_PROTECTION_INVALID", "保护点的实际恢复范围已变化。");
                await ValidatePinnedTargetAsync(lastTargetClient, game.PlayniteId, match, existingTarget!, ct).ConfigureAwait(false);
            }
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
                var expectedBytes = reuse?.TargetFiles ?? targetProtection?.Files;
                if (expectedBytes != null && _ludusavi is LudusaviClient checker &&
                    !RestoreProtectionBytes.Match(expectedBytes,
                        await VerifiedExistingRestoreProtection.ReadLiveAsync(checker.Options, expectedBytes.Keys, ct).ConfigureAwait(false)))
                {
                    report.VerificationState = TaskState.Failed;
                    throw new WorkerOperationException("RESTORE_POST_VALIDATION_FAILED", "恢复后文件与归档的字节不一致。");
                }
                state=RestoreState.PostRestoreValidated;await AuditAsync(game.PlayniteId,state,request,ct).ConfigureAwait(false);
                if (active != null) await _store.FinishRestoreReuseAsync(active, applied: true, ct).ConfigureAwait(false);
                report.VerificationState = TaskState.Succeeded;
                progress.SetRestoreReport(report);
            }
            catch(Exception restoreError)
            {
                if (report.WriteState == TaskState.Running) report.WriteState = TaskState.Cancelled;
                if (report.VerificationState == TaskState.Running) report.VerificationState = TaskState.Cancelled;
                progress.SetRestoreReport(report);
                // Safety rollback must not inherit a user cancellation token: once live files
                // may have changed, restoring the locked snapshot is mandatory best effort.
                state=RestoreState.RollbackAttempted;
                try { await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message},CancellationToken.None).ConfigureAwait(false); }
                catch { /* An audit error must not suppress a mandatory rollback after possible live writes. */ }
                try
                {
                    if (reuse != null && (await VerifiedExistingRestoreProtection.ArchiveDigestAsync(reuse.ProtectedZip, CancellationToken.None).ConfigureAwait(false) != reuse.ArchiveSha256
                        || !(await VerifyProtectionLockAsync(game.PlayniteId, match, prior, preVersion.BackupId, CancellationToken.None, reused: true).ConfigureAwait(false)).IsLocked))
                        throw new InvalidDataException("保护版本在回滚前已变化，不使用其他版本代替。");
                    if (reuse != null && _ludusavi is LudusaviClient preRollbackClient
                        && !IsExactFilePreview(preRollbackClient,
                            await RestoreTargetAsync(null, match, preVersion.BackupId, true, CancellationToken.None).ConfigureAwait(false),
                            match, reuse.Files.Keys))
                        throw new InvalidDataException("保护档的回滚目标已发生变化，不向未经确认的位置写入。");
                    var rollback=await _ludusavi.RestoreAsync(match,preVersion.BackupId,false,CancellationToken.None).ConfigureAwait(false);
                    if(!rollback.Success||!rollback.Json.HasValue||LudusaviResultParser.SomeGamesFailed(rollback.Json.Value))
                    {
                        state=RestoreState.ManualInterventionRequired;
                        report.Stage="回滚";report.OutcomeKind="ManualIntervention";report.RequiresManualIntervention=true;report.FailureCode="RESTORE_ROLLBACK_FAILED";progress.SetRestoreReport(report);
                        await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message,rollback=rollback.ErrorMessage},CancellationToken.None).ConfigureAwait(false);
                        throw new WorkerOperationException("RESTORE_ROLLBACK_FAILED","恢复失败，自动回滚也失败，需要人工检查存档目录。",rollback.ErrorMessage,restoreError);
                    }
                    if (reuse != null && _ludusavi is LudusaviClient rollbackClient
                        && !RestoreProtectionBytes.Match(reuse.Files,
                            await VerifiedExistingRestoreProtection.ReadLiveAsync(rollbackClient.Options, reuse.Files.Keys, CancellationToken.None).ConfigureAwait(false)))
                        throw new InvalidDataException("回滚后的实际文件未匹配已核实的现有保护版本。");
                    if (active != null)
                    {
                        try { await _store.FinishRestoreReuseAsync(active, applied: false, CancellationToken.None).ConfigureAwait(false); }
                        catch { /* Leave the durable event as interrupted; file bytes have already been verified. */ }
                    }
                    state=RestoreState.RolledBack;
                    report.Stage="回滚";report.OutcomeKind="RolledBack";report.WasRolledBack=true;report.FailureCode="RESTORE_FAILED_ROLLED_BACK";progress.SetRestoreReport(report);
                    try { await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId,error=restoreError.Message},CancellationToken.None).ConfigureAwait(false); }
                    catch { /* A diagnostic cannot change the observed rollback result. */ }
                    throw new WorkerOperationException("RESTORE_FAILED_ROLLED_BACK",reuse == null
                        ? "恢复未完成，已自动恢复到操作前的 PreRestore 快照。"
                        : "恢复未完成，已从复用的现有保护版本恢复并核对操作前的文件。",restoreError.Message,restoreError);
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
            state=RestoreState.Completed;report.Stage="已完成";report.OutcomeKind="Completed";report.FailureCode=string.Empty;progress.SetRestoreReport(report);
            if (active != null)
            {
                try { await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId},CancellationToken.None).ConfigureAwait(false); }
                catch { /* Files and the committed protection event are already verified. */ }
            }
            else await AuditAsync(game.PlayniteId,state,new{request,preVersion.BackupId},ct).ConfigureAwait(false);
            await progress.ReportAsync(100,reuse == null ? "安全恢复完成；执行前保护快照已创建并锁定" : "安全恢复完成；复用了已核实并锁定的现有保护版本，未新建备份").ConfigureAwait(false);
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
        IReadOnlyList<BackupVersionDto> prior, string newId, CancellationToken token, bool reused = false)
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
                versions.Count != prior.Count + (reused ? 0 : 1) || !versions.TryGetValue(newId, out var current) || !current.IsLocked ||
                prior.Any(x => !versions.TryGetValue(x.BackupId, out var old)
                    || (!reused || x.BackupId != newId) && x.IsLocked != old.IsLocked
                    || reused && (x.CreatedUtc != old.CreatedUtc || x.Comment != old.Comment || x.ArchivePath != old.ArchivePath)))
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

    private async Task<(string Path, Dictionary<string, RestoreProtectionBytes.FileIdentity> Files)> ValidatePinnedTargetAsync(
        LudusaviClient client, string gameId, string match, SqliteStateStore.RestoreReuseEvent use, CancellationToken token)
    {
        var root = client.Options.LudusaviBackupDirectory;
        var scope = await BackupCloudScope.ResolveLocalAsync(_store, gameId, root, token).ConfigureAwait(false);
        var list = await client.ListBackupsAsync(new[] { match }, token).ConfigureAwait(false);
        if (!list.Success || !list.Json.HasValue || LudusaviResultParser.SomeGamesFailed(list.Json.Value))
            throw new WorkerOperationException("RESTORE_REUSED_PROTECTION_INVALID", "无法复核曾用于恢复保护的现有版本。");
        var listed = LudusaviResultParser.ParseBackupList(list.Json.Value, gameId, match);
        var row = listed.SingleOrDefault(version => version.BackupId == use.BackupId);
        if (LudusaviResultParser.GetReportedBackupCount(list.Json.Value, match) != listed.Count || row?.IsLocked != true
            || !scope.Versions.SetEquals(listed.Select(version => version.BackupId)))
            throw new WorkerOperationException("RESTORE_REUSED_PROTECTION_INVALID", "已使用的现有保护版本缺失、被解锁或索引变化。");
        var file = BackupCloudScope.SafeFile(root, scope.Folder + "/" + row.BackupId);
        if (!VerifiedExistingRestoreProtection.MatchesArchivePath(file, row.ArchivePath)
            || await VerifiedExistingRestoreProtection.ArchiveDigestAsync(file, token).ConfigureAwait(false) != use.Digest)
            throw new WorkerOperationException("RESTORE_REUSED_PROTECTION_INVALID", "已使用的现有保护档已变动，未使用其他版本替代。");
        return (file, await RestoreProtectionBytes.ReadZipAsync(file, scope.GetFileOnlyFullZipPaths(row.BackupId), token).ConfigureAwait(false));
    }

    public Task<TaskStatusDto> UndoAsync(string playniteId,CancellationToken token,string requestId = "")
        => ExecuteCoreAsync(new RestoreRequestDto
        {
            RequestId = requestId, PlayniteId = playniteId, ConfirmedCurrentSnapshot = true,
            ConfirmedGameClosed = true, UserComment = "Undo previous restore"
        }, null, token, undo: true);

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

    private static bool IsExactFilePreview(LudusaviClient client, LudusaviCommandResult preview, string title,
        IEnumerable<string> expected)
        => preview.Success && preview.Json.HasValue && !LudusaviResultParser.SomeGamesFailed(preview.Json.Value)
           && VerifiedExistingRestoreProtection.GetFilePaths(client.Options, preview.Json.Value, title).SetEquals(expected);

    private Task AuditAsync(string gameId,RestoreState state,object detail,CancellationToken token)=>_store.AppendAuditAsync("Restore",state.ToString(),JsonSerializer.Serialize(new{gameId,state,detail}),token);
}
