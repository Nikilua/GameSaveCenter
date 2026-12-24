using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Core.Models;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Ipc;

/// <summary>Maps versioned IPC requests to Worker services.</summary>
public sealed class IpcRequestDispatcher
{
    private readonly JsonSerializerOptions _json=new(JsonSerializerDefaults.Web){PropertyNameCaseInsensitive=true};
    private readonly GameCatalogService _catalog;
    private readonly GameSessionCoordinator _sessions;
    private readonly BackupOrchestrator _backup;
    private readonly RestoreOrchestrator _restore;
    private readonly MediaSyncService _media;
    private readonly SavePathDetectionService _detection;
    private readonly DashboardService _dashboard;
    private readonly SqliteStateStore _store;
    private readonly TaskCoordinator _tasks;
    private readonly LudusaviClient _ludusavi;
    private readonly WorkerOptions _options;
    private readonly GameToolService _gameTools;
    private readonly ITrainerCatalogSource _trainerCatalog;
    private readonly DeviceStateService _deviceStates;
    private readonly RemoteBackupStagingService _remoteBackups;
    private readonly RestoreReadinessService _restoreReadiness;
    private readonly EnvironmentCheckService _environment;
    private readonly DiagnosticsPackageService _diagnostics;
    private readonly IntegrityCheckService _integrityCheck;
    private readonly MetadataBackupService _metadataBackup;
    private readonly RepositoryRebuildService _repositoryRebuild;
    private readonly PathRemapService _pathRemap;
    private readonly TaskReconcileService _taskReconcile;
    private readonly StorageAnalysisService _storageAnalysis;
    private readonly RetentionSimulationService _retentionSimulation;
    private readonly LocalMirrorService _localMirror;
    private readonly MaintenanceReportService _maintenanceReport;
    private readonly HealthInspectionService _healthInspection;
    private readonly CloudTransferStateService _cloudState;
    private readonly GameOperationLock _gameLock;
    private readonly IpcReadCancellationRegistry _readCancellations;
    private readonly ILogger<IpcRequestDispatcher> _logger;

    public IpcRequestDispatcher(GameCatalogService catalog,GameSessionCoordinator sessions,BackupOrchestrator backup,RestoreOrchestrator restore,
        MediaSyncService media,SavePathDetectionService detection,DashboardService dashboard,SqliteStateStore store,TaskCoordinator tasks,
        LudusaviClient ludusavi,WorkerOptions options,GameToolService gameTools,ITrainerCatalogSource trainerCatalog,
        DeviceStateService deviceStates,RemoteBackupStagingService remoteBackups,RestoreReadinessService restoreReadiness,EnvironmentCheckService environment,DiagnosticsPackageService diagnostics,IntegrityCheckService integrityCheck,MetadataBackupService metadataBackup,RepositoryRebuildService repositoryRebuild,PathRemapService pathRemap,TaskReconcileService taskReconcile,StorageAnalysisService storageAnalysis,RetentionSimulationService retentionSimulation,LocalMirrorService localMirror,MaintenanceReportService maintenanceReport,HealthInspectionService healthInspection,CloudTransferStateService cloudState,GameOperationLock gameLock,ILogger<IpcRequestDispatcher> logger, IpcReadCancellationRegistry? readCancellations = null)
    { _catalog=catalog;_sessions=sessions;_backup=backup;_restore=restore;_media=media;_detection=detection;_dashboard=dashboard;_store=store;_tasks=tasks;_ludusavi=ludusavi;_options=options;_gameTools=gameTools;_trainerCatalog=trainerCatalog;_deviceStates=deviceStates;_remoteBackups=remoteBackups;_restoreReadiness=restoreReadiness;_environment=environment;_diagnostics=diagnostics;_integrityCheck=integrityCheck;_metadataBackup=metadataBackup;_repositoryRebuild=repositoryRebuild;_pathRemap=pathRemap;_taskReconcile=taskReconcile;_storageAnalysis=storageAnalysis;_retentionSimulation=retentionSimulation;_localMirror=localMirror;_maintenanceReport=maintenanceReport;_healthInspection=healthInspection;_cloudState=cloudState;_gameLock=gameLock;_readCancellations=readCancellations ?? new IpcReadCancellationRegistry();_logger=logger; }

    public async Task<IpcEnvelope> DispatchAsync(IpcEnvelope request,CancellationToken token)
    {
        if(request.ProtocolVersion!=ProtocolConstants.ProtocolVersion)return Error(request,"PROTOCOL_MISMATCH","Worker and plugin protocol versions do not match.");
        try
        {
            object payload=request.Type switch
            {
                MessageTypes.Ping=>new WorkerPingDto
                {
                    Utc = DateTime.UtcNow,
                    Version = typeof(IpcRequestDispatcher).Assembly.GetName().Version?.ToString() ?? "dev",
                    BuildIdentity = BuildIdentity.ForAssembly(typeof(IpcRequestDispatcher).Assembly)
                },
                MessageTypes.Handshake=>new WorkerHandshakeDto
                {
                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                    MinimumSupportedProtocolVersion = ProtocolConstants.ProtocolVersion,
                    WorkerVersion = typeof(IpcRequestDispatcher).Assembly.GetName().Version?.ToString() ?? "dev",
                    AppVersion = typeof(IpcRequestDispatcher).Assembly.GetName().Version?.ToString() ?? "dev",
                    BuildIdentity = BuildIdentity.ForAssembly(typeof(IpcRequestDispatcher).Assembly),
                    Capabilities = new List<string>(WorkerCapabilities.Current),
                    Utc = DateTime.UtcNow
                },
                MessageTypes.CancelReadRequest=>new CancelReadRequestResultDto
                {
                    Accepted = _readCancellations.Cancel(Read<CancelReadRequestDto>(request).RequestId)
                },
                MessageTypes.GetDashboard=>await _dashboard.GetAsync(token).ConfigureAwait(false),
                MessageTypes.UpsertGames=>await UpsertAsync(Read<List<GameDescriptorDto>>(request),token).ConfigureAwait(false),
                MessageTypes.GetGameDiagnostic=>await _catalog.GetDiscoveryDiagnosticAsync(Read<GameDiscoveryDiagnosticRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.SyncGameDescriptor=>await SyncGameDescriptorAsync(Read<GameDescriptorSyncRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RetryGameMatch=>await _catalog.RetryGameMatchAsync(Read<GameMatchRetryRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.GameSessionStarted=>await _sessions.StartAsync(Read<GameSessionEventDto>(request),token).ConfigureAwait(false),
                MessageTypes.GameSessionStopped=>await StopAsync(Read<GameSessionEventDto>(request),token).ConfigureAwait(false),
                MessageTypes.BackupGame=>await _backup.BackupAsync(ReadCorrelated<BackupRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewBackup=>await _backup.PreviewAsync(Read<BackupRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.BackupAll=>await _backup.SubmitAllAsync(ReadCorrelated<BackupRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListBackups=>await ListBackupsAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListBackupHistoryPage=>await ListBackupHistoryPageAsync(Read<BackupHistoryPageQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetBackupCalendar=>await _store.GetBackupCalendarAsync(Read<BackupCalendarQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.CompareBackups=>await CompareBackupsAsync(Read<BackupCompareRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewRetention=>await PreviewRetentionAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.UpdateBackupMetadata=>await UpdateMetadataAsync(Read<BackupMetadataUpdateDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetBackupCover=>await GetBackupCoverAsync(Read<BackupCoverQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.SetBackupCover=>await _store.SetBackupCoverAsync(Read<BackupCoverUpdateDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListBackupCoversForMedia=>await _store.GetBackupCoversForMediaAsync(Read<BackupCoverMediaQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListBackupCoverGallery=>await _store.GetBackupCoverGalleryAsync(Read<BackupCoverGalleryQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListPlaySessionHistory=>await _store.GetPlaySessionHistoryAsync(Read<PlaySessionHistoryQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetSessionMedia=>await _store.GetSessionMediaAsync(Read<GameMediaIdentityDto>(request),token).ConfigureAwait(false),
                MessageTypes.ValidateRestoreReadiness=>await ValidateRestoreReadinessAsync(Read<RestoreReadinessRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RestorePreview=>await _restore.PreviewMappingAsync(Read<RestoreMappingPreviewRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RestoreConfirmationPreview=>await _restore.PreviewConfirmationAsync(Read<RestoreConfirmationPreviewQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.RestoreExecute=>await _restore.ExecuteAsync(ReadCorrelated<RestoreRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.UndoRestore=>await _restore.UndoAsync(Read<GameQueryDto>(request).PlayniteId,token,request.RequestId).ConfigureAwait(false),
                MessageTypes.SyncMedia=>await _media.SyncAsync(Read<MediaSyncRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListMedia=>await ListMediaAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListMediaPage=>await _store.GetMediaPageAsync(Read<MediaQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListMediaDuplicateGroups=>await _media.GetDuplicateGroupsAsync(Read<MediaDuplicateQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetMediaSummary=>await _store.GetMediaSummaryAsync(Read<GameQueryDto>(request).PlayniteId,token).ConfigureAwait(false),
                MessageTypes.UpdateMediaMetadata=>await UpdateMediaMetadataAsync(Read<MediaMetadataUpdateDto>(request),token).ConfigureAwait(false),
                MessageTypes.UpdateMediaMetadataBatch=>await UpdateMediaMetadataBatchAsync(Read<MediaMetadataBatchUpdateDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListUnassignedMedia=>await ListUnassignedMediaAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListUnassignedMediaPage=>await _store.GetUnassignedMediaPageAsync(Read<MediaQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListIgnoredMedia=>await ListIgnoredMediaAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListIgnoredMediaPage=>await _store.GetIgnoredMediaPageAsync(Read<MediaQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ReassignMedia=>await _media.ReassignAsync(Read<ReassignMediaRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ReassignMediaBatch=>await _media.ReassignBatchAsync(Read<MediaInboxBatchRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.IgnoreMedia=>await _media.IgnoreAsync(Read<IgnoreMediaRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.IgnoreMediaBatch=>await _media.IgnoreBatchAsync(Read<MediaInboxBatchRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RestoreIgnoredMediaBatch=>await _media.RestoreIgnoredBatchAsync(Read<MediaInboxBatchRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewMediaClassification=>await _media.CreateClassificationPreviewAsync(Read<MediaClassificationPreviewRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ApplyMediaClassification=>await _media.ApplyClassificationPreviewAsync(Read<MediaClassificationApplyRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.UndoMediaClassification=>await _media.UndoClassificationBatchAsync(Read<MediaClassificationUndoRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListMediaClassificationHistory=>await _media.GetClassificationHistoryAsync(Read<MediaClassificationHistoryRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.AddMediaSource=>await AddMediaSourceAsync(Read<MediaSourceRuleDto>(request),token).ConfigureAwait(false),
                MessageTypes.UpdateMediaSource=>await UpdateMediaSourceAsync(Read<MediaSourceRuleDto>(request),token).ConfigureAwait(false),
                MessageTypes.DeleteMediaSource=>await DeleteMediaSourceAsync(Read<MediaSourceRuleDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListMediaSources=>await _store.GetMediaSourcesAsync(Read<GameQueryDto>(request).PlayniteId,token).ConfigureAwait(false),
                MessageTypes.PreviewMediaSource=>await _media.PreviewMediaSourceRuleAsync(Read<MediaSourcePreviewRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ScanSaveCandidates=>await _detection.ScanAsync(Read<DetectionRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListSaveCandidatePage=>await _store.GetSaveCandidatePageAsync(Read<SaveCandidateQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.RestoreIgnoredSavePath=>await _detection.RestoreIgnoredAsync(Read<AcceptSavePathRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.DetectSavePaths=>await _detection.DetectAsync(Read<DetectionRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListSaveCandidates=>await _store.GetSaveCandidatesAsync(Read<GameQueryDto>(request).PlayniteId,token).ConfigureAwait(false),
                MessageTypes.InspectSaveRules or MessageTypes.ChangeSaveRule =>
                    await new ManagedSaveRuleService(_options, _store, _ludusavi, _gameLock)
                        .ExecuteAsync(Read<ManagedSaveRuleRequestDto>(request), request.Type == MessageTypes.ChangeSaveRule, token).ConfigureAwait(false),
                MessageTypes.AcceptSavePath=>await _detection.AcceptAsync(Read<AcceptSavePathRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RejectSavePath=>await _detection.RejectAsync(Read<AcceptSavePathRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ValidateGame=>await ValidateAsync(Read<ValidateGameRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetGamePolicy=>await _store.GetPolicyAsync(Read<GameQueryDto>(request).PlayniteId,token).ConfigureAwait(false),
                MessageTypes.UpdateGamePolicy=>await UpdatePolicyAsync(Read<GamePolicyUpdateDto>(request),token).ConfigureAwait(false),
                MessageTypes.ProtectionPromptDecision=>await SaveProtectionPromptDecisionAsync(Read<ProtectionPromptDecisionDto>(request),token).ConfigureAwait(false),
                MessageTypes.ApplyRecommendedProtection=>await ApplyRecommendedProtectionAsync(Read<ApplyRecommendedProtectionDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListPolicyTemplates=>await _store.GetPolicyTemplatesAsync(token).ConfigureAwait(false),
                MessageTypes.SavePolicyTemplate=>await SavePolicyTemplateAsync(Read<PolicyTemplateSaveDto>(request),token).ConfigureAwait(false),
                MessageTypes.DeletePolicyTemplate=>await DeletePolicyTemplateAsync(Read<PolicyTemplateDeleteDto>(request),token).ConfigureAwait(false),
                MessageTypes.ApplyPolicyTemplate=>await ApplyPolicyTemplateAsync(Read<ApplyPolicyTemplateDto>(request),token).ConfigureAwait(false),
                MessageTypes.ApplyPolicyTemplateBatch=>await ApplyPolicyTemplateBatchAsync(Read<ApplyPolicyTemplateBatchDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetTasks=>await _store.GetRecentTasksAsync(200,token).ConfigureAwait(false),
                MessageTypes.GetTaskPage=>await _store.GetTaskPageAsync(Read<TaskQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.ResolveWorklistReferences=>await _store.ResolveWorklistReferencesAsync(Read<WorklistReferenceQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetValidationFinding=>new ValidationFindingQueryResultDto
                {
                    Finding = await _store.GetValidationFindingAsync(Read<ValidationFindingQueryDto>(request),token).ConfigureAwait(false)
                },
                MessageTypes.GetTaskChanges=>GetTaskChanges(Read<TaskChangeRequestDto>(request)),
                MessageTypes.WaitForTaskChanges=>await WaitForTaskChangesAsync(Read<TaskChangeRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.AddNotificationRecord=>await _store.TryAddNotificationAsync(Read<NotificationRecordDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetNotificationRecords=>await _store.GetRecentNotificationRecordsAsync(Read<NotificationRecordsQueryDto>(request).Limit,token).ConfigureAwait(false),
                MessageTypes.MarkNotificationRecordsRead=>await _store.MarkNotificationRecordsReadAsync(Read<NotificationRecordIdsDto>(request).NotificationIds,token).ConfigureAwait(false),
                MessageTypes.ClearReadNotificationRecords=>await _store.ClearReadNotificationRecordsAsync(token).ConfigureAwait(false),
                MessageTypes.RetryCloudUpload=>await RetryCloudUploadAsync(Read<GameQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.RetryMediaCloudUpload=>await RetryMediaCloudUploadAsync(Read<MediaCloudRetryRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetCloudTransferStatus=>await _cloudState.GetStatusAsync(Read<CloudTransferStatusRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.VerifyCloudTransfer=>await _cloudState.VerifyAsync(Read<CloudTransferVerifyRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.SyncDeviceStates=>await _deviceStates.SyncAsync(token).ConfigureAwait(false),
                MessageTypes.SaveDeviceConflictDecision=>await SaveDeviceConflictDecisionAsync(Read<DeviceConflictDecisionDto>(request),token).ConfigureAwait(false),
                MessageTypes.StageRemoteBackup=>await _remoteBackups.StageAsync(Read<RemoteBackupStageRequestDto>(request),token,request.RequestId).ConfigureAwait(false),
                MessageTypes.RestoreRemoteBackup=>await _restore.ExecuteRemoteAsync(ReadCorrelated<RemoteRestoreRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ListProcessMappings=>await _store.GetProcessMappingsAsync(token).ConfigureAwait(false),
                MessageTypes.SaveProcessMapping=>await SaveProcessMappingAsync(Read<ProcessMappingDto>(request),token).ConfigureAwait(false),
                MessageTypes.DeleteProcessMapping=>await DeleteProcessMappingAsync(Read<ProcessMappingDto>(request).ExecutableName,token).ConfigureAwait(false),
                MessageTypes.GetLogs=>await _store.GetAuditAsync(500,token).ConfigureAwait(false),
                MessageTypes.GetSettings=>SanitizedSettings(),
                MessageTypes.UpdateSettings=>await UpdateSettingsAsync(Read<WorkerSettingsDto>(request),token).ConfigureAwait(false),
                MessageTypes.CheckEnvironment=>await _environment.RunAsync(Read<EnvironmentCheckRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.CheckIntegrity=>await _integrityCheck.RunAsync(token).ConfigureAwait(false),
                MessageTypes.GetHealthInspection=>await _healthInspection.GetStatusAsync(token).ConfigureAwait(false),
                MessageTypes.RunHealthInspection=>await _healthInspection.RunNowAsync(token).ConfigureAwait(false),
                MessageTypes.CreateMetadataBackup=>await _metadataBackup.CreateAsync(Read<MetadataBackupCreateRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewMetadataRestore=>await _metadataBackup.PreviewAsync(Read<MetadataRestoreRequestDto>(request).PackagePath,token).ConfigureAwait(false),
                MessageTypes.ExecuteMetadataRestore=>await _metadataBackup.RestoreAsync(Read<MetadataRestoreRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RollbackMetadataRestore=>await _metadataBackup.RollbackAsync(Read<MetadataRestoreRollbackRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RebuildRepository=>await _repositoryRebuild.RebuildAsync(Read<RepositoryRebuildRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewRepositoryRebuild=>await _repositoryRebuild.PreviewAsync(token).ConfigureAwait(false),
                MessageTypes.PathRemap=>await _pathRemap.RemapAsync(Read<PathRemapRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.PreviewPathRemap=>await _pathRemap.PreviewAsync(Read<PathRemapRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ReconcileTasks=>await _taskReconcile.ReconcileAsync(token).ConfigureAwait(false),
                MessageTypes.PreviewDiagnosticsPackage=>_diagnostics.Preview(Read<CreateDiagnosticsPackageRequestDto>(request)),
                MessageTypes.CreateDiagnosticsPackage=>await _diagnostics.CreateAsync(Read<CreateDiagnosticsPackageRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.StorageAnalysis=>await _storageAnalysis.AnalyzeAsync(token).ConfigureAwait(false),
                MessageTypes.PreviewRetentionSimulation=>await _retentionSimulation.PreviewAsync(token).ConfigureAwait(false),
                MessageTypes.CompareRetentionScenario=>await _retentionSimulation.CompareScenarioAsync(Read<RetentionScenarioComparisonRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ApplyRetentionSimulation=>await _retentionSimulation.ApplyAsync(Read<RetentionSimulationApplyRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetRetentionQuarantineEntries=>await _store.GetRetentionQuarantinePageAsync(Read<RetentionQuarantinePageRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RecoverRetentionQuarantine=>await RecoverRetentionQuarantineAsync(Read<RetentionQuarantineRecoveryRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.MirrorLocalStatus=>await _localMirror.StatusAsync(token).ConfigureAwait(false),
                MessageTypes.MirrorLocalSync=>await _localMirror.SyncAsync(token).ConfigureAwait(false),
                MessageTypes.GetMaintenanceReport=>await _maintenanceReport.GetAsync(Read<MaintenanceReportRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.CancelTask=>new CancelTaskResultDto{Cancelled=await _tasks.CancelAsync(Read<CancelTaskRequestDto>(request).TaskId).ConfigureAwait(false)},
                MessageTypes.ListGameTools=>await _gameTools.ListAsync(Read<GameQueryDto>(request).PlayniteId,token).ConfigureAwait(false),
                MessageTypes.InspectGameToolImport=>await _gameTools.InspectImportAsync(Read<InspectGameToolImportRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.ImportGameTool=>await _gameTools.ImportAsync(Read<ImportGameToolRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.UpdateGameTool=>await _gameTools.UpdateAsync(Read<UpdateGameToolRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.RelocateGameTool=>await _gameTools.RelocateAsync(Read<RelocateGameToolRequestDto>(request),token).ConfigureAwait(false),
                MessageTypes.DeleteGameTool=>await _gameTools.DeleteAsync(Read<GameToolCommandRequestDto>(request).ToolId,token).ConfigureAwait(false),
                MessageTypes.LaunchGameTool=>await _gameTools.LaunchAsync(Read<GameToolCommandRequestDto>(request).ToolId,token).ConfigureAwait(false),
                MessageTypes.OpenGameToolDirectory=>await _gameTools.OpenDirectoryAsync(Read<GameToolCommandRequestDto>(request).ToolId,token).ConfigureAwait(false),
                MessageTypes.SyncTrainerCatalog=>await _trainerCatalog.SyncCatalogAsync(token).ConfigureAwait(false),
                MessageTypes.SearchTrainerCatalog=>await SearchTrainerCatalogAsync(Read<TrainerCatalogQueryDto>(request),token).ConfigureAwait(false),
                MessageTypes.GetTrainerReleases=>await _trainerCatalog.GetReleasesAsync(Read<TrainerCatalogQueryDto>(request).CatalogId,token).ConfigureAwait(false),
                MessageTypes.DownloadTrainer=>await _gameTools.DownloadAsync(Read<DownloadTrainerRequestDto>(request),token).ConfigureAwait(false),
                _=>throw new NotSupportedException($"Unknown IPC message type: {request.Type}")
            };
            return Success(request,payload);
        }
        catch(WorkerOperationException ex)
        {
            _logger.LogError(ex,"IPC request {Type} failed with {Code}",request.Type,ex.Code);
            var message=string.IsNullOrWhiteSpace(ex.DiagnosticDetail)?ex.Message:$"{ex.Message} | {ex.DiagnosticDetail}";
            return Error(request,ex.Code,message);
        }
        catch(Exception ex)
        {
            _logger.LogError(ex,"IPC request {Type} failed",request.Type);
            return Error(request,ex.GetType().Name,ex.Message);
        }
    }

    private Task<TaskStatusDto> RetryCloudUploadAsync(GameQueryDto request, CancellationToken token)
        => _backup.RetryCloudUploadAsync(request.PlayniteId, token, request.NotificationIssueId);

    private Task<MediaCloudRetryResultDto> RetryMediaCloudUploadAsync(MediaCloudRetryRequestDto request, CancellationToken token)
        => _media.RetryCloudUploadForUserAsync(request.PlayniteId, token, request.NotificationIssueId);

    private async Task<object> UpsertAsync(List<GameDescriptorDto> games,CancellationToken token){await _catalog.UpsertAndMatchAsync(games,token).ConfigureAwait(false);return new{accepted=games.Count};}
    private async Task<object> SyncGameDescriptorAsync(GameDescriptorSyncRequestDto request, CancellationToken token)
    {
        if (request?.Descriptor == null)
            throw new ArgumentException("必须提供游戏描述。", nameof(request));
        await _catalog.UpsertDescriptorOnlyAsync(request.Descriptor, token).ConfigureAwait(false);
        return new { accepted = true, playniteId = request.Descriptor.PlayniteId };
    }
    private object GetTaskChanges(TaskChangeRequestDto request)=>_tasks.GetChanges(request.AfterSequence,request.Limit);
    private Task<TaskChangeFeedDto> WaitForTaskChangesAsync(TaskChangeRequestDto request,CancellationToken token)
        =>_tasks.WaitForChangesAsync(request.AfterSequence,request.Limit,request.WaitSeconds,token);

    private async Task<RetentionQuarantineRecoverySummaryDto> RecoverRetentionQuarantineAsync(
        RetentionQuarantineRecoveryRequestDto request,
        CancellationToken token)
    {
        if (request == null || !request.Confirmed)
            throw new WorkerOperationException("RETENTION_RECOVERY_CONFIRMATION_REQUIRED", "隔离账本协调必须经过明确确认。", request?.EntryId);

        var result = await _retentionSimulation.RecoverPendingQuarantineAsync(token, request.EntryId).ConfigureAwait(false);
        return new RetentionQuarantineRecoverySummaryDto
        {
            RestoredCount = result.RestoredCount,
            DeletedCount = result.DeletedCount,
            RecoveryRequiredCount = result.RecoveryRequiredCount
        };
    }
    private async Task<object> SaveProcessMappingAsync(ProcessMappingDto mapping,CancellationToken token)
    {
        mapping.ExecutableName=Path.GetFileNameWithoutExtension(mapping.ExecutableName??string.Empty).Trim();
        if(string.IsNullOrWhiteSpace(mapping.ExecutableName)||string.IsNullOrWhiteSpace(mapping.PlayniteId))throw new ArgumentException("必须提供 EXE 名称和目标游戏。");
        var game=await _catalog.GetGameAsync(mapping.PlayniteId,token).ConfigureAwait(false)??throw new InvalidOperationException("目标游戏不存在。");
        mapping.GameName=game.Name;mapping.CreatedUtc=DateTime.UtcNow;await _store.UpsertProcessMappingAsync(mapping,token).ConfigureAwait(false);return mapping;
    }
    private async Task<object> DeleteProcessMappingAsync(string executableName,CancellationToken token)
    { await _store.DeleteProcessMappingAsync(executableName,token).ConfigureAwait(false);return new { deleted=true }; }
    private async Task<DeviceConflictDecisionDto> SaveDeviceConflictDecisionAsync(DeviceConflictDecisionDto decision,CancellationToken token)
    {
        var allowed=new[]{"Defer","KeepBoth","PreferLocal","PreferRemote"};
        if(string.IsNullOrWhiteSpace(decision.PlayniteId)||string.IsNullOrWhiteSpace(decision.RemoteDevice))throw new ArgumentException("必须选择设备冲突记录。");
        if(!allowed.Contains(decision.Decision,StringComparer.Ordinal))throw new ArgumentException("设备冲突决策无效。");
        decision.Comment=(decision.Comment??string.Empty).Trim();
        if(decision.Comment.Length>1000)throw new ArgumentException("决策备注不能超过 1000 个字符。");
        decision.DecidedUtc=DateTime.UtcNow;
        await _store.SaveDeviceConflictDecisionAsync(decision,token).ConfigureAwait(false);
        await _store.AppendAuditAsync("DeviceConflict","已记录人工冲突决策",JsonSerializer.Serialize(decision),token).ConfigureAwait(false);
        return decision;
    }
    private Task<GameSessionStopResultDto> StopAsync(GameSessionEventDto value,CancellationToken token)
        =>_sessions.StopAsync(value,token);
    private const int MaximumMediaInboxPageSize = 500;
    internal const int MaximumMediaPageSize = 1000;
    internal static int ClampMediaPageSize(int requested)
        =>Math.Clamp(requested,1,MaximumMediaPageSize);
    private Task<List<MediaItemDto>> ListUnassignedMediaAsync(GameQueryDto query,CancellationToken token)
        =>_store.GetUnassignedMediaAsync(Math.Min(query.Limit,MaximumMediaInboxPageSize),token,query.Offset);
    private Task<List<MediaItemDto>> ListIgnoredMediaAsync(GameQueryDto query,CancellationToken token)
        =>_store.GetIgnoredMediaAsync(Math.Min(query.Limit,MaximumMediaInboxPageSize),token,query.Offset);
    private async Task<List<BackupVersionDto>> ListBackupsAsync(GameQueryDto query,CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(query.PlayniteId)) return new List<BackupVersionDto>();

        var cached = await _store.GetBackupVersionsAsync(query.PlayniteId, token).ConfigureAwait(false);

        // Cached history is the normal read path. Reconcile only when the cache is empty or the
        // caller explicitly asks for disk refresh; successful backup/restore tasks already update it.
        Exception? reconcileError = null;
        if (_ludusavi.IsAvailable && (query.ForceRefresh || cached.Count == 0))
        {
            try
            {
                var matches = await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
                if (matches.TryGetValue(query.PlayniteId, out var match) && !string.IsNullOrWhiteSpace(match.Name))
                {
                    await _backup.RefreshBackupHistoryAsync(query.PlayniteId, match.Name, token).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                reconcileError = ex;
                _logger.LogWarning(ex, "Could not reconcile backup history for {PlayniteId}", query.PlayniteId);
                await _store.AppendAuditAsync(
                    "BackupHistory",
                    "读取历史版本失败，已保留最后一次有效索引",
                    ex.ToString(),
                    token).ConfigureAwait(false);
            }
        }

        if (query.ForceRefresh || cached.Count == 0)
            cached = await _store.GetBackupVersionsAsync(query.PlayniteId, token).ConfigureAwait(false);
        if (cached.Count == 0 && reconcileError != null)
        {
            throw new WorkerOperationException(
                "BACKUP_HISTORY_REFRESH_FAILED",
                "磁盘备份可能已经存在，但读取历史索引失败；请查看诊断页中的 BackupHistory 日志。",
                reconcileError.ToString());
        }
        return cached;
    }

    private async Task<BackupVersionPageDto> ListBackupHistoryPageAsync(BackupHistoryPageQueryDto query, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(query.PlayniteId)) return new BackupVersionPageDto();

        if (!string.IsNullOrWhiteSpace(query.SearchText) || !string.IsNullOrWhiteSpace(query.ExactBackupId)
            || query.CreatedFromUtc.HasValue || query.CreatedBeforeUtc.HasValue
            || query.VersionType != BackupHistoryTypeFilter.All)
            return await _store.GetBackupVersionPageAsync(
                query.PlayniteId, query.Limit, query.BeforeCreatedUtcKey, query.BeforeBackupId, token,
                query.SearchText, query.CreatedFromUtc, query.CreatedBeforeUtc,
                exactBackupId: query.ExactBackupId, versionType: query.VersionType).ConfigureAwait(false);

        var page = await _store.GetBackupVersionPageAsync(
            query.PlayniteId,
            query.Limit,
            query.BeforeCreatedUtcKey,
            query.BeforeBackupId,
            token).ConfigureAwait(false);

        Exception? reconcileError = null;
        if (_ludusavi.IsAvailable && (query.ForceRefresh || page.TotalCount == 0))
        {
            try
            {
                var matches = await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
                if (matches.TryGetValue(query.PlayniteId, out var match) && !string.IsNullOrWhiteSpace(match.Name))
                {
                    await _backup.RefreshBackupHistoryAsync(query.PlayniteId, match.Name, token).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                reconcileError = ex;
                _logger.LogWarning(ex, "Could not reconcile backup history for {PlayniteId}", query.PlayniteId);
                await _store.AppendAuditAsync(
                    "BackupHistory",
                    "读取历史版本失败，已保留最后一次有效索引",
                    ex.ToString(),
                    token).ConfigureAwait(false);
            }

            page = await _store.GetBackupVersionPageAsync(
                query.PlayniteId,
                query.Limit,
                query.BeforeCreatedUtcKey,
                query.BeforeBackupId,
                token).ConfigureAwait(false);
        }

        if (page.TotalCount == 0 && reconcileError != null)
        {
            throw new WorkerOperationException(
                "BACKUP_HISTORY_REFRESH_FAILED",
                "磁盘备份可能已经存在，但读取历史索引失败；请查看诊断页中的 BackupHistory 日志。",
                reconcileError.ToString());
        }

        return page;
    }

    private Task<BackupCoverDto> GetBackupCoverAsync(BackupCoverQueryDto query, CancellationToken token)
        => _store.GetBackupCoverAsync(query.PlayniteId, query.BackupId, token);
    private Task<List<MediaItemDto>> ListMediaAsync(GameQueryDto query,CancellationToken token)
        =>_store.GetMediaAsync(query.PlayniteId,ClampMediaPageSize(query.Limit),token);
    private async Task<MediaItemDto> UpdateMediaMetadataAsync(MediaMetadataUpdateDto update,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(update.MediaId))throw new ArgumentException("必须选择媒体。");
        update.Comment=(update.Comment??string.Empty).Trim();
        if(update.Comment.Length>1000)throw new ArgumentException("媒体备注不能超过 1000 个字符。");
        var existing=await _store.GetMediaByIdAsync(update.MediaId,token).ConfigureAwait(false)
                     ?? throw new InvalidOperationException("媒体记录不存在。");
        await _store.UpdateMediaMetadataAsync(update,token).ConfigureAwait(false);
        existing.IsFavorite=update.IsFavorite;
        existing.Comment=update.Comment;
        await _store.AppendAuditAsync("MediaMetadata","Updated media metadata",
            JsonSerializer.Serialize(new{update.MediaId,update.IsFavorite}),token).ConfigureAwait(false);
        return existing;
    }

    private async Task<List<MediaItemDto>> UpdateMediaMetadataBatchAsync(MediaMetadataBatchUpdateDto update,CancellationToken token)
    {
        update.MediaIds=(update.MediaIds??new List<string>())
            .Where(x=>!string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if(update.MediaIds.Count==0)throw new ArgumentException("必须选择至少一个媒体文件。");
        if(update.MediaIds.Count>500)throw new ArgumentException("单次最多批量更新 500 个媒体文件。");
        update.Comment=(update.Comment??string.Empty).Trim();
        if(update.UpdateComment&&update.Comment.Length>1000)throw new ArgumentException("媒体备注不能超过 1000 个字符。");
        if(!update.IsFavorite.HasValue&&!update.UpdateComment)throw new ArgumentException("没有需要更新的媒体元数据。");

        await _store.UpdateMediaMetadataBatchAsync(update,token).ConfigureAwait(false);
        var result=new List<MediaItemDto>(update.MediaIds.Count);
        foreach(var mediaId in update.MediaIds)
        {
            var item=await _store.GetMediaByIdAsync(mediaId,token).ConfigureAwait(false)
                     ?? throw new InvalidOperationException("批量更新后无法读取媒体记录。");
            result.Add(item);
        }
        await _store.AppendAuditAsync("MediaMetadata","批量更新媒体元数据",
            JsonSerializer.Serialize(new{count=result.Count,update.IsFavorite,update.UpdateComment,mediaIds=update.MediaIds}),token).ConfigureAwait(false);
        return result;
    }

    private async Task<object> UpdatePolicyAsync(GamePolicyUpdateDto update,CancellationToken token)
    {
        update.Policy ??= new BackupPolicyDto();
        update.Policy.DuringPlayIntervalMinutes = Math.Clamp(update.Policy.DuringPlayIntervalMinutes, 1, 1440);
        using var lease = await AcquireGameOperationAsync(update.PlayniteId, token).ConfigureAwait(false);
        await _store.SetPolicyAsync(update.PlayniteId,update.Policy,token).ConfigureAwait(false);
        await _store.AppendAuditAsync("Policy","Updated game policy",JsonSerializer.Serialize(new{update.PlayniteId,update.Policy}),token).ConfigureAwait(false);
        return new{updated=true};
    }

    private async Task<object> SaveProtectionPromptDecisionAsync(ProtectionPromptDecisionDto request,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(request.PlayniteId))throw new ArgumentException("PlayniteId is required.");
        var state=request.Choice switch
        {
            ProtectionPromptChoice.EnableRecommended=>ProtectionPromptState.Enabled,
            ProtectionPromptChoice.NeverRemind=>ProtectionPromptState.Dismissed,
            _=>ProtectionPromptState.Deferred
        };
        if (request.Choice == ProtectionPromptChoice.EnableRecommended)
        {
            using var lease = await AcquireGameOperationAsync(request.PlayniteId, token).ConfigureAwait(false);
            if (_options.SafeModeEnabled) throw new InvalidOperationException("安全模式下不能启用自动保护。");
            if (!await _store.EnableProtectionAsync(request.PlayniteId, false, token).ConfigureAwait(false))
                throw new InvalidOperationException("游戏不在当前清单中，请刷新后重试。");
        }
        else await _store.SetProtectionPromptStateAsync(request.PlayniteId,state,token).ConfigureAwait(false);
        return new{updated=true,state};
    }

    private async Task<ApplyRecommendedProtectionResultDto> ApplyRecommendedProtectionAsync(
        ApplyRecommendedProtectionDto request, CancellationToken token)
    {
        var result = new ApplyRecommendedProtectionResultDto();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in request?.PlayniteIds ?? new List<string>())
        {
            token.ThrowIfCancellationRequested();
            if (seen.Count >= 100 || string.IsNullOrWhiteSpace(id) || !seen.Add(id))
            {
                result.SkippedCount++;
                continue;
            }
            try
            {
                using var lease = await AcquireGameOperationAsync(id, token).ConfigureAwait(false);
                if (_options.SafeModeEnabled)
                {
                    result.Failures.Add(new() { PlayniteId = id, Reason = "安全模式下不能启用自动保护。" });
                    continue;
                }
                if (await _store.EnableProtectionAsync(id, true, token).ConfigureAwait(false))
                    result.AppliedIds.Add(id);
                else result.SkippedCount++;
            }
            catch (Exception ex) when (ex is WorkerOperationException or Microsoft.Data.Sqlite.SqliteException or JsonException)
            {
                _logger.LogWarning(ex, "Could not apply automatic policy for {GameId}", id);
                result.Failures.Add(new() { PlayniteId = id, Reason = ex is WorkerOperationException
                    ? ex.Message : "策略未保存，请检查本地数据库后重试。" });
            }
        }
        result.FailedCount = result.Failures.Count;
        result.Count = result.AppliedIds.Count;
        result.Updated = result.Count > 0;
        return result;
    }

    private async Task<object> SavePolicyTemplateAsync(PolicyTemplateSaveDto request, CancellationToken token)
    {
        var template = request?.Template ?? new BackupPolicyTemplateDto();
        template.TemplateId = (template.TemplateId ?? string.Empty).Trim();
        template.Name = (template.Name ?? string.Empty).Trim();
        if (template.Name.Length == 0 || template.Name.Length > 80)
            throw new ArgumentException("策略模板名称必须为 1–80 个字符。");
        if (BackupPolicyTemplateCatalog.IsBuiltInId(template.TemplateId) || template.IsBuiltIn)
            throw new InvalidOperationException("内置策略模板不可修改。");
        if (template.TemplateId.Length == 0)
            template.TemplateId = "custom-" + Guid.NewGuid().ToString("N");
        if (!template.TemplateId.StartsWith("custom-", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("用户模板 ID 无效。");

        template.IsBuiltIn = false;
        template.Policy = BackupPolicyTemplateCatalog.ClonePolicy(template.Policy);
        await _store.UpsertPolicyTemplateAsync(template,token).ConfigureAwait(false);
        await _store.AppendAuditAsync("PolicyTemplate", "Saved user policy template",
            JsonSerializer.Serialize(new { template.TemplateId, template.Name, template.Policy }), token).ConfigureAwait(false);
        return template;
    }

    private async Task<object> DeletePolicyTemplateAsync(PolicyTemplateDeleteDto request, CancellationToken token)
    {
        var templateId = (request?.TemplateId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(templateId)) throw new ArgumentException("策略模板 ID 不能为空。");
        var template = await _store.GetPolicyTemplateAsync(templateId,token).ConfigureAwait(false)
                       ?? throw new KeyNotFoundException("策略模板不存在。");
        if (template.IsBuiltIn || BackupPolicyTemplateCatalog.IsBuiltInId(template.TemplateId))
            throw new InvalidOperationException("内置策略模板不可删除。");
        await _store.DeletePolicyTemplateAsync(template.TemplateId,token).ConfigureAwait(false);
        await _store.AppendAuditAsync("PolicyTemplate", "Deleted user policy template",
            JsonSerializer.Serialize(new { template.TemplateId, template.Name }), token).ConfigureAwait(false);
        return new { deleted = true, templateId = template.TemplateId };
    }

    private async Task<object> ApplyPolicyTemplateAsync(ApplyPolicyTemplateDto request, CancellationToken token)
    {
        var playniteId = (request?.PlayniteId ?? string.Empty).Trim();
        var templateId = (request?.TemplateId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(playniteId)) throw new ArgumentException("游戏 ID 不能为空。");
        if (string.IsNullOrWhiteSpace(templateId)) throw new ArgumentException("策略模板 ID 不能为空。");
        var game = await _catalog.GetGameAsync(playniteId,token).ConfigureAwait(false)
                   ?? throw new KeyNotFoundException("目标游戏不存在。");
        var template = await _store.GetPolicyTemplateAsync(templateId,token).ConfigureAwait(false)
                       ?? throw new KeyNotFoundException("策略模板不存在。");
        var policy = BackupPolicyTemplateCatalog.ClonePolicy(template.Policy);
        using var lease = await AcquireGameOperationAsync(game.PlayniteId, token).ConfigureAwait(false);
        await _store.SetPolicyAsync(game.PlayniteId,policy,token).ConfigureAwait(false);
        await _store.AppendAuditAsync("PolicyTemplate", "Applied policy template to game",
            JsonSerializer.Serialize(new { game.PlayniteId, template.TemplateId, template.Name, policy }), token).ConfigureAwait(false);
        return new { applied = true, template = BackupPolicyTemplateCatalog.Clone(template) };
    }

    private async Task<object> ApplyPolicyTemplateBatchAsync(ApplyPolicyTemplateBatchDto request, CancellationToken token)
    {
        var templateId = (request?.TemplateId ?? string.Empty).Trim();
        var playniteIds = (request?.PlayniteIds ?? new List<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (string.IsNullOrWhiteSpace(templateId)) throw new ArgumentException("策略模板 ID 不能为空。");
        if (playniteIds.Count == 0) throw new ArgumentException("至少需要一个明确选择的目标游戏。");
        if (playniteIds.Count > 100) throw new ArgumentException("单次最多应用到 100 个目标游戏。");

        var template = await _store.GetPolicyTemplateAsync(templateId, token).ConfigureAwait(false)
                       ?? throw new KeyNotFoundException("策略模板不存在。");
        var items = new List<PolicyTemplateBatchApplyItemDto>(playniteIds.Count);
        foreach (var playniteId in playniteIds)
        {
            try
            {
                var game = await _catalog.GetGameAsync(playniteId, token).ConfigureAwait(false)
                           ?? throw new KeyNotFoundException("目标游戏不存在。");
                var policy = BackupPolicyTemplateCatalog.ClonePolicy(template.Policy);
                using var lease = await AcquireGameOperationAsync(game.PlayniteId, token).ConfigureAwait(false);
                await _store.SetPolicyAsync(game.PlayniteId, policy, token).ConfigureAwait(false);
                await _store.AppendAuditAsync("PolicyTemplate", "批量应用策略模板",
                    JsonSerializer.Serialize(new { game.PlayniteId, template.TemplateId, template.Name, policy }), token).ConfigureAwait(false);
                items.Add(new PolicyTemplateBatchApplyItemDto
                {
                    TemplateId = template.TemplateId,
                    PlayniteId = game.PlayniteId,
                    GameName = game.Name,
                    Applied = true
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                items.Add(new PolicyTemplateBatchApplyItemDto
                {
                    TemplateId = template.TemplateId,
                    PlayniteId = playniteId,
                    GameName = playniteId,
                    Error = ex.Message
                });
            }
        }

        var appliedCount = items.Count(item => item.Applied);
        return new ApplyPolicyTemplateBatchResultDto
        {
            TemplateId = template.TemplateId,
            RequestedCount = playniteIds.Count,
            AppliedCount = appliedCount,
            FailedCount = items.Count - appliedCount,
            Items = items
        };
    }

    private async Task<object> AddMediaSourceAsync(MediaSourceRuleDto source,CancellationToken token)
    {
        source.RootPath=Path.GetFullPath(Environment.ExpandEnvironmentVariables(source.RootPath));
        if(!Directory.Exists(source.RootPath))throw new DirectoryNotFoundException(source.RootPath);
        if(string.IsNullOrWhiteSpace(source.SourceId))source.SourceId=Guid.NewGuid().ToString("N");
        source.IncludePattern=string.IsNullOrWhiteSpace(source.IncludePattern)?"*":source.IncludePattern;
        await _store.AddMediaSourceAsync(source,token).ConfigureAwait(false);
        return source;
    }

    private async Task<object> UpdateMediaSourceAsync(MediaSourceRuleDto source,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(source.SourceId))throw new InvalidOperationException("媒体来源 ID 不能为空。");
        return await AddMediaSourceAsync(source,token).ConfigureAwait(false);
    }

    private async Task<object> DeleteMediaSourceAsync(MediaSourceRuleDto source,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(source.SourceId))throw new InvalidOperationException("媒体来源 ID 不能为空。");
        await _store.DeleteMediaSourceAsync(source.SourceId,token).ConfigureAwait(false);
        return new{deleted=true};
    }

    private async Task<BackupDiffDto> CompareBackupsAsync(BackupCompareRequestDto request,CancellationToken token)
    {
        var left=JsonSerializer.Deserialize<List<FileManifestEntry>>(await _store.GetBackupManifestAsync(request.PlayniteId,request.LeftBackupId,token).ConfigureAwait(false),_json)??new List<FileManifestEntry>();
        var right=JsonSerializer.Deserialize<List<FileManifestEntry>>(await _store.GetBackupManifestAsync(request.PlayniteId,request.RightBackupId,token).ConfigureAwait(false),_json)??new List<FileManifestEntry>();
        var diff=new FileManifestDiffService().Compare(left,right);
        return new BackupDiffDto
        {
            LeftBackupId=request.LeftBackupId,RightBackupId=request.RightBackupId,Added=diff.Added.Select(x=>x.RelativePath).ToList(),Removed=diff.Removed.Select(x=>x.RelativePath).ToList(),
            Modified=diff.Modified.Select(x=>x.RelativePath).ToList(),UnchangedCount=diff.Unchanged.Count,
            TotalBytesDelta=diff.AfterTotalBytes-diff.BeforeTotalBytes,
            ComparisonQuality=!diff.IsValid?"InvalidManifest":diff.IsExactComparison?"Exact":"Estimated",
            Summary=!diff.IsValid
                ? $"Manifest 无效，无法可靠比较：{string.Join("；", diff.Warnings.Take(2))}"
                : $"新增 {diff.Added.Count}，删除 {diff.Removed.Count}，修改 {diff.Modified.Count}，未变化 {diff.Unchanged.Count}；大小变化 {FormatBytes(diff.AfterTotalBytes-diff.BeforeTotalBytes)}（{(diff.IsExactComparison?"精确":"估算")}）"
        };
    }

    private async Task<RetentionPreviewDto> PreviewRetentionAsync(GameQueryDto query,CancellationToken token)
    {
        var versions=await _store.GetBackupVersionsAsync(query.PlayniteId,token).ConfigureAwait(false);
        var policy=await _store.GetPolicyAsync(query.PlayniteId,token).ConfigureAwait(false);
        var snapshots=versions.Select(x=>new BackupSnapshot{BackupId=x.BackupId,CreatedUtc=x.CreatedUtc,TotalBytes=x.TotalBytes,FileCount=x.FileCount,IsLocked=x.IsLocked,IsPreRestore=x.IsPreRestore,Comment=x.Comment,SourceDevice=x.SourceDevice,ReadinessStatus=x.RestoreReadiness?.Status,HasSevereAnomaly=x.FileCount==0||x.TotalBytes<=0||x.RestoreReadiness?.Status is RestoreReadinessStatus.Corrupted or RestoreReadinessStatus.Failed}).ToList();
        var plan=new RetentionPlanner().CreatePlan(snapshots,new RetentionPolicy{KeepAllFor=TimeSpan.FromHours(policy.KeepRecentAllHours),KeepDailyDays=policy.KeepDailyDays,KeepWeeklyWeeks=policy.KeepWeeklyWeeks,KeepMonthlyMonths=policy.KeepMonthlyMonths},DateTime.UtcNow);
        return new RetentionPreviewDto{KeepBackupIds=plan.Keep.Select(x=>x.BackupId).ToList(),ProtectedHealthBackupIds=plan.HealthProtected.Select(x=>x.BackupId).ToList(),DeleteCandidateIds=plan.DeleteCandidates.Select(x=>x.BackupId).ToList(),Summary=$"建议保留 {plan.Keep.Count} 个版本；其中 {plan.HealthProtected.Count} 个健康恢复点受保护；{plan.DeleteCandidates.Count} 个版本可由用户审核后清理。自动删除未启用。"};
    }

    private static string FormatBytes(long bytes) => ByteSizeFormatter.FormatSignedDelta(bytes);

    private async Task<object> ValidateAsync(ValidateGameRequestDto request,CancellationToken token)
    {
        var versions=await _store.GetBackupVersionsAsync(request.PlayniteId,token).ConfigureAwait(false);
        var latest=versions.FirstOrDefault();
        if(latest==null)return new{valid=false,message="No indexed backup exists."};
        var valid=latest.FileCount>0&&latest.TotalBytes>0;
        if(!valid) await _store.AddFindingAsync(request.PlayniteId,new ValidationFindingDto
        {
            PlayniteId=request.PlayniteId,BackupId=latest.BackupId,Severity=FindingSeverity.Error,Code="LATEST_BACKUP_EMPTY",Title="最新备份摘要为空",
            Detail=$"文件数 {latest.FileCount}，体积 {latest.TotalBytes} 字节。",SuggestedAction="重新运行备份并核对 Ludusavi 匹配与存档路径。"
        },token).ConfigureAwait(false);
        return new{valid,latest.BackupId,latest.FileCount,latest.TotalBytes};
    }

    private async Task<RestoreReadinessDto> ValidateRestoreReadinessAsync(RestoreReadinessRequestDto request, CancellationToken token)
    {
        using var lease = await AcquireGameOperationAsync(request.PlayniteId, token).ConfigureAwait(false);
        var version = (await _store.GetBackupVersionsAsync(request.PlayniteId, token).ConfigureAwait(false))
            .FirstOrDefault(x => string.Equals(x.BackupId, request.BackupId, StringComparison.OrdinalIgnoreCase));
        if (version == null) throw new InvalidOperationException("找不到需要验证的备份版本。");

        var manifest = await _store.GetBackupManifestAsync(request.PlayniteId, request.BackupId, token).ConfigureAwait(false);
        var readiness = await _restoreReadiness.ValidateAsync(
            version,
            manifest,
            Path.Combine(_options.DataDirectory, "RestoreReadiness"),
            token).ConfigureAwait(false);
        await _store.SaveRestoreReadinessAsync(request.PlayniteId, request.BackupId, readiness, token).ConfigureAwait(false);
        await _store.AppendAuditAsync(
            "RestoreReadiness",
            $"已验证备份版本 {request.BackupId}：{readiness.StatusDisplay}",
            JsonSerializer.Serialize(readiness, _json),
            token).ConfigureAwait(false);
        return readiness;
    }

    private async Task<object> UpdateMetadataAsync(BackupMetadataUpdateDto update,CancellationToken token)
    {
        using var lease = await AcquireGameOperationAsync(update.PlayniteId, token).ConfigureAwait(false);
        var matches=await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
        if(!matches.TryGetValue(update.PlayniteId,out var match)||string.IsNullOrWhiteSpace(match.Name))throw new InvalidOperationException("Game is not matched to Ludusavi.");
        if (update.Locked == false && await _store.GetLatestRestoreReuseAsync(update.PlayniteId, update.BackupId, token).ConfigureAwait(false) != null)
            throw new WorkerOperationException("RESTORE_PROTECTION_PINNED", "该现有版本仍是已验证的恢复保护点，不能解锁。");
        var edited=await _ludusavi.EditBackupAsync(match.Name,update.BackupId,update.Comment,update.Locked,token).ConfigureAwait(false);
        if(!edited.Success)throw new InvalidOperationException(edited.ErrorMessage);
        await _backup.RefreshBackupHistoryAsync(update.PlayniteId,match.Name,token).ConfigureAwait(false);
        return new{updated=true};
    }

    private async Task<GameOperationLease> AcquireGameOperationAsync(string playniteId, CancellationToken token)
    {
        var lease = await _gameLock.AcquireAsync(playniteId, GameOperationKind.Metadata, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        return lease ?? throw new WorkerOperationException("GAME_OPERATION_BUSY", "该游戏已有备份、恢复、媒体或保留清理操作正在执行，请稍后重试。", playniteId);
    }



    private async Task<object> UpdateSettingsAsync(WorkerSettingsDto settings,CancellationToken token)
    {
        _options.Apply(settings,persist:true);
        await _healthInspection.SyncPlanAsync(token).ConfigureAwait(false);
        await _store.AppendAuditAsync("Settings","Worker settings updated",JsonSerializer.Serialize(new
        {
            _options.LudusaviExecutable,_options.LudusaviBackupDirectory,_options.BackupFormat,_options.FullBackupLimit,_options.DifferentialBackupLimit
        }),token).ConfigureAwait(false);
        return SanitizedSettings();
    }

    private async Task<List<TrainerCatalogItemDto>> SearchTrainerCatalogAsync(TrainerCatalogQueryDto query,CancellationToken token)
    {
        var result=await _trainerCatalog.SearchAsync(query.Query,query.Limit,token).ConfigureAwait(false);
        if(result.Count==0)
        {
            try
            {
                await _trainerCatalog.SyncCatalogAsync(token).ConfigureAwait(false);
                result=await _trainerCatalog.SearchAsync(query.Query,query.Limit,token).ConfigureAwait(false);
            }
            catch(Exception ex)
            {
                _logger.LogWarning(ex,"FLiNG catalog refresh failed; returning cached search results");
                throw new WorkerOperationException("FLING_CATALOG_UNAVAILABLE",
                    "FLiNG 目录暂不可用，且本地缓存中没有匹配结果。请稍后重试；已安装的本地工具不受影响。",ex.Message);
            }
        }
        return result;
    }

    private WorkerSettingsSnapshotDto SanitizedSettings()=>new()
    {
        DataDirectory=_options.DataDirectory,
        IsolatedSavePathScanRoot=_options.IsolatedSavePathScanRoot,
        SafeModeEnabled=_options.SafeModeEnabled,
        SafeModeRequested=_options.SafeModeRequested,
        LudusaviExecutable=_options.LudusaviExecutable,
        LudusaviBackupDirectory=_options.LudusaviBackupDirectory,
        RcloneExecutable=_options.RcloneExecutable,
        RcloneDestinationConfigured=!string.IsNullOrWhiteSpace(_options.RcloneDestination),
        MediaArchiveDirectory=_options.MediaArchiveDirectory,
        EnableLocalMirror=_options.EnableLocalMirror,
        LocalMirrorPath=_options.LocalMirrorPath,
        ProcessPollingSeconds=_options.ProcessPollingSeconds,
        DefaultBackupIntervalMinutes=_options.DefaultBackupIntervalMinutes,
        EnableProcessDetection=_options.EnableProcessDetection,
        EnableSessionSavePathDetection=_options.EnableSessionSavePathDetection,
        EnableMediaSync=_options.EnableMediaSync,
        EnableSteamMedia=_options.EnableSteamMedia,
        EnableXboxGameBarMedia=_options.EnableXboxGameBarMedia,
        EnableWindowsScreenshotMedia=_options.EnableWindowsScreenshotMedia,
        EnablePlatformAdjacentMedia=_options.EnablePlatformAdjacentMedia,
        EnableCustomMedia=_options.EnableCustomMedia,
        EnableCloudUpload=_options.EnableCloudUpload,
        CloudUploadQueuePaused=_options.CloudUploadQueuePaused,
        CloudUploadAllowedStartMinute=_options.CloudUploadAllowedStartMinute,
        CloudUploadAllowedEndMinute=_options.CloudUploadAllowedEndMinute,
        BackupFormat=_options.BackupFormat,
        Compression=_options.Compression,
        CompressionLevel=_options.CompressionLevel,
        FullBackupLimit=_options.FullBackupLimit,
        DifferentialBackupLimit=_options.DifferentialBackupLimit,
        HealthInspectionEnabled=_options.HealthInspectionEnabled,
        HealthInspectionIntervalMinutes=_options.HealthInspectionIntervalMinutes,
        HealthInspectionStaleAfterDays=_options.HealthInspectionStaleAfterDays
    };

    private T Read<T>(IpcEnvelope envelope)=>JsonSerializer.Deserialize<T>(envelope.PayloadJson,_json)??throw new InvalidOperationException($"Invalid payload for {envelope.Type}.");
    private T ReadCorrelated<T>(IpcEnvelope envelope) where T : IIpcRequestWithId
    {
        var payload=Read<T>(envelope);
        payload.RequestId=envelope.RequestId;
        return payload;
    }
    private IpcEnvelope Success(IpcEnvelope request,object payload)=>new(){RequestId=request.RequestId,Type=request.Type,IsResponse=true,Success=true,PayloadJson=JsonSerializer.Serialize(payload,_json)};
    private static IpcEnvelope Error(IpcEnvelope request,string code,string message)=>new(){RequestId=request.RequestId,Type=request.Type,IsResponse=true,Success=false,ErrorCode=code,ErrorMessage=message,PayloadJson="{}"};
}
