using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Threading;
using Microsoft.Win32;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Services;
using GameSaveCenter.Playnite.Settings;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.ViewModels
{
    /// <summary>Apple-inspired dashboard state; all file operations remain in the Worker.</summary>
    public sealed partial class DashboardViewModel : ObservableObject, IProgressRecapOrderInteractionSource
    {
        partial void OnWorkspaceStateInitialize();
        partial void OnNavigationStateInitialize();
        partial void OnRecentAccessInitialize();
        partial void OnWorklistsInitialize();
        partial void OnBackupHistoryInitialize();
        partial void OnNotificationInboxInitialize();
        partial void OnRestorePlanDraftsInitialize();
        partial void OnWorkspaceStateInputsChanged();

        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly GameSaveCenterPlugin plugin;
        private readonly GamePickerViewModel gamePicker;
        private readonly PlayniteGameIconProvider gameIconProvider;
        private readonly PlayniteGameBackgroundProvider gameBackgroundProvider;
        private readonly Dictionary<string, TaskState> knownTaskStates = new Dictionary<string, TaskState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<TaskChangeEventDto>> taskTimelineChanges = new Dictionary<string, List<TaskChangeEventDto>>(StringComparer.OrdinalIgnoreCase);
        private readonly TaskIndexedCollection taskIndex = new TaskIndexedCollection();
        private const int MaxTaskTimelineEventsPerTask = 64;
        private const int MaxTaskTimelineTasks = 200;
        private readonly BusyOperationCoordinator busyOperationCoordinator = new BusyOperationCoordinator();
        private readonly DateTime dashboardOpenedUtc = DateTime.UtcNow;
        private bool isBusy;
        private bool isCheckingEnvironment;
        private bool isBackgroundRefreshing;
        private bool isCancellingTask;
        private bool taskSnapshotInitialized;
        private bool initialSelectionApplied;
        private string? pendingAutoSelectPlayniteId;
        private string? lastStartedPlayniteId;
        private ImageSource selectedGameIcon = null!;
        private ImageSource? selectedGameBackground;
        private Brush? selectedGameBackgroundAmbientBrush;
        private bool hasSelectedGameBackgroundAmbientMaterial;
        private long lastTaskEventSequence;
        private readonly BackupHistoryRefreshTracker backupHistoryRefreshTracker = new BackupHistoryRefreshTracker();
        private CancellationTokenSource? taskEventSubscription;
        private CancellationTokenSource? gamePickerPersistenceCancellation;
        private CancellationTokenSource? detailsLoadCancellation;
        private CancellationTokenSource? mediaPageRequestCancellation;
        private CancellationTokenSource? mediaInboxRequestCancellation;
        private readonly LatestRequestCoordinator taskPageRequests = new LatestRequestCoordinator();
        private readonly LatestRequestCoordinator dashboardRefreshRequests = new LatestRequestCoordinator();
        private static readonly TimeSpan WorkspaceRevisitFreshness = TimeSpan.FromSeconds(15);
        private readonly WorkspaceRevisitLoadGate workspaceRevisitLoadGate =
            new WorkspaceRevisitLoadGate(WorkspaceRevisitFreshness);
        private CancellationTokenSource? cloudTransferRequestCancellation;
        private CancellationTokenSource? mediaClassificationHistoryRequestCancellation;
        private CancellationTokenSource? selectedGameBackgroundCancellation;
        private CancellationTokenSource? initialSynchronizationCancellation;
        private long deferredUiWorkGeneration;
        private long detailsLoadGeneration;
        private long selectedGameBackgroundGeneration;
        private bool selectedGameBackgroundPreferenceApplied;
        private Task? taskEventListener;
        private TaskEventUiBatcher? taskEventBatcher;
        private bool commandRefreshScheduled;
        private readonly DebouncedRefresh taskSearchRefresh;
        private readonly DebouncedRefresh taskHistoryQueryRefresh;
        private readonly DebouncedRefresh mediaSearchRefresh;
        private readonly DebouncedRefresh mediaPageQueryRefresh;
        private readonly DebouncedRefresh cloudTransferFilterRefresh;
        private readonly DebouncedRefresh uiStateSave;
        private DateTime lastFullDashboardRefreshUtc=DateTime.MinValue;
        private string? selectedGamePolicyId;
        private BackupPolicyDto? selectedGamePolicyBaseline;
        private BackupPolicyDto? subscribedSelectedGamePolicy;
        private BackupPolicyDto? subscribedPolicyTemplateDraftPolicy;
        private string statusMessage = "准备就绪";
        private string statusMessageFullDisplay = "准备就绪";
        private BackupVersionDto selectedBackup = null!;
        private DashboardSnapshotDto snapshot = new DashboardSnapshotDto();
        private bool dashboardSnapshotLoaded;
        private EnvironmentCheckReportDto environmentCheck = new EnvironmentCheckReportDto();
        private bool environmentCheckLoaded;
        private bool safeModePromptShown;
        private RecentProtectionSummary recentProtection = new RecentProtectionSummary(30, 0, 0, 0, 0, Array.Empty<RecentProtectionItem>());
        private SavePathCandidateDto selectedCandidate = null!;
        private string backupComment = string.Empty;
        private bool lockSelectedBackup;
        private bool backupCommentDirty;
        private bool backupLockDirty;
        private BackupPreviewDto backupPreview = new BackupPreviewDto();
        private BackupResultDto backupResult = new BackupResultDto();
        private MediaItemDto selectedMedia = null!;
        private MediaStorageSummaryDto mediaSummary = new MediaStorageSummaryDto();
        private string mediaComment = string.Empty;
        private bool mediaFavorite;
        private bool mediaCommentDirty;
        private bool mediaFavoriteDirty;
        private bool applyingEditorSelection;
        private string mediaSearchText = string.Empty;
        private string mediaFilter = "全部";
        private string mediaInboxMode = "待归类";
        private GameStatusDto mediaTargetGame = null!;
        private MediaItemDto selectedInboxMedia = null!;
        private long mediaPageGeneration;
        private string mediaPageCursor = string.Empty;
        private int mediaPageTotalCount;
        private bool mediaPageHasMore;
        private readonly MediaComparisonSelection mediaComparisonSelection = new MediaComparisonSelection();
        private MediaComparisonCandidateNavigator mediaComparisonCandidateNavigator = new MediaComparisonCandidateNavigator();
        private readonly MediaPageAccumulator mediaPageAccumulator;
        private readonly MediaPageAccumulator unassignedMediaPageAccumulator;
        private readonly MediaPageAccumulator ignoredMediaPageAccumulator;
        private string unassignedMediaPageCursor = string.Empty;
        private int unassignedMediaPageTotalCount;
        private bool unassignedMediaPageHasMore;
        private string ignoredMediaPageCursor = string.Empty;
        private int ignoredMediaPageTotalCount;
        private bool ignoredMediaPageHasMore;
        private long mediaDuplicateLoadGeneration;
        private MediaDuplicateInspectionDto mediaDuplicateInspection = new MediaDuplicateInspectionDto();
        private MediaDuplicateGroupDto? selectedMediaDuplicateGroup;
        private MediaClassificationPreviewDto? mediaClassificationPreview;
        private string mediaClassificationStatus = "尚未生成归类建议。建议只会使用来源规则、会话和进程映射等本地证据。";
        private string lastMediaClassificationBatchId = string.Empty;
        private MediaClassificationBatchSummaryDto? selectedMediaClassificationBatch;
        private string mediaInboxBatchMessageType = string.Empty;
        private string mediaInboxBatchOperation = string.Empty;
        private string mediaInboxBatchTargetPlayniteId = string.Empty;
        private string mediaInboxBatchTargetName = string.Empty;
        private string mediaClassificationHistoryStateFilter = string.Empty;
        private int mediaClassificationHistoryPage;
        private bool mediaClassificationHistoryHasMore;
        private string mediaClassificationHistoryConsistencyToken = string.Empty;
        private string? pendingMediaClassificationBatchId;
        private string? pendingWorklistMediaId;
        private bool mediaClassificationHistoryNeedsManualRefresh;
        private long mediaClassificationHistoryLoadGeneration;
        private string? pendingTaskBackupId;
        private const int MediaInboxBatchSize = 500;
        private TaskStatusDto selectedTask = null!;
        private ValidationFindingDto selectedFinding = null!;
        private WorkerSettingsSnapshotDto effectiveSettings = new WorkerSettingsSnapshotDto();
        private string diagnosticSummary = "诊断信息尚未加载。";
        private string integritySummary = "尚未运行完整性自检。";
        private string metadataBackupSummary = "尚未生成元数据灾备包。";
        private string metadataRestoreSummary = "尚未预览元数据恢复。";
        private string repositoryRebuildSummary = "尚未重建备份索引。";
        private string pathRemapOldRoot = string.Empty;
        private string pathRemapNewRoot = string.Empty;
        private string pathRemapSummary = "尚未执行路径迁移。";
        private PathRemapPreviewDto pathRemapPreview = new PathRemapPreviewDto();
        private string taskReconcileSummary = "尚未协调中断任务。";
        private StorageAnalysisDto storageAnalysis = CreatePendingStorageAnalysis();
        private RetentionSimulationPreviewDto retentionSimulation = new RetentionSimulationPreviewDto { Summary = "尚未生成全局保留预览。" };
        private bool retentionSimulationRefreshFailed;
        private RetentionScenarioComparisonDto retentionScenarioComparison = new RetentionScenarioComparisonDto();
        private RetentionScenarioGameSummaryDto? selectedRetentionScenarioGame;
        private CancellationTokenSource? retentionScenarioComparisonCancellation;
        private bool isRetentionScenarioComparisonRunning;
        private LocalMirrorStatusDto localMirrorStatus = new LocalMirrorStatusDto { Message = "尚未检查本地镜像。" };
        private string diffSummary = "选择两个版本后，比较结果会显示在这里。";
        private string diffComparedSummary = "尚未选择可比较的版本。";
        private string retentionSummary = string.Empty;
        private BackupPolicyTemplateDto selectedPolicyTemplate = null!;
        private BackupPolicyTemplateDto policyTemplateDraft = new BackupPolicyTemplateDto();
        private string policyTemplateNameDraft = string.Empty;
        private string policyTemplateBatchSearchText = string.Empty;
        private bool policyTemplatesLoaded;
        private BackupDiffDto? lastBackupDiff;
        private BackupVersionDto? compareLeftBackup;
        private BackupVersionDto? compareRightBackup;
        private string compareSelectionSummary = "请选择两个不同版本。A 为基准版本，B 为对照版本；新增属于 B，删除属于 A。";
        private bool suppressComparisonSelectionRefresh;
        private string diffPathSearchText = string.Empty;
        private string diffPathKindFilter = "全部";
        private int diffPathVisibleLimit = 120;
        private bool diffByDirectory;
        private IReadOnlyList<BackupDiffDirectory> diffDirectories = Array.Empty<BackupDiffDirectory>();
        private int diffAddedMatchCount;
        private int diffModifiedMatchCount;
        private int diffRemovedMatchCount;
        private int diffPathVisibleCount;
        private bool diffPathHasMore;
        private string diffPathFilterSummary = "比较两个版本后，可按类型和路径筛选。";
        private string diffUnknownSummary = "差异质量和未变化数量会在比较后单独显示。";
        private RetentionPreviewDto? lastRetentionPreview;
        private bool suppressSelectionLoad;
        private string gameSearchText = string.Empty;
        private string gameStatusFilter = "全部";
        private string gameSortMode = "名称";
        private int filteredGameCount;
        private WorkspaceKind currentWorkspace = WorkspaceKind.Overview;
        private LayoutMode layoutMode = LayoutMode.Standard;
        private GameToolDto selectedGameTool = null!;
        private GameToolVersionDto selectedGameToolVersion = null!;
        private TrainerCatalogItemDto selectedTrainerCatalogItem = null!;
        private TrainerReleaseDto selectedTrainerRelease = null!;
        private string trainerSearchText = string.Empty;
        private bool showTrainerLibrary;
        private bool isTrainerCatalogLoading;
        private bool isLaunchingGameTool;
        private bool isTrainerReleasesLoading;
        private bool isTrainerDownloadActive;
        private bool isCancellingTrainerDownload;
        private int trainerDownloadProgress;
        private string trainerDownloadStatus = "选择一个版本后，下载内容会先校验，再绑定到当前游戏。";
        private string trainerDownloadNextStep = "下载文件不会自动运行；完成后可在“已绑定工具”页查看。";
        private string? trainerDownloadTaskId;
        private string? trainerDownloadGameId;
        private DateTime trainerDownloadStartedUtc;
        private long trainerReleaseLoadGeneration;
        private string? trainerReleaseLoadCatalogId;
        private string? pendingTrainerReleaseCatalogId;
        private long mediaInboxLoadGeneration;
        private long cloudTransferLoadGeneration;
        private long taskPageGeneration;
        private bool taskHistoryQueryQueued;
        private string? pendingMediaInboxLoadMode;
        private string taskStatusFilter = "全部";
        private string taskGameFilter = "全部";
        private string taskTypeFilter = "全部";
        private string pendingTaskGameFilter = "全部";
        private string pendingTaskTypeFilter = "全部";
        private bool pendingTaskDynamicFilterRestore;
        private string taskSearchText = string.Empty;
        private string taskNavigationGameId = string.Empty;
        private string taskNavigationGameName = string.Empty;
        private bool applyingTaskNavigation;
        private bool synchronizingTaskFilterOptions;
        private TaskSummaryDto taskSummary = new TaskSummaryDto();
        private int todaySucceededTaskCount;
        private string taskHistoryScope = "最近任务";
        private string taskHistoryRange = "全部时间";
        private string taskHistoryCursor = string.Empty;
        private int taskHistoryTotalCount;
        private bool taskHistoryHasMore;
        private bool taskHistoryActive;
        private string deviceStateMessage = "尚未刷新多设备状态。该功能只比较摘要，绝不自动恢复或覆盖存档。";
        private DeviceConflictStatusDto selectedDeviceComparison = null!;
        private string deviceDecision = "稍后处理";
        private string deviceDecisionComment = string.Empty;
        private RemoteBackupStageResultDto? stagedRemoteBackup;
        private string stagedRemoteBackupStatus = "尚未下载远端存档。下载只会写入本机隔离区，不会覆盖当前存档。";
        private string stagedRemoteBackupStatusFullDisplay = "尚未下载远端存档。下载只会写入本机隔离区，不会覆盖当前存档。";
        private string processMappingExecutable = string.Empty;
        private GameStatusDto processMappingTargetGame = null!;
        private ProcessMappingDto selectedProcessMapping = null!;
        private GameToolEntryCandidateDto selectedImportEntryCandidate = null!;
        private string pendingGameToolImportSource = string.Empty;
        private GameToolType pendingGameToolImportType = GameToolType.Trainer;
        private string pendingGameToolImportPlayniteId = string.Empty;
        private string pendingGameToolImportGameName = string.Empty;
        private bool hasPendingGameToolEntrySelection;
        private CloudTransferSummaryDto cloudTransferViewSummary = new CloudTransferSummaryDto();
        private CloudTransferStatusDto selectedCloudTransfer = null!;
        private int cloudTransferPage;
        private bool cloudTransferHasMore;
        private string cloudTransferConsistencyToken = string.Empty;
        private bool cloudTransferNeedsManualRefresh;
        private string cloudTransferStateFilter = string.Empty;
        private string cloudTransferKindFilter = string.Empty;
        private string cloudTransferGameFilter = string.Empty;
        private string cloudTransferSourceDeviceFilter = string.Empty;
        private string cloudTransferTimeFilter = string.Empty;
        private bool cloudTransferLoadFailed;
        private DateTime? cloudTransferLastSuccessUtc;
        private string cloudTransferErrorMessage = string.Empty;
        private int maintenanceTabIndex;
        private int mediaTabIndex = 1;
        private int saveTabIndex;
        private readonly RecentProtectionAssessmentService recentProtectionAssessment = new RecentProtectionAssessmentService();
        private readonly PlayniteGameStartedSubscription playniteGameStartedSubscription;

        public DashboardViewModel(GameSaveCenterPlugin plugin)
        {
            this.plugin = plugin;
            playniteGameStartedSubscription = new PlayniteGameStartedSubscription(
                callback => plugin.PlayniteGameStarted += callback,
                callback => plugin.PlayniteGameStarted -= callback,
                OnPlayniteGameStarted);
            currentWorkspace = plugin.SessionLastWorkspace ?? WorkspaceKind.Overview;
            gamePicker = new GamePickerViewModel();
            gamePicker.ApplyPersistedState(plugin.Settings.GamePickerSearchText, plugin.Settings.GamePickerStatusFilter, plugin.Settings.GamePickerPlatformFilter, plugin.Settings.GamePickerSortMode);
            gamePicker.StateChanged += OnGamePickerStateChanged;
            gamePicker.PropertyChanged += OnGamePickerPropertyChanged;
            OnWorkspaceStateInitialize();
            OnNavigationStateInitialize();
            OnRecentAccessInitialize();
            OnWorklistsInitialize();
            OnBackupHistoryInitialize();
            OnNotificationInboxInitialize();
            OnRestorePlanDraftsInitialize();
            gameIconProvider = new PlayniteGameIconProvider(plugin.PlayniteApi);
            gameBackgroundProvider = new PlayniteGameBackgroundProvider(plugin.PlayniteApi);
            gameSearchText = gamePicker.SearchText;
            gameStatusFilter = gamePicker.StatusFilter;
            gameSortMode = gamePicker.SortMode;
            gameDiagnosticPlayniteId = plugin.Settings.GamePickerSelectedGameId ?? string.Empty;
            GamesView = CollectionViewSource.GetDefaultView(Games);
            GamesView.Filter = FilterGame;
            PolicyTemplateBatchTargetsView = CollectionViewSource.GetDefaultView(PolicyTemplateBatchTargets);
            PolicyTemplateBatchTargetsView.Filter = FilterPolicyTemplateBatchTarget;
            TasksView = CollectionViewSource.GetDefaultView(Tasks);
            TasksView.Filter = FilterTask;
            MediaView = CollectionViewSource.GetDefaultView(Media);
            MediaView.Filter = FilterMedia;
            mediaPageAccumulator = new MediaPageAccumulator(Media);
            unassignedMediaPageAccumulator = new MediaPageAccumulator(UnassignedMedia);
            ignoredMediaPageAccumulator = new MediaPageAccumulator(IgnoredMedia);
            MediaInboxItems = UnassignedMedia;
            taskSearchRefresh = new DebouncedRefresh(() => ApplyOnUi(RefreshTasksView), TimeSpan.FromMilliseconds(180));
            taskHistoryQueryRefresh = new DebouncedRefresh(() => ApplyOnUi(StartQueuedTaskHistoryQuery), TimeSpan.FromMilliseconds(240));
            mediaSearchRefresh = new DebouncedRefresh(() => ApplyOnUi(RefreshMediaView), TimeSpan.FromMilliseconds(180));
            mediaPageQueryRefresh = new DebouncedRefresh(() => Run(LoadFilteredMediaPageAsync), TimeSpan.FromMilliseconds(240));
            cloudTransferFilterRefresh = new DebouncedRefresh(() => Run(() => LoadCloudTransferPageAsync(true)), TimeSpan.FromMilliseconds(240));
            // Both debounced writers persist the same Playnite config.json. Read the
            // bound filters and serialize settings on the same dispatcher as the picker.
            uiStateSave = new DebouncedRefresh(() => ApplyOnUi(SaveUiStateSettings), TimeSpan.FromMilliseconds(500));
            InitializeFilterPresets();
            InitializeRetentionScenarioDrafts();
            taskStatusFilter = TaskStatusFilterOptions.Contains(plugin.Settings.TaskStatusFilterState) ? plugin.Settings.TaskStatusFilterState : "全部";
            pendingTaskGameFilter = plugin.Settings.TaskGameFilterState ?? "全部";
            pendingTaskTypeFilter = plugin.Settings.TaskTypeFilterState ?? "全部";
            pendingTaskDynamicFilterRestore = true;
            taskGameFilter = "全部";
            taskTypeFilter = "全部";
            taskSearchText = plugin.Settings.TaskSearchTextState ?? string.Empty;
            taskHistoryScope = TaskHistoryScopeOptions.Contains(plugin.Settings.TaskHistoryScopeState) ? plugin.Settings.TaskHistoryScopeState : "最近任务";
            taskHistoryRange = TaskHistoryRangeOptions.Contains(plugin.Settings.TaskHistoryRangeState) ? plugin.Settings.TaskHistoryRangeState : "全部时间";
            taskHistoryActive = !string.Equals(taskHistoryScope, "最近任务", StringComparison.Ordinal)
                                || !string.Equals(taskHistoryRange, "全部时间", StringComparison.Ordinal);
            mediaFilter = MediaFilterOptions.Contains(plugin.Settings.MediaFilterState) ? plugin.Settings.MediaFilterState : "全部";
            mediaSearchText = plugin.Settings.MediaSearchTextState ?? string.Empty;
            ApplyGameSort();
            RefreshCommand = new RelayCommand(_ => Run(RefreshAsync), _ => !IsBusy);
            BackupSelectedCommand = new RelayCommand(_ => Run(BackupSelectedAsync), _ => !IsBusy && SelectedGame != null && SelectedGame.LudusaviMatched && Snapshot.LudusaviAvailable);
            PreviewBackupCommand = new RelayCommand(_ => Run(PreviewBackupAsync), _ => !IsBusy && SelectedGame != null && SelectedGame.LudusaviMatched && Snapshot.LudusaviAvailable);
            RetrySelectedGameCloudUploadCommand = new RelayCommand(_ => Run(RetrySelectedGameCloudUploadAsync), _ => !IsBusy && CanRetrySelectedGameCloudUpload());
            BackupAllCommand = new RelayCommand(_ => Run(BackupAllAsync), _ => !IsBusy && Snapshot.LudusaviAvailable && Games.Any(x => x.LudusaviMatched));
            SyncMediaCommand = new RelayCommand(_ => Run(SyncMediaAsync), _ => !IsBusy);
            DetectPathsCommand = new RelayCommand(_ => Run(DetectPathsAsync), _ => !IsBusy && SelectedGame != null);
            ValidateCommand = new RelayCommand(_ => Run(ValidateAsync), _ => !IsBusy && SelectedGame != null && SelectedGame.LudusaviMatched);
            RestoreCommand = new RelayCommand(_ => Run(RestoreAsync), _ => !IsBusy && SelectedGame != null && SelectedBackup != null && Snapshot.LudusaviAvailable);
            ValidateRestoreReadinessCommand = new RelayCommand(_ => Run(ValidateRestoreReadinessAsync), _ => !IsBusy && SelectedGame != null && SelectedBackup != null);
            UndoRestoreCommand = new RelayCommand(_ => Run(UndoRestoreAsync), _ => !IsBusy
                && RestoreProtectionUiPolicy.HasUndoCandidate(SelectedGame?.PlayniteId, Backups));
            LoadDetailsCommand = new RelayCommand(_ => Run(() => LoadDetailsAsync(true)), _ => !IsBusy && SelectedGame != null);
            SavePolicyCommand = new RelayCommand(_ => Run(SavePolicyAsync), _ => !IsBusy && SelectedGame != null);
            CancelPolicyDraftCommand = new RelayCommand(_ => CancelPolicyDraft(), _ => !IsBusy && HasSelectedGamePolicyChanges);
            CreatePolicyTemplateCommand = new RelayCommand(_ => CreatePolicyTemplate(), _ => !IsBusy);
            SavePolicyTemplateCommand = new RelayCommand(_ => Run(SavePolicyTemplateAsync), _ => !IsBusy && PolicyTemplateDraft != null && !PolicyTemplateDraft.IsBuiltIn && !string.IsNullOrWhiteSpace(PolicyTemplateNameDraft));
            ApplyPolicyTemplateCommand = new RelayCommand(_ => Run(ApplyPolicyTemplateAsync), _ => !IsBusy && SelectedGame != null && !HasSelectedGamePolicyChanges && SelectedPolicyTemplate != null && !string.IsNullOrWhiteSpace(SelectedPolicyTemplate.TemplateId));
            ApplyPolicyTemplateBatchCommand = new RelayCommand(_ => Run(ApplyPolicyTemplateBatchAsync), _ => !IsBusy && CanApplyPolicyTemplateBatch);
            RetryPolicyTemplateBatchItemCommand = new RelayCommand(value =>
            {
                if (value is PolicyTemplateBatchApplyItemDto item) Run(() => RetryPolicyTemplateBatchItemAsync(item));
            }, value => !IsBusy && value is PolicyTemplateBatchApplyItemDto item && item.CanRetry && SelectedPolicyTemplate != null && string.Equals(item.TemplateId, SelectedPolicyTemplate.TemplateId, StringComparison.OrdinalIgnoreCase));
            DeletePolicyTemplateCommand = new RelayCommand(_ => Run(DeletePolicyTemplateAsync), _ => !IsBusy && PolicyTemplateDraft != null && !PolicyTemplateDraft.IsBuiltIn && !string.IsNullOrWhiteSpace(PolicyTemplateDraft.TemplateId));
            UpdateBackupMetadataCommand = new RelayCommand(_ => Run(UpdateBackupMetadataAsync), _ => !IsBusy && SelectedGame != null && SelectedBackup != null);
            CancelBackupMetadataCommand = new RelayCommand(_ => CancelBackupMetadataEdit(), _ => !IsBusy && SelectedBackup != null && HasBackupMetadataChanges);
            CompareBackupCommand = new RelayCommand(_ => Run(CompareBackupAsync), _ => !IsBusy && SelectedGame != null && CanCompareSelectedBackups);
            SwapCompareBackupCommand = new RelayCommand(_ => Run(SwapAndCompareBackupAsync), _ => !IsBusy && SelectedGame != null && CanCompareSelectedBackups && LastBackupDiff != null);
            LoadMoreDiffPathsCommand = new RelayCommand(_ => LoadMoreDiffPaths(), _ => !IsBusy && DiffPathHasMore);
            ClearDiffPathFiltersCommand = new RelayCommand(_ => ClearDiffPathFilters(), _ => !IsBusy && (!string.IsNullOrWhiteSpace(DiffPathSearchText) || !string.Equals(DiffPathKindFilter, "全部", StringComparison.Ordinal)));
            PreviewRetentionCommand = new RelayCommand(_ => Run(PreviewRetentionAsync), _ => CanRequestRetentionPreview());
            AddMediaSourceCommand = new RelayCommand(_ => Run(AddMediaSourceAsync), _ => !IsBusy && SelectedGame != null);
            PreviewMediaSourceCommand = new RelayCommand(_ => Run(PreviewMediaSourceAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(CustomMediaSourcePath));
            UpdateMediaSourceCommand = new RelayCommand(value => Run(() => UpdateMediaSourceAsync(value as MediaSourceRuleDto)), _ => !IsBusy);
            DeleteMediaSourceCommand = new RelayCommand(value => Run(() => DeleteMediaSourceAsync(value as MediaSourceRuleDto)), _ => !IsBusy);
            InitializeManagedRuleCommands();
            AcceptCandidateCommand = new RelayCommand(_ => Run(AcceptCandidateAsync), _ => CanDecideCandidate);
            RejectCandidateCommand = new RelayCommand(_ => Run(RejectCandidateAsync), _ => CanDecideCandidate);
            RestoreIgnoredCandidateCommand = new RelayCommand(_ => Run(RestoreIgnoredCandidateAsync),
                _ => CanChangeCandidate && SelectedCandidate.Status == "Rejected");
            TogglePendingCandidatesCommand = new RelayCommand(_ => Run(() => NavigateCandidatesAsync(0, false, !candidatePage.PendingOnly)),
                _ => SupportsPendingCandidates && CanPageCandidates);
            ToggleIgnoredCandidatesCommand = new RelayCommand(_ => Run(() => NavigateCandidatesAsync(0, !candidatePage.IgnoredOnly, false)), _ => CanPageCandidates);
            PreviousCandidatesCommand = new RelayCommand(_ => Run(() => NavigateCandidatesAsync(candidatePage.Offset - CandidatePageSize, candidatePage.IgnoredOnly, candidatePage.PendingOnly)),
                _ => CanPageCandidates && candidatePage.Offset > 0);
            NextCandidatesCommand = new RelayCommand(_ => Run(() => NavigateCandidatesAsync(candidatePage.Offset + CandidatePageSize, candidatePage.IgnoredOnly, candidatePage.PendingOnly)),
                _ => CanPageCandidates && candidatePage.Offset + candidatePage.Items.Count < candidatePage.Total);
            ReassignMediaCommand = new RelayCommand(_ => Run(ReassignMediaAsync), _ => !IsBusy && SelectedMedia != null && MediaTargetGame != null);
            LoadMoreMediaCommand = new RelayCommand(_ => Run(LoadMoreMediaPageAsync), _ => !IsBusy && CurrentWorkspace == WorkspaceKind.Media && SelectedGame != null && MediaPageHasMore);
            ReloadMediaWindowCommand = new RelayCommand(_ => Run(ReloadMediaWindowAsync), _ => !IsBusy && CurrentWorkspace == WorkspaceKind.Media && SelectedGame != null);
            ReloadMediaDuplicateGroupsCommand = new RelayCommand(_ => Run(ReloadMediaDuplicateGroupsAsync), _ => !IsBusy && CurrentWorkspace == WorkspaceKind.Media && SelectedGame != null);
            AddSelectedMediaToComparisonCommand = new RelayCommand(AddSelectedMediaToComparison);
            ClearMediaComparisonCommand = new RelayCommand(_ => ClearMediaComparison(), _ => MediaComparisonItems.Count > 0);
            ToggleMediaComparisonWorkspaceCommand = new RelayCommand(_ => ToggleMediaComparisonWorkspace(), _ => MediaComparisonItems.Count == MediaComparisonSelection.MaximumItems);
            PreviousMediaComparisonCandidateCommand = new RelayCommand(_ => NavigateMediaComparisonCandidate(-1), _ => CanNavigatePreviousMediaComparisonCandidate);
            NextMediaComparisonCandidateCommand = new RelayCommand(_ => NavigateMediaComparisonCandidate(1), _ => CanNavigateNextMediaComparisonCandidate);
            MarkMediaComparisonToKeepCommand = new RelayCommand(value => SetMediaComparisonOpinion(value, MediaComparisonOpinionKind.Keep), CanSetMediaComparisonOpinion);
            MarkMediaComparisonToReviewCommand = new RelayCommand(value => SetMediaComparisonOpinion(value, MediaComparisonOpinionKind.Review), CanSetMediaComparisonOpinion);
            ClearMediaComparisonOpinionCommand = new RelayCommand(ClearMediaComparisonOpinion, CanClearMediaComparisonOpinion);
            CreateMediaComparisonClassificationPreviewCommand = new RelayCommand(_ => Run(CreateMediaComparisonClassificationPreviewFromOpinionsAsync), _ => CanCreateMediaComparisonClassificationPreview);
            ClearMediaFiltersCommand = new RelayCommand(_ => ClearMediaFilters(), _ => !IsBusy);
            ApplyMediaFilterPresetCommand = new RelayCommand(_ => ApplyMediaFilterPreset(), _ => !IsBusy && SelectedMediaFilterPreset != null);
            SaveMediaFilterPresetCommand = new RelayCommand(_ => Observe(SaveMediaFilterPresetAsync()), _ => !IsBusy && !string.IsNullOrWhiteSpace(MediaFilterPresetNameDraft));
            RenameMediaFilterPresetCommand = new RelayCommand(_ => Observe(RenameMediaFilterPresetAsync()), _ => !IsBusy && SelectedMediaFilterPreset != null && !string.IsNullOrWhiteSpace(MediaFilterPresetNameDraft));
            DeleteMediaFilterPresetCommand = new RelayCommand(_ => Observe(DeleteMediaFilterPresetAsync()), _ => !IsBusy && SelectedMediaFilterPreset != null);
            UpdateMediaMetadataCommand = new RelayCommand(_ => Run(UpdateMediaMetadataAsync), _ => !IsBusy && SelectedMedia != null);
            FavoriteSelectedMediaCommand = new RelayCommand(value => Run(() => UpdateMediaMetadataBatchAsync(value, true, false)), _ => !IsBusy);
            UnfavoriteSelectedMediaCommand = new RelayCommand(value => Run(() => UpdateMediaMetadataBatchAsync(value, false, false)), _ => !IsBusy);
            CommentSelectedMediaCommand = new RelayCommand(value => Run(() => UpdateMediaMetadataBatchAsync(value, null, true)), _ => !IsBusy);
            OpenSelectedMediaCommand = new RelayCommand(_ => RunLocal(OpenSelectedMedia), _ => SelectedMedia != null && !string.IsNullOrWhiteSpace(SelectedMedia.ArchivePath));
            RevealSelectedMediaCommand = new RelayCommand(_ => RunLocal(() => OpenPath(SelectedMedia.ArchivePath)), _ => SelectedMedia != null && !string.IsNullOrWhiteSpace(SelectedMedia.ArchivePath));
            PreviousMediaCommand = new RelayCommand(_ => SelectAdjacentMedia(-1), _ => CanNavigatePreviousMedia);
            NextMediaCommand = new RelayCommand(_ => SelectAdjacentMedia(1), _ => CanNavigateNextMedia);
            AssignInboxMediaCommand = new RelayCommand(_ => Run(AssignInboxMediaAsync), _ => !IsBusy && MediaInboxMode == "待归类" && SelectedInboxMedia != null && SelectedGame != null);
            IgnoreInboxMediaCommand = new RelayCommand(_ => Run(IgnoreInboxMediaAsync), _ => !IsBusy && MediaInboxMode == "待归类" && SelectedInboxMedia != null);
            AssignInboxMediaBatchCommand = new RelayCommand(value => Run(() => AssignInboxMediaBatchAsync(value)), value => !IsBusy && MediaInboxMode == "待归类" && SelectedGame != null && GetSelectedInboxMedia(value).Count > 0);
            IgnoreInboxMediaBatchCommand = new RelayCommand(value => Run(() => IgnoreInboxMediaBatchAsync(value)), value => !IsBusy && MediaInboxMode == "待归类" && GetSelectedInboxMedia(value).Count > 0);
            RestoreIgnoredMediaBatchCommand = new RelayCommand(value => Run(() => RestoreIgnoredMediaBatchAsync(value)), value => !IsBusy && MediaInboxMode == "已忽略" && GetSelectedInboxMedia(value).Count > 0);
            RetryFailedMediaInboxBatchCommand = new RelayCommand(_ => Run(RetryFailedMediaInboxBatchAsync), _ => !IsBusy && MediaInboxBatchFailures.Count > 0 && !string.IsNullOrWhiteSpace(mediaInboxBatchMessageType));
            PreviewMediaClassificationCommand = new RelayCommand(value => Run(() => PreviewMediaClassificationAsync(value)), value => !IsBusy && MediaInboxMode == "待归类" && GetSelectedInboxMedia(value).Count > 0);
            ApplyMediaClassificationCommand = new RelayCommand(_ => Run(ApplyMediaClassificationAsync), _ => !IsBusy && MediaClassificationPreview != null && MediaClassificationPreview.SelectedHighConfidenceCount > 0);
            UndoMediaClassificationCommand = new RelayCommand(_ => Run(UndoMediaClassificationAsync), _ => !IsBusy && CanUndoMediaClassification());
            RefreshMediaClassificationHistoryCommand = new RelayCommand(_ => Run(() => LoadMediaClassificationHistoryAsync(true)), _ => !IsBusy);
            LoadMoreMediaClassificationHistoryCommand = new RelayCommand(_ => Run(() => LoadMediaClassificationHistoryAsync(false)), _ => !IsBusy && MediaClassificationHistoryHasMore);
            LoadMoreMediaInboxCommand = new RelayCommand(_ => Run(LoadMoreMediaInboxPageAsync), _ => !IsBusy && MediaInboxPageHasMore);
            ReloadMediaInboxCommand = new RelayCommand(_ => Run(ReloadMediaInboxWindowAsync), _ => !IsBusy && CurrentWorkspace == WorkspaceKind.Media);
            CancelTaskCommand = new RelayCommand(_ => _ = CancelSelectedTaskAsync(), _ => SelectedTask != null && SelectedTask.CanCancel && !IsCancellingTask);
            // Purpose-navigation commands are initialized by the navigation partial so
            // route state stays separate from business operations.
            RetryTaskCommand = new RelayCommand(_ => Run(RetrySelectedTaskAsync), _ => !IsBusy && CanRetrySelectedTask());
            RetryAllTasksCommand = new RelayCommand(_ => Run(RetryAllTasksAsync), _ => !IsBusy && RetryableTaskCount > 0);
            LoadMoreTasksCommand = new RelayCommand(_ => Run(() => LoadTaskPageAsync(false)), _ => !IsBusy && taskHistoryActive && TaskHistoryHasMore);
            ClearTaskFiltersCommand = new RelayCommand(_ => ClearTaskFilters(), _ => !IsBusy);
            ApplyTaskFilterPresetCommand = new RelayCommand(_ => ApplyTaskFilterPreset(), _ => !IsBusy && SelectedTaskFilterPreset != null);
            SaveTaskFilterPresetCommand = new RelayCommand(_ => Observe(SaveTaskFilterPresetAsync()), _ => !IsBusy && !string.IsNullOrWhiteSpace(TaskFilterPresetNameDraft));
            RenameTaskFilterPresetCommand = new RelayCommand(_ => Observe(RenameTaskFilterPresetAsync()), _ => !IsBusy && SelectedTaskFilterPreset != null && !string.IsNullOrWhiteSpace(TaskFilterPresetNameDraft));
            DeleteTaskFilterPresetCommand = new RelayCommand(_ => Observe(DeleteTaskFilterPresetAsync()), _ => !IsBusy && SelectedTaskFilterPreset != null);
            CopyTaskErrorCommand = new RelayCommand(
                _ => Run(CopySelectedTaskErrorAsync),
                _ => SelectedTask != null
                     && (SelectedTask.HasRestoreReport
                         || !string.IsNullOrWhiteSpace(SelectedTask.ErrorMessage)
                         || !string.IsNullOrWhiteSpace(SelectedTask.ErrorCode)
                         || !string.IsNullOrWhiteSpace(SelectedTask.DetailMessage)));
            CopyPathCommand = new RelayCommand(
                value =>
                {
                    if (value is string path && !string.IsNullOrWhiteSpace(path)) Run(() => CopyPathAsync(path));
                },
                value => !IsBusy && value is string path && !string.IsNullOrWhiteSpace(path));
            OpenAttentionCenterCommand = new RelayCommand(_ => OpenAttentionCenter());
            OpenMaintenanceCommand = new RelayCommand(_ => OpenMaintenance());
            OpenEnvironmentCheckCommand = new RelayCommand(_ =>
            {
                MaintenanceTabIndex = 0;
                CurrentWorkspace = WorkspaceKind.Maintenance;
                EnvironmentCheckRequested?.Invoke(this, EventArgs.Empty);
            });
            OpenCloudQueueCommand = new RelayCommand(_ => OpenCloudQueue());
            OpenMediaWorkspaceCommand = new RelayCommand(_ => OpenMediaWorkspace());
            OpenFailedTasksCommand = new RelayCommand(_ => OpenFailedTasks());
            OpenOverviewGamePickerCommand = new RelayCommand(_ => OpenOverviewGamePicker());
            OpenActivityCommand = new RelayCommand(value => OpenActivity(value as ActivityEntryDto), value => value is ActivityEntryDto);
            OpenAttentionFindingCommand = new RelayCommand(value => OpenAttentionFinding(value as ValidationFindingDto));
            OpenSelectedFindingNavigationCommand = new RelayCommand(_ => OpenSelectedFindingNavigation(), _ => SelectedFindingNavigation.IsAvailable && !IsBusy);
            OpenProtectionGamesCommand = new RelayCommand(_ => OpenProtectionGames());
            OpenProtectionItemCommand = new RelayCommand(value => OpenProtectionItem(value as RecentProtectionItem));
            ApplyRecommendedProtectionCommand = new RelayCommand(_ => Run(ApplyRecommendedProtectionAsync), _ => !IsBusy);
            RefreshDiagnosticsCommand = new RelayCommand(_ => Run(RefreshDiagnosticsAsync), _ => !IsBusy);
            RunMaintenanceActionCommand = new RelayCommand(value => Run(() => RunMaintenanceActionAsync(value)), value => !IsBusy && value is MaintenanceActionItem);
            LoadMoreRetentionQuarantineCommand = new RelayCommand(_ => Run(LoadMoreRetentionQuarantineAsync), _ => !IsBusy && RetentionQuarantineHasMore);
            RefreshCloudTransfersCommand = new RelayCommand(_ => Run(() => LoadCloudTransferPageAsync(true)), _ => !IsBusy);
            LoadMoreCloudTransfersCommand = new RelayCommand(_ => Run(() => LoadCloudTransferPageAsync(false)), _ => !IsBusy && CloudTransferHasMore);
            ClearCloudTransferFiltersCommand = new RelayCommand(_ => Run(ClearCloudTransferFiltersAsync), _ => !IsBusy && CloudTransferHasActiveFilters);
            VerifyCloudTransferCommand = new RelayCommand(_ => Run(VerifySelectedCloudTransferAsync), _ => !IsBusy && CanVerifySelectedCloudTransfer());
            RetryCloudUploadCommand = new RelayCommand(_ => Run(RetrySelectedCloudUploadAsync), _ => !IsBusy && CanRetrySelectedCloudUpload());
            DiagnoseGameCommand = new RelayCommand(_ => RunGameDiscoveryDiagnostic(), _ => !IsBusy && !IsGameDiagnosticLoading && !string.IsNullOrWhiteSpace(GameDiagnosticPlayniteId));
            SyncGameDescriptorCommand = new RelayCommand(_ => Run(SynchronizeGameDescriptorAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(GameDiagnosticPlayniteId));
            RetryGameMatchCommand = new RelayCommand(_ => Run(RetryGameMatchAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(GameDiagnosticPlayniteId));
            ClearGamePickerFiltersCommand = new RelayCommand(_ => ClearGamePickerFilters());
            RunIntegrityCheckCommand = new RelayCommand(_ => Run(RunIntegrityCheckAsync), _ => !IsBusy);
            RunHealthInspectionCommand = new RelayCommand(_ => Run(RunHealthInspectionAsync), _ => !IsBusy);
            CreateMetadataBackupCommand = new RelayCommand(_ => Run(CreateMetadataBackupAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(EffectiveSettings.DataDirectory));
            RestoreMetadataBackupCommand = new RelayCommand(_ => Run(RestoreMetadataBackupAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(EffectiveSettings.DataDirectory));
            RebuildRepositoryCommand = new RelayCommand(_ => Run(RebuildRepositoryAsync), _ => !IsBusy && Snapshot.LudusaviAvailable);
            RunPathRemapCommand = new RelayCommand(_ => Run(RunPathRemapAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(PathRemapOldRoot) && !string.IsNullOrWhiteSpace(PathRemapNewRoot));
            ReconcileTasksCommand = new RelayCommand(_ => Run(ReconcileTasksAsync), _ => !IsBusy);
            RefreshStorageAnalysisCommand = new RelayCommand(_ => Run(RefreshStorageAnalysisAsync), _ => !IsBusy);
            RefreshRetentionSimulationCommand = new RelayCommand(_ => Run(RefreshRetentionSimulationAsync), _ => !IsBusy);
            CompareRetentionScenarioCommand = new RelayCommand(_ => Run(CompareRetentionScenarioAsync), _ => !IsBusy && RetentionScenarioInput.IsValid);
            CancelRetentionScenarioComparisonCommand = new RelayCommand(_ => CancelRetentionScenarioComparison(), _ => IsRetentionScenarioComparisonRunning);
            SaveRetentionScenarioDraftCommand = new RelayCommand(_ => Observe(SaveRetentionScenarioDraftAsync()), _ => CanSaveRetentionScenarioDraft);
            CopyRetentionScenarioDraftCommand = new RelayCommand(_ => Observe(CopyRetentionScenarioDraftAsync()), _ => CanCopyRetentionScenarioDraft);
            RenameRetentionScenarioDraftCommand = new RelayCommand(_ => Observe(RenameRetentionScenarioDraftAsync()), _ => CanRenameRetentionScenarioDraft);
            DeleteRetentionScenarioDraftCommand = new RelayCommand(_ => Observe(DeleteRetentionScenarioDraftAsync()), _ => CanDeleteRetentionScenarioDraft);
            HandoffRetentionScenarioToPolicyTemplateCommand = new RelayCommand(_ => HandoffRetentionScenarioToPolicyTemplate(), _ => CanHandoffRetentionScenarioToPolicyTemplate);
            ApplyRetentionSimulationCommand = new RelayCommand(_ => Run(ApplyRetentionSimulationAsync), _ => !IsBusy && RetentionSimulation.DeleteCandidateCount > 0);
            RetentionScenarioInput.PropertyChanged += (_, _) => OnRetentionScenarioInputChanged();
            RetentionScenarioInput.ErrorsChanged += (_, _) => OnRetentionScenarioInputChanged();
            RefreshLocalMirrorStatusCommand = new RelayCommand(_ => Run(RefreshLocalMirrorStatusAsync), _ => !IsBusy);
            SyncLocalMirrorCommand = new RelayCommand(_ => Run(SyncLocalMirrorAsync), _ => !IsBusy && EffectiveSettings.EnableLocalMirror);
            CopyMaintenanceReportCommand = new RelayCommand(_ => Run(CopyMaintenanceReportAsync), _ => !IsBusy);
            ExportMaintenanceReportCommand = new RelayCommand(_ => Run(ExportMaintenanceReportAsync), _ => !IsBusy);
            ExitSafeModeCommand = new RelayCommand(_ => Run(ExitSafeModeAsync), _ => !IsBusy);
            RunEnvironmentCheckCommand = new RelayCommand(_ => Observe(RunManualEnvironmentCheckAsync()), _ => !IsBusy);
            SkipOnboardingCommand = new RelayCommand(_ => SkipOnboarding(), _ => !IsBusy && IsOnboardingPending);
            CompleteOnboardingCommand = new RelayCommand(_ => CompleteOnboarding(), _ => !IsBusy && IsOnboardingPending && EnvironmentCheck.IsReady && EnvironmentCheck.CheckedUtc != default(DateTime));
            OnboardingTestBackupCommand = new RelayCommand(_ => Run(BackupSelectedAsync), _ => !IsBusy && IsOnboardingPending && SelectedGame != null && SelectedGame.LudusaviMatched && Snapshot.LudusaviAvailable);
            SyncDeviceStatesCommand = new RelayCommand(_ => Run(SyncDeviceStatesAsync), _ => !IsBusy);
            SaveDeviceDecisionCommand = new RelayCommand(_ => Run(SaveDeviceDecisionAsync), _ => !IsBusy && SelectedDeviceComparison != null);
            StageRemoteBackupCommand = new RelayCommand(_ => Run(StageRemoteBackupAsync), _ => !IsBusy && SelectedDeviceComparison != null && !string.IsNullOrWhiteSpace(SelectedDeviceComparison.RemoteBackupId));
            RestoreStagedRemoteBackupCommand = new RelayCommand(_ => Run(RestoreStagedRemoteBackupAsync), _ => !IsBusy && StagedRemoteBackup != null && StagedRemoteBackup.Verified);
            CancelRemoteBackupStageCommand = new RelayCommand(_ => CancelRemoteBackupStage(), _ => IsRemoteBackupStageActive);
            SaveProcessMappingCommand = new RelayCommand(_ => Run(SaveProcessMappingAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(ProcessMappingExecutable) && ProcessMappingTargetGame != null);
            DeleteProcessMappingCommand = new RelayCommand(
                parameter =>
                {
                    if (parameter is ProcessMappingDto mapping)
                        Run(() => DeleteProcessMappingAsync(mapping));
                },
                parameter => !IsBusy && parameter is ProcessMappingDto);
            CopyDiagnosticsCommand = new RelayCommand(_ => Run(CopyDiagnosticsAsync), _ => !string.IsNullOrWhiteSpace(DiagnosticSummary));
            CreateDiagnosticsPackageCommand = new RelayCommand(_ => Run(CreateDiagnosticsPackageAsync), _ => !IsBusy && !string.IsNullOrWhiteSpace(EffectiveSettings.DataDirectory));
            OpenDataDirectoryCommand = new RelayCommand(_ => RunLocal(() => OpenPath(EffectiveSettings.DataDirectory)), _ => !string.IsNullOrWhiteSpace(EffectiveSettings.DataDirectory));
            OpenBackupDirectoryCommand = new RelayCommand(_ => RunLocal(() => OpenPath(EffectiveSettings.LudusaviBackupDirectory)), _ => !string.IsNullOrWhiteSpace(EffectiveSettings.LudusaviBackupDirectory));
            OpenMediaDirectoryCommand = new RelayCommand(_ => RunLocal(() => OpenPath(EffectiveSettings.MediaArchiveDirectory)), _ => !string.IsNullOrWhiteSpace(EffectiveSettings.MediaArchiveDirectory));
            OpenWorkerLogCommand = new RelayCommand(_ => RunLocal(OpenWorkerLog));
            ImportTrainerCommand = new RelayCommand(_ => Run(() => ImportGameToolAsync(GameToolType.Trainer)), _ => !IsBusy && SelectedGame != null);
            ImportCheatTableCommand = new RelayCommand(_ => Run(() => ImportGameToolAsync(GameToolType.CheatTable)), _ => !IsBusy && SelectedGame != null);
            ImportCustomLaunchItemCommand = new RelayCommand(_ => Run(ImportCustomLaunchItemAsync), _ => !IsBusy && SelectedGame != null);
            ImportToolFolderCommand = new RelayCommand(_ => Run(ImportGameToolFolderAsync), _ => !IsBusy && SelectedGame != null);
            ConfirmGameToolImportCommand = new RelayCommand(_ => Run(ConfirmGameToolImportAsync), _ => !IsBusy && HasPendingGameToolEntrySelection && SelectedImportEntryCandidate != null);
            CancelGameToolImportCommand = new RelayCommand(_ => ClearPendingGameToolImport(), _ => HasPendingGameToolEntrySelection);
            SaveGameToolCommand = new RelayCommand(_ => Run(SaveSelectedGameToolAsync), _ => !IsBusy && SelectedGameTool != null);
            LaunchGameToolCommand = new RelayCommand(_ => Run(LaunchSelectedGameToolAsync), _ => !IsBusy && SelectedGameTool != null && SelectedGameTool.ActiveVersion.IsAvailable);
            OpenGameToolDirectoryCommand = new RelayCommand(_ => Run(OpenSelectedGameToolDirectoryAsync), _ => !IsBusy && SelectedGameTool != null);
            DeleteGameToolCommand = new RelayCommand(_ => Run(DeleteSelectedGameToolAsync), _ => !IsBusy && SelectedGameTool != null);
            RelocateGameToolCommand = new RelayCommand(_ => Run(RelocateSelectedGameToolAsync), _ => !IsBusy && SelectedGameTool != null && SelectedGameTool.IsExternalReference);
            SyncTrainerCatalogCommand = new RelayCommand(_ => Run(SyncTrainerCatalogAsync), _ => !IsBusy);
            SearchTrainerCatalogCommand = new RelayCommand(_ => Run(SearchTrainerCatalogAsync), _ => !IsBusy);
            LoadTrainerReleasesCommand = new RelayCommand(value => RequestTrainerReleasesLoad(value as TrainerCatalogItemDto), _ => SelectedTrainerCatalogItem != null);
            DownloadTrainerCommand = new RelayCommand(_ => Run(DownloadTrainerAsync), _ => !IsBusy && SelectedGame != null && SelectedTrainerRelease != null);
            CancelTrainerDownloadCommand = new RelayCommand(_ => Observe(CancelTrainerDownloadAsync()), _ => IsTrainerDownloadActive && !string.IsNullOrWhiteSpace(trainerDownloadTaskId) && !IsCancellingTrainerDownload);
            // Initial rendering is cache-first and must not pass through RunAsync: that helper
            // waits for Worker startup before doing anything and marks the whole dashboard busy.
            // On a large Playnite library this made opening the panel look hung even though the
            // durable snapshot was already available.  Initialization now renders independently
            // and lets the existing background synchronization establish the Worker connection.
            Observe(InitializeAsync());
        }

        public BatchObservableCollection<GameStatusDto> Games { get; } = new BatchObservableCollection<GameStatusDto>();
        /// <summary>Shared global picker state. The dashboard keeps the legacy bindings below for compatibility.</summary>
        public GamePickerViewModel GamePicker => gamePicker;
        public BatchObservableCollection<TaskStatusDto> Tasks { get; } = new BatchObservableCollection<TaskStatusDto>();
        public BatchObservableCollection<TaskTimelineEntryDto> SelectedTaskTimeline { get; } = new BatchObservableCollection<TaskTimelineEntryDto>();
        public bool HasSelectedTaskTimeline => SelectedTaskTimeline.Count > 0;
        public BatchObservableCollection<TaskStatusDto> OverviewTasks { get; } = new BatchObservableCollection<TaskStatusDto>();
        public BatchObservableCollection<ActivityEntryDto> Activities { get; } = new BatchObservableCollection<ActivityEntryDto>();
        public ObservableCollection<string> TaskGameFilterOptions { get; } = new ObservableCollection<string> { "全部" };
        public ObservableCollection<string> TaskTypeFilterOptions { get; } = new ObservableCollection<string> { "全部" };
        public BatchObservableCollection<ValidationFindingDto> Findings { get; } = new BatchObservableCollection<ValidationFindingDto>();
        /// <summary>Small overview projection so a warning count always has a visible reason.</summary>
        public BatchObservableCollection<ValidationFindingDto> AttentionFindings { get; } = new BatchObservableCollection<ValidationFindingDto>();
        public BatchObservableCollection<DeviceConflictStatusDto> DeviceComparisons { get; } = new BatchObservableCollection<DeviceConflictStatusDto>();
        public IReadOnlyList<string> DeviceDecisionOptions { get; } = new[] { "稍后处理", "保留两者", "以本机为准", "以远端为准" };
        public BatchObservableCollection<ProcessMappingDto> ProcessMappings { get; } = new BatchObservableCollection<ProcessMappingDto>();
        public BatchObservableCollection<BackupVersionDto> Backups { get; } = new BatchObservableCollection<BackupVersionDto>();
        public BatchObservableCollection<string> DiffAddedPaths { get; } = new BatchObservableCollection<string>();
        public BatchObservableCollection<BackupDiffDirectory> VisibleDiffDirectories { get; } = new BatchObservableCollection<BackupDiffDirectory>();
        public BatchObservableCollection<string> DiffModifiedPaths { get; } = new BatchObservableCollection<string>();
        public BatchObservableCollection<string> DiffRemovedPaths { get; } = new BatchObservableCollection<string>();
        public IReadOnlyList<string> DiffPathKindOptions { get; } = new[] { "全部", "新增", "修改", "删除" };
        public BatchObservableCollection<BackupPolicyTemplateDto> PolicyTemplates { get; } = new BatchObservableCollection<BackupPolicyTemplateDto>();
        public BatchObservableCollection<PolicyTemplateBatchTarget> PolicyTemplateBatchTargets { get; } = new BatchObservableCollection<PolicyTemplateBatchTarget>();
        public ICollectionView PolicyTemplateBatchTargetsView { get; }
        public ObservableCollection<PolicyTemplateBatchApplyItemDto> PolicyTemplateBatchResults { get; } = new ObservableCollection<PolicyTemplateBatchApplyItemDto>();
        public IReadOnlyList<BackupAnomalyProtectionOption> BackupAnomalyProtectionOptions { get; } = new[]
        {
            new BackupAnomalyProtectionOption(BackupAnomalyProtectionLevel.Off, "关闭比较告警"),
            new BackupAnomalyProtectionOption(BackupAnomalyProtectionLevel.Normal, "标准保护"),
            new BackupAnomalyProtectionOption(BackupAnomalyProtectionLevel.Strict, "严格保护")
        };
        public BatchObservableCollection<MediaItemDto> Media { get; } = new BatchObservableCollection<MediaItemDto>();
        private BatchObservableCollection<MediaItemDto> unassignedMedia = new BatchObservableCollection<MediaItemDto>();
        public BatchObservableCollection<MediaItemDto> UnassignedMedia
        {
            get => unassignedMedia;
            private set => SetValue(ref unassignedMedia, value);
        }
        private BatchObservableCollection<MediaItemDto> ignoredMedia = new BatchObservableCollection<MediaItemDto>();
        public BatchObservableCollection<MediaItemDto> IgnoredMedia
        {
            get => ignoredMedia;
            private set => SetValue(ref ignoredMedia, value);
        }
        private BatchObservableCollection<MediaItemDto> mediaInboxItems = new BatchObservableCollection<MediaItemDto>();
        public BatchObservableCollection<MediaItemDto> MediaInboxItems
        {
            get => mediaInboxItems;
            private set => SetValue(ref mediaInboxItems, value);
        }
        public BatchObservableCollection<AuditLogEntryDto> Audit { get; } = new BatchObservableCollection<AuditLogEntryDto>();
        public BatchObservableCollection<SavePathCandidateDto> SaveCandidates { get; } = new BatchObservableCollection<SavePathCandidateDto>();
        public BatchObservableCollection<MediaSourceRuleDto> MediaSources { get; } = new BatchObservableCollection<MediaSourceRuleDto>();
        public BatchObservableCollection<GameToolDto> GameTools { get; } = new BatchObservableCollection<GameToolDto>();
        public BatchObservableCollection<GameToolEntryCandidateDto> ImportEntryCandidates { get; } = new BatchObservableCollection<GameToolEntryCandidateDto>();
        public BatchObservableCollection<TrainerCatalogItemDto> TrainerCatalogResults { get; } = new BatchObservableCollection<TrainerCatalogItemDto>();
        public BatchObservableCollection<TrainerReleaseDto> TrainerReleases { get; } = new BatchObservableCollection<TrainerReleaseDto>();
        public BatchObservableCollection<CloudTransferStatusDto> CloudTransferItems { get; } = new BatchObservableCollection<CloudTransferStatusDto>();
        public BatchObservableCollection<MediaClassificationBatchSummaryDto> MediaClassificationHistoryItems { get; } = new BatchObservableCollection<MediaClassificationBatchSummaryDto>();
        public ObservableCollection<MediaInboxBatchFailureDto> MediaInboxBatchFailures { get; } = new ObservableCollection<MediaInboxBatchFailureDto>();
        public IReadOnlyList<CloudTransferFilterOption> CloudTransferStateOptions { get; } = new[]
        {
            new CloudTransferFilterOption(string.Empty, "全部状态"),
            new CloudTransferFilterOption("Pending", "待上传"),
            new CloudTransferFilterOption("RetryScheduled", "下次尝试"),
            new CloudTransferFilterOption("AuthenticationRequired", "认证需处理"),
            new CloudTransferFilterOption("Uploaded", "已上传"),
            new CloudTransferFilterOption("RemoteVerified", "已校验"),
            new CloudTransferFilterOption("CheckFailed", "校验失败"),
            new CloudTransferFilterOption("Failed", "上传失败"),
            new CloudTransferFilterOption("Paused", "已暂停")
        };
        public IReadOnlyList<CloudTransferFilterOption> CloudTransferKindOptions { get; } = new[]
        {
            new CloudTransferFilterOption(string.Empty, "全部类型"),
            new CloudTransferFilterOption("Backup", "备份"),
            new CloudTransferFilterOption("Media", "媒体")
        };
        public IReadOnlyList<GameToolRunningOption> GameToolIfAlreadyRunningOptions { get; } = new[]
        {
            new GameToolRunningOption(GameToolIfAlreadyRunning.Skip, "已有实例：跳过启动"),
            new GameToolRunningOption(GameToolIfAlreadyRunning.Restart, "已有实例：关闭后重启"),
            new GameToolRunningOption(GameToolIfAlreadyRunning.AllowAnotherInstance, "已有实例：允许多开")
        };
        public IReadOnlyList<GameToolRiskOption> GameToolRiskCategoryOptions { get; } = new[]
        {
            new GameToolRiskOption(GameToolRiskCategory.Unknown, "未分类（反作弊游戏需授权）"),
            new GameToolRiskOption(GameToolRiskCategory.GeneralUtility, "通用工具"),
            new GameToolRiskOption(GameToolRiskCategory.GameModification, "游戏修改工具")
        };
        public ICollectionView GamesView { get; }
        public ICollectionView TasksView { get; }
        public ICollectionView MediaView { get; }
        public bool MediaPageHasMore => mediaPageHasMore;
        public string MediaLoadedSummary => mediaPageTotalCount <= 0
            ? $"当前保留 {Media.Count} 条（窗口上限 {mediaPageAccumulator.Capacity}）"
            : $"当前保留 {Media.Count} / {mediaPageTotalCount} 条（窗口上限 {mediaPageAccumulator.Capacity}）";
        public bool MediaInboxPageHasMore => MediaInboxMode == "已忽略" ? ignoredMediaPageHasMore : unassignedMediaPageHasMore;
        public string MediaInboxLoadedSummary => (MediaInboxMode == "已忽略" ? ignoredMediaPageTotalCount : unassignedMediaPageTotalCount) <= 0
            ? $"当前保留 {MediaInboxItems.Count} 条（窗口上限 {CurrentMediaInboxAccumulator.Capacity}）"
            : $"当前保留 {MediaInboxItems.Count} / {(MediaInboxMode == "已忽略" ? ignoredMediaPageTotalCount : unassignedMediaPageTotalCount)} 条（窗口上限 {CurrentMediaInboxAccumulator.Capacity}）";
        public MediaDuplicateInspectionDto MediaDuplicateInspection
        {
            get => mediaDuplicateInspection;
            private set
            {
                SetValue(ref mediaDuplicateInspection, value ?? new MediaDuplicateInspectionDto());
                OnPropertyChanged(nameof(MediaDuplicateGroupsSummary));
            }
        }
        public MediaDuplicateGroupDto? SelectedMediaDuplicateGroup
        {
            get => selectedMediaDuplicateGroup;
            set
            {
                SetValue(ref selectedMediaDuplicateGroup, value);
                OnPropertyChanged(nameof(MediaDuplicateSelectionSummary));
            }
        }
        public string MediaDuplicateGroupsSummary => MediaDuplicateInspection.SummaryDisplay;
        public string MediaDuplicateSelectionSummary => SelectedMediaDuplicateGroup == null
            ? "选择一个重复组查看文件；这里只读，不会删除或移动媒体。"
            : $"{SelectedMediaDuplicateGroup.SummaryDisplay} · {SelectedMediaDuplicateGroup.ReasonDisplay}";
        public MediaClassificationBatchSummaryDto? SelectedMediaClassificationBatch
        {
            get => selectedMediaClassificationBatch;
            set { SetValue(ref selectedMediaClassificationBatch, value); RaiseCommandStates(); }
        }
        public string MediaClassificationHistoryStateFilter
        {
            get => mediaClassificationHistoryStateFilter;
            set { SetValue(ref mediaClassificationHistoryStateFilter, value ?? string.Empty); }
        }
        public bool MediaClassificationHistoryHasMore => mediaClassificationHistoryHasMore;
        public bool MediaClassificationHistoryNeedsManualRefresh => mediaClassificationHistoryNeedsManualRefresh;
        public string MediaClassificationHistoryLoadedSummary => MediaClassificationHistoryItems.Count == 0
            ? mediaClassificationHistoryNeedsManualRefresh
                ? "数据仍在变化，请点击“刷新”后继续"
                : "暂无归类批次历史"
            : mediaClassificationHistoryHasMore
                ? $"已加载 {MediaClassificationHistoryItems.Count} 个批次，还可继续加载"
                : mediaClassificationHistoryNeedsManualRefresh
                    ? $"数据仍在变化，已暂停自动重试，请点击“刷新”后继续"
                    : $"已加载全部 {MediaClassificationHistoryItems.Count} 个批次";
        public IReadOnlyList<string> MediaFilterOptions { get; } = new[] { "全部", "截图", "录像", "收藏" };
        public bool MediaHasActiveFilters
            => !string.IsNullOrWhiteSpace(MediaSearchText)
               || !string.Equals(MediaFilter, "全部", StringComparison.Ordinal);
        public string MediaActiveFiltersSummary => FilterConditionSummary.Media(MediaSearchText, MediaFilter);
        public IReadOnlyList<string> GameStatusFilterOptions { get; } = new[] { "全部", "已就绪", "未匹配", "运行中", "需关注", "有历史" };
        public IReadOnlyList<string> GameSortOptions { get; } = new[] { "名称", "运行优先", "匹配优先", "最近备份" };
        public CloudTransferSummaryDto CloudTransferViewSummary
        {
            get => cloudTransferViewSummary;
            private set
            {
                SetValue(ref cloudTransferViewSummary, value ?? new CloudTransferSummaryDto());
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferScopeSummary));
                OnPropertyChanged(nameof(CloudTransferGlobalCount));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
            }
        }
        public CloudTransferStatusDto SelectedCloudTransfer { get { return selectedCloudTransfer; } set { SetValue(ref selectedCloudTransfer, value); OnPropertyChanged(nameof(CloudTransferAvailabilityHint)); OnPropertyChanged(nameof(CloudTransferNeedsMaintenance)); RaiseCommandStates(); } }
        public bool CloudTransferHasMore => cloudTransferHasMore;
        public bool CloudTransferNeedsManualRefresh => cloudTransferNeedsManualRefresh;
        public bool CloudTransferLoadFailed => cloudTransferLoadFailed;
        public bool CloudTransferStaleVisible => CloudTransferLoadFailed && CloudTransferItems.Count > 0;
        public string CloudTransferStateDetail => FilterConditionSummary.StaleStateDetail(cloudTransferLastSuccessUtc, cloudTransferErrorMessage);
        public string CloudTransferActiveFiltersSummary => FilterConditionSummary.Cloud(
            CloudTransferStateFilter,
            CloudTransferKindFilter,
            CloudTransferGameFilter,
            CloudTransferSourceDeviceFilter,
            CloudTransferTimeFilter);
        public string CloudTransferLoadedSummary => CloudTransferViewSummary.TotalCount <= 0
            ? CloudTransferLoadFailed
                ? "读取失败；当前列表不代表没有记录，请点击“刷新队列”重试"
                : cloudTransferNeedsManualRefresh
                ? "数据仍在变化，请点击“刷新队列”后继续"
                : CloudTransferHasActiveFilters
                    ? $"当前筛选 0/{CloudTransferGlobalCount} 项 · 暂无匹配记录"
                    : "暂无云端传输记录"
            : CloudTransferLoadFailed && CloudTransferItems.Count > 0
                ? $"{CloudTransferScopeSummary} · 读取失败，已保留旧数据"
                : $"{CloudTransferScopeSummary} · {(cloudTransferHasMore ? $"已加载 {CloudTransferItems.Count}/{CloudTransferViewSummary.TotalCount} 项" : cloudTransferNeedsManualRefresh ? "数据仍在变化，已暂停自动重试，请点击“刷新队列”后继续" : $"已加载全部 {CloudTransferItems.Count} 项")}";
        public string CloudTransferEmptyStateMessage
            => FilterConditionSummary.CloudEmptyState(
                CloudTransferLoadFailed,
                CloudTransferHasActiveFilters,
                CloudTransferActiveFiltersSummary);
        public string CloudTransferStateFilter
        {
            get => cloudTransferStateFilter;
            set
            {
                SetValue(ref cloudTransferStateFilter, value ?? string.Empty);
                OnPropertyChanged(nameof(CloudTransferHasActiveFilters));
                OnPropertyChanged(nameof(CloudTransferActiveFiltersSummary));
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
            }
        }
        public string CloudTransferKindFilter
        {
            get => cloudTransferKindFilter;
            set
            {
                SetValue(ref cloudTransferKindFilter, value ?? string.Empty);
                OnPropertyChanged(nameof(CloudTransferHasActiveFilters));
                OnPropertyChanged(nameof(CloudTransferActiveFiltersSummary));
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
            }
        }
        public IReadOnlyList<CloudTransferFilterOption> CloudTransferTimeFilterOptions { get; } = new[]
        {
            new CloudTransferFilterOption(string.Empty, "全部时间"),
            new CloudTransferFilterOption("24h", "最近 24 小时"),
            new CloudTransferFilterOption("7d", "最近 7 天"),
            new CloudTransferFilterOption("30d", "最近 30 天")
        };
        public bool CloudTransferHasActiveFilters
            => !string.IsNullOrWhiteSpace(CloudTransferStateFilter)
               || !string.IsNullOrWhiteSpace(CloudTransferKindFilter)
               || !string.IsNullOrWhiteSpace(CloudTransferGameFilter)
               || !string.IsNullOrWhiteSpace(CloudTransferSourceDeviceFilter)
               || !string.IsNullOrWhiteSpace(CloudTransferTimeFilter);
        public int CloudTransferGlobalCount
            => Math.Max(CloudTransferViewSummary.GlobalTotalCount, CloudTransferViewSummary.TotalCount);
        public string CloudTransferScopeSummary
            => FormatCloudTransferScopeSummary(CloudTransferHasActiveFilters, CloudTransferViewSummary);
        internal static string FormatCloudTransferScopeSummary(bool hasActiveFilters, CloudTransferSummaryDto summary)
        {
            if (summary == null) throw new ArgumentNullException(nameof(summary));
            var globalCount = Math.Max(summary.GlobalTotalCount, summary.TotalCount);
            return hasActiveFilters
                ? $"当前筛选 {summary.TotalCount}/{globalCount} 项"
                : $"全局 {globalCount} 项";
        }
        public string CloudTransferGameFilter
        {
            get => cloudTransferGameFilter;
            set
            {
                var next = value ?? string.Empty;
                if (string.Equals(cloudTransferGameFilter, next, StringComparison.Ordinal)) return;
                SetValue(ref cloudTransferGameFilter, next);
                OnPropertyChanged(nameof(CloudTransferHasActiveFilters));
                OnPropertyChanged(nameof(CloudTransferActiveFiltersSummary));
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
                cloudTransferFilterRefresh.Schedule();
            }
        }
        public string CloudTransferSourceDeviceFilter
        {
            get => cloudTransferSourceDeviceFilter;
            set
            {
                var next = value ?? string.Empty;
                if (string.Equals(cloudTransferSourceDeviceFilter, next, StringComparison.Ordinal)) return;
                SetValue(ref cloudTransferSourceDeviceFilter, next);
                OnPropertyChanged(nameof(CloudTransferHasActiveFilters));
                OnPropertyChanged(nameof(CloudTransferActiveFiltersSummary));
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
                cloudTransferFilterRefresh.Schedule();
            }
        }
        public string CloudTransferTimeFilter
        {
            get => cloudTransferTimeFilter;
            set
            {
                var next = value ?? string.Empty;
                if (string.Equals(cloudTransferTimeFilter, next, StringComparison.Ordinal)) return;
                SetValue(ref cloudTransferTimeFilter, next);
                OnPropertyChanged(nameof(CloudTransferHasActiveFilters));
                OnPropertyChanged(nameof(CloudTransferActiveFiltersSummary));
                OnPropertyChanged(nameof(CloudTransferLoadedSummary));
                OnPropertyChanged(nameof(CloudTransferEmptyStateMessage));
            }
        }

        public DashboardSnapshotDto Snapshot
        {
            get => snapshot;
            private set
            {
                var nextSnapshot = value ?? new DashboardSnapshotDto();
                dashboardSnapshotLoaded = value != null;
                SetValue(ref snapshot, nextSnapshot);
                UpdateLibraryRefreshState(failed: false);
                NotifyOverviewSnapshotDisplaysChanged();
                NotifyOverviewPriorityChanged();
                OnWorkspaceStateInputsChanged();
            }
        }
        public bool IsDashboardSnapshotLoaded => dashboardSnapshotLoaded;
        public string OverviewSnapshotScopeDisplay => OverviewSnapshotDisplay.Scope(IsDashboardSnapshotLoaded, Snapshot.GeneratedUtc);
        public string OverviewSnapshotUpdatedDisplay => OverviewSnapshotDisplay.UpdatedFull(IsDashboardSnapshotLoaded, Snapshot.GeneratedUtc);
        public string OverviewSnapshotUpdatedRawUtcDisplay => OverviewSnapshotDisplay.UpdatedRawUtc(IsDashboardSnapshotLoaded, Snapshot.GeneratedUtc);
        public string OverviewCurrentGameScopeDisplay => OverviewSnapshotDisplay.CurrentGameScope(IsDashboardSnapshotLoaded, Snapshot.GeneratedUtc);
        public string OverviewManagedGamesDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.ManagedGames);
        public string OverviewMatchedGamesDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.MatchedGames);
        public string OverviewRunningGamesDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.RunningGames);
        public string OverviewWarningGamesDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.WarningGames);
        public string OverviewCloudQueueDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.CloudTransfers?.QueueCount ?? 0);
        public string OverviewCloudAttentionDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.CloudTransfers?.AttentionCount ?? 0);
        public string OverviewCloudStatusTone => IsDashboardSnapshotLoaded
            ? StatusToneResolver.CloudTransfers(Snapshot.CloudTransfers)
            : "Neutral";
        public string OverviewUnassignedMediaDisplay => OverviewSnapshotDisplay.Count(IsDashboardSnapshotLoaded, Snapshot.UnassignedMediaCount);
        public string OverviewHealthBreakdownDisplay => IsDashboardSnapshotLoaded
            ? $"健康 {Snapshot.HealthyGames} · 注意 {Snapshot.AttentionGames} · 风险 {Snapshot.RiskGames} · 未知 {Snapshot.UnknownGames}"
            : "健康 — · 注意 — · 风险 — · 未知 —";
        public string OverviewRecentAccessCountDisplay => IsDashboardSnapshotLoaded ? $"全部 {RecentAccessItems.Count} 个" : "全部 —";
        public string OverviewTasksCountDisplay => IsDashboardSnapshotLoaded ? $"全部 {OverviewTasks.Count} 个" : "全部 —";
        public string SelectedGameBackupVersionDisplay => IsDashboardSnapshotLoaded && SelectedGame != null ? SelectedGame.BackupVersionCount.ToString() : "—";
        public string SelectedGameMediaCountDisplay => IsDashboardSnapshotLoaded && SelectedGame != null ? $"{SelectedGame.MediaCount} 项" : "—";
        public string SelectedGameCloudStateDisplay => IsDashboardSnapshotLoaded && SelectedGame != null ? SelectedGame.CloudStateDisplay : "—";
        public string SelectedGameLastBackupDisplay
            => !IsDashboardSnapshotLoaded
                ? "—"
                : SelectedGame?.LastBackupUtc is DateTime backupUtc
                    ? backupUtc.ToLocalTime().ToString("MM-dd HH:mm")
                    : "暂无";
        public string SelectedGameLastBackupRelativeDisplay
            => !IsDashboardSnapshotLoaded
                ? "—"
                : SelectedGame?.LastBackupUtc is DateTime
                    ? SelectedGame.LastBackupRelativeDisplay
                    : "暂无";
        public string SelectedGameLastBackupFullDisplay
            => !IsDashboardSnapshotLoaded
                ? "—"
                : SelectedGame?.LastBackupUtc is DateTime
                    ? SelectedGame.LastBackupFullDisplay
                    : "暂无";
        public string SelectedGameLastBackupRawUtcDisplay
            => SelectedGame?.LastBackupUtc is DateTime
                ? SelectedGame.LastBackupRawUtcDisplay
                : "未记录 UTC 时间";
        public int MaintenanceTabIndex { get => maintenanceTabIndex; set { SetValue(ref maintenanceTabIndex, value); } }
        /// <summary>Remembers the ordinary media tab; purpose actions may override it once.</summary>
        public int MediaTabIndex { get => mediaTabIndex; set { SetValue(ref mediaTabIndex, Math.Max(0, Math.Min(3, value))); } }
        /// <summary>Remembers the ordinary save tab; diagnostics can route directly to paths.</summary>
        public int SaveTabIndex
        {
            get => saveTabIndex;
            set
            {
                var index = Math.Max(0, Math.Min(PlaySessionHistoryTabIndex, value));
                if (saveTabIndex == index) return;
                var leavingGallery = saveTabIndex == BackupGalleryTabIndex;
                var leavingHistory = saveTabIndex == 0;
                SetValue(ref saveTabIndex, index);
                if (leavingGallery) CancelPendingProgressRecapPreview();
                if (leavingHistory) CancelBackupSearchForNavigation();
                if (index == BackupGalleryTabIndex) EnsureBackupGalleryLoaded();
                if (index == PlaySessionHistoryTabIndex) EnsurePlaySessionHistoryLoaded();
            }
        }
        public EnvironmentCheckReportDto EnvironmentCheck
        {
            get => environmentCheck;
            private set
            {
                SetValue(ref environmentCheck, value ?? new EnvironmentCheckReportDto());
                OnPropertyChanged(nameof(EnvironmentCheckTone));
                OnPropertyChanged(nameof(OnboardingDescription));
                NotifyOverviewPriorityChanged();
                RaiseCommandStates();
            }
        }
        public string EnvironmentCheckTone => StatusToneResolver.EnvironmentCheck(EnvironmentCheck);
        public bool IsOnboardingPending => !plugin.Settings.OnboardingCompleted;
        /// <summary>Provides the existing Playnite settings store to view-local UI preference controllers.</summary>
        internal GameSaveCenterSettings PluginSettings => plugin.Settings;

        /// <summary>Persists a debounced view preference without entering the settings editor.</summary>
        internal void PersistUiPreference() => plugin.SavePluginSettings(plugin.Settings);

        public string OnboardingTitle => IsOnboardingPending ? "首次使用：准备环境" : "环境检查";
        public string OnboardingDescription => OverviewPriorityResolver.DescribeEnvironmentCheck(EnvironmentCheck, IsOnboardingPending);
        private OverviewPriorityState OverviewPriority => libraryRefreshFailed
            ? new OverviewPriorityState("Worker", "Refresh", "本次刷新未完成", LibrarySnapshotTime, "重新读取")
            : !IsDashboardSnapshotLoaded
            ? new OverviewPriorityState("Loading", "Refresh", "正在读取概览数据", "全库快照尚未成功返回；数字显示为 —，不把未加载当成 0。", "重新读取")
            : OverviewPriorityResolver.Resolve(Snapshot, IsOnboardingPending, EnvironmentCheck);
        public string OverviewPriorityKind => OverviewPriority.Kind;
        public string OverviewPriorityTitle => OverviewPriority.Title;
        public string OverviewPriorityDescription => OverviewPriority.Description;
        public string OverviewPriorityActionText => OverviewPriority.ActionText;
        public string OverviewPriorityActionToolTip => OverviewPriority.ActionToolTip;
        public ICommand OverviewPriorityActionCommand => OverviewPriority.ActionKind switch
        {
            "Maintenance" => OpenMaintenanceCommand,
            "EnvironmentCheck" => OpenEnvironmentCheckCommand,
            "CloudQueue" => OpenCloudQueueCommand,
            "Media" => OpenMediaWorkspaceCommand,
            "Tasks" => OpenFailedTasksCommand,
            "GamePicker" => OpenOverviewGamePickerCommand,
            "Attention" => OpenAttentionCenterCommand,
            _ => RefreshCommand
        };
        private void NotifyOverviewPriorityChanged()
        {
            OnPropertyChanged(nameof(OverviewPriorityKind));
            OnPropertyChanged(nameof(OverviewPriorityTitle));
            OnPropertyChanged(nameof(OverviewPriorityDescription));
            OnPropertyChanged(nameof(OverviewPriorityActionText));
            OnPropertyChanged(nameof(OverviewPriorityActionToolTip));
            OnPropertyChanged(nameof(OverviewPriorityActionCommand));
        }

        private void NotifyOverviewSnapshotDisplaysChanged()
        {
            OnPropertyChanged(nameof(IsDashboardSnapshotLoaded));
            OnPropertyChanged(nameof(OverviewSnapshotScopeDisplay));
            OnPropertyChanged(nameof(OverviewSnapshotUpdatedDisplay));
            OnPropertyChanged(nameof(OverviewSnapshotUpdatedRawUtcDisplay));
            OnPropertyChanged(nameof(OverviewCurrentGameScopeDisplay));
            OnPropertyChanged(nameof(OverviewManagedGamesDisplay));
            OnPropertyChanged(nameof(OverviewMatchedGamesDisplay));
            OnPropertyChanged(nameof(OverviewRunningGamesDisplay));
            OnPropertyChanged(nameof(OverviewWarningGamesDisplay));
            OnPropertyChanged(nameof(OverviewCloudQueueDisplay));
            OnPropertyChanged(nameof(OverviewCloudAttentionDisplay));
            OnPropertyChanged(nameof(OverviewCloudStatusTone));
            OnPropertyChanged(nameof(OverviewUnassignedMediaDisplay));
            OnPropertyChanged(nameof(OverviewHealthBreakdownDisplay));
            OnPropertyChanged(nameof(OverviewRecentAccessCountDisplay));
            OnPropertyChanged(nameof(OverviewTasksCountDisplay));
            NotifyOverviewSelectedGameDisplaysChanged();
        }

        private void NotifyOverviewSelectedGameDisplaysChanged()
        {
            OnPropertyChanged(nameof(SelectedGameBackupVersionDisplay));
            OnPropertyChanged(nameof(SelectedGameMediaCountDisplay));
            OnPropertyChanged(nameof(SelectedGameCloudStateDisplay));
            OnPropertyChanged(nameof(SelectedGameLastBackupDisplay));
            OnPropertyChanged(nameof(SelectedGameLastBackupRelativeDisplay));
            OnPropertyChanged(nameof(SelectedGameLastBackupFullDisplay));
            OnPropertyChanged(nameof(SelectedGameLastBackupRawUtcDisplay));
        }
        public RecentProtectionSummary RecentProtection { get => recentProtection; private set => SetValue(ref recentProtection, value); }
        public WorkerSettingsSnapshotDto EffectiveSettings
        {
            get => effectiveSettings;
            private set
            {
                SetValue(ref effectiveSettings, value);
                OnWorkspaceStateInputsChanged();
                RaiseCommandStates();
            }
        }
        public bool IsBusy
        {
            get => isBusy;
            private set
            {
                SetValue(ref isBusy, value);
                OnWorkspaceStateInputsChanged();
                RaiseCommandStates();
            }
        }
        public bool IsBackgroundRefreshing { get => isBackgroundRefreshing; private set => SetValue(ref isBackgroundRefreshing, value); }
        public bool IsCancellingTask
        {
            get => isCancellingTask;
            private set
            {
                SetValue(ref isCancellingTask, value);
                RaiseCommandStates();
            }
        }
        public string StatusMessage
        {
            get => statusMessage;
            private set
            {
                SetValue(ref statusMessage, value);
                StatusMessageFullDisplay = value;
            }
        }
        public string StatusMessageFullDisplay { get => statusMessageFullDisplay; private set => SetValue(ref statusMessageFullDisplay, value); }
        public BackupPreviewDto BackupPreview { get => backupPreview; private set => SetValue(ref backupPreview, value ?? new BackupPreviewDto()); }
        private bool manualBackupRunning;
        public bool ManualBackupRunning { get => manualBackupRunning; private set => SetValue(ref manualBackupRunning, value); }
        private bool manualBackupSucceeded;
        public bool ManualBackupSucceeded { get => manualBackupSucceeded; private set => SetValue(ref manualBackupSucceeded, value); }

        public BackupResultDto BackupResult { get => backupResult; private set => SetValue(ref backupResult, value ?? new BackupResultDto()); }
        public string DiagnosticSummary { get => diagnosticSummary; private set => SetValue(ref diagnosticSummary, value); }
        public string IntegritySummary { get => integritySummary; private set => SetValue(ref integritySummary, value); }
        public string MetadataBackupSummary { get => metadataBackupSummary; private set => SetValue(ref metadataBackupSummary, value); }
        public string MetadataRestoreSummary { get => metadataRestoreSummary; private set => SetValue(ref metadataRestoreSummary, value); }
        public string RepositoryRebuildSummary { get => repositoryRebuildSummary; private set => SetValue(ref repositoryRebuildSummary, value); }
        public string PathRemapOldRoot
        {
            get => pathRemapOldRoot;
            set
            {
                var next = value ?? string.Empty;
                if (!string.Equals(pathRemapOldRoot, next, StringComparison.Ordinal))
                {
                    SetValue(ref pathRemapOldRoot, next);
                    PathRemapPreview = new PathRemapPreviewDto();
                    PathRemapSummary = "路径已变化，请重新生成预览。";
                }
                RaiseCommandStates();
            }
        }
        public string PathRemapNewRoot
        {
            get => pathRemapNewRoot;
            set
            {
                var next = value ?? string.Empty;
                if (!string.Equals(pathRemapNewRoot, next, StringComparison.Ordinal))
                {
                    SetValue(ref pathRemapNewRoot, next);
                    PathRemapPreview = new PathRemapPreviewDto();
                    PathRemapSummary = "路径已变化，请重新生成预览。";
                }
                RaiseCommandStates();
            }
        }
        public string PathRemapSummary { get => pathRemapSummary; private set => SetValue(ref pathRemapSummary, value); }
        public PathRemapPreviewDto PathRemapPreview { get => pathRemapPreview; private set => SetValue(ref pathRemapPreview, value ?? new PathRemapPreviewDto()); }
        public string TaskReconcileSummary { get => taskReconcileSummary; private set => SetValue(ref taskReconcileSummary, value); }
        public StorageAnalysisDto StorageAnalysis { get => storageAnalysis; private set => SetValue(ref storageAnalysis, value ?? CreatePendingStorageAnalysis()); }
        private static StorageAnalysisDto CreatePendingStorageAnalysis() => new StorageAnalysisDto
        {
            CheckedUtc = default,
            Summary = "尚未分析备份存储。"
        };
        public RetentionSimulationPreviewDto RetentionSimulation
        {
            get => retentionSimulation;
            private set
            {
                var next = value ?? new RetentionSimulationPreviewDto();
                if (ReferenceEquals(retentionSimulation, next)) return;
                SetValue(ref retentionSimulation, next);
                OnPropertyChanged(nameof(SavePolicyLibraryReleaseDisplay));
                OnPropertyChanged(nameof(HasMaintenanceRetentionSimulation));
                OnPropertyChanged(nameof(MaintenanceRetentionSimulationStatus));
            }
        }

        public bool HasMaintenanceRetentionSimulation => !string.IsNullOrWhiteSpace(RetentionSimulation.PreviewId);
        public string MaintenanceRetentionSimulationStatus => retentionSimulationRefreshFailed
            ? HasMaintenanceRetentionSimulation
                ? "重新计算失败；下方仍是上次的全库预览，不是本次结果。"
                : "全库清理预览读取失败。请重新计算。"
            : HasMaintenanceRetentionSimulation
                ? "全库估算 · 预览不清理归档。"
                : "尚未生成全库清理预览。";
        public RetentionScenarioDraft RetentionScenarioInput { get; } = new RetentionScenarioDraft();
        public RetentionScenarioComparisonDto RetentionScenarioComparison { get => retentionScenarioComparison; private set => SetValue(ref retentionScenarioComparison, value ?? new RetentionScenarioComparisonDto()); }
        public bool IsRetentionScenarioComparisonRunning
        {
            get => isRetentionScenarioComparisonRunning;
            private set
            {
                if (isRetentionScenarioComparisonRunning == value) return;
                SetValue(ref isRetentionScenarioComparisonRunning, value);
                RaiseCommandStates();
            }
        }
        public RetentionScenarioGameSummaryDto? SelectedRetentionScenarioGame { get => selectedRetentionScenarioGame; set => SetValue(ref selectedRetentionScenarioGame, value); }
        public LocalMirrorStatusDto LocalMirrorStatus { get => localMirrorStatus; private set => SetValue(ref localMirrorStatus, value ?? new LocalMirrorStatusDto()); }
        public string GameSearchText
        {
            get => gameSearchText;
            set
            {
                SetValue(ref gameSearchText, value ?? string.Empty);
                if (!string.Equals(gamePicker.SearchText, gameSearchText, StringComparison.Ordinal)) gamePicker.SearchText = gameSearchText;
                RefreshGameView();
            }
        }
        public string GameStatusFilter
        {
            get => gameStatusFilter;
            set
            {
                SetValue(ref gameStatusFilter, string.IsNullOrWhiteSpace(value) ? "全部" : value);
                var pickerFilter = gameStatusFilter == "全部" ? "全部" : gameStatusFilter;
                if (!string.Equals(gamePicker.StatusFilter, pickerFilter, StringComparison.Ordinal)) gamePicker.StatusFilter = pickerFilter;
                RefreshGameView();
            }
        }
        public string GameSortMode
        {
            get => gameSortMode;
            set
            {
                SetValue(ref gameSortMode, string.IsNullOrWhiteSpace(value) ? "名称" : value);
                if (!string.Equals(gamePicker.SortMode, gameSortMode, StringComparison.Ordinal)) gamePicker.SortMode = gameSortMode;
                ApplyGameSort();
                RefreshGameView();
            }
        }
        public IReadOnlyList<string> TaskStatusFilterOptions { get; } = new[] { "全部", "运行中", "等待中", "失败", "已完成" };
        public IReadOnlyList<string> TaskHistoryScopeOptions { get; } = new[] { "最近任务", "全部历史" };
        public IReadOnlyList<string> TaskHistoryRangeOptions { get; } = new[] { "全部时间", "今天", "昨天", "近7天", "近30天" };
        public TaskSummaryDto TaskSummary { get => taskSummary; private set => SetValue(ref taskSummary, value ?? new TaskSummaryDto()); }
        public int TaskTotalCount => TaskSummary.TotalCount;
        public string TaskTotalCountLabel => taskHistoryActive ? "任务总数（当前筛选）" : "任务总数（全部历史）";
        public int RunningTaskCount => TaskSummary.RunningCount;
        public int WaitingTaskCount => TaskSummary.QueuedCount + TaskSummary.WaitingForUserCount;
        public string TaskWaitingSummary => $"排队/等待确认：{WaitingTaskCount}";
        public int RetryableTaskCount => TasksView?.Cast<TaskStatusDto>().Count(CanRetryTask) ?? Tasks.Count(CanRetryTask);
        public string TaskRetrySummary => $"失败 {TaskSummary.FailedCount} · 已取消 {TaskSummary.CancelledCount}";
        public string SelectedTaskRetryGuidance => TaskRetryGuidanceResolver.Resolve(SelectedTask, CanRetryTask(SelectedTask));
        public int CompletedTaskCount => todaySucceededTaskCount;
        public int LoadedTaskCount => Tasks.Count;
        public bool TaskHistoryHasMore { get => taskHistoryHasMore; private set => SetValue(ref taskHistoryHasMore, value); }
        public string TaskLoadedSummary => taskHistoryActive
            ? $"已加载 {Tasks.Count} / {taskHistoryTotalCount} 条 · {TaskHistoryScope}{(TaskHistoryRange == "全部时间" ? string.Empty : " · " + TaskHistoryRange)}"
            : $"最近加载 {Tasks.Count} 条 · 全部任务 {TaskTotalCount} 条";

        internal string GetTaskScrollDiagnosticContext()
            => $"taskPage={Interlocked.Read(ref taskPageGeneration)},historyActive={taskHistoryActive},queued={taskHistoryQueryQueued},cursor={(string.IsNullOrEmpty(taskHistoryCursor) ? "empty" : "set")},state={TaskPageState}";

        internal string GetMediaScrollDiagnosticContext()
            => $"theme={plugin.Settings.ThemeMode},mediaPage={Interlocked.Read(ref mediaPageGeneration)},inboxPage={Interlocked.Read(ref mediaInboxLoadGeneration)},details={Interlocked.Read(ref detailsLoadGeneration)}";

        private bool TaskHasNarrowingFilters
            => !string.IsNullOrWhiteSpace(TaskSearchText)
               || !string.Equals(TaskStatusFilter, "全部", StringComparison.Ordinal)
               || !string.Equals(TaskTypeFilter, "全部", StringComparison.Ordinal)
               || !string.Equals(TaskGameFilter, "全部", StringComparison.Ordinal)
               || HasTaskNavigationTarget
               || !string.Equals(TaskHistoryRange, "全部时间", StringComparison.Ordinal);

        public bool TaskHasActiveFilters
            => TaskHasNarrowingFilters || !string.Equals(TaskHistoryScope, "最近任务", StringComparison.Ordinal);
        public string TaskActiveFiltersSummary
        {
            get
            {
                var active = new List<string>();
                if (!string.IsNullOrWhiteSpace(TaskSearchText)) active.Add($"搜索“{TaskSearchText}”");
                if (!string.Equals(TaskStatusFilter, "全部", StringComparison.Ordinal)) active.Add($"状态：{TaskStatusFilter}");
                if (!string.Equals(TaskTypeFilter, "全部", StringComparison.Ordinal)) active.Add($"类型：{TaskTypeFilter}");
                if (!string.Equals(TaskGameFilter, "全部", StringComparison.Ordinal)) active.Add($"游戏：{TaskGameFilter}");
                if (HasTaskNavigationTarget) active.Add($"诊断目标：{TaskNavigationDisplayName}");
                if (!string.Equals(TaskHistoryScope, "最近任务", StringComparison.Ordinal)) active.Add(TaskHistoryScope);
                if (!string.Equals(TaskHistoryRange, "全部时间", StringComparison.Ordinal)) active.Add(TaskHistoryRange);
                return TaskHasActiveFilters ? "当前：" + string.Join(" · ", active) : "当前未设置额外条件";
            }
        }
        public string TaskHistoryScope
        {
            get => taskHistoryScope;
            set
            {
                ClearTaskNavigationTargetIfUserChangedFilter();
                var normalized = value == "全部历史" ? "全部历史" : "最近任务";
                if (string.Equals(taskHistoryScope, normalized, StringComparison.Ordinal)) return;
                SetValue(ref taskHistoryScope, normalized);
                RequestTaskHistoryRefresh(immediate: true, force: true);
                OnPropertyChanged(nameof(TaskLoadedSummary));
                OnPropertyChanged(nameof(TaskHasActiveFilters));
                OnPropertyChanged(nameof(TaskActiveFiltersSummary));
                uiStateSave?.Schedule();
                RaiseCommandStates();
            }
        }
        public string TaskHistoryRange
        {
            get => taskHistoryRange;
            set
            {
                ClearTaskNavigationTargetIfUserChangedFilter();
                var normalized = TaskHistoryRangeOptions.Contains(value) ? value : "全部时间";
                if (string.Equals(taskHistoryRange, normalized, StringComparison.Ordinal)) return;
                SetValue(ref taskHistoryRange, normalized);
                RequestTaskHistoryRefresh(immediate: true, force: true);
                OnPropertyChanged(nameof(TaskLoadedSummary));
                OnPropertyChanged(nameof(TaskHasActiveFilters));
                OnPropertyChanged(nameof(TaskActiveFiltersSummary));
                uiStateSave?.Schedule();
                RaiseCommandStates();
            }
        }
        public string TaskSearchText
        {
            get => taskSearchText;
            set
            {
                ClearTaskNavigationTargetIfUserChangedFilter();
                SetValue(ref taskSearchText, value ?? string.Empty);
                taskSearchRefresh.Schedule(value);
                RequestTaskHistoryRefresh(immediate: false, force: false);
                uiStateSave?.Schedule();
                OnPropertyChanged(nameof(TaskHasActiveFilters));
                OnPropertyChanged(nameof(TaskActiveFiltersSummary));
            }
        }
        public string TaskStatusFilter
        {
            get => taskStatusFilter;
            set
            {
                ClearTaskNavigationTargetIfUserChangedFilter();
                SetValue(ref taskStatusFilter, string.IsNullOrWhiteSpace(value) ? "全部" : value);
                RefreshTasksView();
                RequestTaskHistoryRefresh(immediate: false, force: false);
                uiStateSave?.Schedule();
                OnPropertyChanged(nameof(TaskHasActiveFilters));
                OnPropertyChanged(nameof(TaskActiveFiltersSummary));
            }
        }
        public string TaskGameFilter
        {
            get => taskGameFilter;
            set
            {
                if (!synchronizingTaskFilterOptions)
                    pendingTaskDynamicFilterRestore = false;
                ClearTaskNavigationTargetIfUserChangedFilter();
                SetValue(ref taskGameFilter, string.IsNullOrWhiteSpace(value) ? "全部" : value);
                if (!synchronizingTaskFilterOptions) ApplyDynamicTaskFilters();
            }
        }
        public string TaskTypeFilter
        {
            get => taskTypeFilter;
            set
            {
                if (!synchronizingTaskFilterOptions)
                    pendingTaskDynamicFilterRestore = false;
                ClearTaskNavigationTargetIfUserChangedFilter();
                SetValue(ref taskTypeFilter, string.IsNullOrWhiteSpace(value) ? "全部" : value);
                if (!synchronizingTaskFilterOptions) ApplyDynamicTaskFilters();
            }
        }

        private void ApplyDynamicTaskFilters()
        {
            RefreshTasksView();
            RequestTaskHistoryRefresh(immediate: false, force: false);
            uiStateSave?.Schedule();
            OnPropertyChanged(nameof(TaskHasActiveFilters));
            OnPropertyChanged(nameof(TaskActiveFiltersSummary));
        }

        public bool HasTaskNavigationTarget => TaskNavigationScope.IsActive(taskNavigationGameId, taskNavigationGameName);

        private string TaskNavigationDisplayName
            => string.IsNullOrWhiteSpace(taskNavigationGameName) ? taskNavigationGameId : taskNavigationGameName;

        public string TaskNavigationSourceSummary
            => !HasTaskNavigationTarget
                ? string.Empty
                : $"诊断目标：“{TaskNavigationDisplayName}”"
                    + (string.IsNullOrWhiteSpace(taskNavigationGameId) ? " · 仅按诊断名称浏览，未核定游戏 ID。" : " · 仅匹配已核定的游戏 ID。")
                    + "清除只移除此条件，保留其他筛选。";

        private void ClearTaskNavigationTargetIfUserChangedFilter()
        {
            if (applyingTaskNavigation || synchronizingTaskFilterOptions || !HasTaskNavigationTarget)
                return;

            taskNavigationGameId = string.Empty;
            taskNavigationGameName = string.Empty;
            OnPropertyChanged(nameof(HasTaskNavigationTarget));
            OnPropertyChanged(nameof(TaskNavigationSourceSummary));
            OnPropertyChanged(nameof(TaskHasActiveFilters));
            OnPropertyChanged(nameof(TaskActiveFiltersSummary));
        }

        private void SetTaskNavigationTarget(FindingGameTarget target)
        {
            taskNavigationGameId = target.IsExact ? target.PlayniteId : string.Empty;
            taskNavigationGameName = target.GameName ?? string.Empty;
            OnPropertyChanged(nameof(HasTaskNavigationTarget));
            OnPropertyChanged(nameof(TaskNavigationSourceSummary));
            OnPropertyChanged(nameof(TaskHasActiveFilters));
            OnPropertyChanged(nameof(TaskActiveFiltersSummary));
        }

        public int FilteredGameCount { get => filteredGameCount; private set => SetValue(ref filteredGameCount, value); }
        public WorkspaceKind CurrentWorkspace
        {
            get => currentWorkspace;
            set
            {
                var previousWorkspace = currentWorkspace;
                if (currentWorkspace != value)
                {
                    CancelDetailsLoad();
                    ResetBackupHistorySearch();
                    ResetBackupCalendar();
                    if (currentWorkspace == WorkspaceKind.Saves)
                    {
                        ResetBackupCover();
                        ResetBackupGallery();
                        ResetPlaySessionHistory();
                    }
                }
                if (currentWorkspace == WorkspaceKind.Maintenance && value != WorkspaceKind.Maintenance)
                    CancelCloudTransferRequest();
                if (currentWorkspace == WorkspaceKind.Media && value != WorkspaceKind.Media)
                {
                    CancelMediaClassificationHistoryRequest();
                    ResetMediaBackupLinks();
                }
                SetValue(ref currentWorkspace, value);
                if (value == WorkspaceKind.Saves && previousWorkspace != value)
                {
                    RefreshBackupCover();
                    EnsureBackupGalleryLoaded();
                    EnsurePlaySessionHistoryLoaded();
                }
                plugin.SessionLastWorkspace = value;
                uiStateSave?.Schedule();
                RecordRecentAccess();
            }
        }
        public LayoutMode LayoutMode { get => layoutMode; set => SetValue(ref layoutMode, value); }
        public bool ShowTrainerLibrary { get => showTrainerLibrary; set => SetValue(ref showTrainerLibrary, value); }
        public string TrainerSearchText { get => trainerSearchText; set => SetValue(ref trainerSearchText, value ?? string.Empty); }
        public bool IsTrainerDownloadActive
        {
            get => isTrainerDownloadActive;
            private set { SetValue(ref isTrainerDownloadActive, value); RaiseCommandStates(); }
        }
        public bool IsCancellingTrainerDownload
        {
            get => isCancellingTrainerDownload;
            private set { SetValue(ref isCancellingTrainerDownload, value); RaiseCommandStates(); }
        }
        public int TrainerDownloadProgress { get => trainerDownloadProgress; private set => SetValue(ref trainerDownloadProgress, Math.Max(0, Math.Min(100, value))); }
        public string TrainerDownloadStatus { get => trainerDownloadStatus; private set => SetValue(ref trainerDownloadStatus, value ?? string.Empty); }
        public string TrainerDownloadNextStep { get => trainerDownloadNextStep; private set => SetValue(ref trainerDownloadNextStep, value ?? string.Empty); }
        public GameToolDto SelectedGameTool
        {
            get => selectedGameTool;
            set
            {
                SetValue(ref selectedGameTool,value);
                SelectedGameToolVersion=value==null?null!:value.ActiveVersion;
                RaiseCommandStates();
            }
        }
        public GameToolVersionDto SelectedGameToolVersion
        {
            get => selectedGameToolVersion;
            set
            {
                SetValue(ref selectedGameToolVersion,value);
                if(selectedGameTool!=null&&value!=null)selectedGameTool.ActiveVersionId=value.VersionId;
                RaiseCommandStates();
            }
        }
        public TrainerCatalogItemDto SelectedTrainerCatalogItem
        {
            get => selectedTrainerCatalogItem;
            set
            {
                var previousCatalogId = selectedTrainerCatalogItem == null ? null : selectedTrainerCatalogItem.CatalogId;
                var selectionChanged = !Equals(selectedTrainerCatalogItem, value);
                selectedTrainerCatalogItem = value!;
                if (selectionChanged)
                    OnPropertyChanged(nameof(SelectedTrainerCatalogItem));
                var currentCatalogId = value?.CatalogId;
                if (!string.Equals(previousCatalogId, currentCatalogId, StringComparison.OrdinalIgnoreCase))
                    Interlocked.Increment(ref trainerReleaseLoadGeneration);
                if (string.IsNullOrWhiteSpace(currentCatalogId))
                    pendingTrainerReleaseCatalogId = null;
                TrainerReleases.Clear();
                SelectedTrainerRelease = null!;
                RaiseCommandStates();
            }
        }
        public TrainerReleaseDto SelectedTrainerRelease
        {
            get => selectedTrainerRelease;
            set { SetValue(ref selectedTrainerRelease,value); RaiseCommandStates(); }
        }
        // Populated only by the verified hosted synthetic media probe and removed
        // synchronously in its finally. Nothing is retained or logged in normal use.
        internal Action<string>? HostedGameSelectionPhaseForAudit { get; set; }
        private void TraceHostedGameSelectionPhase(string phase) => HostedGameSelectionPhaseForAudit?.Invoke(phase);

        public GameStatusDto SelectedGame
        {
            get => gamePicker.SelectedGame!;
            set
            {
                if (!string.Equals(gamePicker.SelectedGame?.PlayniteId, value?.PlayniteId, StringComparison.OrdinalIgnoreCase))
                    ResetRestorePlanMappingPreview();
                TraceHostedGameSelectionPhase("setter-restore-plan-invalidated");
                gamePicker.SelectGame(value);
                TraceHostedGameSelectionPhase("setter-game-picker-returned");
            }
        }
        public ImageSource SelectedGameIcon
        {
            get => selectedGameIcon;
            private set => SetValue(ref selectedGameIcon, value);
        }
        public ImageSource? SelectedGameBackground
        {
            get => selectedGameBackground;
            private set
            {
                if (!ReferenceEquals(selectedGameBackground, value))
                    SetValue(ref selectedGameBackground, value);
            }
        }
        // The History-specific cover and background use independent SDK sources, but
        // still respect the existing preference that stops decorative artwork decoding.
        public bool IsHistoryGameArtworkEnabled => selectedGameBackgroundPreferenceApplied;

        public Brush? SelectedGameBackgroundAmbientBrush
        {
            get => selectedGameBackgroundAmbientBrush;
            private set
            {
                if (!ReferenceEquals(selectedGameBackgroundAmbientBrush, value))
                    SetValue(ref selectedGameBackgroundAmbientBrush, value);
            }
        }
        public bool HasSelectedGameBackgroundAmbientMaterial
        {
            get => hasSelectedGameBackgroundAmbientMaterial;
            private set
            {
                if (hasSelectedGameBackgroundAmbientMaterial != value)
                    SetValue(ref hasSelectedGameBackgroundAmbientMaterial, value);
            }
        }

        /// <summary>
        /// Applies a changed visual preference without reloading the artwork when another
        /// appearance setting changes. Turning the preference off also releases the decoded
        /// image and cancels the in-flight provider operation immediately.
        /// </summary>
        public void ApplySelectedGameBackgroundPreference()
        {
            var enabled = plugin.Settings.FollowSelectedGameBackground;
            if (enabled == selectedGameBackgroundPreferenceApplied) return;
            RefreshSelectedGameBackground();
        }

        /// <summary>
        /// Restores a cancelled background load when the embedded dashboard is shown again.
        /// This is intentionally a one-shot safety check; normal dashboard polling must not
        /// restart the same decode while the selected game has not changed.
        /// </summary>
        public void EnsureSelectedGameBackgroundLoaded()
        {
            if (!plugin.Settings.FollowSelectedGameBackground
                || gamePicker.SelectedGame == null
                || SelectedGameBackground != null
                || HasSelectedGameBackgroundAmbientMaterial
                || selectedGameBackgroundCancellation != null)
                return;

            RefreshSelectedGameBackground();
        }
        public BackupVersionDto SelectedBackup
        {
            get => selectedBackup;
            set
            {
                var sameBackup = value != null
                    && string.Equals(selectedBackup?.BackupId, value.BackupId, StringComparison.OrdinalIgnoreCase);
                if (!ReferenceEquals(selectedBackup, value))
                {
                    selectedBackup = value!;
                    OnPropertyChanged(nameof(SelectedBackup));
                }
                if (!sameBackup) ResetRestorePlanMappingPreview();
                RefreshSelectedBackupLineage();
                if (!sameBackup) ResetRestoreWorkflow();
                if (!HasPinnedHistoryComparison && (!sameBackup || !IsBackupInCurrentCollection(CompareLeftBackup) || !IsBackupInCurrentCollection(CompareRightBackup)))
                {
                    ClearBackupComparison();
                    SetDefaultComparisonSelection(value);
                }
                SyncBackupEditor(value, sameBackup);
                OnPropertyChanged(nameof(CanEditSelectedBackupLock));
                OnPropertyChanged(nameof(BackupProtectionExplanationDisplay));
                if (!sameBackup) RefreshBackupCover();
                OnPropertyChanged(nameof(RestoreAvailabilityHint));
                OnPropertyChanged(nameof(RestoreAvailabilityNeedsMaintenance));
                RaiseCommandStates();
            }
        }
        public SavePathCandidateDto SelectedCandidate
        {
            get => selectedCandidate;
            set
            {
                if (!ReferenceEquals(value, selectedCandidate)) IncludeCandidateChildren = false;
                SetValue(ref selectedCandidate, value);
                RaiseCommandStates();
            }
        }
        public TaskStatusDto SelectedTask
        {
            get => selectedTask;
            set
            {
                SetValue(ref selectedTask, value);
                OnPropertyChanged(nameof(SelectedTaskRetryGuidance));
                RebuildSelectedTaskTimeline();
                OnPropertyChanged(nameof(SelectedTaskSourceReferences));
                OnPropertyChanged(nameof(HasSelectedTaskSources));
                OnPropertyChanged(nameof(SelectedTaskObjectReferences));
                OnPropertyChanged(nameof(HasSelectedTaskObjectReferences));
                RaiseCommandStates();
            }
        }
        public ValidationFindingDto SelectedFinding
        {
            get => selectedFinding;
            set
            {
                SetValue(ref selectedFinding, value);
                OnPropertyChanged(nameof(SelectedFindingNavigationText));
                OnPropertyChanged(nameof(SelectedFindingNavigationToolTip));
                OnPropertyChanged(nameof(HasSelectedFindingNavigation));
                OnPropertyChanged(nameof(HasSelectedFindingWorklistIdentity));
                OnPropertyChanged(nameof(SelectedFindingWorklistAvailabilityHint));
                RaiseCommandStates();
            }
        }
        private FindingNavigation SelectedFindingNavigation => FindingNavigationResolver.Resolve(SelectedFinding);
        public string SelectedFindingNavigationText => SelectedFindingNavigation.Text;
        public string SelectedFindingNavigationToolTip => SelectedFindingNavigation.ToolTip;
        public bool HasSelectedFindingNavigation => SelectedFindingNavigation.IsAvailable;
        public bool HasSelectedFindingWorklistIdentity
            => !string.IsNullOrWhiteSpace(WorklistEntryPreviewFactory.FromValidationFinding(SelectedFinding)?.StableObjectId);
        public string SelectedFindingWorklistAvailabilityHint
            => HasSelectedFindingWorklistIdentity
                ? "将问题主键加入人工待办；不会更改校验或问题状态。"
                : "此问题没有持久记录编号，暂不能加入清单。";
        public string BackupComment
        {
            get => backupComment;
            set
            {
                var normalized = value ?? string.Empty;
                if (!applyingEditorSelection && !string.Equals(backupComment, normalized, StringComparison.Ordinal))
                    backupCommentDirty = true;
                SetValue(ref backupComment, normalized);
                OnPropertyChanged(nameof(HasBackupMetadataChanges));
                RaiseCommandStates();
            }
        }
        public bool LockSelectedBackup
        {
            get => lockSelectedBackup;
            set
            {
                if (!applyingEditorSelection && lockSelectedBackup != value)
                    backupLockDirty = true;
                SetValue(ref lockSelectedBackup, value);
                OnPropertyChanged(nameof(HasBackupMetadataChanges));
                OnPropertyChanged(nameof(BackupProtectionExplanationDisplay));
                RaiseCommandStates();
            }
        }
        public bool HasBackupMetadataChanges => backupCommentDirty || backupLockDirty;
        public bool CanEditSelectedBackupLock => SelectedBackup?.IsReusedRestoreProtection != true;
        public string BackupProtectionExplanationDisplay => SelectedBackup is { IsReusedRestoreProtection: true } protection
            ? protection.RetentionProtectionExplanationDisplay + " 仍用作恢复保护时不能解锁。"
            : LockSelectedBackup
            ? "当前草稿已锁定：保留预览会始终跳过此版本；取消锁定并保存后，下一次预览才会按策略重新评估。"
            : "当前草稿未锁定：保留预览会按当前策略评估；如需长期保留，请勾选锁定并保存。";
        public MediaItemDto SelectedMedia
        {
            get => selectedMedia;
            set
            {
                var sameMedia = value != null
                    && string.Equals(selectedMedia?.MediaId, value.MediaId, StringComparison.OrdinalIgnoreCase);
                if (!ReferenceEquals(selectedMedia, value))
                {
                    selectedMedia = value!;
                    OnPropertyChanged(nameof(SelectedMedia));
                }
                SyncMediaEditor(value, sameMedia);
                if (!sameMedia) ResetMediaBackupLinks();
                OnPropertyChanged(nameof(CanNavigatePreviousMedia));
                OnPropertyChanged(nameof(CanNavigateNextMedia));
                OnPropertyChanged(nameof(MediaDetailNavigationDisplay));
                RaiseCommandStates();
            }
        }
        public MediaStorageSummaryDto MediaSummary { get => mediaSummary; private set => SetValue(ref mediaSummary,value??new MediaStorageSummaryDto()); }
        public string MediaComment
        {
            get => mediaComment;
            set
            {
                var normalized = value ?? string.Empty;
                if (!applyingEditorSelection && !string.Equals(mediaComment, normalized, StringComparison.Ordinal))
                    mediaCommentDirty = true;
                SetValue(ref mediaComment, normalized);
            }
        }
        public bool MediaFavorite
        {
            get => mediaFavorite;
            set
            {
                if (!applyingEditorSelection && mediaFavorite != value)
                    mediaFavoriteDirty = true;
                SetValue(ref mediaFavorite, value);
            }
        }

        private void SyncBackupEditor(BackupVersionDto? value, bool preserveDirtyFields)
        {
            var applyComment = !preserveDirtyFields || !backupCommentDirty;
            var applyLock = value?.IsReusedRestoreProtection == true || !preserveDirtyFields || !backupLockDirty;
            applyingEditorSelection = true;
            try
            {
                if (applyComment) BackupComment = value?.Comment ?? string.Empty;
                if (applyLock) LockSelectedBackup = value?.IsLocked ?? false;
            }
            finally
            {
                applyingEditorSelection = false;
            }

            if (applyComment) backupCommentDirty = false;
            if (applyLock) backupLockDirty = false;
        }

        private void SyncMediaEditor(MediaItemDto? value, bool preserveDirtyFields)
        {
            var applyComment = !preserveDirtyFields || !mediaCommentDirty;
            var applyFavorite = !preserveDirtyFields || !mediaFavoriteDirty;
            applyingEditorSelection = true;
            try
            {
                if (applyComment) MediaComment = value?.Comment ?? string.Empty;
                if (applyFavorite) MediaFavorite = value?.IsFavorite ?? false;
            }
            finally
            {
                applyingEditorSelection = false;
            }

            if (applyComment) mediaCommentDirty = false;
            if (applyFavorite) mediaFavoriteDirty = false;
        }
        public string MediaSearchText
        {
            get => mediaSearchText;
            set
            {
                var normalized = value ?? string.Empty;
                var changed = !string.Equals(mediaSearchText, normalized, StringComparison.Ordinal);
                SetValue(ref mediaSearchText, normalized);
                if (changed) InvalidateMediaDetailsContext();
                mediaSearchRefresh.Schedule(value);
                ScheduleMediaPageQuery();
                uiStateSave?.Schedule();
                OnPropertyChanged(nameof(MediaHasActiveFilters));
                OnPropertyChanged(nameof(MediaActiveFiltersSummary));
                NotifyMediaDetailsStateChanged();
            }
        }
        public string MediaFilter
        {
            get => mediaFilter;
            set
            {
                var normalized = string.IsNullOrWhiteSpace(value) ? "全部" : value;
                var changed = !string.Equals(mediaFilter, normalized, StringComparison.Ordinal);
                SetValue(ref mediaFilter, normalized);
                if (changed) InvalidateMediaDetailsContext();
                MediaView.Refresh();
                RaiseMediaComparisonCandidateStateChanged();
                ScheduleMediaPageQuery();
                uiStateSave?.Schedule();
                OnPropertyChanged(nameof(MediaHasActiveFilters));
                OnPropertyChanged(nameof(MediaActiveFiltersSummary));
                NotifyMediaDetailsStateChanged();
            }
        }
        public IReadOnlyList<string> MediaInboxModeOptions { get; } = new[] { "待归类", "已忽略" };
        public string MediaInboxMode
        {
            get => mediaInboxMode;
            set
            {
                var normalized = string.Equals(value, "已忽略", StringComparison.Ordinal) ? "已忽略" : "待归类";
                if (string.Equals(mediaInboxMode, normalized, StringComparison.Ordinal)) return;
                SetValue(ref mediaInboxMode, normalized);
                mediaInboxStateCache.SwitchContext(normalized);
                OnPropertyChanged(nameof(MediaInboxTitle));
                OnPropertyChanged(nameof(MediaInboxEmptyText));
                ApplyMediaInboxMode();
                ResetMediaInboxPageState();
                pendingMediaInboxLoadMode = normalized;
                var requestGeneration = Interlocked.Increment(ref mediaInboxLoadGeneration);
                BeginMediaInboxLoad(normalized, requestGeneration);
                StartQueuedMediaInboxLoad();
                OnPropertyChanged(nameof(MediaInboxAvailabilityHint));
                OnPropertyChanged(nameof(MediaInboxNeedsMaintenance));
                RaiseCommandStates();
            }
        }
        public string MediaInboxTitle => MediaInboxMode == "已忽略" ? "已忽略媒体" : "待归类媒体";
        public string MediaInboxEmptyText => MediaInboxMode == "已忽略" ? "当前没有已忽略的媒体。" : "当前没有等待归类的媒体。";
        public GameStatusDto MediaTargetGame
        {
            get => mediaTargetGame;
            set
            {
                SetValue(ref mediaTargetGame, value);
                RaiseCommandStates();
            }
        }
        public MediaItemDto SelectedInboxMedia
        {
            get => selectedInboxMedia;
            set
            {
                SetValue(ref selectedInboxMedia, value);
                OnPropertyChanged(nameof(MediaInboxAvailabilityHint));
                OnPropertyChanged(nameof(MediaInboxNeedsMaintenance));
                RaiseCommandStates();
            }
        }
        public string DiffSummary { get => diffSummary; private set => SetValue(ref diffSummary, value); }
        public string DiffComparedSummary { get => diffComparedSummary; private set => SetValue(ref diffComparedSummary, value); }
        public string CompareSelectionSummary { get => compareSelectionSummary; private set => SetValue(ref compareSelectionSummary, value); }
        public string CompareSelectionSummaryFullDisplay => BuildComparisonSelectionSummaryFull(CompareLeftBackup, CompareRightBackup);
        public string DiffComparedSummaryFullDisplay => LastBackupDiff == null
            ? "尚未选择可比较的版本。"
            : BuildComparisonSummaryFull(CompareLeftBackup, CompareRightBackup);
        public string DiffPathSearchText
        {
            get => diffPathSearchText;
            set
            {
                SetValue(ref diffPathSearchText, value ?? string.Empty);
                diffPathVisibleLimit = 120;
                RefreshDiffPathResults();
                RaiseCommandStates();
            }
        }
        public string DiffPathKindFilter
        {
            get => diffPathKindFilter;
            set
            {
                var normalized = DiffPathKindOptions.Contains(value) ? value : "全部";
                SetValue(ref diffPathKindFilter, normalized);
                diffPathVisibleLimit = 120;
                RefreshDiffPathResults();
                RaiseCommandStates();
            }
        }
        public int DiffAddedMatchCount { get => diffAddedMatchCount; private set => SetValue(ref diffAddedMatchCount, value); }
        public bool DiffByDirectory
        {
            get => diffByDirectory;
            set
            {
                if (diffByDirectory == value) return;
                SetValue(ref diffByDirectory, value);
                diffPathVisibleLimit = BackupDiffDirectory.PageSize;
                RefreshDiffPathResults();
                RaiseCommandStates();
            }
        }
        public int DiffModifiedMatchCount { get => diffModifiedMatchCount; private set => SetValue(ref diffModifiedMatchCount, value); }
        public int DiffRemovedMatchCount { get => diffRemovedMatchCount; private set => SetValue(ref diffRemovedMatchCount, value); }
        public int DiffPathVisibleCount { get => diffPathVisibleCount; private set => SetValue(ref diffPathVisibleCount, value); }
        public bool DiffPathHasMore { get => diffPathHasMore; private set => SetValue(ref diffPathHasMore, value); }
        public string DiffPathFilterSummary { get => diffPathFilterSummary; private set => SetValue(ref diffPathFilterSummary, value); }
        public string DiffUnknownSummary { get => diffUnknownSummary; private set => SetValue(ref diffUnknownSummary, value); }
        public string RetentionSummary
        {
            get => RetentionPreviewMatchesSelection && !string.IsNullOrWhiteSpace(retentionSummary)
                ? retentionSummary : "尚未预览此游戏的保留策略。";
            private set => SetValue(ref retentionSummary, value);
        }
        public IReadOnlyList<BackupPolicyDiffEntry> SelectedGamePolicyDiffEntries
            => SelectedGame == null || selectedGamePolicyBaseline == null
                ? Array.Empty<BackupPolicyDiffEntry>()
                : BackupPolicyDiff.Compare(selectedGamePolicyBaseline, SelectedGame.Policy);
        public bool HasSelectedGamePolicyChanges => SelectedGamePolicyDiffEntries.Count > 0;
        public string SelectedGamePolicyDiffSummary
            => HasSelectedGamePolicyChanges
                ? $"当前草稿将显式覆盖 {SelectedGamePolicyDiffEntries.Count} 项；保存前不会写入 Worker。"
                : "当前草稿与已保存值一致，不会写入策略变更。";
        public IReadOnlyList<BackupPolicyDiffEntry> PolicyTemplateDiffEntries
            => !HasPolicyTemplateDraft || SelectedGame == null || selectedGamePolicyBaseline == null || PolicyTemplateDraft == null
                ? Array.Empty<BackupPolicyDiffEntry>()
                : BackupPolicyDiff.Compare(selectedGamePolicyBaseline, PolicyTemplateDraft.Policy);
        public bool HasPolicyTemplateDiff => PolicyTemplateDiffEntries.Count > 0;
        public string PolicyTemplateDiffSummary
            => HasSelectedGamePolicyChanges
                ? "当前游戏还有未保存的策略草稿，请先保存或取消；模板不会覆盖未保存草稿。"
                : !HasPolicyTemplateDraft
                ? "选择或新建策略模板后，这里会显示应用前的字段差异。"
                : HasPolicyTemplateDiff
                ? $"模板将一次性覆盖 {PolicyTemplateDiffEntries.Count} 项；不会建立继承关系。"
                : "模板与当前已保存策略一致；应用不会产生策略差异。";
        public string PolicyTemplateBatchSearchText
        {
            get => policyTemplateBatchSearchText;
            set
            {
                SetValue(ref policyTemplateBatchSearchText, value ?? string.Empty);
                PolicyTemplateBatchTargetsView?.Refresh();
                OnPropertyChanged(nameof(PolicyTemplateBatchVisibleCount));
                OnPropertyChanged(nameof(PolicyTemplateBatchHiddenSelectedCount));
                OnPropertyChanged(nameof(PolicyTemplateBatchSummary));
            }
        }
        public int PolicyTemplateBatchVisibleCount
            => PolicyTemplateBatchTargetsView?.Cast<object>().Count() ?? 0;
        public int PolicyTemplateBatchSelectedCount
            => PolicyTemplateBatchPreview.Select(PolicyTemplateBatchTargets).Count;
        public int PolicyTemplateBatchHiddenSelectedCount
            => CountPolicyTemplateBatchHiddenSelected(PolicyTemplateBatchTargets, PolicyTemplateBatchSearchText);
        public int PolicyTemplateBatchExcludedCount
            => Math.Max(0, PolicyTemplateBatchTargets.Count - PolicyTemplateBatchSelectedCount);
        public int PolicyTemplateBatchChangeCount
            => PolicyTemplateBatchPreview.Select(PolicyTemplateBatchTargets).Sum(target => target.ChangeCount);
        public bool HasPolicyTemplateBatchResults => PolicyTemplateBatchResults.Count > 0;
        public string PolicyTemplateBatchSummary
            => BuildPolicyTemplateBatchSummary(
                SelectedPolicyTemplate != null,
                PolicyTemplateBatchTargets.Count,
                PolicyTemplateBatchVisibleCount,
                PolicyTemplateBatchSelectedCount,
                PolicyTemplateBatchHiddenSelectedCount,
                PolicyTemplateBatchExcludedCount,
                PolicyTemplateBatchChangeCount);

        internal static bool MatchesPolicyTemplateBatchTarget(PolicyTemplateBatchTarget target, string? searchText)
        {
            if (target == null) return false;
            var query = (searchText ?? string.Empty).Trim();
            return query.Length == 0
                || target.GameName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                || target.PlayniteId.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static int CountPolicyTemplateBatchHiddenSelected(
            IEnumerable<PolicyTemplateBatchTarget> targets,
            string? searchText)
        {
            if (targets == null) return 0;
            return PolicyTemplateBatchPreview.Select(targets)
                .Count(target => !MatchesPolicyTemplateBatchTarget(target, searchText));
        }

        internal static string BuildPolicyTemplateBatchSummary(
            bool hasTemplate,
            int totalCount,
            int visibleCount,
            int selectedCount,
            int hiddenSelectedCount,
            int excludedCount,
            int changeCount)
        {
            if (!hasTemplate)
                return "选择已保存策略模板后，可明确勾选批量应用目标。";

            var total = Math.Max(0, totalCount);
            var visible = Math.Max(0, Math.Min(total, visibleCount));
            var selected = Math.Max(0, selectedCount);
            var hidden = Math.Max(0, Math.Min(selected, hiddenSelectedCount));
            var excluded = Math.Max(0, excludedCount);
            var resultScope = $"当前筛选结果 {visible}/{total} 个游戏";
            if (selected == 0)
                return $"尚未选择目标；{resultScope}；隐藏选择 0 个；排除 {excluded} 个。筛选不会自动选择全部游戏。";
            if (selected > PolicyTemplateBatchPreview.MaxTargetCount)
                return $"已选择 {selected} 个目标；{resultScope}；隐藏选择 {hidden} 个；超过单次最多 {PolicyTemplateBatchPreview.MaxTargetCount} 个，请减少选择。";
            return $"已选择 {selected} 个目标；{resultScope}；隐藏选择 {hidden} 个；排除 {excluded} 个；预计覆盖 {Math.Max(0, changeCount)} 项字段；筛选隐藏项仍按稳定 ID 保留选择。";
        }
        public bool CanApplyPolicyTemplateBatch
            => SelectedPolicyTemplate != null
                && !string.IsNullOrWhiteSpace(SelectedPolicyTemplate.TemplateId)
                && !HasSelectedGamePolicyChanges
                && PolicyTemplateBatchSelectedCount > 0
                && PolicyTemplateBatchSelectedCount <= PolicyTemplateBatchPreview.MaxTargetCount;
        public BackupDiffDto? LastBackupDiff
        {
            get => lastBackupDiff;
            private set
            {
                SetValue(ref lastBackupDiff, value);
                diffPathVisibleLimit = 120;
                RefreshDiffPathResults();
                OnPropertyChanged(nameof(DiffComparedSummaryFullDisplay));
            }
        }
        public BackupVersionDto? CompareLeftBackup
        {
            get => compareLeftBackup;
            set
            {
                if (ReferenceEquals(compareLeftBackup, value)) return;
                SetValue(ref compareLeftBackup, value);
                OnComparisonSelectionChanged();
            }
        }
        public BackupVersionDto? CompareRightBackup
        {
            get => compareRightBackup;
            set
            {
                if (ReferenceEquals(compareRightBackup, value)) return;
                SetValue(ref compareRightBackup, value);
                OnComparisonSelectionChanged();
            }
        }
        public bool CanCompareSelectedBackups => IsValidComparisonSelection(CompareLeftBackup, CompareRightBackup);
        public RetentionPreviewDto? LastRetentionPreview
        {
            get => RetentionPreviewMatchesSelection ? lastRetentionPreview : null;
            private set => SetValue(ref lastRetentionPreview, value);
        }
        public BackupPolicyTemplateDto SelectedPolicyTemplate
        {
            get => selectedPolicyTemplate;
            set
            {
                if (ReferenceEquals(selectedPolicyTemplate, value)) return;
                SetValue(ref selectedPolicyTemplate, value);
                PolicyTemplateDraft = value == null
                    ? new BackupPolicyTemplateDto()
                    : GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.Clone(value);
                PolicyTemplateNameDraft = PolicyTemplateDraft.Name;
                OnPropertyChanged(nameof(HasPolicyTemplateDraft));
                OnPropertyChanged(nameof(PolicyTemplateDiffEntries));
                OnPropertyChanged(nameof(HasPolicyTemplateDiff));
                OnPropertyChanged(nameof(PolicyTemplateDiffSummary));
                PolicyTemplateBatchResults.Clear();
                OnPropertyChanged(nameof(HasPolicyTemplateBatchResults));
                RefreshPolicyTemplateBatchTargets();
                OnPropertyChanged(nameof(PolicyTemplateBatchSummary));
                OnPropertyChanged(nameof(CanApplyPolicyTemplateBatch));
                RaiseCommandStates();
            }
        }
        public BackupPolicyTemplateDto PolicyTemplateDraft
        {
            get => policyTemplateDraft;
            private set
            {
                SetValue(ref policyTemplateDraft, value ?? new BackupPolicyTemplateDto());
                SubscribePolicyTemplateDraft(policyTemplateDraft);
                OnPropertyChanged(nameof(CanEditPolicyTemplate));
                OnPropertyChanged(nameof(PolicyTemplateDiffEntries));
                OnPropertyChanged(nameof(HasPolicyTemplateDiff));
                OnPropertyChanged(nameof(PolicyTemplateDiffSummary));
            }
        }
        public bool CanEditPolicyTemplate => PolicyTemplateDraft != null && !PolicyTemplateDraft.IsBuiltIn;
        public bool HasPolicyTemplateDraft
            => SelectedPolicyTemplate != null || !string.IsNullOrWhiteSpace(PolicyTemplateNameDraft);
        public string PolicyTemplateNameDraft
        {
            get => policyTemplateNameDraft;
            set
            {
                SetValue(ref policyTemplateNameDraft, value ?? string.Empty);
                OnPropertyChanged(nameof(HasPolicyTemplateDraft));
                OnPropertyChanged(nameof(PolicyTemplateDiffEntries));
                OnPropertyChanged(nameof(PolicyTemplateDiffSummary));
                RaiseCommandStates();
            }
        }

        public ICommand RefreshCommand { get; }
        public ICommand BackupSelectedCommand { get; }
        public ICommand PreviewBackupCommand { get; }
        public ICommand RetrySelectedGameCloudUploadCommand { get; }
        public ICommand BackupAllCommand { get; }
        public ICommand SyncMediaCommand { get; }
        public ICommand DetectPathsCommand { get; }
        public ICommand ValidateCommand { get; }
        public ICommand RestoreCommand { get; }
        public ICommand ValidateRestoreReadinessCommand { get; }
        public ICommand UndoRestoreCommand { get; }
        public ICommand LoadDetailsCommand { get; }
        public ICommand SavePolicyCommand { get; }
        public ICommand CancelPolicyDraftCommand { get; }
        public ICommand CreatePolicyTemplateCommand { get; }
        public ICommand SavePolicyTemplateCommand { get; }
        public ICommand ApplyPolicyTemplateCommand { get; }
        public ICommand ApplyPolicyTemplateBatchCommand { get; }
        public ICommand RetryPolicyTemplateBatchItemCommand { get; }
        public ICommand DeletePolicyTemplateCommand { get; }
        public ICommand UpdateBackupMetadataCommand { get; }
        public ICommand CancelBackupMetadataCommand { get; }
        public ICommand CompareBackupCommand { get; }
        public ICommand SwapCompareBackupCommand { get; }
        public ICommand LoadMoreDiffPathsCommand { get; }
        public ICommand ClearDiffPathFiltersCommand { get; }
        public ICommand PreviewRetentionCommand { get; }
        public ICommand AddMediaSourceCommand { get; }
        public ICommand PreviewMediaSourceCommand { get; }
        public ICommand UpdateMediaSourceCommand { get; }
        public ICommand DeleteMediaSourceCommand { get; }
        public ICommand AcceptCandidateCommand { get; }
        public ICommand RejectCandidateCommand { get; }
        public ICommand ReassignMediaCommand { get; }
        public ICommand LoadMoreMediaCommand { get; }
        public ICommand ReloadMediaWindowCommand { get; }
        public ICommand ReloadMediaDuplicateGroupsCommand { get; }
        public ICommand AddSelectedMediaToComparisonCommand { get; }
        public ICommand ClearMediaComparisonCommand { get; }
        public ICommand ToggleMediaComparisonWorkspaceCommand { get; }
        public ICommand PreviousMediaComparisonCandidateCommand { get; }
        public ICommand NextMediaComparisonCandidateCommand { get; }
        public ICommand MarkMediaComparisonToKeepCommand { get; }
        public ICommand MarkMediaComparisonToReviewCommand { get; }
        public ICommand ClearMediaComparisonOpinionCommand { get; }
        public ICommand CreateMediaComparisonClassificationPreviewCommand { get; }
        public ICommand ClearMediaFiltersCommand { get; }
        public ICommand ApplyMediaFilterPresetCommand { get; }
        public ICommand SaveMediaFilterPresetCommand { get; }
        public ICommand RenameMediaFilterPresetCommand { get; }
        public ICommand DeleteMediaFilterPresetCommand { get; }
        public ICommand UpdateMediaMetadataCommand { get; }
        public ICommand FavoriteSelectedMediaCommand { get; }
        public ICommand UnfavoriteSelectedMediaCommand { get; }
        public ICommand CommentSelectedMediaCommand { get; }
        public ICommand OpenSelectedMediaCommand { get; }
        public ICommand RevealSelectedMediaCommand { get; }
        public ICommand PreviousMediaCommand { get; }
        public ICommand NextMediaCommand { get; }
        public ICommand AssignInboxMediaCommand { get; }
        public ICommand IgnoreInboxMediaCommand { get; }
        public ICommand AssignInboxMediaBatchCommand { get; }
        public ICommand IgnoreInboxMediaBatchCommand { get; }
        public ICommand RestoreIgnoredMediaBatchCommand { get; }
        public ICommand RetryFailedMediaInboxBatchCommand { get; }
        public ICommand PreviewMediaClassificationCommand { get; }
        public ICommand ApplyMediaClassificationCommand { get; }
        public ICommand UndoMediaClassificationCommand { get; }
        public ICommand RefreshMediaClassificationHistoryCommand { get; }
        public ICommand LoadMoreMediaClassificationHistoryCommand { get; }
        public ICommand LoadMoreMediaInboxCommand { get; }
        public ICommand ReloadMediaInboxCommand { get; }
        public ICommand CancelTaskCommand { get; }
        public ICommand RetryTaskCommand { get; }
        public ICommand RetryAllTasksCommand { get; }
        public ICommand LoadMoreTasksCommand { get; }
        public ICommand ClearTaskFiltersCommand { get; }
        public ICommand ApplyTaskFilterPresetCommand { get; }
        public ICommand SaveTaskFilterPresetCommand { get; }
        public ICommand RenameTaskFilterPresetCommand { get; }
        public ICommand DeleteTaskFilterPresetCommand { get; }
        public ICommand CopyTaskErrorCommand { get; }
        public ICommand CopyPathCommand { get; }
        public ICommand OpenAttentionCenterCommand { get; }
        public ICommand OpenMaintenanceCommand { get; }
        public ICommand OpenEnvironmentCheckCommand { get; }
        public ICommand OpenCloudQueueCommand { get; }
        public ICommand OpenMediaWorkspaceCommand { get; }
        public ICommand OpenFailedTasksCommand { get; }
        public ICommand OpenOverviewGamePickerCommand { get; }
        public ICommand OpenActivityCommand { get; }
        public ICommand OpenAttentionFindingCommand { get; }
        public ICommand OpenSelectedFindingNavigationCommand { get; }
        public ICommand OpenProtectionGamesCommand { get; }
        public ICommand OpenProtectionItemCommand { get; }
        public ICommand ApplyRecommendedProtectionCommand { get; }
        public ICommand RefreshDiagnosticsCommand { get; }
        public ICommand RunMaintenanceActionCommand { get; }
        public ICommand LoadMoreRetentionQuarantineCommand { get; }
        public ICommand RefreshCloudTransfersCommand { get; }
        public ICommand LoadMoreCloudTransfersCommand { get; }
        public ICommand ClearCloudTransferFiltersCommand { get; }
        public ICommand VerifyCloudTransferCommand { get; }
        public ICommand RetryCloudUploadCommand { get; }
        public ICommand DiagnoseGameCommand { get; }
        public ICommand SyncGameDescriptorCommand { get; }
        public ICommand RetryGameMatchCommand { get; }
        public ICommand ClearGamePickerFiltersCommand { get; }
        public ICommand RunIntegrityCheckCommand { get; }
        public ICommand RunHealthInspectionCommand { get; }
        public ICommand CreateMetadataBackupCommand { get; }
        public ICommand RestoreMetadataBackupCommand { get; }
        public ICommand RebuildRepositoryCommand { get; }
        public ICommand RunPathRemapCommand { get; }
        public ICommand ReconcileTasksCommand { get; }
        public ICommand RefreshStorageAnalysisCommand { get; }
        public ICommand RefreshRetentionSimulationCommand { get; }
        public ICommand CompareRetentionScenarioCommand { get; }
        public ICommand CancelRetentionScenarioComparisonCommand { get; }
        public ICommand ApplyRetentionSimulationCommand { get; }
        public ICommand RefreshLocalMirrorStatusCommand { get; }
        public ICommand SyncLocalMirrorCommand { get; }
        public ICommand CopyMaintenanceReportCommand { get; }
        public ICommand ExportMaintenanceReportCommand { get; }
        public ICommand ExitSafeModeCommand { get; }
        public ICommand RunEnvironmentCheckCommand { get; }
        public ICommand SkipOnboardingCommand { get; }
        public ICommand CompleteOnboardingCommand { get; }
        public ICommand OnboardingTestBackupCommand { get; }
        public ICommand SyncDeviceStatesCommand { get; }
        public ICommand SaveDeviceDecisionCommand { get; }
        public ICommand StageRemoteBackupCommand { get; }
        public ICommand RestoreStagedRemoteBackupCommand { get; }
        public ICommand CancelRemoteBackupStageCommand { get; }
        public ICommand SaveProcessMappingCommand { get; }
        public ICommand DeleteProcessMappingCommand { get; }
        public ICommand CopyDiagnosticsCommand { get; }
        public ICommand CreateDiagnosticsPackageCommand { get; }
        public ICommand OpenDataDirectoryCommand { get; }
        public ICommand OpenBackupDirectoryCommand { get; }
        public ICommand OpenMediaDirectoryCommand { get; }
        public ICommand OpenWorkerLogCommand { get; }
        public string DeviceStateMessage { get => deviceStateMessage; private set => SetValue(ref deviceStateMessage,value); }
        private string deviceComparisonCoverage = string.Empty;
        public string DeviceComparisonCoverage
        {
            get => deviceComparisonCoverage;
            private set => SetValue(ref deviceComparisonCoverage, value);
        }
        public DeviceConflictStatusDto SelectedDeviceComparison
        {
            get=>selectedDeviceComparison;
            set
            {
                SetValue(ref selectedDeviceComparison,value);
                OnPropertyChanged(nameof(SelectedDeviceComparisonEvidence));
                DeviceDecision=value?.DecisionDisplay switch
                {
                    "保留两者"=>"保留两者","记录为优先本机"=>"以本机为准","记录为优先远端"=>"以远端为准",_=>"稍后处理"
                };
                DeviceDecisionComment=value?.DecisionComment??string.Empty;
                if(StagedRemoteBackup!=null&&(value==null||
                   !string.Equals(StagedRemoteBackup.PlayniteId,value.PlayniteId,StringComparison.OrdinalIgnoreCase)||
                   !string.Equals(StagedRemoteBackup.RemoteDevice,value.RemoteDevice,StringComparison.OrdinalIgnoreCase)||
                   !string.Equals(StagedRemoteBackup.BackupId,value.RemoteBackupId,StringComparison.OrdinalIgnoreCase)))
                    StagedRemoteBackup=null;
                OnPropertyChanged(nameof(RemoteRestoreAvailabilityHint));
                RaiseCommandStates();
            }
        }
        public IReadOnlyList<string> SelectedDeviceComparisonEvidence
            => DeviceConflictComparisonDisplayBuilder.Build(SelectedDeviceComparison);
        public RemoteBackupStageResultDto? StagedRemoteBackup
        {
            get=>stagedRemoteBackup;
            private set
            {
                SetValue(ref stagedRemoteBackup,value);
                StagedRemoteBackupStatus=BuildStagedRemoteBackupStatus(value, useFullTime: false);
                StagedRemoteBackupStatusFullDisplay=BuildStagedRemoteBackupStatus(value, useFullTime: true);
                OnPropertyChanged(nameof(RemoteRestoreAvailabilityHint));
                RaiseCommandStates();
            }
        }
        public string StagedRemoteBackupStatus
        {
            get=>stagedRemoteBackupStatus;
            private set
            {
                SetValue(ref stagedRemoteBackupStatus,value);
                StagedRemoteBackupStatusFullDisplay=value;
            }
        }
        public string StagedRemoteBackupStatusFullDisplay
        {
            get=>stagedRemoteBackupStatusFullDisplay;
            private set=>SetValue(ref stagedRemoteBackupStatusFullDisplay,value);
        }
        internal static string BuildStagedRemoteBackupStatus(RemoteBackupStageResultDto? value, bool useFullTime)
            => value == null
                ? "尚未下载远端存档。下载只会写入本机隔离区，不会覆盖当前存档。"
                : useFullTime
                    ? $"已校验：{value.GameName} / {value.RemoteDevice} / {value.BackupId}；有效期至：{value.ExpiresFullDisplay}。"
                    : $"已校验：{value.GameName} / {value.RemoteDevice} / {value.BackupId}；有效期：{value.ExpiresRelativeDisplay}。";
        public string DeviceDecision { get=>deviceDecision; set=>SetValue(ref deviceDecision,value??"稍后处理"); }
        public string DeviceDecisionComment { get=>deviceDecisionComment; set=>SetValue(ref deviceDecisionComment,value??string.Empty); }
        public string ProcessMappingExecutable { get => processMappingExecutable; set { SetValue(ref processMappingExecutable,value??string.Empty); RaiseCommandStates(); } }
        public GameStatusDto ProcessMappingTargetGame { get => processMappingTargetGame; set { SetValue(ref processMappingTargetGame,value); RaiseCommandStates(); } }
        public ProcessMappingDto SelectedProcessMapping { get => selectedProcessMapping; set { SetValue(ref selectedProcessMapping,value); RaiseCommandStates(); } }
        public GameToolEntryCandidateDto SelectedImportEntryCandidate
        {
            get => selectedImportEntryCandidate;
            set { SetValue(ref selectedImportEntryCandidate,value); RaiseCommandStates(); }
        }
        public bool HasPendingGameToolEntrySelection
        {
            get => hasPendingGameToolEntrySelection;
            private set { SetValue(ref hasPendingGameToolEntrySelection,value); RaiseCommandStates(); }
        }
        public ICommand ImportTrainerCommand { get; }
        public ICommand ImportCheatTableCommand { get; }
        public ICommand ImportCustomLaunchItemCommand { get; }
        public ICommand ImportToolFolderCommand { get; }
        public ICommand ConfirmGameToolImportCommand { get; }
        public ICommand CancelGameToolImportCommand { get; }
        public ICommand SaveGameToolCommand { get; }
        public ICommand LaunchGameToolCommand { get; }
        public ICommand OpenGameToolDirectoryCommand { get; }
        public ICommand DeleteGameToolCommand { get; }
        public ICommand RelocateGameToolCommand { get; }
        public ICommand SyncTrainerCatalogCommand { get; }
        public ICommand SearchTrainerCatalogCommand { get; }
        public ICommand LoadTrainerReleasesCommand { get; }
        public ICommand DownloadTrainerCommand { get; }
        public ICommand CancelTrainerDownloadCommand { get; }

        public Task RefreshAsync()
        {
            // A manual refresh is explicit user intent. Do not leave the idle, delayed
            // large-library startup sync queued behind it; the explicit operation becomes
            // the single source of truth for this refresh cycle.
            CancelInitialSynchronization();
            return RefreshCoreAsync(true);
        }

        /// <summary>
        /// Synchronizes the current Playnite runtime flags whenever this page becomes visible.
        /// This intentionally does not use the Worker session snapshot: the Worker may have
        /// started after a game was already running and deliberately treats its first process
        /// scan as a baseline. Page activation can therefore select the live Playnite game
        /// without creating a duplicate session or changing backup automation.
        /// </summary>
        public void SelectCurrentlyRunningGameOnViewActivation()
        {
            if (Games.Count == 0) return;

            var runningIds = plugin.TryGetCurrentlyRunningPlayniteGameIds();
            if (runningIds == null) return;
            var runningIdSet = new HashSet<Guid>(runningIds);
            var runningGames = new List<GameStatusDto>();
            var stateChanged = false;

            foreach (var game in Games)
            {
                var isRunning = Guid.TryParse(game.PlayniteId, out var playniteId)
                    && runningIdSet.Contains(playniteId);
                if (game.IsRunning != isRunning)
                {
                    game.IsRunning = isRunning;
                    stateChanged = true;
                }
                if (isRunning) runningGames.Add(game);
            }

            if (stateChanged)
            {
                Snapshot.RunningGames = runningGames.Count;
                OnPropertyChanged(nameof(Snapshot));
                gamePicker.RefreshGameStates();
                RefreshGameView(false);
                OnPropertyChanged(nameof(SelectedGame));
                RaiseCommandStates();
            }

            // No running game means the user's remembered selection remains authoritative.
            // When one is running, use the same deterministic priority as initial open.
            if (runningGames.Count == 0) return;
            var selected = GameSelectionResolver.ResolveInitial(
                Games,
                plugin.Settings.GamePickerSelectedGameId,
                lastStartedPlayniteId);
            if (selected == null || !selected.IsRunning) return;

            pendingAutoSelectPlayniteId = null;
            initialSelectionApplied = true;
            gamePicker.SelectGame(selected);
        }

        /// <summary>Turns the overview warning count into a route to its concrete reasons.</summary>
        private void OpenMaintenance()
        {
            CurrentWorkspace = WorkspaceKind.Maintenance;
            AttentionCenterRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OpenCloudQueue(string? transferKey = null, string? transferState = null, CloudTransferKind? transferKind = null)
        {
            CurrentWorkspace = WorkspaceKind.Maintenance;
            MaintenanceTabIndex = 1;
            pendingCloudTransferKey = transferKey;
            if (!string.IsNullOrWhiteSpace(transferState))
                CloudTransferStateFilter = transferState ?? string.Empty;
            if (transferKind.HasValue)
                CloudTransferKindFilter = transferKind.Value.ToString();
            RequestWorkspaceLoad();
        }

        private void OpenMediaWorkspace()
        {
            MediaTabIndex = 0;
            CurrentWorkspace = WorkspaceKind.Media;
            RequestWorkspaceLoad();
        }

        private void OpenFailedTasks()
        {
            TaskStatusFilter = "失败";
            CurrentWorkspace = WorkspaceKind.Tasks;
            taskSearchRefresh.Cancel();
            taskHistoryQueryRefresh.Cancel();
            Run(() => LoadTaskPageAsync(true));
        }

        private void OpenOverviewGamePicker()
        {
            GamePicker.StatusFilter = OverviewPriority.Kind == "Backupable" ? "可备份" : "未匹配";
            CurrentWorkspace = WorkspaceKind.Overview;
            GamePickerRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Routes a curated overview activity to the workspace that owns the event. A
        /// game-scoped activity carries its stable Playnite id so a renamed game cannot
        /// make the click land on a similarly named row.
        /// </summary>
        private void OpenActivity(ActivityEntryDto? activity)
        {
            if (activity == null) return;

            if (!string.IsNullOrWhiteSpace(activity.PlayniteId))
            {
                var game = Games.FirstOrDefault(candidate =>
                    string.Equals(candidate.PlayniteId, activity.PlayniteId, StringComparison.OrdinalIgnoreCase));
                if (game != null)
                    SelectedGame = game;
                else
                    StatusMessage = "活动对应的游戏当前不在已加载库中，将打开相关工作区。";
            }

            switch (activity.Kind)
            {
                case "Backup":
                case "Restore":
                    SaveTabIndex = 0;
                    CurrentWorkspace = WorkspaceKind.Saves;
                    break;
                case "Media":
                    MediaTabIndex = 0;
                    CurrentWorkspace = WorkspaceKind.Media;
                    break;
                case "GameTool":
                    CurrentWorkspace = WorkspaceKind.Trainers;
                    break;
                case "Cloud":
                    OpenCloudQueue();
                    return;
                default:
                    CurrentWorkspace = WorkspaceKind.Maintenance;
                    break;
            }

            RequestWorkspaceLoad();
        }

        private void OpenSelectedFindingNavigation()
        {
            var finding = SelectedFinding;
            var navigation = FindingNavigationResolver.Resolve(finding);
            switch (navigation.Kind)
            {
                case FindingNavigationKind.Save:
                    var saveTarget = FindingNavigationTargetResolver.ResolveExactGame(finding, Games);
                    if (!saveTarget.IsAvailable)
                    {
                        StatusMessage = saveTarget.Message;
                        return;
                    }

                    PushNavigationReturnTarget("返回告警", $"来源：维护中心 · {finding?.Title ?? "诊断项"}");
                    pendingFindingBackupId = string.Empty;
                    pendingStorageBackupId = string.Empty;
                    SelectedGame = Games.First(game => string.Equals(
                        game.PlayniteId,
                        saveTarget.PlayniteId,
                        StringComparison.OrdinalIgnoreCase));
                    SelectedBackup = null!;
                    SaveTabIndex = 1;
                    CurrentWorkspace = WorkspaceKind.Saves;
                    RequestWorkspaceLoad();
                    break;
                case FindingNavigationKind.BackupVersion:
                    var versionTarget = FindingNavigationTargetResolver.ResolveExactGame(finding, Games);
                    var findingBackupId = FindingNavigationTargetResolver.ResolveBackupId(finding);
                    if (!versionTarget.IsAvailable || string.IsNullOrWhiteSpace(findingBackupId))
                    {
                        StatusMessage = !versionTarget.IsAvailable
                            ? versionTarget.Message
                            : "该诊断缺少稳定的备份版本标识，保留诊断但未跳转。请先刷新诊断。";
                        return;
                    }

                    PushNavigationReturnTarget("返回告警", $"来源：维护中心 · {finding?.Title ?? "诊断项"}");
                    pendingTaskBackupId = null;
                    pendingStorageBackupId = string.Empty;
                    pendingFindingBackupId = findingBackupId;
                    SaveTabIndex = 0;
                    CurrentWorkspace = WorkspaceKind.Saves;
                    SelectedBackup = null!;
                    SelectedGame = Games.First(game => string.Equals(
                        game.PlayniteId,
                        versionTarget.PlayniteId,
                        StringComparison.OrdinalIgnoreCase));
                    StatusMessage = $"正在打开诊断对应版本“{findingBackupId}”；仅按稳定游戏/版本 ID 查找。";
                    RequestWorkspaceLoad();
                    break;
                case FindingNavigationKind.FailedTasks:
                    var taskTarget = FindingNavigationTargetResolver.ResolveTaskGame(finding, Games);
                    if (!taskTarget.IsAvailable && !string.IsNullOrWhiteSpace(taskTarget.Message))
                    {
                        StatusMessage = taskTarget.Message;
                        return;
                    }

                    PushNavigationReturnTarget("返回告警", $"来源：维护中心 · {finding?.Title ?? "诊断项"}");
                    applyingTaskNavigation = true;
                    try
                    {
                        SetTaskNavigationTarget(taskTarget);
                        TaskStatusFilter = "失败";
                    }
                    finally
                    {
                        applyingTaskNavigation = false;
                    }

                    CurrentWorkspace = WorkspaceKind.Tasks;
                    // The filter setters already schedule a debounced query for typing. A
                    // purpose navigation is an explicit route, so cancel that pending work
                    // and issue one immediate, generation-protected read instead of racing
                    // two queries or relying on a timer to make the target appear.
                    taskSearchRefresh.Cancel();
                    taskHistoryQueryRefresh.Cancel();
                    Run(() => LoadTaskPageAsync(true));
                    if (!string.IsNullOrWhiteSpace(taskTarget.Message))
                        StatusMessage = taskTarget.Message;
                    break;
                case FindingNavigationKind.CloudQueue:
                    OpenCloudQueue();
                    break;
            }
        }

        private void OpenAttentionCenter()
        {
            var finding=Findings.FirstOrDefault(x=>x.Severity>=FindingSeverity.Warning);
            if(finding==null)
            {
                StatusMessage="当前没有需要处理的关注项。";
                return;
            }

            SelectedFinding=finding;
            CurrentWorkspace=WorkspaceKind.Maintenance;
            AttentionCenterRequested?.Invoke(this,EventArgs.Empty);
        }

        private void OpenAttentionFinding(ValidationFindingDto? finding)
        {
            if (finding == null) { OpenAttentionCenter(); return; }
            SelectedFinding = finding;
            CurrentWorkspace = WorkspaceKind.Maintenance;
            AttentionCenterRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OpenProtectionGames()
        {
            var selected = ProtectionRecommendationPreview.Select(RecentProtection.Items);
            var first = selected.FirstOrDefault(x => IsSelectedGame(x.PlayniteId))
                ?? selected.FirstOrDefault() ?? RecentProtection.AttentionItems.FirstOrDefault();
            if (first == null)
            {
                StatusMessage = "最近保护窗口内没有需要处理的游戏。";
                return;
            }

            OpenProtectionItem(first);
            if (!IsSelectedGame(first.PlayniteId)) return;
            SaveTabIndex = first.NeedsConfiguration ? 1 : 0;
            CurrentWorkspace = WorkspaceKind.Saves;
            RequestWorkspaceLoad();
            StatusMessage = first.NeedsConfiguration
                ? $"请为“{first.GameName}”核对候选路径或配置规则，确认后再预览备份。"
                : $"请为“{first.GameName}”预览备份范围并核对历史版本。";
        }

        private async Task ApplyRecommendedProtectionAsync()
        {
            var selectedItems = ProtectionRecommendationPreview.Select(RecentProtection.Items);
            var selected = selectedItems.Select(x => x.PlayniteId).ToList();
            if(selected.Count==0)
            {
                StatusMessage="请先选择需要启用自动保护的游戏。";
                return;
            }

            var confirmed = await plugin.ConfirmAsync(
                "确认启用自动保护",
                ProtectionRecommendationPreview.Build(selectedItems),
                "确认应用",
                "取消").ConfigureAwait(true);
            if (!confirmed)
            {
                StatusMessage = "已取消批量启用自动保护。";
                return;
            }

            var result = await plugin.RequestAsync<ApplyRecommendedProtectionResultDto>(
                MessageTypes.ApplyRecommendedProtection, new ApplyRecommendedProtectionDto { PlayniteIds = selected });
            var complete = ProtectionRecommendationPreview.HasCompleteResult(selected, result);
            if (complete)
            {
                var applied = new HashSet<string>(result.AppliedIds, StringComparer.OrdinalIgnoreCase);
                foreach (var item in RecentProtection.Items.Where(x => applied.Contains(x.PlayniteId)))
                    item.IsSelected = false;
            }
            await RefreshCoreAsync(false);
            if (!complete)
            {
                StatusMessage = "未收到完整的逐项结果，请刷新并核对实际策略。";
                plugin.ShowWarning(StatusMessage);
                return;
            }
            var summary = $"策略已开 {result.Count} 个，失败 {result.FailedCount} 个，跳过 {result.SkippedCount} 个。本次未创建备份。";
            if (result.FailedCount == 0 && result.SkippedCount == 0)
                ConfirmSuccess(summary);
            else
            {
                var failed = result.Failures.FirstOrDefault();
                var target = selectedItems.FirstOrDefault(x => string.Equals(x.PlayniteId, failed?.PlayniteId, StringComparison.OrdinalIgnoreCase));
                StatusMessage = summary + (failed == null ? "请核对游戏清单。" : $" {target?.GameName}：{failed.Reason}");
                plugin.ShowWarning(StatusMessage);
            }
        }

        private void OpenProtectionItem(RecentProtectionItem? item)
        {
            if (item == null) return;
            var game = Games.FirstOrDefault(candidate => string.Equals(candidate.PlayniteId, item.PlayniteId, StringComparison.OrdinalIgnoreCase));
            if (game == null)
            {
                StatusMessage = "该游戏已不在当前快照中，请先刷新面板。";
                return;
            }

            SelectedGame = game;
            StatusMessage = $"已选择“{game.Name}”，请确认后再执行备份或校验。";
        }

        public event EventHandler? AttentionCenterRequested;
        internal event EventHandler? EnvironmentCheckRequested;
        public event EventHandler? GamePickerRequested;

        /// <summary>Starts the Playnite game-started subscription once for the visible Dashboard.</summary>
        public void StartPlayniteGameStartedSubscription() => playniteGameStartedSubscription.Start();

        /// <summary>Stops the Playnite game-started subscription for an unloaded Dashboard.</summary>
        public void StopPlayniteGameStartedSubscription() => playniteGameStartedSubscription.Stop();

        /// <summary>
        /// Enables the optional Worker event connection while the WPF dashboard is visible.
        /// Normal task polling remains active as the durable fallback after a Worker restart,
        /// missed event, or temporarily unavailable event pipe.
        /// </summary>
        public void StartTaskEventSubscription()
        {
            if (taskEventSubscription != null) return;
            taskEventBatcher = new TaskEventUiBatcher(
                (action, immediate) =>
                {
                    var dispatcher = plugin.PlayniteApi.MainView.UIDispatcher;
                    if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;
                    if (immediate)
                        dispatcher.Invoke(action, DispatcherPriority.DataBind);
                    else
                        dispatcher.BeginInvoke(action, DispatcherPriority.Background);
                },
                ApplyTaskEventBatchOnUi);
            taskEventSubscription = new CancellationTokenSource();
            var token = taskEventSubscription.Token;
            taskEventListener = ListenForTaskEventsWhenReadyAsync(token);
        }

        private async Task ListenForTaskEventsWhenReadyAsync(CancellationToken token)
        {
            try
            {
                // A large Playnite profile can take a few seconds to start the Worker and open
                // SQLite. Do not spin an event-pipe reconnect loop while the host is importing
                // hundreds of games; the durable snapshot poll remains the fallback and the
                // event stream becomes useful once the dashboard has settled.
                if (plugin.IsLargeLibraryForUi)
                    await Task.Delay(TimeSpan.FromSeconds(60), token).ConfigureAwait(false);
                await plugin.ListenForTaskEventsAsync(ApplyTaskEventAsync, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Unloading the dashboard intentionally cancels the delayed listener. Observe
                // the cancellation here so the fire-and-forget task cannot surface as a
                // Dispatcher/Playnite unhandled exception.
            }
        }

        public void StopTaskEventSubscription()
        {
            var batcher = taskEventBatcher;
            taskEventBatcher = null;
            batcher?.Dispose();
            var subscription = taskEventSubscription;
            taskEventSubscription = null;
            if (subscription == null) return;
            try { subscription.Cancel(); }
            finally { subscription.Dispose(); }
            taskEventListener = null;
        }

        public void CancelDeferredUiWork()
        {
            CancelBackupSearchForNavigation();
            CancelPendingProgressRecapPreview();
            workspaceRevisitLoadGate.InvalidateAll();
            gamePicker.CancelPendingRefresh();
            taskSearchRefresh.Cancel();
            taskHistoryQueryRefresh.Cancel();
            mediaSearchRefresh.Cancel();
            mediaPageQueryRefresh.Cancel();
            cloudTransferFilterRefresh.Cancel();
            Interlocked.Increment(ref mediaPageGeneration);
            Interlocked.Increment(ref mediaDuplicateLoadGeneration);
            Interlocked.Increment(ref mediaInboxLoadGeneration);
            Interlocked.Increment(ref taskPageGeneration);
            taskHistoryQueryQueued = false;
            pendingMediaInboxLoadMode = null;
            taskPageRequests.Cancel();
            dashboardRefreshRequests.Cancel();
            CancelMediaPageRequest();
            CancelMediaInboxRequest();
            CancelMediaClassificationHistoryRequest();
            CancelDetailsLoad();
            CancelSelectedGameBackgroundLoad();
            CancelInitialSynchronization();
            var persistence = gamePickerPersistenceCancellation;
            gamePickerPersistenceCancellation = null;
            if (persistence == null) return;
            try { persistence.Cancel(); }
            finally { persistence.Dispose(); }
        }

        private void CancelInitialSynchronization()
        {
            Interlocked.Increment(ref deferredUiWorkGeneration);
            var pending = initialSynchronizationCancellation;
            initialSynchronizationCancellation = null;
            if (pending == null) return;
            // The delayed task owns disposal in its finally block. Disposing the source here
            // races with Task.Delay's cancellation registration on the WPF dispatcher and can
            // turn an intentional unload into an ObjectDisposedException.
            try { pending.Cancel(); }
            catch (ObjectDisposedException)
            {
                // The retry/synchronization task completed and released the source between
                // the field exchange above and this cancellation call. The unload is already
                // safe; there is no remaining work to cancel.
            }
        }

        private void RememberTaskTimelineChange(TaskChangeEventDto change)
        {
            if (change?.Task == null || string.IsNullOrWhiteSpace(change.Task.TaskId)) return;
            if (!taskTimelineChanges.TryGetValue(change.Task.TaskId, out var changes))
            {
                changes = new List<TaskChangeEventDto>();
                taskTimelineChanges[change.Task.TaskId] = changes;
            }

            if (change.Sequence > 0 && changes.Any(existing => existing.Sequence == change.Sequence)) return;
            changes.Add(change);
            if (changes.Count > MaxTaskTimelineEventsPerTask)
                changes.RemoveRange(0, changes.Count - MaxTaskTimelineEventsPerTask);

            while (taskTimelineChanges.Count > MaxTaskTimelineTasks)
            {
                var oldest = taskTimelineChanges
                    .OrderBy(pair => pair.Value.Count == 0 ? long.MaxValue : pair.Value[pair.Value.Count - 1].Sequence)
                    .FirstOrDefault();
                if (oldest.Key == null) break;
                taskTimelineChanges.Remove(oldest.Key);
            }
        }

        private void RebuildSelectedTaskTimeline()
        {
            var task = SelectedTask;
            IEnumerable<TaskChangeEventDto> changes = task == null || !taskTimelineChanges.TryGetValue(task.TaskId, out var observed)
                ? Array.Empty<TaskChangeEventDto>()
                : observed;
            var timeline = task == null
                ? Array.Empty<TaskTimelineEntryDto>()
                : TaskTimelineBuilder.Build(task, changes);
            SelectedTaskTimeline.ReplaceAll(timeline, (left, right) =>
                left.Sequence == right.Sequence
                && string.Equals(left.Kind, right.Kind, StringComparison.Ordinal)
                && string.Equals(left.Title, right.Title, StringComparison.Ordinal)
                && string.Equals(left.Detail, right.Detail, StringComparison.Ordinal)
                && left.OccurredUtc == right.OccurredUtc);
            OnPropertyChanged(nameof(HasSelectedTaskTimeline));
        }

        private async Task ApplyTaskEventAsync(TaskChangeEventDto change)
        {
            if (change == null || change.Task == null) return;
            taskEventBatcher?.Enqueue(change);

            if (change.Task.State == TaskState.Succeeded || change.Task.State == TaskState.Failed || change.Task.State == TaskState.Cancelled)
            {
                // Terminal states bypass the progress batch and are painted before the
                // durable follow-up refresh. The refresh remains the source-of-truth repair
                // path if the transient event pipe reconnects or a page is unloaded.
                await RequestBackgroundRefreshAsync();
            }
        }

        private void ApplyTaskEventBatchOnUi(IReadOnlyList<TaskChangeEventDto> changes)
        {
            if (changes == null || changes.Count == 0) return;
            Tasks.ApplyBatch(() =>
            {
                foreach (var change in changes)
                {
                    if (change == null || change.Task == null) continue;
                    RememberTaskTimelineChange(change);
                    taskIndex.Merge(Tasks, change.Task);
                    ObserveRestoreExecutionTask(change.Task);
                    knownTaskStates[change.Task.TaskId] = change.Task.State;
                    taskSnapshotInitialized = true;
                    ApplyTrainerDownloadTaskUpdate(change.Task);
                    ApplyRemoteBackupStageTaskUpdate(change.Task);
                }
            });

            Replace(OverviewTasks, Tasks.OrderByDescending(x => x.CreatedUtc).Take(8), SnapshotComparers.Task);
            OnPropertyChanged(nameof(OverviewTasksCountDisplay));
            var selectedTaskId = SelectedTask?.TaskId;
            var selectedEvent = changes.LastOrDefault(change => change?.Task != null
                && (string.IsNullOrWhiteSpace(selectedTaskId)
                    || string.Equals(selectedTaskId, change.Task.TaskId, StringComparison.OrdinalIgnoreCase)));
            var taskToSelect = selectedTaskId == null
                ? selectedEvent?.Task?.TaskId
                : selectedTaskId;
            if (!string.IsNullOrWhiteSpace(taskToSelect))
                SelectedTask = Tasks.FirstOrDefault(x => string.Equals(x.TaskId, taskToSelect, StringComparison.OrdinalIgnoreCase));
            RaiseCommandStates();
        }

        private async Task InitializeAsync()
        {
            // Render durable SQLite state first. The library synchronization runs separately, so
            // opening the panel never waits for a large Playnite library to be rematched.
            try
            {
                // A first dashboard paint must not wait the full IPC default timeout when the
                // Worker is still being started. Fail fast to the cache/empty state and let the
                // scheduled background refresh retry once the pipe is ready.
                await RefreshCoreAsync(false, TimeSpan.FromSeconds(5));
            }
            catch (Exception ex)
            {
                // The Worker may still be starting. Keep the shell usable and let the scheduled
                // synchronization retry the cache read once the pipe is ready.
                StatusMessage = "正在启动后台服务，稍后刷新本地状态…";
                Logger.Debug(ex, "GameSaveCenter dashboard cache read deferred until Worker startup completes.");
            }
            // A large library remains cache-first for painting, but the descriptor sync itself
            // is safe to start in the background: GameCatalogService persists the changed
            // Playnite rows quickly and moves the expensive Ludusavi matching into a throttled
            // Worker queue. This is important on a second machine, where the local cache may
            // be empty or may not contain a game that Steam/Playnite already knows about.
            var generation = Interlocked.Read(ref deferredUiWorkGeneration);
            _ = RefreshAfterSynchronizationAsync(TimeSpan.Zero, generation);
        }

        private async Task RefreshAfterSynchronizationAsync(TimeSpan delay, long generation)
        {
            if (generation != Interlocked.Read(ref deferredUiWorkGeneration)) return;
            var cancellation = new CancellationTokenSource();
            initialSynchronizationCancellation = cancellation;
            try
            {
                if (generation != Interlocked.Read(ref deferredUiWorkGeneration)) return;
                if (delay > TimeSpan.Zero)
                {
                    ApplyOnUi(() => StatusMessage = Games.Count > 0
                        ? "已显示本地缓存；大型目录同步将在空闲时进行。"
                        : "已打开工作区；大型目录同步将在后台开始。\n首次索引可能需要一些时间。\n");
                    await Task.Delay(delay, cancellation.Token).ConfigureAwait(false);
                }

                // The startup hook may already be synchronizing a large Playnite library. Join
                // that task instead of marking another full refresh as pending when the user
                // opens the sidebar. The cache-first snapshot is already rendered above.
                await plugin.SynchronizeFromDashboardAsync();
                await RefreshDashboardAsync(false, false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // The view was unloaded or the user requested an explicit refresh. The
                // cancellation is intentional and must not surface as a Playnite exception.
            }
            catch (Exception ex)
            {
                ApplyOnUi(() => StatusMessage = "已显示本地缓存；后台同步暂不可用：" + ex.Message);
            }
            finally
            {
                if (ReferenceEquals(initialSynchronizationCancellation, cancellation))
                    initialSynchronizationCancellation = null;
                cancellation.Dispose();
            }
        }

        /// <summary>Lightweight polling entry used by the view timer. It remains active while a manual task is running.</summary>
        public async Task RequestBackgroundRefreshAsync()
        {
            var started = false;
            var selectedGameId = string.Empty;
            var historyWorkspaceActive = false;
            var feedReceived = false;
            var priorSnapshot = Snapshot;
            try
            {
                ApplyOnUi(() =>
                {
                    if (!plugin.Settings.EnableDashboardAutoRefresh || IsBackgroundRefreshing) return;
                    IsBackgroundRefreshing = true;
                    selectedGameId = SelectedGame?.PlayniteId ?? string.Empty;
                    historyWorkspaceActive = CurrentWorkspace == WorkspaceKind.Saves;
                    started = true;
                });
                if (!started) return;
                await plugin.EnsureWorkerAsync();
                var taskChanges=await plugin.RequestAsync<TaskChangeFeedDto>(MessageTypes.GetTaskChanges,
                    new TaskChangeRequestDto{AfterSequence=lastTaskEventSequence,Limit=100});
                feedReceived = true;
                // The feed may be truncated to Limit. Advance only through events actually
                // returned, except on reset when the retained window is no longer complete.
                lastTaskEventSequence = BackupHistoryRefreshTracker.NextTaskSequence(taskChanges);
                // The terminal event may arrive before the snapshot, making its state diff look unchanged.
                var selectedGameBackupArrival = historyWorkspaceActive
                    && (taskChanges.ResetRequired || HasCompletedBackupVersionArrival(taskChanges, selectedGameId));
                if (selectedGameBackupArrival) backupHistoryRefreshTracker.Request(selectedGameId);
                var refreshDashboard=IsLibrarySnapshotStale||taskChanges.ResetRequired||taskChanges.Changes.Count>0||
                    (historyWorkspaceActive && backupHistoryRefreshTracker.Capture(selectedGameId) != 0) ||
                    DateTime.UtcNow-lastFullDashboardRefreshUtc>=TimeSpan.FromMinutes(1);
                if(!refreshDashboard)return;
                var refreshDetails = await RefreshDashboardAsync(false, true);
                var loadDetails = false;
                ApplyOnUi(() =>
                {
                    var stillShowingArrivalGame = string.Equals(
                        SelectedGame?.PlayniteId,
                        selectedGameId,
                        StringComparison.OrdinalIgnoreCase);
                    loadDetails = !IsBusy && SelectedGame != null
                        && (refreshDetails || (backupHistoryRefreshTracker.Capture(selectedGameId) != 0
                            && stillShowingArrivalGame
                            && CurrentWorkspace == WorkspaceKind.Saves));
                });
                if (loadDetails) await LoadDetailsAsync();
            }
            catch (Exception ex)
            {
                ApplyOnUi(() =>
                {
                    if (started && !feedReceived && ReferenceEquals(Snapshot, priorSnapshot))
                        UpdateLibraryRefreshState(failed: true);
                    StatusMessage = "自动刷新暂不可用：" + ex.Message;
                });
            }
            finally
            {
                if (started) ApplyOnUi(() => IsBackgroundRefreshing = false);
            }
        }

        private static bool HasCompletedBackupVersionArrival(TaskChangeFeedDto taskChanges, string selectedGameId)
        {
            if (taskChanges?.Changes == null || string.IsNullOrWhiteSpace(selectedGameId)) return false;
            return taskChanges.Changes.Any(change =>
            {
                var task = change?.Task;
                return task != null
                    && task.State == TaskState.Succeeded
                    && string.Equals(task.TaskType, "Backup", StringComparison.Ordinal)
                    && string.Equals(task.GameId, selectedGameId, StringComparison.OrdinalIgnoreCase)
                    && task.SourceReferences?.Any(source => source != null
                        && source.Kind == TaskSourceReferenceKind.BackupVersion
                        && string.Equals(source.PlayniteId, selectedGameId, StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(source.StableId)) == true;
            });
        }

        private async Task RefreshCoreAsync(bool synchronize, TimeSpan? snapshotTimeout = null)
        {
            var refreshRequest = dashboardRefreshRequests.Begin();
            var workspace = CurrentWorkspace;
            var inboxMode = MediaInboxMode;
            ApplyOnUi(() =>
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                if (workspace == WorkspaceKind.Media)
                {
                    BeginMediaInboxLoad(inboxMode);
                    if (SelectedGame != null) BeginMediaDetailsLoad();
                }
                else if (workspace == WorkspaceKind.Maintenance)
                {
                    BeginMaintenanceLoad();
                }
            });
            try
            {
                await RefreshCoreBodyAsync(synchronize, snapshotTimeout, refreshRequest);
            }
            catch (OperationCanceledException)
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                ApplyOnUi(() =>
                {
                    if (workspace == WorkspaceKind.Media)
                    {
                        CancelMediaInboxLoad(inboxMode);
                        CancelMediaDetailsLoad();
                    }
                    else if (workspace == WorkspaceKind.Maintenance)
                    {
                        CancelMaintenanceLoad();
                    }
                });
                throw;
            }
            catch (Exception ex)
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                ApplyOnUi(() =>
                {
                    if (workspace == WorkspaceKind.Media)
                    {
                        FailMediaInboxLoad(inboxMode, ex);
                        FailMediaDetailsLoad(ex);
                    }
                    else if (workspace == WorkspaceKind.Maintenance)
                    {
                        FailMaintenanceLoad(ex);
                    }
                });
                throw;
            }
            finally
            {
                dashboardRefreshRequests.End(refreshRequest);
            }
        }

        private async Task RefreshCoreBodyAsync(
            bool synchronize,
            TimeSpan? snapshotTimeout,
            LatestRequestCoordinator.RequestScope refreshRequest)
        {
            StatusMessage = synchronize ? "正在同步设置与游戏库…" : "正在读取本地状态…";
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            await RefreshDashboardAsync(synchronize, false, snapshotTimeout, refreshRequest);
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            if (taskHistoryActive) await LoadTaskPageAsync(true);
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            if (!policyTemplatesLoaded) await LoadPolicyTemplatesAsync();
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            if (CurrentWorkspace == WorkspaceKind.Media)
            {
                await LoadInboxAsync();
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                await LoadMediaClassificationHistoryAsync(true);
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                if (MediaInboxMode == "已忽略") await LoadIgnoredMediaAsync();
            }
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            if (CurrentWorkspace == WorkspaceKind.Maintenance) await LoadDiagnosticsAsync();
            if (CurrentWorkspace == WorkspaceKind.Notifications) await LoadNotificationInboxAsync();
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
            if (SelectedGame != null && IsGameScopedWorkspace(CurrentWorkspace)) await LoadDetailsAsync();
            else ClearSelectedGameDetails();
        }

        private async Task<bool> RefreshDashboardAsync(bool synchronize, bool notifyTaskChanges, TimeSpan? snapshotTimeout = null)
        {
            var refreshRequest = dashboardRefreshRequests.Begin();
            try
            {
                return await RefreshDashboardAsync(synchronize, notifyTaskChanges, snapshotTimeout, refreshRequest);
            }
            finally
            {
                dashboardRefreshRequests.End(refreshRequest);
            }
        }

        private async Task<bool> RefreshDashboardAsync(
            bool synchronize,
            bool notifyTaskChanges,
            TimeSpan? snapshotTimeout,
            LatestRequestCoordinator.RequestScope refreshRequest)
        {
            if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return false;
            if (synchronize)
            {
                try { await plugin.SynchronizeAsync(); }
                catch (Exception) when (!refreshRequest.Token.IsCancellationRequested)
                {
                    ApplyOnUi(() =>
                    {
                        if (dashboardRefreshRequests.IsCurrent(refreshRequest)) UpdateLibraryRefreshState(failed: true);
                    });
                    throw;
                }
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return false;
            }
            Logger.Debug($"[IPC] GetDashboard start generation={refreshRequest.Generation} synchronize={synchronize} notify={notifyTaskChanges}");
            var fetchTimer = Stopwatch.StartNew();
            DashboardSnapshotDto data;
            try
            {
                data = await plugin.RequestAsync<DashboardSnapshotDto>(
                    MessageTypes.GetDashboard,
                    new { },
                    snapshotTimeout,
                    refreshRequest.Token);
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return false;
            }
            catch (OperationCanceledException)
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return false;
                ApplyOnUi(() =>
                {
                    if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                    if (!refreshRequest.Token.IsCancellationRequested) UpdateLibraryRefreshState(failed: true);
                    CancelTaskPageLoad();
                });
                throw;
            }
            catch (Exception ex)
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return false;
                ApplyOnUi(() =>
                {
                    if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                    UpdateLibraryRefreshState(failed: true);
                    FailTaskPageLoad(ex);
                });
                throw;
            }
            fetchTimer.Stop();
            var notifications = new List<TaskStatusDto>();
            var selectedTaskCompleted = false;
            var applyTimer = Stopwatch.StartNew();
            ApplyOnUi(() =>
            {
                if (!dashboardRefreshRequests.IsCurrent(refreshRequest)) return;
                var selectedGameId = SelectedGame?.PlayniteId;
                var selectedGamePolicyDraft = CaptureSelectedGamePolicyDraft(selectedGameId);
                var selectedTaskIndex = SelectedTask == null ? -1 : Tasks.IndexOf(SelectedTask);
                var selectedTaskId = SelectedTask?.TaskId;
                var mediaTargetId = MediaTargetGame?.PlayniteId;
                if (taskSnapshotInitialized)
                {
                    foreach (var task in data.RecentTasks)
                    {
                        var changed = !knownTaskStates.TryGetValue(task.TaskId, out var oldState) || oldState != task.State;
                        var terminal = task.State == TaskState.Succeeded || task.State == TaskState.Failed || task.State == TaskState.Cancelled;
                        if (notifyTaskChanges && !IsBusy && changed && terminal && task.CreatedUtc >= dashboardOpenedUtc.AddSeconds(-5))
                            notifications.Add(task);
                        if (changed && terminal && !string.IsNullOrWhiteSpace(selectedGameId) && string.Equals(task.GameId, selectedGameId, StringComparison.OrdinalIgnoreCase))
                            selectedTaskCompleted = true;
                    }
                }
                knownTaskStates.Clear();
                foreach (var task in data.RecentTasks) knownTaskStates[task.TaskId] = task.State;
                taskSnapshotInitialized = true;

                Snapshot = data;
                suppressSelectionLoad = true;
                try
                {
                    var displayGames = selectedGamePolicyDraft == null
                        ? data.Games
                        : data.Games.Select(game => string.Equals(game.PlayniteId, selectedGameId, StringComparison.OrdinalIgnoreCase)
                            ? CloneGameWithPolicy(game, selectedGamePolicyDraft)
                            : game).ToList();
                    var gamesChanged = Replace(Games, displayGames, SnapshotComparers.Game);
                    RefreshRecentAccessItems(pruneMissing: true);
                    var pickerChanged = gamePicker.SetItems(Games, selectedGameId ?? plugin.Settings.GamePickerSelectedGameId);
                    if (gamesChanged || pickerChanged)
                        RefreshGameView(false);
                    SelectedGame = gamePicker.SelectedGame
                        ?? Games.FirstOrDefault(x => x.PlayniteId == selectedGameId && GamesView.Contains(x))
                        ?? GamesView.Cast<GameStatusDto>().FirstOrDefault();
                    MediaTargetGame = Games.FirstOrDefault(x => string.Equals(x.PlayniteId, mediaTargetId, StringComparison.OrdinalIgnoreCase))
                                      ?? SelectedGame
                                      ?? Games.FirstOrDefault();
                    TryApplyPendingAutoSelection();
                    SelectCurrentlyRunningGameOnViewActivation();
                    ApplyInitialSelectionIfNeeded();
                    var selectedGameChanged = !string.Equals(
                        selectedGameId,
                        SelectedGame?.PlayniteId,
                        StringComparison.OrdinalIgnoreCase);
                    if (selectedGameChanged)
                    {
                        RefreshSelectedGameIcon();
                        RefreshSelectedGameBackground();
                    }
                    if (selectedGamePolicyDraft == null)
                        UpdateSelectedGamePolicyBaseline(SelectedGame);
                    else
                    {
                        SubscribeSelectedGamePolicy(SelectedGame);
                        NotifyV3SavePolicyContext();
                        OnPropertyChanged(nameof(SelectedGamePolicyDiffEntries));
                        OnPropertyChanged(nameof(HasSelectedGamePolicyChanges));
                        OnPropertyChanged(nameof(SelectedGamePolicyDiffSummary));
                    }
                    RefreshPolicyTemplateBatchTargets(data.Games);
                }
                finally { suppressSelectionLoad = false; }
                // Cache-first snapshots can be older than the current wall clock. The protection
                // window is a user-facing "recent" promise, so anchor it to now rather than to
                // the snapshot's generation time when Worker data is temporarily unavailable.
                var nextProtection = recentProtectionAssessment.Assess(data.Games, plugin.Settings.RecentProtectionWindowDays, DateTime.UtcNow);
                ProtectionRecommendationPreview.RestoreSelection(RecentProtection.Items, nextProtection.Items);
                RecentProtection = nextProtection;
                TaskSummary = data.TaskSummary ?? new TaskSummaryDto();
                todaySucceededTaskCount = data.TodaySucceededTaskCount;
                OnPropertyChanged(nameof(TaskTotalCount));
                OnPropertyChanged(nameof(RunningTaskCount));
                OnPropertyChanged(nameof(WaitingTaskCount));
                OnPropertyChanged(nameof(TaskWaitingSummary));
                OnPropertyChanged(nameof(RetryableTaskCount));
                OnPropertyChanged(nameof(TaskRetrySummary));
                OnPropertyChanged(nameof(CompletedTaskCount));
                OnPropertyChanged(nameof(TaskLoadedSummary));
                var tasksChanged = taskHistoryActive ? false : Replace(Tasks, data.RecentTasks, SnapshotComparers.Task);
                if (tasksChanged) taskIndex.Rebuild(Tasks);
                if (tasksChanged) OnPropertyChanged(nameof(LoadedTaskCount));
                if (tasksChanged) OnPropertyChanged(nameof(TaskLoadedSummary));
                if (!taskHistoryActive)
                    CompleteTaskPageLoad();
                Replace(OverviewTasks, data.RecentTasks.Take(8), SnapshotComparers.Task);
                OnPropertyChanged(nameof(OverviewTasksCountDisplay));
                Replace(Activities, data.RecentActivities.Take(12), SnapshotComparers.Activity);
                RebuildTaskFilters();
                RestoreTaskSelection(selectedTaskId, selectedTaskIndex);
                var findingTriage = FindingTriageResolver.Resolve(data.Findings);
                data.Findings = findingTriage.Items.ToList();
                ApplyFindingTriage(findingTriage);
                var previousFindingIndex = SelectedFinding == null ? -1 : Findings.IndexOf(SelectedFinding);
                var previousFindingPlayniteId = SelectedFinding?.PlayniteId;
                var previousFindingBackupId = SelectedFinding?.BackupId;
                var previousFindingCode = SelectedFinding?.Code;
                var previousFindingTitle = SelectedFinding?.Title;
                Replace(Findings, data.Findings, SnapshotComparers.Finding);
                var previousFindingKey = BuildFindingSelectionKey(previousFindingPlayniteId, previousFindingBackupId, previousFindingCode, previousFindingTitle);
                SelectedFinding = previousFindingIndex >= 0 || !string.IsNullOrWhiteSpace(previousFindingKey)
                    ? SelectionAnchorResolver.Restore(Findings, previousFindingKey, previousFindingIndex, BuildFindingSelectionKey)!
                    : null!;
                // OverviewView gives this projection its own finite viewport. Keep the
                // complete attention set here so additional findings scroll inside the
                // card instead of being silently discarded before the view can render them.
                Replace(AttentionFindings, data.Findings.Where(x => x.Severity >= FindingSeverity.Warning), SnapshotComparers.Finding);
                Replace(Audit, data.RecentAudit, SnapshotComparers.Audit);
                StatusMessage = data.WorkerHealthy
                    ? data.LudusaviAvailable ? "Worker 与 Ludusavi 均正常" : "Worker 正常，Ludusavi 尚未配置"
                    : "Worker 不可用";
            });
            applyTimer.Stop();
            Logger.Debug($"[PERF] DashboardSnapshot fetch={fetchTimer.ElapsedMilliseconds}ms apply={applyTimer.ElapsedMilliseconds}ms games={data.Games.Count} tasks={data.RecentTasks.Count} findings={data.Findings.Count}");
            Logger.Debug($"[IPC] GetDashboard commit generation={refreshRequest.Generation} games={data.Games.Count} tasks={data.RecentTasks.Count} findings={data.Findings.Count}");
            foreach (var task in notifications) plugin.ShowTaskNotification(task);
            lastFullDashboardRefreshUtc=DateTime.UtcNow;
            return selectedTaskCompleted;
        }

        private async Task LoadDiagnosticsAsync()
        {
            ApplyOnUi(BeginMaintenanceLoad);
            try
            {
                var settings = await plugin.RequestAsync<WorkerSettingsSnapshotDto>(MessageTypes.GetSettings, new { });
                var mappings = await plugin.RequestAsync<List<ProcessMappingDto>>(MessageTypes.ListProcessMappings, new { });
                ApplyOnUi(() =>
                {
                    EffectiveSettings = settings;
                    DiagnosticSummary = BuildDiagnosticSummary(settings);
                    var previousMappingIndex = SelectedProcessMapping == null ? -1 : ProcessMappings.IndexOf(SelectedProcessMapping);
                    var selectedMappingExecutable = SelectedProcessMapping?.ExecutableName;
                    Replace(ProcessMappings,mappings, SnapshotComparers.ProcessMapping);
                    SelectedProcessMapping = previousMappingIndex >= 0 || !string.IsNullOrWhiteSpace(selectedMappingExecutable)
                        ? SelectionAnchorResolver.Restore(ProcessMappings, selectedMappingExecutable, previousMappingIndex, mapping => mapping.ExecutableName)!
                        : null!;
                    if(ProcessMappingTargetGame==null) ProcessMappingTargetGame=SelectedGame??Games.FirstOrDefault();
                });
                var quarantinePage = await plugin.RequestAsync<RetentionQuarantinePageDto>(
                    MessageTypes.GetRetentionQuarantineEntries,
                    new RetentionQuarantinePageRequestDto { Limit = 100 });
                ApplyOnUi(() => UpdatePendingQuarantineEntries(quarantinePage, reset: true));
                if (MaintenanceTabIndex == 1)
                    await LoadCloudTransferPageAsync(true);
                if (settings.SafeModeRequested && !safeModePromptShown)
                {
                    safeModePromptShown = true;
                    var useSafe = await plugin.ConfirmAsync(
                        "安全模式",
                        "GameSaveCenter 最近连续启动失败。是否使用安全模式打开？",
                        "使用安全模式",
                        "暂不");
                    plugin.Settings.SafeModeEnabled = useSafe;
                    plugin.Settings.SafeModeRequested = false;
                    plugin.SavePluginSettings(plugin.Settings);
                    await plugin.RequestAsync<object>(MessageTypes.UpdateSettings, plugin.Settings.ToWorkerSettings());
                    await LoadDiagnosticsAsync();
                }
                if (IsOnboardingPending && !environmentCheckLoaded)
                    await RunEnvironmentCheckAsync(false);
                ApplyOnUi(CompleteMaintenanceLoad);
            }
            catch (OperationCanceledException)
            {
                ApplyOnUi(CancelMaintenanceLoad);
                throw;
            }
            catch (Exception ex)
            {
                ApplyOnUi(() => FailMaintenanceLoad(ex));
                throw;
            }
        }

        private BackupPolicyDto? CaptureSelectedGamePolicyDraft(string? selectedGameId)
        {
            if (string.IsNullOrWhiteSpace(selectedGameId)
                || selectedGamePolicyBaseline == null
                || !string.Equals(selectedGamePolicyId, selectedGameId, StringComparison.OrdinalIgnoreCase))
                return null;

            var selected = gamePicker.SelectedGame;
            if (selected == null || SnapshotComparers.Policy(selected.Policy, selectedGamePolicyBaseline))
                return null;

            return GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.ClonePolicy(selected.Policy);
        }

        private void SubscribeSelectedGamePolicy(GameStatusDto? game)
        {
            var policy = game?.Policy;
            if (ReferenceEquals(subscribedSelectedGamePolicy, policy)) return;
            if (subscribedSelectedGamePolicy != null)
                subscribedSelectedGamePolicy.PropertyChanged -= OnSelectedGamePolicyChanged;
            subscribedSelectedGamePolicy = policy;
            if (subscribedSelectedGamePolicy != null)
                subscribedSelectedGamePolicy.PropertyChanged += OnSelectedGamePolicyChanged;
        }

        private void SubscribePolicyTemplateDraft(BackupPolicyTemplateDto? template)
        {
            var policy = template?.Policy;
            if (ReferenceEquals(subscribedPolicyTemplateDraftPolicy, policy)) return;
            if (subscribedPolicyTemplateDraftPolicy != null)
                subscribedPolicyTemplateDraftPolicy.PropertyChanged -= OnPolicyTemplateDraftChanged;
            subscribedPolicyTemplateDraftPolicy = policy;
            if (subscribedPolicyTemplateDraftPolicy != null)
                subscribedPolicyTemplateDraftPolicy.PropertyChanged += OnPolicyTemplateDraftChanged;
        }

        private void OnSelectedGamePolicyChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(SelectedGamePolicyDiffEntries));
            OnPropertyChanged(nameof(HasSelectedGamePolicyChanges));
            OnPropertyChanged(nameof(SelectedGamePolicyDiffSummary));
            RaiseCommandStates();
        }

        private void OnPolicyTemplateDraftChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(PolicyTemplateDiffEntries));
            OnPropertyChanged(nameof(HasPolicyTemplateDiff));
            OnPropertyChanged(nameof(PolicyTemplateDiffSummary));
            RaiseCommandStates();
        }

        private bool FilterPolicyTemplateBatchTarget(object item)
        {
            return item is PolicyTemplateBatchTarget target
                && MatchesPolicyTemplateBatchTarget(target, PolicyTemplateBatchSearchText);
        }

        private void RefreshPolicyTemplateBatchTargets(IEnumerable<GameStatusDto>? source = null)
        {
            var selectedIds = new HashSet<string>(
                PolicyTemplateBatchTargets.Where(target => target.IsSelected).Select(target => target.PlayniteId),
                StringComparer.OrdinalIgnoreCase);
            foreach (var target in PolicyTemplateBatchTargets)
                target.PropertyChanged -= OnPolicyTemplateBatchTargetChanged;

            var next = SelectedPolicyTemplate == null
                || string.IsNullOrWhiteSpace(SelectedPolicyTemplate.TemplateId)
                ? Array.Empty<PolicyTemplateBatchTarget>()
                : PolicyTemplateBatchPreview.Build(source ?? Games, SelectedPolicyTemplate.Policy, selectedIds);
            PolicyTemplateBatchTargets.ReplaceAll(next, (left, right) =>
                string.Equals(left.PlayniteId, right.PlayniteId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(left.GameName, right.GameName, StringComparison.Ordinal)
                && left.ChangeCount == right.ChangeCount
                && left.IsSelected == right.IsSelected);
            foreach (var target in PolicyTemplateBatchTargets)
                target.PropertyChanged += OnPolicyTemplateBatchTargetChanged;

            PolicyTemplateBatchTargetsView?.Refresh();
            OnPropertyChanged(nameof(PolicyTemplateBatchVisibleCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchSelectedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchHiddenSelectedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchExcludedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchChangeCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchSummary));
            OnPropertyChanged(nameof(CanApplyPolicyTemplateBatch));
            RaiseCommandStates();
        }

        private void OnPolicyTemplateBatchTargetChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (!string.Equals(e.PropertyName, nameof(PolicyTemplateBatchTarget.IsSelected), StringComparison.Ordinal)) return;
            OnPropertyChanged(nameof(PolicyTemplateBatchSelectedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchHiddenSelectedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchExcludedCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchChangeCount));
            OnPropertyChanged(nameof(PolicyTemplateBatchSummary));
            OnPropertyChanged(nameof(CanApplyPolicyTemplateBatch));
            RaiseCommandStates();
        }

        private void CancelPolicyDraft()
        {
            if (SelectedGame == null || selectedGamePolicyBaseline == null) return;
            BackupPolicyDiff.CopyTo(selectedGamePolicyBaseline, SelectedGame.Policy);
            StatusMessage = "已撤销未保存的游戏策略修改；未写入 Worker。";
            OnPropertyChanged(nameof(SelectedGamePolicyDiffEntries));
            OnPropertyChanged(nameof(HasSelectedGamePolicyChanges));
            OnPropertyChanged(nameof(SelectedGamePolicyDiffSummary));
            RaiseCommandStates();
        }

        private void UpdateSelectedGamePolicyBaseline(GameStatusDto? game, BackupPolicyDto? savedPolicy = null)
        {
            selectedGamePolicyId = game?.PlayniteId;
            selectedGamePolicyBaseline = game == null
                ? null
                : GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.ClonePolicy(savedPolicy ?? game.Policy);
            SubscribeSelectedGamePolicy(game);
            NotifyV3SavePolicyContext();
            OnPropertyChanged(nameof(SelectedGamePolicyDiffEntries));
            OnPropertyChanged(nameof(HasSelectedGamePolicyChanges));
            OnPropertyChanged(nameof(SelectedGamePolicyDiffSummary));
            OnPropertyChanged(nameof(PolicyTemplateDiffEntries));
            OnPropertyChanged(nameof(HasPolicyTemplateDiff));
            OnPropertyChanged(nameof(PolicyTemplateDiffSummary));
        }

        private static GameStatusDto CloneGameWithPolicy(GameStatusDto source, BackupPolicyDto policy)
        {
            return new GameStatusDto
            {
                PlayniteId = source.PlayniteId,
                Name = source.Name,
                IconPath = source.IconPath,
                Platform = source.Platform,
                IsInstalled = source.IsInstalled,
                LastPlayedUtc = source.LastPlayedUtc,
                IsRunning = source.IsRunning,
                LudusaviMatched = source.LudusaviMatched,
                LudusaviName = source.LudusaviName,
                LastBackupUtc = source.LastBackupUtc,
                LastStartedBackupUtc = source.LastStartedBackupUtc,
                LastStartedBackupState = source.LastStartedBackupState,
                EnabledManagedSaveRuleCount = source.EnabledManagedSaveRuleCount,
                HasExplicitBackupPolicy = source.HasExplicitBackupPolicy,
                LastVerifiedBackupUtc = source.LastVerifiedBackupUtc,
                ProtectionRule = source.ProtectionRule,
                ProtectionRuleReason = source.ProtectionRuleReason,
                ProtectionSuspended = source.ProtectionSuspended,
                BackupVersionCount = source.BackupVersionCount,
                LastMediaSyncUtc = source.LastMediaSyncUtc,
                MediaCount = source.MediaCount,
                CloudState = source.CloudState,
                HealthState = source.HealthState,
                HealthSummary = source.HealthSummary,
                HealthReasons = source.HealthReasons == null ? new List<string>() : new List<string>(source.HealthReasons),
                LatestRestoreReadinessStatus = source.LatestRestoreReadinessStatus,
                Policy = GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.ClonePolicy(policy)
            };
        }

        private async Task ExitSafeModeAsync()
        {
            plugin.Settings.SafeModeEnabled = false;
            plugin.Settings.SafeModeRequested = false;
            plugin.SavePluginSettings(plugin.Settings);
            await plugin.RequestAsync<object>(MessageTypes.UpdateSettings, plugin.Settings.ToWorkerSettings());
            await LoadDiagnosticsAsync();
            StatusMessage = "已恢复正常模式";
        }

        public bool IsCheckingEnvironment
        {
            get => isCheckingEnvironment;
            private set => SetValue(ref isCheckingEnvironment, value);
        }

        private async Task RunManualEnvironmentCheckAsync()
        {
            if (IsBusy || IsCheckingEnvironment) return;
            IsCheckingEnvironment = true;
            try
            {
                await RunAsync(() => RunEnvironmentCheckAsync(true));
            }
            finally
            {
                IsCheckingEnvironment = false;
            }
        }

        private async Task RunEnvironmentCheckAsync(bool includeFullProbes)
        {
            var report = await plugin.RequestAsync<EnvironmentCheckReportDto>(
                MessageTypes.CheckEnvironment,
                new EnvironmentCheckRequestDto
                {
                    IncludeRemoteProbe = includeFullProbes,
                    IncludeBackupProbe = includeFullProbes
                },
                TimeSpan.FromMinutes(3));
            ApplyOnUi(() =>
            {
                EnvironmentCheck = report;
                environmentCheckLoaded = true;
                StatusMessage = report.Summary;
            });
        }

        private async Task RunIntegrityCheckAsync()
        {
            var result = await plugin.RequestAsync<IntegrityCheckResultDto>(MessageTypes.CheckIntegrity, new { }, TimeSpan.FromMinutes(3));
            ApplyOnUi(() =>
            {
                IntegritySummary = $"完整性自检：{result.StateDisplay}（错误 {result.ErrorCount} / 警告 {result.WarningCount}）\n{result.Summary}";
                StatusMessage = result.Summary;
            });
        }

        private async Task RunHealthInspectionAsync()
        {
            var result = await plugin.RequestAsync<HealthInspectionStateDto>(
                MessageTypes.RunHealthInspection, new { }, TimeSpan.FromMinutes(10));
            await RefreshDashboardAsync(false, false);
            StatusMessage = $"恢复可用性巡检：{result.LastStatusDisplay}。{result.LastSummary}";
        }

        private async Task CreateMetadataBackupAsync()
        {
            var result = await plugin.RequestAsync<MetadataBackupResultDto>(
                MessageTypes.CreateMetadataBackup,
                new MetadataBackupCreateRequestDto { PluginSettingsJson = plugin.Settings.ExportPortableJson() },
                TimeSpan.FromMinutes(5));
            ApplyOnUi(() =>
            {
                MetadataBackupSummary = $"元数据灾备包已生成：{result.PackagePath}（{result.SizeDisplay}）" +
                    (result.PluginSettingsIncluded ? "，已包含 Playnite 插件设置。" : string.Empty);
                StatusMessage = result.Summary;
            });
        }

        private async Task RestoreMetadataBackupAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择元数据灾备包",
                Filter = "ZIP 灾备包 (*.zip)|*.zip",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true) return;

            var preRestorePluginJson = plugin.Settings.ExportPortableJson();
            var preview = await plugin.RequestAsync<MetadataRestorePreviewDto>(
                MessageTypes.PreviewMetadataRestore,
                new MetadataRestoreRequestDto { PackagePath = dialog.FileName },
                TimeSpan.FromMinutes(2));
            ApplyOnUi(() => MetadataRestoreSummary = preview.Summary);
            if (!preview.Valid)
            {
                plugin.ShowInfo(preview.Summary);
                return;
            }

            if (!string.IsNullOrWhiteSpace(preview.PluginSettingsJson))
            {
                try
                {
                    GameSaveCenterSettings.ValidatePortableJson(preview.PluginSettingsJson);
                }
                catch (Exception ex)
                {
                    ApplyOnUi(() => MetadataRestoreSummary = "插件设置校验失败，已取消恢复：" + ex.Message);
                    plugin.ShowInfo(MetadataRestoreSummary);
                    return;
                }
            }

            var confirmed = await plugin.ConfirmAsync(
                "恢复元数据",
                preview.Summary + "\n\n恢复会替换数据库与 Worker/Playnite 设置，并保留恢复前副本。是否继续？",
                "恢复",
                "取消",
                isDangerous: true);
            if (!confirmed) return;

            var result = await plugin.RequestAsync<MetadataRestoreResultDto>(
                MessageTypes.ExecuteMetadataRestore,
                new MetadataRestoreRequestDto { PackagePath = dialog.FileName, Confirmed = true },
                TimeSpan.FromMinutes(10));
            if (!string.IsNullOrWhiteSpace(result.PluginSettingsJson))
            {
                var importReport = await MetadataRestoreCoordinator.ApplyPluginSettingsAsync(
                    plugin.Settings,
                    () => plugin.SavePluginSettings(plugin.Settings),
                    () => plugin.NotifyVisualSettingsChanged(),
                    () => plugin.ApplySettingsAndAwaitAsync(),
                    result.PluginSettingsJson,
                    preRestorePluginJson,
                    () => plugin.RequestAsync<MetadataRestoreRollbackResultDto>(
                        MessageTypes.RollbackMetadataRestore,
                        new MetadataRestoreRollbackRequestDto
                        {
                            PreRestorePath = result.PreRestorePath,
                            Confirmed = true
                        },
                        TimeSpan.FromMinutes(10)));
                ApplyOnUi(() => MetadataRestoreSummary = result.Summary + "\n" + importReport.Summary);
            }
            else
            {
                ApplyOnUi(() => MetadataRestoreSummary = result.Summary);
            }
            StatusMessage = result.Summary;
            await LoadDiagnosticsAsync();
        }

        private async Task RebuildRepositoryAsync()
        {
            var preview = await plugin.RequestAsync<RepositoryRebuildPreviewDto>(
                MessageTypes.PreviewRepositoryRebuild,
                new { },
                TimeSpan.FromMinutes(10));
            ApplyOnUi(() => RepositoryRebuildSummary = preview.Summary);
            var confirmed = await plugin.ConfirmAsync(
                "确认重建备份索引",
                preview.Summary + "\n\n仅重建 SQLite 索引，不会删除或上传归档。是否继续？",
                "重建索引",
                "取消");
            if (!confirmed) return;

            var result = await plugin.RequestAsync<RepositoryRebuildResultDto>(
                MessageTypes.RebuildRepository,
                new RepositoryRebuildRequestDto { Confirmed = true },
                TimeSpan.FromMinutes(10));
            ApplyOnUi(() =>
            {
                RepositoryRebuildSummary = $"备份索引重建：{result.RebuiltGameCount} 个游戏成功，{result.FailedGameCount} 个失败，共索引 {result.IndexedVersionCount} 个版本";
                StatusMessage = result.Summary;
            });
        }

        private async Task RunPathRemapAsync()
        {
            var preview = await plugin.RequestAsync<PathRemapPreviewDto>(
                MessageTypes.PreviewPathRemap,
                new PathRemapRequestDto
                {
                    OldRoot = PathRemapOldRoot,
                    NewRoot = PathRemapNewRoot
                },
                TimeSpan.FromMinutes(2));
            ApplyOnUi(() =>
            {
                PathRemapPreview = preview;
                PathRemapSummary = preview.Summary;
            });
            var message = $"预览到 {preview.AffectedRowCount} 条路径需要迁移。\n\n此操作会更新数据库、Worker 及插件目录设置，但不会移动任何文件。";
            if (preview.MissingTargetCount > 0)
                message += $"\n\n其中 {preview.MissingTargetCount} 条目标路径当前不存在；继续将仍应用迁移，取消则按默认策略跳过本次迁移。";
            var confirmed = await plugin.ConfirmAsync(
                "确认路径迁移",
                message,
                "继续迁移",
                "取消",
                true);
            if (!confirmed) return;
            var result = await plugin.RequestAsync<PathRemapResultDto>(MessageTypes.PathRemap, new PathRemapRequestDto
            {
                OldRoot = PathRemapOldRoot,
                NewRoot = PathRemapNewRoot,
                Confirmed = true,
                PreviewFingerprint = preview.PreviewFingerprint,
                ApplyMissingTargets = preview.MissingTargetCount > 0
            }, TimeSpan.FromMinutes(5));
            ApplyOnUi(() =>
            {
                if (result.SaveDirectoryChange != null)
                    EffectiveSettings.LudusaviBackupDirectory = result.SaveDirectoryChange.NewPath;
                if (result.MediaDirectoryChange != null)
                    EffectiveSettings.MediaArchiveDirectory = result.MediaDirectoryChange.NewPath;
                OnPropertyChanged(nameof(EffectiveSettings));
                RaiseCommandStates();
                var warning = string.Empty;
                try
                {
                    var current = plugin.Settings.ToWorkerSettings();
                    if (!PathRemapSettingsSync.Apply(result, current,
                        path => plugin.Settings.LudusaviBackupDirectory = path,
                        path => plugin.Settings.MediaArchiveDirectory = path,
                        () => plugin.SavePluginSettings(plugin.Settings)))
                        warning = " 插件目录另有变更，已保留；下次备份前请核对目录设置。";
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "GameSaveCenter could not persist remapped plugin directories.");
                    warning = " 插件目录设置未能保存，重启前请在插件设置中核对并保存新目录。";
                }
                PathRemapSummary = result.Summary + warning;
                StatusMessage = PathRemapSummary;
            });
        }

        private async Task ReconcileTasksAsync()
        {
            var result = await plugin.RequestAsync<TaskReconcileResultDto>(MessageTypes.ReconcileTasks, new { }, TimeSpan.FromMinutes(3));
            ApplyOnUi(() =>
            {
                TaskReconcileSummary = $"任务协调：{result.InterruptedTaskCount} 个中断任务已标记为 WORKER_RESTARTED";
                StatusMessage = result.Summary;
            });
        }

        private async Task RefreshStorageAnalysisAsync()
        {
            var result = await plugin.RequestAsync<StorageAnalysisDto>(MessageTypes.StorageAnalysis, new { }, TimeSpan.FromMinutes(3));
            ApplyOnUi(() =>
            {
                StorageAnalysis = result;
                StatusMessage = result.Summary;
            });
        }

        private async Task RefreshRetentionSimulationAsync()
        {
            RetentionSimulationPreviewDto result;
            try
            {
                result = await plugin.RequestAsync<RetentionSimulationPreviewDto>(MessageTypes.PreviewRetentionSimulation, new { }, TimeSpan.FromMinutes(3));
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                ApplyOnUi(NoteRetentionSimulationRefreshFailure);
                throw;
            }

            ApplyOnUi(() =>
            {
                var hadFailure = retentionSimulationRefreshFailed;
                retentionSimulationRefreshFailed = false;
                RetentionSimulation = result;
                if (hadFailure) OnPropertyChanged(nameof(MaintenanceRetentionSimulationStatus));
                StatusMessage = result.Summary;
                RaiseCommandStates();
            });
        }

        private void NoteRetentionSimulationRefreshFailure()
        {
            if (retentionSimulationRefreshFailed) return;
            retentionSimulationRefreshFailed = true;
            OnPropertyChanged(nameof(MaintenanceRetentionSimulationStatus));
        }

        private async Task CompareRetentionScenarioAsync()
        {
            if (!RetentionScenarioInput.IsValid)
            {
                RetentionScenarioComparison = new RetentionScenarioComparisonDto { Summary = "请先修正情景参数和增长范围。" };
                SelectedRetentionScenarioGame = null;
                return;
            }

            var request = new RetentionScenarioComparisonRequestDto
            {
                KeepAllForHours = RetentionScenarioInput.KeepAllForHours,
                KeepDailyDays = RetentionScenarioInput.KeepDailyDays,
                KeepWeeklyWeeks = RetentionScenarioInput.KeepWeeklyWeeks,
                KeepMonthlyMonths = RetentionScenarioInput.KeepMonthlyMonths,
                GrowthMinimumMiBPer30Days = RetentionScenarioInput.GrowthMinimumMiBPer30Days,
                GrowthMaximumMiBPer30Days = RetentionScenarioInput.GrowthMaximumMiBPer30Days
            };
            var cancellation = new CancellationTokenSource();
            retentionScenarioComparisonCancellation = cancellation;
            IsRetentionScenarioComparisonRunning = true;
            RetentionScenarioComparison = new RetentionScenarioComparisonDto { Summary = "正在比较当前与候选策略；可以取消。" };
            SelectedRetentionScenarioGame = null;
            try
            {
                var result = await plugin.RequestAsync<RetentionScenarioComparisonDto>(
                    MessageTypes.CompareRetentionScenario,
                    request,
                    TimeSpan.FromMinutes(3),
                    cancellation.Token);
                ApplyOnUi(() =>
                {
                    if (!RetentionScenarioInputMatches(request))
                    {
                        RetentionScenarioComparison = new RetentionScenarioComparisonDto { Summary = "对比期间情景参数已变化，请重新生成结果。" };
                        SelectedRetentionScenarioGame = null;
                        StatusMessage = RetentionScenarioComparison.Summary;
                        return;
                    }

                    RetentionScenarioComparison = result;
                    SelectedRetentionScenarioGame = result.Games.FirstOrDefault(x => x.HasScenarioDifference)
                        ?? result.Games.FirstOrDefault();
                    if (!result.IsExpired && !result.IsCancelled)
                        RecordRetentionScenarioSnapshot(request, result);
                    StatusMessage = result.Summary;
                });
            }
            catch (OperationCanceledException)
            {
                ApplyOnUi(() =>
                {
                    if (!RetentionScenarioInputMatches(request)) return;
                    RetentionScenarioComparison = new RetentionScenarioComparisonDto
                    {
                        IsCancelled = true,
                        Summary = "情景比较已取消；未执行清理。可以重新生成对比。"
                    };
                    SelectedRetentionScenarioGame = null;
                    StatusMessage = RetentionScenarioComparison.Summary;
                });
            }
            catch (Exception error)
            {
                ApplyOnUi(() =>
                {
                    if (!RetentionScenarioInputMatches(request)) return;
                    RetentionScenarioComparison = new RetentionScenarioComparisonDto { Summary = error.Message };
                    SelectedRetentionScenarioGame = null;
                });
                throw;
            }
            finally
            {
                if (ReferenceEquals(retentionScenarioComparisonCancellation, cancellation))
                {
                    retentionScenarioComparisonCancellation = null;
                    ApplyOnUi(() => IsRetentionScenarioComparisonRunning = false);
                }
                cancellation.Dispose();
            }
        }

        private void CancelRetentionScenarioComparison()
        {
            retentionScenarioComparisonCancellation?.Cancel();
            StatusMessage = "正在取消保留策略比较。";
        }

        private void OnRetentionScenarioInputChanged()
        {
            if (isLoadingRetentionScenarioDraft) return;
            retentionScenarioComparisonCancellation?.Cancel();
            RetentionScenarioComparison = new RetentionScenarioComparisonDto { Summary = "情景参数已变化，请重新生成对比。" };
            SelectedRetentionScenarioGame = null;
            RefreshRetentionScenarioDraftStatusDisplay();
            RaiseCommandStates();
        }

        private bool RetentionScenarioInputMatches(RetentionScenarioComparisonRequestDto request)
            => RetentionScenarioInput.KeepAllForHours == request.KeepAllForHours
                && RetentionScenarioInput.KeepDailyDays == request.KeepDailyDays
                && RetentionScenarioInput.KeepWeeklyWeeks == request.KeepWeeklyWeeks
                && RetentionScenarioInput.KeepMonthlyMonths == request.KeepMonthlyMonths
                && RetentionScenarioInput.GrowthMinimumMiBPer30Days == request.GrowthMinimumMiBPer30Days
                && RetentionScenarioInput.GrowthMaximumMiBPer30Days == request.GrowthMaximumMiBPer30Days;

        private void RequestTaskHistoryRefresh(bool immediate, bool force)
        {
            InvalidateTaskPageQuery();
            if (!taskHistoryActive && !force)
            {
                taskHistoryQueryQueued = false;
                return;
            }

            taskHistoryQueryQueued = true;
            if (immediate)
            {
                taskHistoryQueryRefresh.Cancel();
                StartQueuedTaskHistoryQuery();
            }
            else
            {
                taskHistoryQueryRefresh.Schedule();
            }
        }

        private void StartQueuedTaskHistoryQuery()
        {
            if (!taskHistoryQueryQueued) return;
            // Keep the latest query pending while another dashboard operation owns the
            // single UI/Worker slot. RunAsync calls this again after it releases IsBusy.
            if (IsBusy) return;
            taskHistoryQueryQueued = false;
            Run(() => LoadTaskPageAsync(true));
        }

        private void InvalidateTaskPageQuery()
        {
            Interlocked.Increment(ref taskPageGeneration);
            taskPageRequests.Cancel();
        }

        private async Task LoadTaskPageAsync(bool reset)
        {
            if (reset)
            {
                var wasActive = taskHistoryActive;
                taskHistoryActive = true;
                taskHistoryCursor = string.Empty;
                taskHistoryTotalCount = 0;
                TaskHistoryHasMore = false;
                if (!wasActive) OnPropertyChanged(nameof(TaskTotalCountLabel));
            }
            if (!taskHistoryActive) return;

            var requestGeneration = Interlocked.Increment(ref taskPageGeneration);
            var request = taskPageRequests.Begin();
            Logger.Debug($"[IPC] GetTaskPage start generation={requestGeneration} request={request.Generation} reset={reset} cursor={(string.IsNullOrEmpty(taskHistoryCursor) ? "empty" : "set")}");
            ApplyOnUi(BeginTaskPageLoad);
            try
            {
                if (!taskPageRequests.IsCurrent(request) || requestGeneration != Interlocked.Read(ref taskPageGeneration)) return;
                var page = await plugin.RequestAsync<TaskPageDto>(
                    MessageTypes.GetTaskPage,
                    BuildTaskQuery(taskHistoryCursor),
                    TimeSpan.FromMinutes(3),
                    request.Token);
                if (!taskPageRequests.IsCurrent(request) || requestGeneration != Interlocked.Read(ref taskPageGeneration)) return;
                ApplyOnUi(() =>
                {
                    if (!taskPageRequests.IsCurrent(request) || requestGeneration != Interlocked.Read(ref taskPageGeneration)) return;
                    var incoming = page?.Items ?? new List<TaskStatusDto>();
                    Logger.Debug($"[IPC] GetTaskPage commit generation={requestGeneration} request={request.Generation} items={incoming.Count} total={page?.TotalCount ?? 0} hasMore={page?.HasMore == true}");
                    var merged = reset
                        ? incoming
                        : Tasks.Concat(incoming.Where(item => !Tasks.Any(existing => string.Equals(existing.TaskId, item.TaskId, StringComparison.OrdinalIgnoreCase)))).ToList();
                    var restoringNavigationSelection = restoringNavigationTaskSelection;
                    var selectedTaskIndex = restoringNavigationSelection
                        ? pendingNavigationTaskIndex
                        : SelectedTask == null ? -1 : Tasks.IndexOf(SelectedTask);
                    var selectedTaskId = restoringNavigationSelection
                        ? pendingNavigationTaskId
                        : SelectedTask?.TaskId;
                    var changed = Replace(Tasks, merged, SnapshotComparers.Task);
                    if (changed) taskIndex.Rebuild(Tasks);
                    taskHistoryCursor = page?.NextCursor ?? string.Empty;
                    taskHistoryTotalCount = page?.TotalCount ?? Tasks.Count;
                    TaskHistoryHasMore = page?.HasMore == true;
                    TaskSummary = page?.Summary ?? new TaskSummaryDto { TotalCount = taskHistoryTotalCount };
                    OnPropertyChanged(nameof(TaskTotalCount));
                    OnPropertyChanged(nameof(RunningTaskCount));
                    OnPropertyChanged(nameof(WaitingTaskCount));
                    OnPropertyChanged(nameof(TaskWaitingSummary));
                    OnPropertyChanged(nameof(RetryableTaskCount));
                    OnPropertyChanged(nameof(TaskRetrySummary));
                    OnPropertyChanged(nameof(CompletedTaskCount));
                    OnPropertyChanged(nameof(LoadedTaskCount));
                    OnPropertyChanged(nameof(TaskLoadedSummary));
                    RebuildTaskFilters();
                    CompleteTaskPageLoad();
                    StatusMessage = TaskLoadedSummary;
                    RestoreTaskSelection(selectedTaskId, selectedTaskIndex);
                    if (restoringNavigationSelection)
                    {
                        restoringNavigationTaskSelection = false;
                        pendingNavigationTaskId = string.Empty;
                        pendingNavigationTaskIndex = -1;
                    }
                    RaiseCommandStates();
                });
            }
            catch (OperationCanceledException)
            {
                if (!taskPageRequests.IsCurrent(request) || requestGeneration != Interlocked.Read(ref taskPageGeneration)) return;
                Logger.Debug($"[IPC] GetTaskPage canceled generation={requestGeneration} request={request.Generation}");
                ApplyOnUi(CancelTaskPageLoad);
                throw;
            }
            catch (Exception ex)
            {
                if (!taskPageRequests.IsCurrent(request) || requestGeneration != Interlocked.Read(ref taskPageGeneration)) return;
                Logger.Debug(ex, $"[IPC] GetTaskPage failed generation={requestGeneration} request={request.Generation}");
                ApplyOnUi(() => FailTaskPageLoad(ex));
                throw;
            }
            finally
            {
                taskPageRequests.End(request);
            }
        }

        private TaskQueryDto BuildTaskQuery(string cursor)
        {
            var query = new TaskQueryDto
            {
                Limit = taskHistoryScope == "全部历史" ? 200 : 50,
                Cursor = cursor ?? string.Empty,
                Search = TaskSearchText,
                ExactTaskId = restoringNavigationTaskSelection ? pendingNavigationTaskId : string.Empty,
                TaskType = TaskTypeFilter == "全部" ? string.Empty : TaskTypeFilter switch
                {
                    "存档备份" => "Backup",
                    "存档恢复" => "Restore",
                    "媒体同步" => "MediaSync",
                    "媒体归类" => "MediaInbox",
                    "整库备份" => "BackupAll",
                    "修改器下载" => "TrainerDownload",
                    "云端上传" => "CloudUpload",
                    "存档校验" => "Validation",
                    _ => TaskTypeFilter
                },
                States = TaskStatusFilter switch
                {
                    "运行中" => new List<TaskState> { TaskState.Running },
                    "等待中" => new List<TaskState> { TaskState.Queued, TaskState.WaitingForUser },
                    "失败" => new List<TaskState> { TaskState.Failed },
                    "已完成" => new List<TaskState> { TaskState.Succeeded, TaskState.Cancelled },
                    _ => new List<TaskState>()
                }
            };
            // Match both pages and counts in the Worker, without constraining a
            // verified game's historic rows to its current display name.
            TaskNavigationScope.ApplyToQuery(query, taskNavigationGameId, taskNavigationGameName, TaskGameFilter);
            var today = DateTime.Today;
            DateTime? start = taskHistoryRange switch
            {
                "今天" => today,
                "昨天" => today.AddDays(-1),
                "近7天" => today.AddDays(-6),
                "近30天" => today.AddDays(-29),
                _ => null
            };
            if (start.HasValue)
            {
                var end = taskHistoryRange == "昨天" ? today : today.AddDays(1);
                query.StartUtc = DateTime.SpecifyKind(start.Value, DateTimeKind.Local).ToUniversalTime();
                query.EndUtc = DateTime.SpecifyKind(end, DateTimeKind.Local).ToUniversalTime();
            }
            return query;
        }

        private async Task ApplyRetentionSimulationAsync()
        {
            var preview = RetentionSimulation;
            if (preview.DeleteCandidateCount <= 0)
            {
                StatusMessage = "当前没有可清理的候选版本。";
                return;
            }
            var confirmed = await plugin.ConfirmAsync(
                "应用保留策略清理",
                $"{preview.Summary}\n\n清理会删除候选 ZIP 归档并移除对应 SQLite 索引；用户锁定、PreRestore 与健康恢复点会被自动跳过。是否继续？",
                "清理候选版本",
                "取消",
                isDangerous: true);
            if (!confirmed) return;

            var result = await plugin.RequestAsync<RetentionSimulationResultDto>(
                MessageTypes.ApplyRetentionSimulation,
                new RetentionSimulationApplyRequestDto
                {
                    Confirmed = true,
                    PreviewId = preview.PreviewId,
                    PreviewGeneratedUtc = preview.GeneratedUtc,
                    ExpectedCandidateCount = preview.DeleteCandidateCount,
                    ExpectedReleaseBytes = preview.EstimatedReleaseBytes
                },
                TimeSpan.FromMinutes(10));
            ApplyOnUi(() =>
            {
                StatusMessage = result.Summary;
                plugin.ShowInfo(result.Summary);
            });
            await RefreshRetentionSimulationAsync();
            await RefreshDashboardAsync(false, false);
        }

        private async Task RefreshLocalMirrorStatusAsync()
        {
            var result = await plugin.RequestAsync<LocalMirrorStatusDto>(MessageTypes.MirrorLocalStatus, new { }, TimeSpan.FromMinutes(2));
            ApplyOnUi(() =>
            {
                LocalMirrorStatus = result;
                StatusMessage = result.Message;
                RaiseCommandStates();
            });
        }

        private async Task SyncLocalMirrorAsync()
        {
            var result = await plugin.RequestAsync<LocalMirrorSyncResultDto>(MessageTypes.MirrorLocalSync, new { }, TimeSpan.FromMinutes(30));
            ApplyOnUi(() =>
            {
                StatusMessage = result.Message;
                plugin.ShowInfo(result.Message);
            });
            await RefreshLocalMirrorStatusAsync();
        }

        private async Task CopyMaintenanceReportAsync()
        {
            var report = await plugin.RequestAsync<MaintenanceReportDto>(MessageTypes.GetMaintenanceReport, CreateMaintenanceReportRequest(), TimeSpan.FromMinutes(3));
            await CopyTextWithRetryAsync(report.ReportText, "健康报告已复制", "健康报告已复制到剪贴板。");
        }

        private async Task ExportMaintenanceReportAsync()
        {
            var report = await plugin.RequestAsync<MaintenanceReportDto>(MessageTypes.GetMaintenanceReport, CreateMaintenanceReportRequest(), TimeSpan.FromMinutes(3));
            var dialog = new SaveFileDialog
            {
                Title = "导出健康报告",
                Filter = "文本文件 (*.txt)|*.txt|Markdown (*.md)|*.md",
                FileName = $"GameSaveCenter-Health-{DateTime.Now:yyyyMMdd-HHmm}.txt",
                AddExtension = true,
                DefaultExt = ".txt"
            };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllText(dialog.FileName, report.ReportText);
            StatusMessage = $"健康报告已导出：{dialog.FileName}";
            plugin.ShowInfo(StatusMessage);
        }

        private MaintenanceReportRequestDto CreateMaintenanceReportRequest()
            => new MaintenanceReportRequestDto
            {
                PluginVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "dev",
                PluginBuildIdentity = BuildIdentity.ForAssembly(System.Reflection.Assembly.GetExecutingAssembly()),
                PlayniteVersion = plugin.PlayniteApi.GetType().Assembly.GetName().Version?.ToString() ?? "unknown"
            };

        private void SkipOnboarding()
        {
            plugin.Settings.OnboardingCompleted = true;
            plugin.SavePluginSettings(plugin.Settings);
            OnPropertyChanged(nameof(IsOnboardingPending));
            OnPropertyChanged(nameof(OnboardingTitle));
            OnPropertyChanged(nameof(OnboardingDescription));
            NotifyOverviewPriorityChanged();
            StatusMessage = "已跳过首次环境检查；之后可在维护中心重新运行。";
            RaiseCommandStates();
        }

        private void CompleteOnboarding()
        {
            if (!EnvironmentCheck.IsReady || EnvironmentCheck.CheckedUtc == default(DateTime))
            {
                StatusMessage = "请先运行环境检查；失败项处理后才能完成设置。";
                return;
            }
            plugin.Settings.OnboardingCompleted = true;
            plugin.SavePluginSettings(plugin.Settings);
            OnPropertyChanged(nameof(IsOnboardingPending));
            OnPropertyChanged(nameof(OnboardingTitle));
            OnPropertyChanged(nameof(OnboardingDescription));
            NotifyOverviewPriorityChanged();
            StatusMessage = "环境检查已完成。测试备份仍需由你明确点击执行。";
            RaiseCommandStates();
        }

        private async Task SaveProcessMappingAsync()
        {
            var executable = ProcessMappingExecutable;
            var target = ProcessMappingTargetGame ?? throw new InvalidOperationException("请选择映射目标游戏。");
            var saved=await plugin.RequestAsync<ProcessMappingDto>(MessageTypes.SaveProcessMapping,new ProcessMappingDto{ExecutableName=executable,PlayniteId=target.PlayniteId});
            await LoadDiagnosticsAsync();
            if (string.Equals(ProcessMappingExecutable, executable, StringComparison.Ordinal))
                ProcessMappingExecutable=string.Empty;
            StatusMessage=$"已将 {saved.ExecutableName} 绑定到 {saved.GameName}";
        }

        private async Task DeleteProcessMappingAsync(ProcessMappingDto mapping)
        {
            SelectedProcessMapping = mapping;
            await plugin.RequestAsync<object>(MessageTypes.DeleteProcessMapping,new ProcessMappingDto{ExecutableName=mapping.ExecutableName});
            await LoadDiagnosticsAsync();StatusMessage="已删除进程映射";
        }

        private async Task RefreshDiagnosticsAsync()
        {
            await RefreshDashboardAsync(false, false);
            await LoadDiagnosticsAsync();
            await RefreshStorageAnalysisAsync();
            await RefreshRetentionSimulationAsync();
            await RefreshLocalMirrorStatusAsync();
            StatusMessage = "诊断信息已更新";
        }

        private async Task CreateDiagnosticsPackageAsync()
        {
            var windowDip = TryGetMainWindowDipSize();
            var request = new CreateDiagnosticsPackageRequestDto
            {
                PluginVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "dev",
                PluginBuildIdentity = BuildIdentity.ForAssembly(System.Reflection.Assembly.GetExecutingAssembly()),
                PlayniteVersion = plugin.PlayniteApi.GetType().Assembly.GetName().Version?.ToString() ?? "unknown",
                ThemeMode = plugin.Settings.ThemeMode.ToString(),
                CurrentWorkspace = CurrentWorkspace.ToString(),
                Scenario = "manual-diagnostics-package",
                EvidenceSource = "RealPlaynite",
                WindowWidthDip = windowDip.Width,
                WindowHeightDip = windowDip.Height,
                LoadedItemCount = GetLoadedDiagnosticItemCount(),
                DpiScale = TryGetDpiScale(),
                ScreenCount = TryGetScreenCount()
            };
            var preview = await plugin.RequestAsync<DiagnosticsPackagePreviewDto>(
                MessageTypes.PreviewDiagnosticsPackage, request, TimeSpan.FromSeconds(30));
            if (!await plugin.ConfirmAsync("确认生成诊断包", preview.ConfirmationText, "生成", "取消"))
            {
                StatusMessage = "已取消生成诊断包；未写入诊断 ZIP，未上传任何内容。";
                return;
            }

            var result = await plugin.RequestAsync<DiagnosticsPackageResultDto>(
                MessageTypes.CreateDiagnosticsPackage, request, TimeSpan.FromMinutes(3));
            StatusMessage = result.ResultDisplay;
            plugin.ShowInfo(result.ResultDisplay);
            OpenPath(result.PackagePath);
        }

        private const int MonitorCountMetric = 80;

        [DllImport("user32.dll", EntryPoint = "GetDpiForSystem")]
        private static extern uint GetDpiForSystemNative();

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        private static double TryGetDpiScale()
        {
            try
            {
                var dpi = GetDpiForSystemNative();
                return dpi > 0 ? Math.Round(dpi / 96d, 2) : 1;
            }
            catch
            {
                return 1;
            }
        }

        private static int TryGetScreenCount()
        {
            try
            {
                return Math.Max(1, GetSystemMetrics(MonitorCountMetric));
            }
            catch
            {
                return 1;
            }
        }

        private static (double Width, double Height) TryGetMainWindowDipSize()
        {
            try
            {
                var window = Application.Current?.MainWindow;
                return window == null
                    ? (0, 0)
                    : (Math.Round(window.ActualWidth, 2), Math.Round(window.ActualHeight, 2));
            }
            catch
            {
                return (0, 0);
            }
        }

        private int GetLoadedDiagnosticItemCount()
            => CurrentWorkspace switch
            {
                WorkspaceKind.Media => Media.Count + MediaInboxItems.Count,
                WorkspaceKind.Tasks => Tasks.Count,
                WorkspaceKind.Saves => SaveCandidates.Count + Backups.Count,
                WorkspaceKind.Trainers => GameTools.Count + TrainerCatalogResults.Count,
                WorkspaceKind.Maintenance => Findings.Count + Audit.Count + CloudTransferItems.Count,
                WorkspaceKind.Notifications => NotificationInboxItems.Count,
                _ => 0
            };

        private async Task SyncDeviceStatesAsync()
        {
            var result=await plugin.RequestAsync<DeviceStateSyncResultDto>(MessageTypes.SyncDeviceStates,new { },TimeSpan.FromMinutes(5));
            ApplyOnUi(()=>
            {
                Replace(DeviceComparisons,result.Comparisons, SnapshotComparers.DeviceComparison);
                DeviceStateMessage=result.StatusMessage;
                DeviceComparisonCoverage=string.Join(Environment.NewLine, result.Coverage.Select(x => x.Display));
            });
            StatusMessage=result.StatusMessage;
        }

        private async Task SaveDeviceDecisionAsync()
        {
            var selected=SelectedDeviceComparison??throw new InvalidOperationException("请先选择设备比较记录。");
            var code=DeviceDecision switch{"保留两者"=>"KeepBoth","以本机为准"=>"PreferLocal","以远端为准"=>"PreferRemote",_=>"Defer"};
            var saved=await plugin.RequestAsync<DeviceConflictDecisionDto>(MessageTypes.SaveDeviceConflictDecision,new DeviceConflictDecisionDto
            {
                PlayniteId=selected.PlayniteId,RemoteDevice=selected.RemoteDeviceId,
                LocalBackupId=selected.LocalBackupId,RemoteBackupId=selected.RemoteBackupId,
                Decision=code,Comment=DeviceDecisionComment
            });
            selected.ApplyRecordedDecision(saved);
            var index=DeviceComparisons.IndexOf(selected);
            if(index>=0)DeviceComparisons[index]=selected;
            SelectedDeviceComparison=selected;
            ConfirmSuccess("已记录人工决策；未下载、恢复、删除或覆盖任何存档");
        }

        private async Task StageRemoteBackupAsync()
        {
            var selected=SelectedDeviceComparison??throw new InvalidOperationException("请先选择包含远端备份的设备记录。");
            if(!await plugin.ConfirmAsync(
                   "下载远端备份到隔离区",
                   $"将从设备“{selected.RemoteDevice}”下载完整 Ludusavi 备份库，并在本机隔离区校验版本“{selected.RemoteBackupId}”。\n\n此步骤不会恢复或覆盖当前存档，但下载量可能较大。是否继续？",
                   "下载到隔离区并校验",
                   "取消"))return;
            BeginRemoteBackupStage();
            try
            {
                var cancellation=remoteStageCancellation?.Token??CancellationToken.None;
                var staged=await plugin.RequestAsync<RemoteBackupStageResultDto>(MessageTypes.StageRemoteBackup,
                    new RemoteBackupStageRequestDto
                    {
                        PlayniteId=selected.PlayniteId,RemoteDevice=selected.RemoteDevice,
                        RemoteDeviceId=selected.RemoteDeviceId,BackupId=selected.RemoteBackupId
                    },TimeSpan.FromHours(3),cancellation);
                StagedRemoteBackup=staged;
                ConfirmSuccess(staged.StatusMessage);
            }
            catch(Exception ex)
            {
                if(remoteStageCancellation?.IsCancellationRequested==true)
                    StagedRemoteBackupStatus="远端备份下载已取消；请以任务事件中的隔离区清理结果为准。";
                else
                    StagedRemoteBackupStatus="远端备份未完成；"+ex.Message;
                OnPropertyChanged(nameof(StagedRemoteBackupStatus));
                throw;
            }
            finally { EndRemoteBackupStage(); }
        }

        private async Task RestoreStagedRemoteBackupAsync()
        {
            var staged=StagedRemoteBackup??throw new InvalidOperationException("请先下载到隔离区并校验远端备份。");
            if(!await plugin.ConfirmAsync(
                   "从已校验的远端备份恢复",
                   $"即将恢复“{staged.GameName}”在设备“{staged.RemoteDevice}”上的版本“{staged.BackupId}”。\n\n恢复前会创建并锁定本机当前存档的 PreRestore 快照。请确认游戏、启动器和 MOD 管理器均已关闭。",
                   "创建快照并恢复",
                   "取消",
                   isDangerous: true))return;
            var task=await plugin.RequestAsync<TaskStatusDto>(MessageTypes.RestoreRemoteBackup,
                new RemoteRestoreRequestDto
                {
                    StagingId=staged.StagingId,ConfirmedCurrentSnapshot=true,ConfirmedGameClosed=true,
                    UserComment="Playnite remote restore wizard"
                },TimeSpan.FromMinutes(45));
            await RefreshCoreAsync(false);
            NotifyTaskResults(new[]{task});
        }

        internal static SavePathCandidateDto? RestoreSaveCandidateSelection(
            IEnumerable<SavePathCandidateDto> candidates,
            SavePathCandidateDto? previouslySelected)
            => RestoreSaveCandidateSelection(candidates, previouslySelected, -1);

        internal static SavePathCandidateDto? RestoreSaveCandidateSelection(
            IEnumerable<SavePathCandidateDto> candidates,
            SavePathCandidateDto? previouslySelected,
            int previousIndex)
        {
            var list = candidates is IList<SavePathCandidateDto> typed
                ? typed
                : candidates.ToList();
            if (previouslySelected != null)
            {
                var restored = list.FirstOrDefault(candidate =>
                    string.Equals(candidate.PlayniteId, previouslySelected.PlayniteId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(candidate.Path, previouslySelected.Path, StringComparison.OrdinalIgnoreCase));
                if (restored != null)
                    return restored;
                if (previousIndex >= 0 && list.Count > 0)
                    return SelectionAnchorResolver.Restore(list, null, previousIndex, _ => null);
            }

            return list.FirstOrDefault(candidate => string.Equals(candidate.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault();
        }

        private async Task LoadDetailsAsync(bool forceBackupHistory = false, CancellationToken cancellationToken = default(CancellationToken), long expectedGeneration = 0, string? expectedGameId = null)
        {
            if (SelectedGame == null) return;
            var id = SelectedGame.PlayniteId;
            if (!string.IsNullOrWhiteSpace(expectedGameId)
                && !string.Equals(expectedGameId, id, StringComparison.OrdinalIgnoreCase)) return;
            var requestWorkspace = CurrentWorkspace;
            var requestGeneration = expectedGeneration != 0
                ? expectedGeneration
                : Interlocked.Increment(ref detailsLoadGeneration);
            if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
            switch (requestWorkspace)
            {
                case WorkspaceKind.Saves:
                {
                    var historyRefreshRevision = backupHistoryRefreshTracker.Capture(id);
                    ApplyOnUi(() =>
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            BeginSaveDetailsLoad();
                    });
                    try
                    {
                        var lineageTargetBackupId = !string.IsNullOrWhiteSpace(pendingTaskBackupId)
                            ? pendingTaskBackupId
                            : !string.IsNullOrWhiteSpace(pendingFindingBackupId)
                                ? pendingFindingBackupId
                                : !string.IsNullOrWhiteSpace(pendingStorageBackupId)
                                    ? pendingStorageBackupId
                                    : SelectedBackup?.BackupId;
                        var backupsTask = LoadBackupHistoryPagesAsync(id, forceBackupHistory, lineageTargetBackupId, cancellationToken);
                        var retainCandidatePage = string.Equals(candidatePageGameId, id, StringComparison.OrdinalIgnoreCase);
                        var candidatesTask = RequestCandidatePageAsync(id, retainCandidatePage ? candidatePage.Offset : 0,
                            retainCandidatePage && candidatePage.IgnoredOnly, !retainCandidatePage || candidatePage.PendingOnly, cancellationToken);
                        await Task.WhenAll(backupsTask, candidatesTask);
                        if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                        ApplyOnUi(() =>
                        {
                            if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                            var selectedBackupIndex = SelectedBackup == null ? -1 : Backups.IndexOf(SelectedBackup);
                            var selectedBackupId = SelectedBackup?.BackupId;
                            var selectedCandidateBeforeRefresh = SelectedCandidate;
                            var selectedCandidateIndex = SelectedCandidate == null ? -1 : SaveCandidates.IndexOf(SelectedCandidate);
                            var isExplicitHistoryReload = forceBackupHistory || !string.IsNullOrWhiteSpace(pendingTaskBackupId)
                                || !string.IsNullOrWhiteSpace(pendingFindingBackupId)
                                || !string.IsNullOrWhiteSpace(pendingStorageBackupId);
                            if (isExplicitHistoryReload) ResetBackupHistorySearch();
                            var retainedHistory = !isExplicitHistoryReload && ApplyBackupArrivalPage(backupsTask.Result);
                            if (!retainedHistory)
                            {
                                ResetBackupArrivals();
                                Replace(Backups, backupsTask.Result.Items, SnapshotComparers.Backup);
                                SetBackupHistoryPageState(backupsTask.Result);
                            }
                            ApplyCandidatePage(id, candidatesTask.Result);
                            var requestedTaskBackupId = pendingTaskBackupId;
                            var requestedFindingBackupId = pendingFindingBackupId;
                            var requestedStorageBackupId = pendingStorageBackupId;
                            var taskBackup = !string.IsNullOrWhiteSpace(requestedTaskBackupId)
                                ? TaskSourceNavigationResolver.ResolveExactBackupVersion(requestedTaskBackupId, Backups)
                                : null;
                            var findingBackup = !string.IsNullOrWhiteSpace(requestedFindingBackupId)
                                ? TaskSourceNavigationResolver.ResolveExactBackupVersion(requestedFindingBackupId, Backups)
                                : null;
                            var storageBackup = !string.IsNullOrWhiteSpace(requestedStorageBackupId)
                                ? TaskSourceNavigationResolver.ResolveExactBackupVersion(requestedStorageBackupId, Backups)
                                : null;
                            if (!string.IsNullOrWhiteSpace(requestedTaskBackupId))
                            {
                                pendingTaskBackupId = null;
                                SelectedBackup = taskBackup!;
                                if (taskBackup == null)
                                    StatusMessage = $"任务来源版本“{requestedTaskBackupId}”已不存在，未选择其他版本；任务诊断仍可查看。";
                            }
                            else if (!string.IsNullOrWhiteSpace(requestedFindingBackupId))
                            {
                                pendingFindingBackupId = string.Empty;
                                SelectedBackup = findingBackup!;
                                if (findingBackup == null)
                                    StatusMessage = $"诊断对应版本“{requestedFindingBackupId}”已不存在，未选择其他版本；诊断仍可从维护中心返回查看。";
                            }
                            else if (!string.IsNullOrWhiteSpace(requestedStorageBackupId))
                            {
                                pendingStorageBackupId = string.Empty;
                                SelectedBackup = storageBackup!;
                                if (storageBackup == null)
                                    StatusMessage = $"存储分析对应版本“{requestedStorageBackupId}”已不存在，未选择其他版本；已打开对应游戏。";
                            }
                            else if (!retainedHistory && backupSearchPage == null)
                                SelectedBackup = SelectionAnchorResolver.Restore(Backups, selectedBackupId, selectedBackupIndex, backup => backup.BackupId)!;
                            MarkRestorePlanDraftsForSnapshot(
                                id,
                                SelectedGame,
                                Backups,
                                !BackupHistoryHasMore && Backups.Count >= backupsTask.Result.TotalCount);
                            SelectedCandidate = RestoreSaveCandidateSelection(SaveCandidates, selectedCandidateBeforeRefresh, selectedCandidateIndex)!;
                            CompleteSaveDetailsLoad();
                            EnsureBackupGalleryLoaded();
                            EnsurePlaySessionHistoryLoaded();
                            RaiseCommandStates();
                            backupHistoryRefreshTracker.Complete(id, historyRefreshRevision);
                        });
                    }
                    catch (OperationCanceledException)
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            ApplyOnUi(CancelSaveDetailsLoad);
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            ApplyOnUi(() => FailSaveDetailsLoad(ex));
                        throw;
                    }
                    break;
                }
                case WorkspaceKind.Media:
                {
                    var mediaRequestGeneration = Interlocked.Increment(ref mediaPageGeneration);
                    ApplyOnUi(() =>
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            BeginMediaDetailsLoad(mediaRequestGeneration);
                    });
                    try
                    {
                        TraceHostedGameSelectionPhase("start-media-first-ipc-call");
                        var mediaLoadTimer = Stopwatch.StartNew();
                        var mediaTask = plugin.RequestAsync<MediaPageDto>(MessageTypes.ListMediaPage, BuildMediaQuery(id, string.Empty), cancellationToken: cancellationToken);
                        TraceHostedGameSelectionPhase("media-page-request-returned");
                        var sourcesTask = plugin.RequestAsync<MediaSourceRuleDto[]>(MessageTypes.ListMediaSources, new GameQueryDto { PlayniteId = id }, cancellationToken: cancellationToken);
                        TraceHostedGameSelectionPhase("media-sources-request-returned");
                        var summaryTask = plugin.RequestAsync<MediaStorageSummaryDto>(MessageTypes.GetMediaSummary, new GameQueryDto { PlayniteId = id }, cancellationToken: cancellationToken);
                        TraceHostedGameSelectionPhase("media-summary-request-returned");
                        var duplicateTask = LoadMediaDuplicateGroupsAsync(id, cancellationToken);
                        TraceHostedGameSelectionPhase("media-all-requests-started-before-await");
                        await Task.WhenAll(mediaTask, sourcesTask, summaryTask, duplicateTask);
                        mediaLoadTimer.Stop();
                        if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                        var mediaApplyTimer = Stopwatch.StartNew();
                        ApplyOnUi(() =>
                        {
                            if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                            if (mediaRequestGeneration != Interlocked.Read(ref mediaPageGeneration)) return;
                            var worklistMediaId = pendingWorklistMediaId;
                            var selectedMediaId = !string.IsNullOrWhiteSpace(worklistMediaId)
                                ? worklistMediaId
                                : SelectedMedia?.MediaId;
                            ApplyMediaPage(mediaTask.Result ?? new MediaPageDto(), reset: true, selectedId: selectedMediaId);
                            if (!string.IsNullOrWhiteSpace(worklistMediaId))
                            {
                                SelectedMedia = Media.FirstOrDefault(item =>
                                    string.Equals(item.MediaId, worklistMediaId, StringComparison.OrdinalIgnoreCase))!;
                                pendingWorklistMediaId = null;
                                StatusMessage = SelectedMedia == null
                                    ? $"待办媒体“{worklistMediaId}”已不在当前游戏的媒体结果中；没有选择相邻项目。可返回清单刷新或移除引用。"
                                    : $"已从待办续接媒体“{worklistMediaId}”；只打开详情，没有修改文件。";
                            }
                            Replace(MediaSources, sourcesTask.Result, SnapshotComparers.MediaSource);
                            MediaSourcePreview = new MediaSourcePreviewDto();
                            MediaSummary=summaryTask.Result;
                            MediaTargetGame = Games.FirstOrDefault(x => string.Equals(x.PlayniteId, MediaTargetGame?.PlayniteId, StringComparison.OrdinalIgnoreCase))
                                              ?? SelectedGame
                                              ?? Games.FirstOrDefault();
                            CompleteMediaDetailsLoad(mediaRequestGeneration);
                            RaiseCommandStates();
                        });
                        mediaApplyTimer.Stop();
                        Logger.Debug($"[PERF] MediaDetails load={mediaLoadTimer.ElapsedMilliseconds}ms apply={mediaApplyTimer.ElapsedMilliseconds}ms media={mediaTask.Result?.Items.Count ?? 0} sources={sourcesTask.Result.Length}");
                    }
                    catch (OperationCanceledException)
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            ApplyOnUi(() =>
                            {
                                CancelMediaDetailsLoad(mediaRequestGeneration);
                                if (CurrentWorkspace != WorkspaceKind.Media || !IsSelectedGame(id))
                                    ClearPendingWorklistMediaContinuation();
                            });
                        else if (CurrentWorkspace != WorkspaceKind.Media || !IsSelectedGame(id))
                            ApplyOnUi(ClearPendingWorklistMediaContinuation);
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace))
                            ApplyOnUi(() =>
                            {
                                FailMediaDetailsLoad(ex, mediaRequestGeneration);
                                ClearPendingWorklistMediaContinuation();
                            });
                        throw;
                    }
                    break;
                }
                case WorkspaceKind.Trainers:
                {
                    var gameTools = await plugin.RequestAsync<GameToolDto[]>(MessageTypes.ListGameTools, new GameQueryDto { PlayniteId = id }, cancellationToken: cancellationToken);
                    if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                    ApplyOnUi(() =>
                    {
                        if (!IsCurrentDetailsLoad(id, cancellationToken, requestGeneration, requestWorkspace)) return;
                        var selectedToolId = SelectedGameTool?.ToolId;
                        Replace(GameTools, gameTools, SnapshotComparers.GameTool);
                        SelectedGameTool = GameTools.FirstOrDefault(x => string.Equals(x.ToolId, selectedToolId, StringComparison.OrdinalIgnoreCase))
                                           ?? GameTools.FirstOrDefault();
                        RaiseCommandStates();
                    });
                    break;
                }
            }
        }

        private bool IsCurrentDetailsLoad(string playniteId, CancellationToken cancellationToken, long expectedGeneration, WorkspaceKind expectedWorkspace)
            => !cancellationToken.IsCancellationRequested
               && expectedGeneration == Interlocked.Read(ref detailsLoadGeneration)
               && CurrentWorkspace == expectedWorkspace
               && IsSelectedGame(playniteId);

        public void RequestWorkspaceLoad()
        {
            var workspace = CurrentWorkspace;
            if (WorkspaceLoadSchedulerOverrideForAudit != null)
            {
                WorkspaceLoadSchedulerOverrideForAudit(workspace);
                return;
            }

            var contextKey = GetWorkspaceLoadContextKey(workspace);
            if (workspace == WorkspaceKind.Media)
                RunWorkspaceLoad(workspace, contextKey, LoadMediaWorkspaceAsync);
            else if (workspace == WorkspaceKind.Maintenance)
                RunWorkspaceLoad(workspace, contextKey, LoadDiagnosticsAsync);
            else if (workspace == WorkspaceKind.Notifications)
                RunWorkspaceLoad(workspace, contextKey, LoadNotificationInboxAsync);
            else if (IsGameScopedWorkspace(workspace))
                RunWorkspaceLoad(workspace, contextKey, () => LoadDetailsAsync());
        }

        /// <summary>Lets interaction tests observe routing without starting Worker-backed reads.</summary>
        internal Action<WorkspaceKind>? WorkspaceLoadSchedulerOverrideForAudit { get; set; }

        private string GetWorkspaceLoadContextKey(WorkspaceKind workspace)
        {
            var gameId = SelectedGame?.PlayniteId ?? string.Empty;
            switch (workspace)
            {
                case WorkspaceKind.Media:
                    return string.Join("\u001f", new[]
                    {
                        workspace.ToString(),
                        gameId,
                        MediaFilter ?? string.Empty,
                        MediaSearchText ?? string.Empty,
                        MediaInboxMode ?? string.Empty
                    });
                case WorkspaceKind.Saves:
                case WorkspaceKind.Trainers:
                    return string.Join("\u001f", new[] { workspace.ToString(), gameId });
                case WorkspaceKind.Maintenance:
                    return workspace.ToString();
                default:
                    return workspace.ToString();
            }
        }

        private void RunWorkspaceLoad(WorkspaceKind workspace, string contextKey, Func<Task> action)
        {
            Run(async () =>
            {
                if (CurrentWorkspace != workspace
                    || !string.Equals(GetWorkspaceLoadContextKey(workspace), contextKey, StringComparison.Ordinal))
                    return;
                if (!workspaceRevisitLoadGate.TryBegin(contextKey, DateTime.UtcNow))
                {
                    Logger.Debug($"[PERF] WorkspaceLoad workspace={workspace} phase=hot-revisit outcome=skipped freshness={WorkspaceRevisitFreshness.TotalSeconds:0}s");
                    return;
                }

                var timer = Stopwatch.StartNew();
                try
                {
                    await action();
                    var currentContext = CurrentWorkspace == workspace
                        && string.Equals(GetWorkspaceLoadContextKey(workspace), contextKey, StringComparison.Ordinal);
                    var completed = currentContext && workspaceRevisitLoadGate.Complete(contextKey, DateTime.UtcNow);
                    if (!currentContext || !completed)
                        workspaceRevisitLoadGate.Cancel(contextKey);
                    timer.Stop();
                    Logger.Debug($"[PERF] WorkspaceLoad workspace={workspace} phase=read outcome={(completed ? "ready" : "discarded")} load={timer.Elapsed.TotalMilliseconds:F3}ms");
                }
                catch (OperationCanceledException)
                {
                    workspaceRevisitLoadGate.Cancel(contextKey);
                    timer.Stop();
                    Logger.Debug($"[PERF] WorkspaceLoad workspace={workspace} phase=read outcome=cancelled load={timer.Elapsed.TotalMilliseconds:F3}ms");
                    throw;
                }
                catch
                {
                    workspaceRevisitLoadGate.Fail(contextKey);
                    timer.Stop();
                    Logger.Debug($"[PERF] WorkspaceLoad workspace={workspace} phase=read outcome=failed load={timer.Elapsed.TotalMilliseconds:F3}ms");
                    throw;
                }
            });
        }

        private bool IsSelectedGame(string playniteId)
            => SelectedGame != null && string.Equals(SelectedGame.PlayniteId, playniteId, StringComparison.OrdinalIgnoreCase);

        private static bool IsGameScopedWorkspace(WorkspaceKind workspace)
            => workspace == WorkspaceKind.Saves || workspace == WorkspaceKind.Trainers || workspace == WorkspaceKind.Media;

        private async Task BackupSelectedAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            ManualBackupSucceeded = false;
            BackupResult = new BackupResultDto();
            ManualBackupRunning = true;
            BackupPreview = new BackupPreviewDto { PlayniteId = gameId, GameName = gameName };
            TaskStatusDto[] tasks;
            try
            {
                tasks = await plugin.RequestAsync<TaskStatusDto[]>(MessageTypes.BackupGame,
                    new BackupRequestDto { PlayniteIds = { gameId }, Force = true, Reason = "Manual" }, TimeSpan.FromMinutes(15));
                NotifyTaskResults(tasks);
                if (!IsSelectedGame(gameId)) return;
                ManualBackupSucceeded = tasks.Any(x => x.State == TaskState.Succeeded
                    && string.Equals(x.GameId, gameId, StringComparison.OrdinalIgnoreCase)
                    && x.BackupResult?.LocalBackupSucceeded == true && !x.BackupResult.IsPartialSuccess);
            }
            catch (Exception ex)
            {
                if (IsSelectedGame(gameId) && !BackupResult.HasResult)
                    BackupResult = new BackupResultDto { LocalState = "Failed", Summary = ex.Message };
                throw;
            }
            finally
            {
                ManualBackupRunning = false;
            }
            BackupPreview = new BackupPreviewDto { PlayniteId = gameId, GameName = gameName, Summary = "执行已结束，请重新预览最新范围。" };
            await RefreshCoreAsync(false);
            if (!IsSelectedGame(gameId)) return;
            AlignBackupResultWithSelectedGame();
            if (CurrentWorkspace != WorkspaceKind.Saves) return;
            await LoadDetailsAsync(expectedGameId: gameId);
            if (!IsSelectedGame(gameId) || CurrentWorkspace != WorkspaceKind.Saves) return;
            var task = tasks.FirstOrDefault(x => string.Equals(x.GameId, gameId, StringComparison.OrdinalIgnoreCase));
            if (task == null || (task.State != TaskState.Succeeded && task.BackupResult?.LocalBackupSucceeded != true))
            {
                StatusMessage = task?.DetailMessage ?? "未收到当前游戏的备份结果，请在任务中心核对。";
                return;
            }
            var version = task.SourceReferences.FirstOrDefault(x => x.Kind == TaskSourceReferenceKind.BackupVersion && x.PlayniteId == gameId);
            if (version == null) { StatusMessage = task.DetailMessage; return; }
            StatusMessage = "已创建本地版本：" + version.StableId;
            if (BackupHistoryHasActiveFilters && !BackupHistoryView.Cast<BackupVersionDto>().Any(x => x.BackupId == version.StableId)
                && await plugin.ConfirmAsync("新版本已保存", "当前筛选未显示本次备份。清除筛选并定位版本 " + version.StableId + "？", "定位版本", "保留筛选")
                && IsSelectedGame(gameId) && CurrentWorkspace == WorkspaceKind.Saves)
            {
                var page = await ReadExactHistoryVersionAsync(gameId, version.StableId);
                if (page.Items.Count > 0 && IsSelectedGame(gameId) && CurrentWorkspace == WorkspaceKind.Saves)
                    FocusHistoryVersion(page, "刚刚创建的本地备份");
            }
        }

        private async Task RetrySelectedGameCloudUploadAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var task = await plugin.RequestAsync<TaskStatusDto>(
                MessageTypes.RetryCloudUpload,
                new GameQueryDto { PlayniteId = game.PlayniteId },
                TimeSpan.FromHours(2));
            NotifyTaskResults(task == null ? Array.Empty<TaskStatusDto>() : new[] { task });
            await RefreshCoreAsync(false);
            AlignBackupResultWithSelectedGame();
            if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(game.PlayniteId))
                await LoadDetailsAsync();
            StatusMessage = task?.State == TaskState.Succeeded
                ? "云端上传已完成；如需确认远端内容，请在维护中心执行远端校验。"
                : "云端上传重试已提交；本地历史版本保持可见。";
        }

        private bool CanRetrySelectedGameCloudUpload()
        {
            if (SelectedGame == null) return false;
            if (BackupResult.CanRetryCloudUpload) return true;
            var state = SelectedGame.CloudState;
            return string.Equals(state, "RetryScheduled", StringComparison.OrdinalIgnoreCase)
                || string.Equals(state, "Failed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(state, "AuthenticationRequired", StringComparison.OrdinalIgnoreCase);
        }

        private void AlignBackupResultWithSelectedGame()
        {
            if (!BackupResult.LocalBackupSucceeded || SelectedGame == null) return;
            var state = SelectedGame.CloudState;
            if (string.Equals(state, "RemoteVerified", StringComparison.OrdinalIgnoreCase)
                || (BackupResult.CloudState != "Disabled"
                    && !string.IsNullOrWhiteSpace(state)
                    && !string.Equals(state, "Disabled", StringComparison.OrdinalIgnoreCase)))
            {
                BackupResult.CloudState = state;
                OnPropertyChanged(nameof(BackupResult));
            }
            RaiseCommandStates();
        }

        private async Task PreviewBackupAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var gameId = game.PlayniteId;
            ApplyOnUi(() => BackupPreview = new BackupPreviewDto
            {
                PlayniteId = gameId,
                GameName = game.Name,
                State = "Loading",
                Summary = "正在扫描本次备份范围；不会创建归档。"
            });
            try
            {
                var result = await plugin.RequestAsync<BackupPreviewDto>(
                    MessageTypes.PreviewBackup,
                    new BackupRequestDto { PlayniteIds = { gameId }, Force = true, Reason = "Preview" },
                    TimeSpan.FromMinutes(15));
                if (!IsSelectedGame(gameId)) return;
                ApplyOnUi(() => BackupPreview = result ?? new BackupPreviewDto
                {
                    PlayniteId = gameId,
                    GameName = game.Name,
                    State = "Error",
                    Summary = "预览没有返回有效摘要，未创建归档。"
                });
                StatusMessage = result?.Summary ?? "预览没有返回有效摘要，未创建归档。";
            }
            catch
            {
                if (IsSelectedGame(gameId))
                {
                    ApplyOnUi(() => BackupPreview = new BackupPreviewDto
                    {
                        PlayniteId = gameId,
                        GameName = game.Name,
                        State = "Error",
                        Summary = "备份范围预览失败，未创建归档。"
                    });
                }
                throw;
            }
        }

        private async Task ImportGameToolAsync(GameToolType type)
        {
            var dialog=new OpenFileDialog
            {
                Title=type==GameToolType.CheatTable?"导入 Cheat Table":"导入修改器（EXE 或 ZIP）",
                Filter=type==GameToolType.CheatTable?"Cheat Engine Table (*.ct)|*.ct|所有文件 (*.*)|*.*":"修改器 (*.exe;*.zip)|*.exe;*.zip|所有文件 (*.*)|*.*",
                Multiselect=false,CheckFileExists=true
            };
            if(dialog.ShowDialog()!=true)return;
            await PrepareGameToolImportAsync(dialog.FileName,type);
        }

        public void ImportDroppedGameTool(string? path)
        {
            if (SelectedGame == null)
            {
                StatusMessage = "请先选择游戏，再拖入工具文件。";
                return;
            }
            Run(() => ImportDroppedGameToolCoreAsync(path));
        }

        private async Task ImportDroppedGameToolCoreAsync(string? path)
        {
            var source = path ?? string.Empty;
            if (string.IsNullOrWhiteSpace(source))
            {
                StatusMessage = "拖入的文件路径为空。";
                return;
            }
            if (Directory.Exists(source))
            {
                await PrepareGameToolImportAsync(source, GameToolType.Trainer).ConfigureAwait(false);
                return;
            }
            var extension = Path.GetExtension(source).ToLowerInvariant();
            switch (extension)
            {
                case ".ct":
                    await PrepareGameToolImportAsync(source, GameToolType.CheatTable).ConfigureAwait(false);
                    break;
                case ".lnk":
                case ".bat":
                case ".cmd":
                case ".ps1":
                    await ExecuteGameToolImportAsync(source, GameToolType.CustomExecutable, Path.GetFileName(source), false).ConfigureAwait(false);
                    break;
                case ".exe":
                    var asTrainer = await plugin.ConfirmAsync(
                        "拖入的 EXE",
                        "这是一个修改器，还是普通启动项？\n\n修改器会在游戏启动时按策略运行；普通启动项属于自定义工具，需要额外分类。",
                        "修改器",
                        "普通启动项",
                        false).ConfigureAwait(false);
                    if (asTrainer)
                        await PrepareGameToolImportAsync(source, GameToolType.Trainer).ConfigureAwait(false);
                    else
                        await ExecuteGameToolImportAsync(source, GameToolType.CustomExecutable, Path.GetFileName(source), false).ConfigureAwait(false);
                    break;
                case ".zip":
                    await PrepareGameToolImportAsync(source, GameToolType.Trainer).ConfigureAwait(false);
                    break;
                default:
                    StatusMessage = "拖入的文件类型不支持；请使用 EXE、CT、LNK、BAT、CMD、PS1、ZIP 或目录。";
                    break;
            }
        }

        private async Task ImportGameToolFolderAsync()
        {
            var folder=plugin.PlayniteApi.Dialogs.SelectFolder();
            if(string.IsNullOrWhiteSpace(folder))return;
            await PrepareGameToolImportAsync(folder,GameToolType.Trainer);
        }

        private async Task ImportCustomLaunchItemAsync()
        {
            var dialog=new OpenFileDialog
            {
                Title="添加自定义启动项",
                Filter="可执行文件 (*.exe)|*.exe|快捷方式 (*.lnk)|*.lnk|脚本 (*.bat;*.cmd;*.ps1)|*.bat;*.cmd;*.ps1|所有文件 (*.*)|*.*",
                Multiselect=false,CheckFileExists=true
            };
            if(dialog.ShowDialog()!=true)return;
            await ExecuteGameToolImportAsync(dialog.FileName,GameToolType.CustomExecutable,Path.GetFileName(dialog.FileName),false);
        }

        private async Task PrepareGameToolImportAsync(string source,GameToolType type)
        {
            var targetGame = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var targetGameId = targetGame.PlayniteId;
            var targetGameName = targetGame.Name;
            var inspection=await plugin.RequestAsync<GameToolImportInspectionDto>(MessageTypes.InspectGameToolImport,
                new InspectGameToolImportRequestDto{SourcePath=source,ToolType=type},TimeSpan.FromMinutes(2));
            if (!IsSelectedGame(targetGameId))
            {
                StatusMessage = $"“{targetGameName}”的导入检测已完成，但当前已切换游戏，请重新导入。";
                return;
            }
            if(inspection.Candidates.Count==1)
            {
                await ExecuteGameToolImportAsync(inspection.SourcePath,type,inspection.Candidates[0].RelativePath,true,targetGameId,targetGameName);
                return;
            }
            ApplyOnUi(() =>
            {
                // RequestAsync completes on an IPC/Worker continuation. ImportEntryCandidates
                // is bound to a WPF CollectionView, so every collection, selection, and status
                // update must be applied through the Playnite dispatcher.
                pendingGameToolImportSource=inspection.SourcePath;
                pendingGameToolImportType=type;
                pendingGameToolImportPlayniteId=targetGameId;
                pendingGameToolImportGameName=targetGameName;
                Replace(ImportEntryCandidates,inspection.Candidates);
                SelectedImportEntryCandidate=ImportEntryCandidates.FirstOrDefault();
                HasPendingGameToolEntrySelection=true;
                StatusMessage=$"检测到 {ImportEntryCandidates.Count} 个可执行文件，请选择主程序";
            });
        }

        private Task ConfirmGameToolImportAsync()
        {
            if(!HasPendingGameToolEntrySelection||SelectedImportEntryCandidate==null)
                throw new InvalidOperationException("请先选择修改器主程序。");
            if (!IsSelectedGame(pendingGameToolImportPlayniteId))
            {
                ClearPendingGameToolImport("当前游戏已切换，本次待确认导入已取消，请重新导入。");
                return Task.CompletedTask;
            }
            return ExecuteGameToolImportAsync(pendingGameToolImportSource,pendingGameToolImportType,SelectedImportEntryCandidate.RelativePath,
                true,pendingGameToolImportPlayniteId,pendingGameToolImportGameName);
        }

        private async Task ExecuteGameToolImportAsync(string source,GameToolType type,string entryFileName,bool copyIntoLibrary=true,
            string? targetGameId=null,string? targetGameName=null)
        {
            var selectedGame = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var requestGameId = string.IsNullOrWhiteSpace(targetGameId) ? selectedGame.PlayniteId : targetGameId!;
            var requestGameName = string.IsNullOrWhiteSpace(targetGameName) ? selectedGame.Name : targetGameName!;
            var imported=await plugin.RequestAsync<GameToolDto>(MessageTypes.ImportGameTool,new ImportGameToolRequestDto
            {
                PlayniteId=requestGameId,ToolType=type,SourcePath=source,EntryFileName=entryFileName,CopyIntoLibrary=copyIntoLibrary
            },TimeSpan.FromMinutes(5));
            var stillSelected = IsSelectedGame(requestGameId);
            ClearPendingGameToolImport();
            if (stillSelected)
            {
                await LoadDetailsAsync();
                ApplyOnUi(() => SelectedGameTool=GameTools.FirstOrDefault(x=>x.ToolId==imported.ToolId)??GameTools.FirstOrDefault());
            }
            var message=type switch
            {
                GameToolType.CheatTable=>"Cheat Table 已导入，自动启动保持关闭",
                GameToolType.CustomExecutable=>"自定义启动项已添加，外部路径引用，不复制文件",
                _=>"修改器已导入，自动启动保持关闭"
            };
            if (!stillSelected)
                message = $"已为“{requestGameName}”完成导入；当前已切换游戏，请回到该游戏查看。";
            ConfirmSuccess(message);
        }

        private void ClearPendingGameToolImport(string statusMessage="已取消本次导入")
        {
            ApplyOnUi(() =>
            {
                pendingGameToolImportSource=string.Empty;
                pendingGameToolImportPlayniteId=string.Empty;
                pendingGameToolImportGameName=string.Empty;
                ImportEntryCandidates.Clear();
                SelectedImportEntryCandidate=null!;
                HasPendingGameToolEntrySelection=false;
                StatusMessage=statusMessage;
            });
        }

        private async Task SaveSelectedGameToolAsync()
        {
            var tool=SelectedGameTool;
            var closeWasUnsafe=tool.CloseOnGameExit&&!tool.CanTrackProcess;
            var adminWasUnsupported=tool.RequiresAdmin&&tool.LaunchKind==GameToolLaunchKind.ShellDocument;
            await plugin.RequestAsync<object>(MessageTypes.UpdateGameTool,CreateGameToolSettingsUpdate(tool));
            await LoadDetailsAsync();
            ConfirmSuccess(closeWasUnsafe
                ? "设置已保存；该类型无法可靠跟踪进程，已自动关闭“随游戏退出关闭”"
                : adminWasUnsupported
                    ? "设置已保存；系统默认程序打开的类型不支持管理员运行"
                    : "游戏工具设置已保存");
        }

        private async Task RelocateSelectedGameToolAsync()
        {
            var tool=SelectedGameTool;
            var dialog=new OpenFileDialog
            {
                Title="重新定位外部启动项",
                Filter="可执行文件 (*.exe)|*.exe|快捷方式 (*.lnk)|*.lnk|脚本 (*.bat;*.cmd;*.ps1)|*.bat;*.cmd;*.ps1|所有文件 (*.*)|*.*",
                Multiselect=false,CheckFileExists=true
            };
            if(dialog.ShowDialog()!=true)return;
            var relocated=await plugin.RequestAsync<GameToolDto>(MessageTypes.RelocateGameTool,
                new RelocateGameToolRequestDto{ToolId=tool.ToolId,SourcePath=dialog.FileName},TimeSpan.FromMinutes(2));
            await LoadDetailsAsync();
            SelectedGameTool=GameTools.FirstOrDefault(x=>x.ToolId==relocated.ToolId)??GameTools.FirstOrDefault();
            ConfirmSuccess("已重新定位外部启动项："+relocated.DisplayName);
        }

        private async Task LaunchSelectedGameToolAsync()
        {
            var selectedTool = SelectedGameTool;
            ApplyOnUi(() => IsLaunchingGameTool = true);
            try
            {
                var result = await plugin.RequestAsync<GameToolLaunchResultDto>(MessageTypes.LaunchGameTool,
                    new GameToolCommandRequestDto { ToolId = selectedTool.ToolId });
                ConfirmSuccess(result.Skipped
                    ? "已有同一路径实例，已跳过启动"
                    : "已启动 " + selectedTool.DisplayName);
            }
            finally
            {
                ApplyOnUi(() => IsLaunchingGameTool = false);
            }
        }

        private async Task OpenSelectedGameToolDirectoryAsync()
        {
            await plugin.RequestAsync<object>(MessageTypes.OpenGameToolDirectory,new GameToolCommandRequestDto{ToolId=SelectedGameTool.ToolId});
        }

        private async Task DeleteSelectedGameToolAsync()
        {
            var name = SelectedGameTool.DisplayName;
            if (!await plugin.ConfirmAsync(
                    "解除修改器绑定",
                    $"确认解除“{name}”与当前游戏的绑定？\n\n本地文件会保留，不会被删除。",
                    "解除绑定",
                    "取消")) return;
            await plugin.RequestAsync<object>(MessageTypes.DeleteGameTool,new GameToolCommandRequestDto{ToolId=SelectedGameTool.ToolId});
            await LoadDetailsAsync();ConfirmSuccess("已解除绑定并保留文件："+name);
        }

        private async Task SyncTrainerCatalogAsync()
        {
            ApplyOnUi(() => IsTrainerCatalogLoading = true);
            try
            {
                var result=await plugin.RequestAsync<TrainerCatalogSyncResultDto>(MessageTypes.SyncTrainerCatalog,new{},TimeSpan.FromMinutes(2));
                ConfirmSuccess(result.Message);
                if(!string.IsNullOrWhiteSpace(TrainerSearchText))await SearchTrainerCatalogAsync();
            }
            finally
            {
                ApplyOnUi(() => IsTrainerCatalogLoading = false);
            }
        }

        private async Task SearchTrainerCatalogAsync()
        {
            ApplyOnUi(() => IsTrainerCatalogLoading = true);
            try
            {
                var query=string.IsNullOrWhiteSpace(TrainerSearchText)?SelectedGame?.Name??string.Empty:TrainerSearchText.Trim();
                var results=await plugin.RequestAsync<TrainerCatalogItemDto[]>(MessageTypes.SearchTrainerCatalog,new TrainerCatalogQueryDto{Query=query,Limit=60},TimeSpan.FromMinutes(2));
                ApplyOnUi(() =>
                {
                    Replace(TrainerCatalogResults,results);
                    SelectedTrainerCatalogItem=TrainerCatalogResults.FirstOrDefault();
                    StatusMessage=results.Length==0?"没有找到匹配的 FLiNG 修改器":"找到 "+results.Length+" 个 FLiNG 结果";
                });
                // A search result is only useful when its downloadable releases are immediately visible.
                // Keep the explicit button for retrying a failed release lookup, but load the first result
                // automatically and load again whenever the user selects another catalogue entry in the view.
                if (results.Length > 0)
                {
                    // The selection event may have queued the same request while IsBusy was still true.
                    // This direct load is already part of the search operation, so consume that queue.
                    pendingTrainerReleaseCatalogId = null;
                    await LoadTrainerReleasesAsync();
                }
            }
            finally
            {
                ApplyOnUi(() => IsTrainerCatalogLoading = false);
            }
        }

        private async Task LoadTrainerReleasesAsync()
        {
            var selected = SelectedTrainerCatalogItem;
            if (selected == null || string.IsNullOrWhiteSpace(selected.CatalogId)) return;
            var catalogId = selected.CatalogId;
            var generation = Interlocked.Read(ref trainerReleaseLoadGeneration);
            trainerReleaseLoadCatalogId = catalogId;
            if (string.Equals(pendingTrainerReleaseCatalogId, catalogId, StringComparison.OrdinalIgnoreCase))
                pendingTrainerReleaseCatalogId = null;
            ApplyOnUi(() => IsTrainerReleasesLoading = true);
            try
            {
                var releases=await plugin.RequestAsync<TrainerReleaseDto[]>(MessageTypes.GetTrainerReleases,
                    new TrainerCatalogQueryDto{CatalogId=catalogId},TimeSpan.FromMinutes(2));
                ApplyOnUi(() =>
                {
                    if (generation != Interlocked.Read(ref trainerReleaseLoadGeneration)
                        || !string.Equals(SelectedTrainerCatalogItem?.CatalogId, catalogId, StringComparison.OrdinalIgnoreCase))
                        return;
                    Replace(TrainerReleases,releases);SelectedTrainerRelease=TrainerReleases.FirstOrDefault();
                    StatusMessage=releases.Length==0?"没有可下载版本":"已加载 "+releases.Length+" 个版本";
                });
            }
            finally
            {
                trainerReleaseLoadCatalogId = null;
                ApplyOnUi(() => IsTrainerReleasesLoading = false);
            }
        }

        private void RequestTrainerReleasesLoad(TrainerCatalogItemDto? requested = null)
        {
            if (requested != null
                && !string.IsNullOrWhiteSpace(requested.CatalogId)
                && !string.Equals(SelectedTrainerCatalogItem?.CatalogId, requested.CatalogId, StringComparison.OrdinalIgnoreCase))
                SelectedTrainerCatalogItem = requested;
            var selected = SelectedTrainerCatalogItem;
            if (selected == null || string.IsNullOrWhiteSpace(selected.CatalogId)) return;
            var catalogId = selected.CatalogId;
            if (IsTrainerReleasesLoading
                && string.Equals(trainerReleaseLoadCatalogId, catalogId, StringComparison.OrdinalIgnoreCase))
                return;
            pendingTrainerReleaseCatalogId = catalogId;
            IsTrainerReleasesLoading = true;
            StartQueuedTrainerReleaseLoad();
        }

        private void StartQueuedTrainerReleaseLoad()
        {
            if (IsBusy || string.IsNullOrWhiteSpace(pendingTrainerReleaseCatalogId)) return;
            if (!string.Equals(SelectedTrainerCatalogItem?.CatalogId, pendingTrainerReleaseCatalogId, StringComparison.OrdinalIgnoreCase))
            {
                pendingTrainerReleaseCatalogId = null;
                IsTrainerReleasesLoading = false;
                return;
            }
            trainerReleaseLoadCatalogId = pendingTrainerReleaseCatalogId;
            pendingTrainerReleaseCatalogId = null;
            Run(LoadTrainerReleasesAsync);
        }

        private async Task DownloadTrainerAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var catalog = SelectedTrainerCatalogItem ?? throw new InvalidOperationException("请先选择 FLiNG 目录项。");
            var release = SelectedTrainerRelease ?? throw new InvalidOperationException("请先选择要下载的版本。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            var catalogId = catalog.CatalogId;
            var releaseId = release.ReleaseId;
            trainerDownloadGameId = gameId;
            trainerDownloadStartedUtc = DateTime.UtcNow;
            trainerDownloadTaskId = null;
            IsTrainerDownloadActive = true;
            IsCancellingTrainerDownload = false;
            TrainerDownloadProgress = 0;
            TrainerDownloadStatus = $"正在准备下载“{release.VersionDisplay}”…";
            TrainerDownloadNextStep = "Worker 会校验来源并安全解压；下载文件不会自动运行。";
            try
            {
                var task=await plugin.RequestAsync<TaskStatusDto>(MessageTypes.DownloadTrainer,new DownloadTrainerRequestDto
                {PlayniteId=gameId,CatalogId=catalogId,ReleaseId=releaseId},TimeSpan.FromMinutes(10));
                ApplyTrainerDownloadResult(task);
                NotifyTaskResults(new[]{task});
                if (task.State == TaskState.Succeeded)
                {
                    if (IsSelectedGame(gameId))
                    {
                        await LoadDetailsAsync();
                        ShowTrainerLibrary=false;
                        StatusMessage = string.IsNullOrWhiteSpace(task.Message)
                            ? "FLiNG 修改器已下载并绑定，自动启动保持关闭"
                            : task.Message;
                    }
                    else
                    {
                        StatusMessage = $"“{gameName}”的 FLiNG 任务已完成；当前已切换游戏，请回到该游戏查看。";
                    }
                }
            }
            catch (OperationCanceledException)
            {
                TrainerDownloadStatus = "下载请求已取消。";
                TrainerDownloadNextStep = "未创建新的工具绑定；可重新选择版本重试。";
                throw;
            }
            catch (NotifiedTaskException)
            {
                throw;
            }
            catch (Exception)
            {
                TrainerDownloadStatus = "下载任务未能完成。";
                TrainerDownloadNextStep = "请刷新版本列表后重试；也可以回到“已绑定工具”页手动导入可信文件。";
                throw;
            }
            finally
            {
                if (string.Equals(trainerDownloadGameId, gameId, StringComparison.OrdinalIgnoreCase))
                {
                    IsTrainerDownloadActive = false;
                    trainerDownloadTaskId = null;
                    RaiseCommandStates();
                }
            }
        }

        private async Task CancelTrainerDownloadAsync()
        {
            var taskId = trainerDownloadTaskId;
            if (!IsTrainerDownloadActive || string.IsNullOrWhiteSpace(taskId) || IsCancellingTrainerDownload) return;
            if (!await plugin.ConfirmAsync(
                "取消修改器下载",
                "取消后 Worker 会在当前安全边界清理临时文件；不会运行或绑定未完成的下载内容。",
                "取消下载",
                "继续下载",
                true).ConfigureAwait(true)) return;
            try
            {
                IsCancellingTrainerDownload = true;
                await plugin.EnsureWorkerAsync();
                var response = await plugin.RequestAsync<CancelTaskResultDto>(MessageTypes.CancelTask,
                    new CancelTaskRequestDto { TaskId = taskId! });
                TrainerDownloadStatus = response.Cancelled ? "已发送取消请求，正在等待 Worker 收尾。" : "下载任务已经结束或无法取消。";
                TrainerDownloadNextStep = response.Cancelled
                    ? "临时下载内容不会创建新的工具绑定；稍后可重新选择版本。"
                    : "请查看任务中心中的最终状态。";
                if (!response.Cancelled) IsTrainerDownloadActive = false;
            }
            catch (OperationCanceledException)
            {
                TrainerDownloadStatus = "取消请求已取消。";
                TrainerDownloadNextStep = "原下载任务仍由 Worker 管理，请查看任务中心。";
            }
            catch (Exception ex)
            {
                TrainerDownloadStatus = "取消请求失败。";
                TrainerDownloadNextStep = "请在任务中心选择该下载任务并重试取消；原下载文件不会被自动运行。";
                StatusMessage = ex.Message;
            }
            finally
            {
                IsCancellingTrainerDownload = false;
            }
        }

        private void ApplyTrainerDownloadTaskUpdate(TaskStatusDto task)
        {
            if (!IsTrainerDownloadActive
                || !string.Equals(task.TaskType, "TrainerDownload", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(trainerDownloadGameId)
                || !string.Equals(task.GameId, trainerDownloadGameId, StringComparison.OrdinalIgnoreCase)
                || task.CreatedUtc < trainerDownloadStartedUtc.AddSeconds(-2)) return;

            trainerDownloadTaskId = task.TaskId;
            TrainerDownloadProgress = task.ProgressPercent;
            if (task.State == TaskState.Queued)
            {
                TrainerDownloadStatus = "下载任务已排队。";
                TrainerDownloadNextStep = "等待 Worker 获取任务；下载文件不会自动运行。";
            }
            else if (task.State == TaskState.Running)
            {
                TrainerDownloadStatus = string.IsNullOrWhiteSpace(task.Message)
                    ? $"正在下载（{task.ProgressPercent}%）…"
                    : $"{task.Message}（{task.ProgressPercent}%）";
                TrainerDownloadNextStep = "可取消当前任务；Worker 会在安全边界清理临时文件。";
            }
            else
            {
                ApplyTrainerDownloadResult(task);
            }
            RaiseCommandStates();
        }

        private void ApplyTrainerDownloadResult(TaskStatusDto task)
        {
            TrainerDownloadProgress = task.ProgressPercent;
            switch (task.State)
            {
                case TaskState.Succeeded when (task.Message ?? string.Empty).IndexOf("无需重复下载", StringComparison.Ordinal) >= 0:
                    TrainerDownloadStatus = "该版本已经绑定，无需重复下载。";
                    TrainerDownloadNextStep = "可以在“已绑定工具”页查看当前版本；不会重复创建绑定。";
                    break;
                case TaskState.Succeeded:
                    var successMessage = task.Message ?? string.Empty;
                    TrainerDownloadStatus = string.IsNullOrWhiteSpace(successMessage) ? "FLiNG 修改器已下载并绑定。" : successMessage;
                    TrainerDownloadNextStep = "已创建当前游戏的工具绑定，自动启动保持关闭；可到“已绑定工具”页查看。";
                    break;
                case TaskState.Cancelled:
                    TrainerDownloadStatus = "下载已取消。";
                    TrainerDownloadNextStep = "未完成的下载不会创建新的工具绑定；可重新选择版本重试。";
                    break;
                case TaskState.Failed:
                    TrainerDownloadStatus = string.IsNullOrWhiteSpace(task.ErrorMessage) ? "下载失败。" : task.ErrorMessage;
                    TrainerDownloadNextStep = task.ErrorCode switch
                    {
                        "FLING_DOWNLOAD_FORBIDDEN" => "站点拒绝了请求；请刷新目录或稍后重试，必要时使用手动导入。",
                        "FLING_DOWNLOAD_INVALID" => "下载内容未通过格式校验，已拒绝绑定；请换一个版本或手动导入可信文件。",
                        "FLING_RELEASE_PARSE_FAILED" => "版本信息读取失败；请刷新目录后重新选择版本。",
                        _ => "请刷新版本列表后重试；必要时查看任务中心的错误详情。"
                    };
                    break;
                default:
                    TrainerDownloadStatus = task.Message;
                    TrainerDownloadNextStep = "请等待任务完成；下载文件不会自动运行。";
                    break;
            }
        }

        private async Task BackupAllAsync()
        {
            // BackupAll creates a durable Worker task and returns immediately. The full-library
            // scan continues after this pipe request completes and resumes from SQLite after a
            // Worker restart; the task center and terminal notification carry the real outcome.
            var submitted = await plugin.RequestAsync<TaskStatusDto[]>(MessageTypes.BackupAll, new BackupRequestDto { Force = true, Reason = "ManualAll" }, TimeSpan.FromSeconds(30));
            await RefreshCoreAsync(false);
            var job = submitted.FirstOrDefault(x => string.Equals(x.TaskType, "BackupAll", StringComparison.OrdinalIgnoreCase));
            ConfirmSuccess(job == null
                ? "整库备份请求已提交；请在任务中心查看状态"
                : $"已建立整库备份任务：{job.StateDisplay}，进度见任务中心");
        }

        private async Task DetectPathsAsync()
        {
            var id = SelectedGame.PlayniteId;
            var scan = await plugin.RequestAsync<SaveCandidateScanDto>(MessageTypes.ScanSaveCandidates, new DetectionRequestDto { PlayniteId = id }, TimeSpan.FromMinutes(20));
            if (!IsSelectedGame(id)) return;
            await ReloadAfterCandidateChangeAsync(id,
                $"扫描命中 {scan.HitCount} 个路径，本次新增 {scan.NewCount} 个，当前待确认 {scan.PendingCount} 个");
        }

        private async Task ValidateAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            await plugin.RequestAsync<object>(MessageTypes.ValidateGame, new ValidateGameRequestDto { PlayniteId = gameId });
            await RefreshCoreAsync(false);
            ConfirmSuccess($"{gameName} 的存档校验已完成");
        }

        private async Task ValidateRestoreReadinessAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            var selectedId = SelectedBackup?.BackupId ?? throw new InvalidOperationException("请先选择备份版本。");
            BeginRestoreReadinessCheck();
            try
            {
                var result = await plugin.RequestAsync<RestoreReadinessDto>(MessageTypes.ValidateRestoreReadiness,
                    new RestoreReadinessRequestDto { PlayniteId = gameId, BackupId = selectedId },
                    TimeSpan.FromMinutes(15));
                if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(gameId))
                    await LoadDetailsAsync(true);
                CompleteRestoreReadinessCheck();
                ConfirmSuccess($"{gameName} / {selectedId}：{result.StatusDisplay}。{result.Summary}");
            }
            catch (Exception ex)
            {
                CompleteRestoreReadinessCheck(ex.Message);
                throw;
            }
        }

        private async Task SavePolicyAsync()
        {
            var selected = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var playniteId = selected.PlayniteId;
            var gameName = selected.Name;
            var policy = GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.ClonePolicy(selected.Policy);
            await plugin.RequestAsync<object>(MessageTypes.UpdateGamePolicy, new GamePolicyUpdateDto { PlayniteId = playniteId, Policy = policy });
            if (IsSelectedGame(playniteId))
            {
                SelectedGame.HasExplicitBackupPolicy = true;
                UpdateSelectedGamePolicyBaseline(SelectedGame, policy);
            }
            ConfirmSuccess($"已保存 {gameName} 的游戏策略");
        }

        private void CreatePolicyTemplate()
        {
            var selected = SelectedPolicyTemplate;
            var source = selected?.Policy ?? SelectedGame?.Policy ?? new BackupPolicyDto();
            var name = selected == null || string.IsNullOrWhiteSpace(selected.Name)
                ? "新策略模板"
                : selected.Name + "（副本）";
            SelectedPolicyTemplate = null!;
            PolicyTemplateDraft = new BackupPolicyTemplateDto
            {
                Name = name,
                Policy = GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.ClonePolicy(source)
            };
            PolicyTemplateNameDraft = PolicyTemplateDraft.Name;
            OnPropertyChanged(nameof(PolicyTemplateDraft));
            OnPropertyChanged(nameof(CanEditPolicyTemplate));
            RaiseCommandStates();
        }

        private async Task LoadPolicyTemplatesAsync()
        {
            var templates = await plugin.RequestAsync<BackupPolicyTemplateDto[]>(MessageTypes.ListPolicyTemplates, new { });
            var selectedId = SelectedPolicyTemplate?.TemplateId;
            ApplyOnUi(() =>
            {
                PolicyTemplates.ReplaceAll(templates ?? Array.Empty<BackupPolicyTemplateDto>(),
                    (left, right) => string.Equals(left.TemplateId, right.TemplateId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(left.Name, right.Name, StringComparison.Ordinal)
                        && left.IsBuiltIn == right.IsBuiltIn);
                policyTemplatesLoaded = true;
                SelectedPolicyTemplate = PolicyTemplates.FirstOrDefault(x => string.Equals(x.TemplateId, selectedId, StringComparison.OrdinalIgnoreCase))
                    ?? PolicyTemplates.FirstOrDefault();
            });
        }

        private async Task SavePolicyTemplateAsync()
        {
            var draft = GameSaveCenter.Core.Services.BackupPolicyTemplateCatalog.Clone(PolicyTemplateDraft);
            draft.Name = PolicyTemplateNameDraft.Trim();
            var saved = await plugin.RequestAsync<BackupPolicyTemplateDto>(MessageTypes.SavePolicyTemplate,
                new PolicyTemplateSaveDto { Template = draft });
            policyTemplatesLoaded = false;
            await LoadPolicyTemplatesAsync();
            SelectedPolicyTemplate = PolicyTemplates.FirstOrDefault(x => string.Equals(x.TemplateId, saved.TemplateId, StringComparison.OrdinalIgnoreCase));
            ConfirmSuccess($"已保存策略模板“{saved.Name}”");
        }

        private async Task ApplyPolicyTemplateAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var template = SelectedPolicyTemplate ?? throw new InvalidOperationException("请先选择策略模板。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            var templateId = template.TemplateId;
            var templateName = template.Name;
            await plugin.RequestAsync<object>(MessageTypes.ApplyPolicyTemplate,
                new ApplyPolicyTemplateDto { PlayniteId = gameId, TemplateId = templateId });
            await RefreshDashboardAsync(false, false);
            ConfirmSuccess($"已将策略模板“{templateName}”复制到 {gameName}；后续修改模板不会影响该游戏");
        }

        private async Task ApplyPolicyTemplateBatchAsync()
        {
            var template = SelectedPolicyTemplate ?? throw new InvalidOperationException("请先选择策略模板。");
            var selected = PolicyTemplateBatchPreview.Select(PolicyTemplateBatchTargets);
            if (selected.Count == 0)
            {
                StatusMessage = "请先明确勾选至少一个目标游戏；筛选不会自动选择全部游戏。";
                return;
            }
            if (selected.Count > PolicyTemplateBatchPreview.MaxTargetCount)
            {
                StatusMessage = $"当前选择超过单次最多 {PolicyTemplateBatchPreview.MaxTargetCount} 个目标，请先减少选择。";
                return;
            }

            var confirmed = await plugin.ConfirmAsync(
                "确认批量应用策略模板",
                PolicyTemplateBatchPreview.BuildConfirmation(template.Name, PolicyTemplateBatchTargets),
                "确认应用",
                "取消").ConfigureAwait(true);
            if (!confirmed)
            {
                StatusMessage = "已取消批量应用策略模板；目标选择和草稿保持不变。";
                return;
            }

            var result = await plugin.RequestAsync<ApplyPolicyTemplateBatchResultDto>(
                MessageTypes.ApplyPolicyTemplateBatch,
                new ApplyPolicyTemplateBatchDto
                {
                    TemplateId = template.TemplateId,
                    PlayniteIds = selected.Select(target => target.PlayniteId).ToList()
                });
            PolicyTemplateBatchResults.Clear();
            foreach (var item in result?.Items ?? new List<PolicyTemplateBatchApplyItemDto>())
                PolicyTemplateBatchResults.Add(item);
            OnPropertyChanged(nameof(HasPolicyTemplateBatchResults));
            foreach (var item in result?.Items?.Where(item => item.Applied) ?? Enumerable.Empty<PolicyTemplateBatchApplyItemDto>())
            {
                var target = PolicyTemplateBatchTargets.FirstOrDefault(candidate => string.Equals(candidate.PlayniteId, item.PlayniteId, StringComparison.OrdinalIgnoreCase));
                if (target != null) target.IsSelected = false;
            }

            if (result == null)
            {
                StatusMessage = "批量应用没有返回结果，请保留当前选择后重试。";
                return;
            }
            if (result.FailedCount == 0)
                ConfirmSuccess($"已将策略模板“{template.Name}”应用到 {result.AppliedCount} 个游戏。排除项未改动。");
            else
                StatusMessage = $"策略模板已应用 {result.AppliedCount} 个，{result.FailedCount} 个失败；失败项可在下方逐项重试。";
            await RefreshDashboardAsync(false, false);
        }

        private async Task RetryPolicyTemplateBatchItemAsync(PolicyTemplateBatchApplyItemDto item)
        {
            var template = SelectedPolicyTemplate ?? throw new InvalidOperationException("当前没有可重试的策略模板。");
            if (!item.CanRetry || !string.Equals(item.TemplateId, template.TemplateId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("该失败项已经不属于当前选中的策略模板。");

            var result = await plugin.RequestAsync<ApplyPolicyTemplateBatchResultDto>(
                MessageTypes.ApplyPolicyTemplateBatch,
                new ApplyPolicyTemplateBatchDto
                {
                    TemplateId = template.TemplateId,
                    PlayniteIds = new List<string> { item.PlayniteId }
                });
            var replacement = result?.Items?.FirstOrDefault() ?? new PolicyTemplateBatchApplyItemDto
            {
                TemplateId = template.TemplateId,
                PlayniteId = item.PlayniteId,
                GameName = item.GameName,
                Error = "重试没有返回结果。"
            };
            var index = PolicyTemplateBatchResults.IndexOf(item);
            if (index >= 0) PolicyTemplateBatchResults[index] = replacement;
            if (replacement.Applied)
            {
                var target = PolicyTemplateBatchTargets.FirstOrDefault(candidate => string.Equals(candidate.PlayniteId, replacement.PlayniteId, StringComparison.OrdinalIgnoreCase));
                if (target != null) target.IsSelected = false;
                StatusMessage = $"已重试并应用 {replacement.GameName} 的策略模板。";
            }
            else
                StatusMessage = $"{replacement.GameName} 重试仍失败；可以稍后再次重试。";
            await RefreshDashboardAsync(false, false);
        }

        private async Task DeletePolicyTemplateAsync()
        {
            var name = PolicyTemplateDraft.Name;
            await plugin.RequestAsync<object>(MessageTypes.DeletePolicyTemplate,
                new PolicyTemplateDeleteDto { TemplateId = PolicyTemplateDraft.TemplateId });
            policyTemplatesLoaded = false;
            await LoadPolicyTemplatesAsync();
            ConfirmSuccess($"已删除自定义策略模板“{name}”");
        }

        private async Task UpdateBackupMetadataAsync()
        {
            var gameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            var backupId = SelectedBackup?.BackupId ?? throw new InvalidOperationException("请先选择备份版本。");
            var comment = BackupComment;
            // The currently pinned version allows note changes, not changing its lock state.
            bool? locked = CanEditSelectedBackupLock ? LockSelectedBackup : (bool?)null;
            await plugin.RequestAsync<object>(MessageTypes.UpdateBackupMetadata, new BackupMetadataUpdateDto { PlayniteId = gameId, BackupId = backupId, Comment = comment, Locked = locked });
            if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(gameId))
            {
                if (string.Equals(SelectedBackup?.BackupId, backupId, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(BackupComment, comment, StringComparison.Ordinal)) backupCommentDirty = false;
                    if (!locked.HasValue || LockSelectedBackup == locked.Value) backupLockDirty = false;
                }
                ApplyOnUi(ResetBackupHistorySearch);
                await LoadDetailsAsync();
            }
            ConfirmSuccess("备份备注与锁定状态已保存");
        }

        private void CancelBackupMetadataEdit()
        {
            if (SelectedBackup == null || !HasBackupMetadataChanges) return;

            // Cancellation is a local draft rollback. It must not invoke Worker IPC or alter
            // the archive file/metadata on disk.
            SyncBackupEditor(SelectedBackup, preserveDirtyFields: false);
            OnPropertyChanged(nameof(HasBackupMetadataChanges));
            RaiseCommandStates();
            StatusMessage = "已取消版本备注修改，恢复为原值。";
        }

        private async Task CompareBackupAsync()
        {
            if (!TryGetComparisonSelection(out var leftBackup, out var rightBackup, out var selectionMessage))
            {
                ClearBackupComparison();
                DiffSummary = selectionMessage;
                DiffComparedSummary = selectionMessage;
                return;
            }

            var gameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            var leftBackupId = leftBackup.BackupId;
            var rightBackupId = rightBackup.BackupId;
            if (!await VerifyPinnedHistoryComparisonAsync(gameId, leftBackupId, rightBackupId)) return;
            var comparedSummary = BuildComparisonSummary(leftBackup, rightBackup);
            var diff = await plugin.RequestAsync<BackupDiffDto>(MessageTypes.CompareBackups,
                new BackupCompareRequestDto { PlayniteId = gameId, LeftBackupId = leftBackupId, RightBackupId = rightBackupId });
            if (CurrentWorkspace != WorkspaceKind.Saves
                || !IsSelectedGame(gameId)
                || !IsSameBackup(CompareLeftBackup, leftBackupId)
                || !IsSameBackup(CompareRightBackup, rightBackupId)) return;
            LastBackupDiff = diff;
            DiffSummary = diff.Summary;
            DiffComparedSummary = comparedSummary;
        }

        private async Task SwapAndCompareBackupAsync()
        {
            if (!CanCompareSelectedBackups) return;
            var left = CompareLeftBackup;
            var right = CompareRightBackup;
            suppressComparisonSelectionRefresh = true;
            try
            {
                CompareLeftBackup = right;
                CompareRightBackup = left;
            }
            finally
            {
                suppressComparisonSelectionRefresh = false;
            }
            OnComparisonSelectionChanged();
            await CompareBackupAsync();
        }

        private void SetDefaultComparisonSelection(BackupVersionDto? selected)
        {
            var index = selected == null ? -1 : Backups.IndexOf(selected);
            var previous = index >= 0 && index + 1 < Backups.Count ? Backups[index + 1] : null;
            suppressComparisonSelectionRefresh = true;
            try
            {
                CompareLeftBackup = previous;
                CompareRightBackup = selected;
            }
            finally
            {
                suppressComparisonSelectionRefresh = false;
            }
            OnComparisonSelectionChanged();
        }

        private void OnComparisonSelectionChanged()
        {
            if (suppressComparisonSelectionRefresh) return;
            if (LastBackupDiff != null) ClearBackupComparison();
            CompareSelectionSummary = BuildComparisonSelectionSummary(CompareLeftBackup, CompareRightBackup);
            OnPropertyChanged(nameof(CompareSelectionSummaryFullDisplay));
            OnPropertyChanged(nameof(PinnedHistoryComparisonSummary));
            OnPropertyChanged(nameof(DiffComparedSummaryFullDisplay));
            OnPropertyChanged(nameof(CanCompareSelectedBackups));
            RaiseCommandStates();
        }

        private bool TryGetComparisonSelection(out BackupVersionDto left, out BackupVersionDto right, out string message)
        {
            left = CompareLeftBackup!;
            right = CompareRightBackup!;
            if (left == null || right == null)
            {
                message = "请选择 A、B 两个版本后再比较。";
                return false;
            }
            if (string.IsNullOrWhiteSpace(left.BackupId) || string.IsNullOrWhiteSpace(right.BackupId))
            {
                message = "版本缺少稳定 ID，不能发起比较。";
                return false;
            }
            if (string.Equals(left.BackupId, right.BackupId, StringComparison.OrdinalIgnoreCase))
            {
                message = "A、B 不能选择同一版本；不会发起比较或恢复。";
                return false;
            }
            message = string.Empty;
            return true;
        }

        private static bool IsValidComparisonSelection(BackupVersionDto? left, BackupVersionDto? right)
            => left != null
                && right != null
                && !string.IsNullOrWhiteSpace(left.BackupId)
                && !string.IsNullOrWhiteSpace(right.BackupId)
                && !string.Equals(left.BackupId, right.BackupId, StringComparison.OrdinalIgnoreCase);

        private static bool IsSameBackup(BackupVersionDto? backup, string backupId)
            => backup != null && string.Equals(backup.BackupId, backupId, StringComparison.OrdinalIgnoreCase);

        private bool IsBackupInCurrentCollection(BackupVersionDto? backup)
            => backup != null && Backups.Any(item => IsSameBackup(item, backup.BackupId));

        internal static string BuildComparisonSummary(BackupVersionDto left, BackupVersionDto right)
            => $"比较方向：A（{left.CreatedRelativeDisplay} · {left.BackupId}） → B（{right.CreatedRelativeDisplay} · {right.BackupId}）";

        internal static string BuildComparisonSummaryFull(BackupVersionDto? left, BackupVersionDto? right)
            => left == null || right == null
                ? "尚未选择可比较的版本。"
                : $"比较方向：A（{left.CreatedFullDisplay} · {left.BackupId}） → B（{right.CreatedFullDisplay} · {right.BackupId}）";

        internal static string BuildComparisonSelectionSummary(BackupVersionDto? left, BackupVersionDto? right)
        {
            if (left == null || right == null) return "请选择两个不同版本。A 为基准版本，B 为对照版本；新增属于 B，删除属于 A。";
            if (string.Equals(left.BackupId, right.BackupId, StringComparison.OrdinalIgnoreCase)) return "A、B 当前是同一版本；请选择不同版本，不会发起比较或恢复。";
            return $"A：{left.ComparisonRelativeDisplay} → B：{right.ComparisonRelativeDisplay}；新增属于 B，删除属于 A。";
        }

        internal static string BuildComparisonSelectionSummaryFull(BackupVersionDto? left, BackupVersionDto? right)
        {
            if (left == null || right == null) return "请选择两个不同版本。A 为基准版本，B 为对照版本；新增属于 B，删除属于 A。";
            if (string.Equals(left.BackupId, right.BackupId, StringComparison.OrdinalIgnoreCase)) return "A、B 当前是同一版本；请选择不同版本，不会发起比较或恢复。";
            return $"A：{left.ComparisonFullDisplay} → B：{right.ComparisonFullDisplay}；新增属于 B，删除属于 A。";
        }

        private void LoadMoreDiffPaths()
        {
            if (!DiffPathHasMore) return;
            diffPathVisibleLimit += BackupDiffDirectory.PageSize;
            if (DiffByDirectory)
            {
                foreach (var directory in diffDirectories.Skip(VisibleDiffDirectories.Count).Take(BackupDiffDirectory.PageSize))
                    VisibleDiffDirectories.Add(directory);
                DiffPathHasMore = VisibleDiffDirectories.Count < diffDirectories.Count;
            }
            else
            {
                RefreshDiffPathResults();
            }
            RaiseCommandStates();
        }

        private void ClearDiffPathFilters()
        {
            diffPathVisibleLimit = 120;
            DiffPathSearchText = string.Empty;
            DiffPathKindFilter = "全部";
        }

        private void RefreshDiffPathResults()
        {
            var projection = BackupDiffPathFilter.Apply(LastBackupDiff, DiffPathSearchText, DiffPathKindFilter, diffPathVisibleLimit);
            if (DiffByDirectory)
            {
                diffDirectories = projection.GroupByDirectory();
                VisibleDiffDirectories.ReplaceAll(diffDirectories.Take(diffPathVisibleLimit));
            }
            else
            {
                diffDirectories = Array.Empty<BackupDiffDirectory>();
                VisibleDiffDirectories.ReplaceAll(diffDirectories);
                DiffAddedPaths.ReplaceAll(projection.VisibleAdded);
                DiffModifiedPaths.ReplaceAll(projection.VisibleModified);
                DiffRemovedPaths.ReplaceAll(projection.VisibleRemoved);
            }
            DiffAddedMatchCount = projection.Added.Count;
            DiffModifiedMatchCount = projection.Modified.Count;
            DiffRemovedMatchCount = projection.Removed.Count;
            DiffPathVisibleCount = projection.VisibleCount;
            DiffPathHasMore = DiffByDirectory
                ? VisibleDiffDirectories.Count < diffDirectories.Count
                : projection.HasMore;
            var totalMatches = projection.MatchCount;
            var filterDescription = string.IsNullOrWhiteSpace(DiffPathSearchText) ? "全部路径" : $"路径包含“{DiffPathSearchText.Trim()}”";
            if (!string.Equals(DiffPathKindFilter, "全部", StringComparison.Ordinal)) filterDescription += $" · 类型：{DiffPathKindFilter}";
            DiffPathFilterSummary = LastBackupDiff == null
                ? "比较两个版本后，可按类型和路径筛选。"
                : DiffByDirectory
                    ? $"{filterDescription}：在本次比较返回的路径中匹配 {totalMatches} 条，共 {diffDirectories.Count} 个目录。目录计数包含匹配但尚未展开或加载的文件。"
                    : $"{filterDescription}：匹配 {totalMatches} 条，当前显示 {DiffPathVisibleCount} 条" + (DiffPathHasMore ? "，还可加载更多。" : "。");
            DiffUnknownSummary = LastBackupDiff == null
                ? "差异质量和未变化数量会在比较后单独显示。"
                : string.Equals(LastBackupDiff.ComparisonQuality, "Exact", StringComparison.OrdinalIgnoreCase)
                    ? $"差异质量：精确比较；零变化：{LastBackupDiff.UnchangedCount} 条（不混入路径差异列表）。"
                    : $"未知差异：{LastBackupDiff.ComparisonQualityDisplay}；零变化：{LastBackupDiff.UnchangedCount} 条（不混入路径差异列表）。";
        }

        private void ClearBackupComparison()
        {
            LastBackupDiff = null;
            DiffSummary = "选择两个版本后，比较结果会显示在这里。";
            DiffComparedSummary = "尚未选择可比较的版本。";
        }

        // Maintenance does not load the history page's Backups collection, and
        // asking the Worker for an actual empty preview is valid and read-only.
        internal bool CanRequestRetentionPreview()
            => !IsBusy && !string.IsNullOrWhiteSpace(SelectedGame?.PlayniteId)
                && (CurrentWorkspace == WorkspaceKind.Maintenance
                    || (CurrentWorkspace == WorkspaceKind.Saves && Backups.Count > 0));

        internal bool CanPublishRetentionPreview(WorkspaceKind requestedWorkspace, string gameId)
            => !string.IsNullOrWhiteSpace(gameId)
                && (requestedWorkspace == WorkspaceKind.Saves || requestedWorkspace == WorkspaceKind.Maintenance)
                && CurrentWorkspace == requestedWorkspace
                && IsSelectedGame(gameId);

        private async Task PreviewRetentionAsync()
        {
            var requestedWorkspace = CurrentWorkspace;
            var gameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            if (!CanPublishRetentionPreview(requestedWorkspace, gameId)) return;
            var preview = await plugin.RequestAsync<RetentionPreviewDto>(MessageTypes.PreviewRetention, new GameQueryDto { PlayniteId = gameId });
            if (!CanPublishRetentionPreview(requestedWorkspace, gameId)) return;
            retentionPreviewGameId = gameId;
            LastRetentionPreview = preview;
            RetentionSummary = preview.Summary;
            NotifyV3SavePolicyRetention();
        }

        private async Task RejectCandidateAsync()
        {
            await ChangeCandidateStatusAsync(MessageTypes.RejectSavePath, "已忽略该存档路径候选，可在已忽略列表撤销。");
        }

        internal static string BuildRestoreConfirmation(string gameName, BackupVersionDto backup)
        {
            var backupCreatedRelative = backup.CreatedRelativeDisplay;
            var backupCreatedFull = backup.CreatedFullDisplay;
            var backupType = backup.BackupTypeDisplay;
            var backupSource = backup.SourceDisplay;
            var backupOperatingSystem = backup.OperatingSystemDisplay;
            var backupLockState = backup.LockStateDisplay;
            var readinessStatus = backup.RestoreReadinessStatusDisplay;
            var readinessSummary = backup.RestoreReadinessSummaryDisplay;
            return $"游戏：{gameName}\n版本：{backupCreatedRelative}（{backupCreatedFull}） · {backupType}\n来源：{backupSource} · {backupOperatingSystem}\n状态：{backupLockState} · 可恢复性：{readinessStatus}\n{readinessSummary}\n\n恢复前会先创建并锁定当前存档的 PreRestore 快照；若现有版本与当前存档一致，只有核验并确认锁定后才可复用。请确认游戏、启动器和 MOD 管理器均已关闭。\n\n继续恢复选中的历史版本？";
        }

        private async Task RestoreAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var backup = SelectedBackup ?? throw new InvalidOperationException("请先选择备份版本。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            var backupId = backup.BackupId;
            var confirmation = BuildRestoreConfirmation(gameName, backup);
            RestoreConfirmationPreviewDto? preview = null;
            try
            {
                preview = await plugin.RequestAsync<RestoreConfirmationPreviewDto>(MessageTypes.RestoreConfirmationPreview,
                    new RestoreConfirmationPreviewQueryDto { PlayniteId = gameId, BackupId = backupId },
                    TimeSpan.FromSeconds(25));
            }
            catch (Exception error)
            {
                Logger.Debug(error, "Read-only restore confirmation preview is unavailable.");
            }
            if (!RestoreConfirmationGuard.IsCurrent(gameId, backupId, SelectedGame?.PlayniteId, SelectedBackup?.BackupId))
            {
                StatusMessage = "预览期间游戏或版本已变化，请重新检查当前版本。";
                return;
            }
            if (!await plugin.ConfirmAsync(
                    "GameSaveCenter 安全恢复",
                    confirmation,
                    "开始安全恢复",
                    "取消",
                    isDangerous: true,
                    restoreDetails: new RestoreConfirmationDetails(gameName, backup, preview))) return;
            if (!RestoreConfirmationGuard.IsCurrent(
                    gameId,
                    backupId,
                    SelectedGame?.PlayniteId,
                    SelectedBackup?.BackupId))
            {
                ResetRestoreWorkflow();
                StatusMessage = "确认期间游戏或版本已变化，未执行旧确认；请重新检查并确认当前版本。";
                return;
            }
            BeginRestoreExecution();
            var restoreRequestId = restoreExecutionRequestId;
            TaskStatusDto? task = null;
            try
            {
                task = await plugin.RequestAsync<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
                {
                    PlayniteId = gameId,
                    BackupId = backupId,
                    RequestId = restoreRequestId,
                    ConfirmedCurrentSnapshot = true,
                    ConfirmedGameClosed = true,
                    UserComment = "Playnite restore wizard"
                }, TimeSpan.FromMinutes(30));
                if (restoreExecutionRequestId == restoreRequestId) CompleteRestoreExecution(task);
                await RefreshCoreAsync(false);
                NotifyTaskResults(new[] { task });
            }
            catch (Exception ex)
            {
                if (task == null && restoreExecutionRequestId == restoreRequestId)
                {
                    if (restoreTask?.State == TaskState.Cancelled || restoreTask?.State == TaskState.Succeeded
                        || restoreTask?.State == TaskState.Failed)
                        CompleteRestoreExecution(restoreTask);
                    else
                        CompleteRestoreExecution(null, ex.Message);
                }
                throw;
            }
        }

        private async Task UndoRestoreAsync()
        {
            var game = SelectedGame ?? throw new InvalidOperationException("请先选择游戏。");
            var gameId = game.PlayniteId;
            var gameName = game.Name;
            if (!RestoreProtectionUiPolicy.HasUndoCandidate(gameId, Backups))
            {
                StatusMessage = "当前游戏没有已识别的恢复保护版本。";
                return;
            }
            if (!await plugin.ConfirmAsync(
                    "撤销恢复",
                    $"游戏：{gameName}\n撤销将使用该游戏最近可用的恢复保护版本，并先保护当前存档。确认继续？",
                    "撤销恢复",
                    "取消",
                    isDangerous: true)) return;
            if (!IsSelectedGame(gameId) || !RestoreProtectionUiPolicy.HasUndoCandidate(gameId, Backups))
            {
                StatusMessage = "确认期间游戏或可用保护版本已变化，未执行撤销；请重新检查。";
                return;
            }
            var task = await plugin.RequestAsync<TaskStatusDto>(MessageTypes.UndoRestore, new GameQueryDto { PlayniteId = gameId }, TimeSpan.FromMinutes(30));
            await RefreshCoreAsync(false);
            NotifyTaskResults(new[] { task });
        }

        private bool CanRetrySelectedTask()
        {
            return CanRetryTask(SelectedTask);
        }

        private static bool CanRetryTask(TaskStatusDto? task)
        {
            if (task == null) return false;
            if (task.State != TaskState.Failed && task.State != TaskState.Cancelled) return false;
            if (string.Equals(task.TaskType, "MediaInbox", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(task.TaskType, "BackupAll", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.IsNullOrWhiteSpace(task.GameId)) return false;
            if (string.Equals(task.TaskType, "CloudUpload", StringComparison.OrdinalIgnoreCase)) return true;
            if (task.ErrorCode?.StartsWith("RCLONE_", StringComparison.OrdinalIgnoreCase) == true) return true;
            return string.Equals(task.TaskType, "Backup", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(task.TaskType, "MediaSync", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class RetryBatchCandidate
        {
            private readonly List<TaskSourceReferenceDto> sourceReferences;

            public RetryBatchCandidate(TaskStatusDto task)
            {
                TaskId = task.TaskId;
                TaskType = task.TaskType;
                GameId = task.GameId;
                GameName = task.GameName;
                ErrorCode = task.ErrorCode;
                CreatedUtc = task.CreatedUtc;
                TaskTypeDisplay = task.TaskTypeDisplay;
                NotificationIssueId = task.NotificationIssueId;
                // The live row, its source list and its elements can all change
                // while confirmation is open. Capture the typed routing metadata.
                sourceReferences = task.SourceReferences?
                    .Where(reference => reference != null)
                    .Select(reference => reference!.Clone())
                    .ToList() ?? new List<TaskSourceReferenceDto>();
            }

            public string TaskId { get; }
            public string TaskType { get; }
            public string GameId { get; }
            public string GameName { get; }
            public string ErrorCode { get; }
            public DateTime CreatedUtc { get; }
            public string TaskTypeDisplay { get; }
            public string NotificationIssueId { get; }

            public string DisplayOperation => IsCloudRetryType(TaskType, ErrorCode)
                ? (HasMediaCloudSource(sourceReferences) ? "媒体云端上传" : "存档云端上传")
                : TaskTypeDisplay;

            public TaskStatusDto ToTaskSnapshot()
                => new TaskStatusDto
                {
                    TaskId = TaskId,
                    TaskType = TaskType,
                    GameId = GameId,
                    GameName = GameName,
                    ErrorCode = ErrorCode,
                    CreatedUtc = CreatedUtc,
                    NotificationIssueId = NotificationIssueId,
                    SourceReferences = sourceReferences.Select(reference => reference.Clone()).ToList()
                };
        }

        // The confirmation and execution consume one snapshot derived from
        // exactly the current query result, including any verified navigation scope.
        private static List<RetryBatchCandidate> CaptureRetryBatchCandidates(
            IReadOnlyList<TaskStatusDto> currentResult,
            out int duplicateCount,
            out int notEligibleCount)
        {
            var retryable = currentResult
                .Where(CanRetryTask)
                .ToList();
            var retryableWithStableId = retryable
                .Where(x => !string.IsNullOrWhiteSpace(x.TaskId))
                .ToList();
            var candidates = retryableWithStableId
                .GroupBy(GetRetryGroupKey, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(x => x.CreatedUtc).First())
                .Select(x => new RetryBatchCandidate(x))
                .OrderByDescending(x => x.CreatedUtc)
                .ToList();
            duplicateCount = retryableWithStableId.Count - candidates.Count;
            var missingStableIdCount = retryable.Count - retryableWithStableId.Count;
            notEligibleCount = currentResult.Count - retryable.Count + missingStableIdCount;
            return candidates;
        }

        private async Task RetryAllTasksAsync()
        {
            var currentResult = TasksView.Cast<TaskStatusDto>().ToList();
            var candidates = CaptureRetryBatchCandidates(currentResult, out var duplicateCount, out var notEligibleCount);
            if (candidates.Count == 0)
            {
                StatusMessage = currentResult.Count == 0
                    ? "当前结果没有任务。"
                    : $"当前结果没有带稳定任务 ID 的可安全重试任务，已跳过 {notEligibleCount} 项。";
                return;
            }

            var preview = string.Join("\n", candidates.Take(8).Select(x =>
                string.IsNullOrWhiteSpace(x.GameName) ? x.DisplayOperation : $"{x.GameName} · {x.DisplayOperation}"));
            if (candidates.Count > 8) preview += $"\n……以及另外 {candidates.Count - 8} 项";
            var skipped = $"当前结果 {currentResult.Count} 项：实际计划 {candidates.Count} 项；去重 {duplicateCount} 项；未纳入 {notEligibleCount} 项（状态/任务类型不支持，或缺少稳定任务 ID）。\n已捕获 {candidates.Count} 个稳定任务 ID；确认后按这批任务快照执行，列表随后变化不会改写计划。";
            if (!await plugin.ConfirmAsync(
                    "批量安全重试",
                    $"{skipped}\n\n将按游戏和任务类型各重试一次，存档与媒体云端上传分别处理。\n\n{preview}",
                    "全部重试",
                    "取消"))
            {
                StatusMessage = "已取消批量重试。";
                return;
            }

            await plugin.EnsureWorkerAsync();
            var succeeded = 0;
            var failed = 0;
            var failures = new List<string>();
            foreach (var candidate in candidates)
            {
                try
                {
                    var results = await RetryTaskCoreAsync(candidate.ToTaskSnapshot());
                    foreach (var result in results) plugin.ShowTaskNotification(result);
                    var failedResult = results.FirstOrDefault(x => x.State == TaskState.Failed || x.State == TaskState.Cancelled);
                    if (failedResult == null && results.Count > 0)
                    {
                        succeeded++;
                        continue;
                    }

                    failed++;
                    var detail = failedResult?.ErrorMessage;
                    if (string.IsNullOrWhiteSpace(detail)) detail = failedResult?.DetailMessage;
                    failures.Add($"{candidate.GameName} · {candidate.DisplayOperation}（任务 {candidate.TaskId}）：{(string.IsNullOrWhiteSpace(detail) ? "未完成" : detail)}");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed++;
                    failures.Add($"{candidate.GameName} · {candidate.DisplayOperation}（任务 {candidate.TaskId}）：{ex.Message}");
                }
            }

            await RefreshCoreAsync(false);
            StatusMessage = $"批量重试完成：成功 {succeeded} 项，失败 {failed} 项。";
            if (failed > 0)
            {
                var firstFailure = failures.FirstOrDefault();
                plugin.ShowError(StatusMessage + (string.IsNullOrWhiteSpace(firstFailure) ? string.Empty : $"\n{firstFailure}"));
            }
            else
            {
                plugin.ShowInfo(StatusMessage);
            }
        }

        private static string GetRetryGroupKey(TaskStatusDto task)
        {
            // Save and media transfers may have the same Worker task type and GameId
            // but are separate user operations and use distinct IPC endpoints.
            if (IsCloudRetryType(task.TaskType, task.ErrorCode) && HasMediaCloudSource(task.SourceReferences))
                return $"MediaCloudRetry:{task.TaskType}:{task.GameId}";
            if (string.Equals(task.TaskType, "BackupAll", StringComparison.OrdinalIgnoreCase)) return "BackupAll";
            if (string.Equals(task.TaskType, "MediaInbox", StringComparison.OrdinalIgnoreCase)) return "MediaInbox";
            return $"{task.TaskType}:{task.GameId}";
        }

        private async Task RetrySelectedTaskAsync()
        {
            var task = SelectedTask ?? throw new InvalidOperationException("请先选择失败或已取消的任务。");
            await plugin.EnsureWorkerAsync();
            var results = await RetryTaskCoreAsync(task);
            NotifyTaskResults(results);
            await RefreshCoreAsync(false);
            StatusMessage = "重试任务已完成";
        }

        private static bool IsCloudRetryType(string? taskType, string? errorCode)
            => string.Equals(taskType, "CloudUpload", StringComparison.OrdinalIgnoreCase)
               || errorCode?.StartsWith("RCLONE_", StringComparison.OrdinalIgnoreCase) == true;

        private static bool HasMediaCloudSource(IEnumerable<TaskSourceReferenceDto>? references)
            => references?.Any(reference =>
                reference?.Kind == TaskSourceReferenceKind.CloudTransfer
                && reference.StableId?.StartsWith("Media:", StringComparison.OrdinalIgnoreCase) == true) == true;

        private async Task<List<TaskStatusDto>> RetryTaskCoreAsync(TaskStatusDto task)
        {
            if (IsCloudRetryType(task.TaskType, task.ErrorCode))
            {
                if (HasMediaCloudSource(task.SourceReferences))
                {
                    var mediaRetry = await plugin.RequestAsync<MediaCloudRetryResultDto>(
                        MessageTypes.RetryMediaCloudUpload,
                        new MediaCloudRetryRequestDto
                        {
                            PlayniteId = task.GameId,
                            NotificationIssueId = GetNotificationIssueId(task)
                        },
                        TimeSpan.FromHours(2));
                    return mediaRetry?.Task == null
                        ? new List<TaskStatusDto>()
                        : new List<TaskStatusDto> { mediaRetry.Task };
                }

                var result=await plugin.RequestAsync<TaskStatusDto>(
                    MessageTypes.RetryCloudUpload,
                    new GameQueryDto{PlayniteId=task.GameId,NotificationIssueId=GetNotificationIssueId(task)},
                    TimeSpan.FromHours(2));
                return result == null ? new List<TaskStatusDto>() : new List<TaskStatusDto> { result };
            }
            else if (string.Equals(task.TaskType, "Backup", StringComparison.OrdinalIgnoreCase))
            {
                var result = await plugin.RequestAsync<TaskStatusDto[]>(
                    MessageTypes.BackupGame,
                    new BackupRequestDto { PlayniteIds = { task.GameId }, Force = true, Reason = "Retry", NotificationIssueId = GetNotificationIssueId(task) },
                    TimeSpan.FromMinutes(15));
                return result?.ToList() ?? new List<TaskStatusDto>();
            }
            else if (string.Equals(task.TaskType, "BackupAll", StringComparison.OrdinalIgnoreCase))
            {
                var result = await plugin.RequestAsync<TaskStatusDto[]>(
                    MessageTypes.BackupAll,
                    new BackupRequestDto { Force = true, Reason = "RetryAll", NotificationIssueId = GetNotificationIssueId(task) },
                    TimeSpan.FromSeconds(30));
                return result?.ToList() ?? new List<TaskStatusDto>();
            }
            else if (string.Equals(task.TaskType, "MediaSync", StringComparison.OrdinalIgnoreCase))
            {
                var request = new MediaSyncRequestDto { UploadAfterSync = plugin.Settings.EnableCloudUpload, NotificationIssueId = GetNotificationIssueId(task) };
                request.PlayniteIds.Add(task.GameId);
                var result = await plugin.RequestAsync<TaskStatusDto[]>(MessageTypes.SyncMedia, request, TimeSpan.FromMinutes(60));
                return result?.ToList() ?? new List<TaskStatusDto>();
            }
            else if (string.Equals(task.TaskType, "MediaInbox", StringComparison.OrdinalIgnoreCase))
            {
                var result = await plugin.RequestAsync<TaskStatusDto[]>(MessageTypes.SyncMedia, new MediaSyncRequestDto
                {
                    IncludeUnassignedInbox = true,
                    SharedOnly = true,
                    UploadAfterSync = plugin.Settings.EnableCloudUpload
                }, TimeSpan.FromMinutes(60));
                return result?.ToList() ?? new List<TaskStatusDto>();
            }
            throw new NotSupportedException("该任务类型暂不支持安全重试。");
        }

        private static string GetNotificationIssueId(TaskStatusDto task)
            => string.IsNullOrWhiteSpace(task.NotificationIssueId) ? task.TaskId ?? string.Empty : task.NotificationIssueId;

        private async Task CopySelectedTaskErrorAsync()
        {
            if (SelectedTask == null) return;
            if (SelectedTask.RestoreReport != null)
            {
                await CopyTextWithRetryAsync(
                    SelectedTask.RestoreReport.ToRedactedText(),
                    "恢复报告已复制",
                    "已复制不含路径和诊断凭据的恢复结果报告。");
                return;
            }
            var text = TaskFailureClipboardFormatter.Format(SelectedTask);
            await CopyTextWithRetryAsync(text, "任务详情已复制", "任务详情已复制到剪贴板。");
        }

        private async Task CopyPathAsync(string path)
        {
            // Copy the bound source value directly. Preview converters and visual
            // ellipsis must never leak into the clipboard payload.
            await CopyTextWithRetryAsync(path, "路径已复制", "完整路径已复制到剪贴板。");
        }

        private async Task CopyTextWithRetryAsync(string text, string statusMessage, string infoMessage)
        {
            // Keep every existing copy entry point behind the same allowlist-safe
            // credential redaction used by DataGrid rows. Local paths and normal
            // diagnostic values remain byte-for-byte unchanged.
            text = ClipboardValueSanitizer.Sanitize(text ?? string.Empty);
            if (await ClipboardRetry.TrySetTextAsync(text, Clipboard.SetText).ConfigureAwait(true))
            {
                StatusMessage = statusMessage;
                plugin.ShowCopySuccess(infoMessage);
                return;
            }
            StatusMessage = "复制失败：剪贴板暂时被其他程序占用，请稍后重试";
            plugin.ShowCopyError("无法复制到剪贴板：剪贴板暂时被其他程序占用。请稍后重试。");
        }

        private async Task CancelSelectedTaskAsync()
        {
            try
            {
                if (SelectedTask == null || !SelectedTask.CanCancel || IsCancellingTask) return;
                var taskId = SelectedTask.TaskId;
                if (!await plugin.ConfirmAsync(
                    "取消后台任务",
                    $"取消“{SelectedTask.GameName} · {SelectedTask.TaskType}”任务？\n\n取消请求会在当前文件操作的安全边界生效。",
                    "取消任务",
                    "保留任务",
                    true)) return;
                IsCancellingTask = true;
                await plugin.EnsureWorkerAsync();
                var response = await plugin.RequestAsync<CancelTaskResultDto>(MessageTypes.CancelTask, new CancelTaskRequestDto { TaskId = taskId });
                StatusMessage = response.Cancelled ? "已发送取消请求" : "任务已经结束或无法取消";
                if (response.Cancelled) plugin.ShowWarning(StatusMessage);
                else plugin.ShowInfo(StatusMessage);
                await RefreshDashboardAsync(false, false);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "操作已取消";
            }
            catch (Exception ex)
            {
                ReportDashboardFailure(ex, true);
            }
            finally
            {
                IsCancellingTask = false;
            }
        }

        private async Task CopyDiagnosticsAsync()
        {
            await CopyTextWithRetryAsync(DiagnosticSummary ?? string.Empty, "诊断信息已复制到剪贴板", "GameSaveCenter 诊断信息已复制");
        }

        private string BuildDiagnosticSummary(WorkerSettingsSnapshotDto settings)
        {
            var builder = new StringBuilder();
            builder.AppendLine("GameSaveCenter 诊断摘要");
            builder.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            builder.AppendLine("插件版本：" + (typeof(DashboardViewModel).Assembly.GetName().Version?.ToString() ?? "dev"));
            builder.AppendLine("插件构建身份：" + BuildIdentity.ForAssembly(typeof(DashboardViewModel).Assembly));
            builder.AppendLine("插件实际加载路径：" + typeof(DashboardViewModel).Assembly.Location);
            builder.AppendLine("Worker：" + (Snapshot.WorkerHealthy ? "正常" : "不可用") + " / " + Snapshot.WorkerVersion);
            builder.AppendLine("Worker 构建身份：" + (string.IsNullOrWhiteSpace(Snapshot.WorkerBuildIdentity) ? "不可用" : Snapshot.WorkerBuildIdentity));
            builder.AppendLine("安全模式：" + (settings.SafeModeEnabled || Snapshot.SafeModeEnabled ? "已开启（自动操作已暂停）" : "未开启"));
            builder.AppendLine("Ludusavi：" + (Snapshot.LudusaviAvailable ? "可用" : "不可用") + " / " + Snapshot.LudusaviVersion);
            builder.AppendLine("Ludusavi 路径：" + EmptyAsUnset(settings.LudusaviExecutable));
            builder.AppendLine("存档目录：" + EmptyAsUnset(settings.LudusaviBackupDirectory));
            builder.AppendLine("媒体目录：" + EmptyAsUnset(settings.MediaArchiveDirectory));
            builder.AppendLine("数据目录：" + EmptyAsUnset(settings.DataDirectory));
            builder.AppendLine($"备份策略：{settings.BackupFormat} / {settings.Compression} {settings.CompressionLevel} / 完整 {settings.FullBackupLimit} / 差异 {settings.DifferentialBackupLimit}");
            builder.AppendLine("会话存档候选：" + (settings.EnableSessionSavePathDetection ? "启用" : "关闭"));
            builder.AppendLine("Rclone：" + (Snapshot.RcloneAvailable ? "可用" : "不可用") + " / 远端 " + (settings.RcloneDestinationConfigured ? "已配置" : "未配置"));
            builder.AppendLine($"游戏：管理 {Snapshot.ManagedGames} / 匹配 {Snapshot.MatchedGames} / 运行 {Snapshot.RunningGames} / 警告 {Snapshot.WarningGames}");
            builder.AppendLine();
            builder.AppendLine("最近失败任务：");
            var failed = Tasks.Where(x => x.State == TaskState.Failed).Take(10).ToList();
            if (failed.Count == 0) builder.AppendLine("- 无");
            foreach (var task in failed)
                builder.AppendLine($"- {task.CreatedLocal:yyyy-MM-dd HH:mm:ss} | {task.TaskType} | {task.GameName} | {task.DetailMessage}");
            return builder.ToString().TrimEnd();
        }

        private void OpenWorkerLog()
        {
            var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameSaveCenter", "Logs", "worker-launch.log");
            OpenPath(log);
        }

        private static void OpenPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("路径尚未配置。");
            var expanded = Environment.ExpandEnvironmentVariables(path);
            if (File.Exists(expanded))
            {
                Process.Start("explorer.exe", "/select,\"" + expanded + "\"");
                return;
            }
            if (Directory.Exists(expanded))
            {
                Process.Start("explorer.exe", "\"" + expanded + "\"");
                return;
            }
            var parent = Path.GetDirectoryName(expanded);
            if (!string.IsNullOrWhiteSpace(parent) && Directory.Exists(parent))
            {
                Process.Start("explorer.exe", "\"" + parent + "\"");
                return;
            }
            throw new DirectoryNotFoundException(expanded);
        }

        private void Run(Func<Task> action)
        {
            Observe(RunAsync(action));
        }

        private async Task RunAsync(Func<Task> action)
        {
            await busyOperationCoordinator.TryRunAsync(
                plugin.EnsureWorkerAsync,
                action,
                SetBusyState,
                message => StatusMessage = message,
                error =>
                {
                    if (error is NotifiedTaskException notified)
                        ReportDashboardFailure(notified, !plugin.Settings.EnableTaskNotifications);
                    else
                        ReportDashboardFailure(error, true);
                },
                () =>
                {
                    StartQueuedTaskHistoryQuery();
                    StartQueuedTrainerReleaseLoad();
                    StartQueuedMediaInboxLoad();
                });
        }

        private void SetBusyState(bool busy)
        {
            if (!busy && trainerReleaseLoadCatalogId != null && IsTrainerReleasesLoading)
            {
                trainerReleaseLoadCatalogId = null;
                IsTrainerReleasesLoading = false;
            }

            IsBusy = busy;
        }

        private void RunLocal(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                ReportDashboardFailure(ex, true);
            }
        }

        private void ReportDashboardFailure(Exception error, bool showNotification)
        {
            StatusMessage = error.Message;
            if (!showNotification)
            {
                Logger.Error(error, "GameSaveCenter dashboard command failed.");
                return;
            }

            try
            {
                plugin.ShowError(error.Message);
            }
            catch (Exception notificationError)
            {
                // A notification failure must not turn a recoverable command failure into a
                // Playnite Dispatcher crash. Preserve the original failure in the plugin log.
                Logger.Error(error, "GameSaveCenter dashboard command failed and could not be presented.");
                Logger.Error(notificationError, "GameSaveCenter failed to present dashboard command error.");
            }
        }

        private static void Observe(Task operation)
        {
            _ = operation.ContinueWith(
                task => Logger.Error(task.Exception, "GameSaveCenter dashboard command faulted outside its error boundary."),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private void NotifyTaskResults(IEnumerable<TaskStatusDto> tasks)
        {
            var completed = tasks?.ToList() ?? new List<TaskStatusDto>();
            var backupResultTask = completed.FirstOrDefault(x => x.BackupResult != null);
            if (backupResultTask?.BackupResult != null)
                ApplyOnUi(() =>
                {
                    if (!IsSelectedGame(backupResultTask.GameId)) return;
                    ManualBackupSucceeded = false;
                    BackupResult = backupResultTask.BackupResult;
                });
            foreach (var task in completed) plugin.ShowTaskNotification(task);
            var failed = completed.FirstOrDefault(x => x.State == TaskState.Failed && !x.HasPartialSuccess);
            if (failed != null) throw new NotifiedTaskException(failed.DetailMessage);
            var cancelled = completed.FirstOrDefault(x => x.State == TaskState.Cancelled);
            if (cancelled != null) throw new NotifiedTaskException(string.IsNullOrWhiteSpace(cancelled.Message) ? "任务已取消" : cancelled.Message);
        }

        private void ConfirmSuccess(string message)
        {
            StatusMessage = message;
            plugin.ShowInfo(message);
        }

        private sealed class NotifiedTaskException : InvalidOperationException
        {
            public NotifiedTaskException(string message) : base(message) { }
        }

        private bool FilterGame(object item)
        {
            var game = item as GameStatusDto;
            if (game == null) return false;

            var query = (GameSearchText ?? string.Empty).Trim();
            if (query.Length > 0)
            {
                var matched = Contains(game.Name, query)
                    || Contains(game.LudusaviName, query)
                    || Contains(game.PlatformDisplay, query)
                    || Contains(game.HealthStateDisplay, query);
                if (!matched) return false;
            }

            switch (GameStatusFilter)
            {
                case "已就绪":
                    return game.LudusaviMatched && !IsAttention(game);
                case "未匹配":
                    return !game.LudusaviMatched;
                case "运行中":
                    return game.IsRunning;
                case "需关注":
                    return IsAttention(game);
                case "有历史":
                    return game.BackupVersionCount > 0;
                default:
                    return true;
            }
        }

        private bool FilterTask(object item)
        {
            var task = item as TaskStatusDto;
            if (task == null) return false;
            var search = TaskSearchText.Trim();
            if (search.Length > 0
                && !ContainsTaskSearchValue(task.TaskId, search)
                && !ContainsTaskSearchValue(task.TaskTypeDisplay, search)
                && !ContainsTaskSearchValue(task.GameName, search)
                && !ContainsTaskSearchValue(task.DetailMessage, search)
                && !ContainsTaskSearchValue(task.ErrorMessage, search)) return false;
            if (TaskGameFilter != "全部" && !string.Equals(task.GameName, TaskGameFilter, StringComparison.OrdinalIgnoreCase)) return false;
            if (!MatchesTaskNavigationTarget(task)) return false;
            if (TaskTypeFilter != "全部" && !string.Equals(task.TaskTypeDisplay, TaskTypeFilter, StringComparison.OrdinalIgnoreCase)) return false;
            return TaskStatusFilter switch
            {
                "运行中" => task.State == TaskState.Running,
                "等待中" => task.State == TaskState.Queued || task.State == TaskState.WaitingForUser,
                "失败" => task.State == TaskState.Failed,
                "已完成" => task.State == TaskState.Succeeded || task.State == TaskState.Cancelled,
                _ => true
            };
        }

        private void RestoreTaskSelection(string? selectedTaskId)
            => RestoreTaskSelection(selectedTaskId, -1);

        private void RestoreTaskSelection(string? selectedTaskId, int previousIndex)
        {
            var restored = !string.IsNullOrWhiteSpace(selectedTaskId)
                ? Tasks.FirstOrDefault(item => string.Equals(item.TaskId, selectedTaskId, StringComparison.OrdinalIgnoreCase))
                : null;
            if (restored != null && !MatchesTaskNavigationTarget(restored))
                restored = null;
            if (restoringNavigationTaskSelection && !string.IsNullOrWhiteSpace(selectedTaskId) && restored == null)
            {
                SelectedTask = null!;
                StatusMessage = "返回任务时原任务已不在当前结果中，未替换为其他任务。筛选条件已恢复。";
                return;
            }
            if (restored == null)
                restored = HasTaskNavigationTarget
                    ? Tasks.FirstOrDefault(MatchesTaskNavigationTarget)
                    : SelectionAnchorResolver.Restore(Tasks, null, previousIndex, item => item.TaskId);

            SelectedTask = restored!;
            if (HasTaskNavigationTarget && restored == null)
                StatusMessage = "未找到诊断目标的失败任务记录；已保留当前筛选条件。";
        }

        private static string? BuildFindingSelectionKey(ValidationFindingDto? finding)
            => finding == null ? null : BuildFindingSelectionKey(finding.PlayniteId, finding.BackupId, finding.Code, finding.Title);

        private static string? BuildFindingSelectionKey(string? playniteId, string? backupId, string? code, string? title)
        {
            if (string.IsNullOrWhiteSpace(playniteId)
                && string.IsNullOrWhiteSpace(backupId)
                && string.IsNullOrWhiteSpace(code)
                && string.IsNullOrWhiteSpace(title))
                return null;
            return $"{playniteId}\u001f{backupId}\u001f{code}\u001f{title}";
        }

        private bool MatchesTaskNavigationTarget(TaskStatusDto task)
            => TaskNavigationScope.Includes(task, taskNavigationGameId, taskNavigationGameName);

        private static bool ContainsTaskSearchValue(string? value, string search)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value!.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RefreshTasksView()
        {
            var timer = Stopwatch.StartNew();
            TasksView.Refresh();
            timer.Stop();
            Logger.Debug($"[PERF] TaskSearch refresh={timer.ElapsedMilliseconds}ms tasks={Tasks.Count}");
            NotifyTaskPageStateChanged();
        }

        private void RefreshMediaView()
        {
            var timer = Stopwatch.StartNew();
            MediaView.Refresh();
            RaiseMediaComparisonCandidateStateChanged();
            timer.Stop();
            Logger.Debug($"[PERF] MediaSearch refresh={timer.ElapsedMilliseconds}ms media={Media.Count}");
        }

        private void RebuildTaskFilters()
        {
            // Full snapshots arrive on every refresh even when RecentTasks is unchanged.
            // Skip the O(n log n) game/type option rebuild when the visible task order and
            // identity are identical; user filter changes still refresh TasksView directly.
            var fingerprint = ComputeTaskFilterFingerprint(Tasks);
            if (fingerprint == lastTaskFilterFingerprint && !pendingTaskDynamicFilterRestore)
                return;
            lastTaskFilterFingerprint = fingerprint;

            var restoringDynamicFilters = pendingTaskDynamicFilterRestore;
            var selectedGame = restoringDynamicFilters ? pendingTaskGameFilter : TaskGameFilter;
            var selectedType = pendingTaskDynamicFilterRestore ? pendingTaskTypeFilter : TaskTypeFilter;
            var taskGameNames = Tasks.Select(x => x.GameName);
            if (restoringDynamicFilters
                && !string.IsNullOrWhiteSpace(selectedGame)
                && !string.Equals(selectedGame, "全部", StringComparison.Ordinal)
                && Games.Any(x => string.Equals(x.Name, selectedGame, StringComparison.OrdinalIgnoreCase)))
            {
                taskGameNames = taskGameNames.Concat(new[] { selectedGame });
            }
            var taskTypeNames = Tasks.Select(x => x.TaskTypeDisplay);
            if (restoringDynamicFilters
                && !string.IsNullOrWhiteSpace(selectedType)
                && !string.Equals(selectedType, "全部", StringComparison.Ordinal))
            {
                taskTypeNames = taskTypeNames.Concat(new[] { selectedType });
            }

            // Restore saved dynamic values only after the options are rebuilt. If a game or
            // task type disappeared since the last run, the safe default is "全部".
            synchronizingTaskFilterOptions = true;
            try
            {
                // ComboBox can write a temporary empty selection while options change.
                TaskFilterOptionsSync.Sync(TaskGameFilterOptions, taskGameNames);
                TaskFilterOptionsSync.Sync(TaskTypeFilterOptions, taskTypeNames);
                TaskGameFilter = !string.IsNullOrEmpty(selectedGame)
                    && Games.Any(x => string.Equals(x.Name, selectedGame, StringComparison.OrdinalIgnoreCase))
                    && TaskGameFilterOptions.Contains(selectedGame)
                    ? selectedGame
                    : "全部";
                TaskTypeFilter = !string.IsNullOrEmpty(selectedType) && TaskTypeFilterOptions.Contains(selectedType)
                    ? selectedType
                    : "全部";
            }
            finally
            {
                synchronizingTaskFilterOptions = false;
                pendingTaskDynamicFilterRestore = false;
            }
            ApplyDynamicTaskFilters();
        }

        private long lastTaskFilterFingerprint;

        private static long ComputeTaskFilterFingerprint(IEnumerable<TaskStatusDto> tasks)
        {
            unchecked
            {
                long hash = 17;
                var count = 0;
                foreach (var task in tasks)
                {
                    count++;
                    hash = hash * 31 + (task.TaskId?.GetHashCode() ?? 0);
                }
                return hash * 31 + count;
            }
        }

        private void ApplyGameSort()
        {
            if (GamesView == null) return;
            GamesView.SortDescriptions.Clear();
            switch (GameSortMode)
            {
                case "运行优先":
                    GamesView.SortDescriptions.Add(new SortDescription(nameof(GameStatusDto.IsRunning), ListSortDirection.Descending));
                    break;
                case "匹配优先":
                    GamesView.SortDescriptions.Add(new SortDescription(nameof(GameStatusDto.LudusaviMatched), ListSortDirection.Descending));
                    break;
                case "最近备份":
                    GamesView.SortDescriptions.Add(new SortDescription(nameof(GameStatusDto.LastBackupUtc), ListSortDirection.Descending));
                    break;
            }
            GamesView.SortDescriptions.Add(new SortDescription(nameof(GameStatusDto.Name), ListSortDirection.Ascending));
        }

        private void RefreshGameView(bool keepSelection = true)
        {
            if (GamesView == null) return;
            GamesView.Refresh();
            FilteredGameCount = GamesView.Cast<object>().Count();
            if (!keepSelection || SelectedGame == null || GamesView.Contains(SelectedGame)) return;

            suppressSelectionLoad = true;
            try { SelectedGame = GamesView.Cast<GameStatusDto>().FirstOrDefault(); }
            finally { suppressSelectionLoad = false; }
            CancelDetailsLoad();
            if (SelectedGame != null) Run(() => LoadDetailsAsync());
            else ClearSelectedGameDetails();
        }

        private void OnGamePickerStateChanged(object? sender, EventArgs e)
        {
            // Keep the preference in the plugin settings, but debounce disk writes so fast
            // keyboard search never causes one settings write per keystroke.
            plugin.Settings.GamePickerSearchText = gamePicker.SearchText;
            plugin.Settings.GamePickerStatusFilter = gamePicker.StatusFilter;
            plugin.Settings.GamePickerPlatformFilter = gamePicker.PlatformFilter;
            plugin.Settings.GamePickerSortMode = gamePicker.SortMode;
            plugin.Settings.GamePickerSelectedGameId = gamePicker.SelectedGame?.PlayniteId ?? string.Empty;
            gamePickerPersistenceCancellation?.Cancel();
            gamePickerPersistenceCancellation?.Dispose();
            gamePickerPersistenceCancellation = new CancellationTokenSource();
            var token = gamePickerPersistenceCancellation.Token;
            _ = PersistGamePickerStateAsync(token);
            TraceHostedGameSelectionPhase("picker-persistence-scheduled");
        }

        private void OnGamePickerPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.Equals(e.PropertyName, nameof(GamePickerViewModel.SelectedGame), StringComparison.Ordinal))
            {
                TraceHostedGameSelectionPhase("picker-selected-game-notification-start");
                OnPropertyChanged(nameof(SelectedGame));
                NotifyV3SavePolicyContext();
                NotifySavePathSelectionDisplays();
                NotifyOverviewSelectedGameDisplaysChanged();
                OnPropertyChanged(nameof(HasSelectedNotificationScopeGame));
                OnPropertyChanged(nameof(NotificationGameScopeDescription));
                ApplyNotificationInboxFilters();
                TraceHostedGameSelectionPhase("picker-notification-inbox-filtered");
                OnPropertyChanged(nameof(RestoreAvailabilityHint));
                OnPropertyChanged(nameof(RestoreAvailabilityNeedsMaintenance));
                OnPropertyChanged(nameof(MediaInboxAvailabilityHint));
                RaiseCommandStates();
                return;
            }
            // SelectedItem raises both SelectedItem and SelectedGame notifications. Respond once
            // to the source notification so a rapid keyboard/mouse selection does not enqueue
            // duplicate IPC requests for the same game.
            if (!string.Equals(e.PropertyName, nameof(GamePickerViewModel.SelectedItem), StringComparison.Ordinal)) return;
            TraceHostedGameSelectionPhase("picker-selected-item-notification-start");
            var selected = gamePicker.SelectedGame;
            if (pinnedHistoryGameId != null && !string.Equals(pinnedHistoryGameId, selected?.PlayniteId, StringComparison.OrdinalIgnoreCase))
                ClearHistoryComparisonPins(restoreDefault: false);
            if (backupSearchGameId != null && !string.Equals(backupSearchGameId, selected?.PlayniteId, StringComparison.OrdinalIgnoreCase))
                ResetBackupHistorySearch();
            if (backupGalleryGameId != null && !string.Equals(backupGalleryGameId, selected?.PlayniteId, StringComparison.Ordinal))
                ResetBackupGallery();
                ResetPlaySessionHistory();
            RecordRecentAccess();
            TraceHostedGameSelectionPhase("picker-history-and-recent-access-updated");
            if (selected != null && !string.Equals(GameDiagnosticPlayniteId, selected.PlayniteId, StringComparison.OrdinalIgnoreCase))
                GameDiagnosticPlayniteId = selected.PlayniteId;
            UpdateSelectedGamePolicyBaseline(selected);
            OnPropertyChanged(nameof(SelectedGame));
            NotifySavePathSelectionDisplays();
            NotifyOverviewSelectedGameDisplaysChanged();
            OnPropertyChanged(nameof(RestoreAvailabilityHint));
            OnPropertyChanged(nameof(RestoreAvailabilityNeedsMaintenance));
            OnPropertyChanged(nameof(MediaInboxAvailabilityHint));
            TraceHostedGameSelectionPhase("picker-selection-bindings-notified");
            if (!suppressSelectionLoad)
            {
                RefreshSelectedGameIcon();
                TraceHostedGameSelectionPhase("picker-icon-updated");
                RefreshSelectedGameBackground();
                TraceHostedGameSelectionPhase("picker-background-request-returned");
            }
            RaiseCommandStates();
            if (suppressSelectionLoad) return;
            ClearSelectedGameDetails();
            TraceHostedGameSelectionPhase("picker-clear-details-returned");
            CancelDetailsLoad();
            TraceHostedGameSelectionPhase("picker-cancel-old-load-returned");
            if (selected != null && IsGameScopedWorkspace(CurrentWorkspace))
                Observe(LoadSelectionDetailsAsync(selected.PlayniteId));
            TraceHostedGameSelectionPhase("picker-start-new-load-returned");
        }

        private void OnPlayniteGameStarted(Guid playniteId)
        {
            if (!playniteGameStartedSubscription.IsSubscribed) return;
            ApplyOnUi(() =>
            {
                if (!playniteGameStartedSubscription.IsSubscribed) return;
                lastStartedPlayniteId = playniteId.ToString("D");
                pendingAutoSelectPlayniteId = playniteId.ToString("D");
                TryApplyPendingAutoSelection();
            });
        }

        private void TryApplyPendingAutoSelection()
        {
            if (pendingAutoSelectPlayniteId == null) return;
            var game = Games.FirstOrDefault(x =>
                string.Equals(x.PlayniteId, pendingAutoSelectPlayniteId, StringComparison.OrdinalIgnoreCase));
            if (game == null) return;
            pendingAutoSelectPlayniteId = null;
            initialSelectionApplied = true;
            gamePicker.SelectGame(game);
        }

        private void ApplyInitialSelectionIfNeeded()
        {
            if (initialSelectionApplied) return;
            initialSelectionApplied = true;
            var selected = GameSelectionResolver.ResolveInitial(
                Games,
                plugin.Settings.GamePickerSelectedGameId,
                lastStartedPlayniteId);
            if (selected != null)
            {
                gamePicker.SelectGame(selected);
            }
        }

        private void RefreshSelectedGameIcon()
        {
            ImageSource? icon = null;
            var selected = gamePicker.SelectedGame;
            if (selected != null && Guid.TryParse(selected.PlayniteId, out var playniteId))
                icon = gameIconProvider.Load(playniteId);
            SelectedGameIcon = icon!;
        }

        private void RefreshSelectedGameBackground()
        {
            var followGameBackground = plugin.Settings.FollowSelectedGameBackground;
            if (selectedGameBackgroundPreferenceApplied != followGameBackground)
            {
                selectedGameBackgroundPreferenceApplied = followGameBackground;
                OnPropertyChanged(nameof(IsHistoryGameArtworkEnabled));
            }
            if (!selectedGameBackgroundPreferenceApplied)
            {
                CancelSelectedGameBackgroundLoad();
                SelectedGameBackground = null;
                SelectedGameBackgroundAmbientBrush = null;
                HasSelectedGameBackgroundAmbientMaterial = false;
                return;
            }

            var generation = Interlocked.Increment(ref selectedGameBackgroundGeneration);
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref selectedGameBackgroundCancellation, next);
            previous?.Cancel();
            previous?.Dispose();
            SelectedGameBackground = null;
            SelectedGameBackgroundAmbientBrush = null;
            HasSelectedGameBackgroundAmbientMaterial = false;

            var selected = gamePicker.SelectedGame;
            if (selected == null || !Guid.TryParse(selected.PlayniteId, out var playniteId))
            {
                next.Dispose();
                Interlocked.CompareExchange(ref selectedGameBackgroundCancellation, null, next);
                return;
            }

            _ = LoadSelectedGameBackgroundAsync(playniteId, generation, next);
        }

        private async Task LoadSelectedGameBackgroundAsync(Guid playniteId, long generation, CancellationTokenSource cancellation)
        {
            try
            {
                var visual = await gameBackgroundProvider.LoadVisualAsync(playniteId, cancellation.Token).ConfigureAwait(false);
                if (cancellation.IsCancellationRequested || generation != Interlocked.Read(ref selectedGameBackgroundGeneration)) return;
                ApplyOnUi(() =>
                {
                    if (!cancellation.IsCancellationRequested && generation == Interlocked.Read(ref selectedGameBackgroundGeneration))
                    {
                        SelectedGameBackground = visual?.Image;
                        SelectedGameBackgroundAmbientBrush = visual?.AmbientBrush;
                        HasSelectedGameBackgroundAmbientMaterial = visual != null;
                    }
                });
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Could not load the selected Playnite game background; keeping the theme material fallback.");
            }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref selectedGameBackgroundCancellation, null, cancellation), cancellation))
                    cancellation.Dispose();
            }
        }

        private void CancelSelectedGameBackgroundLoad()
        {
            Interlocked.Increment(ref selectedGameBackgroundGeneration);
            var cancellation = Interlocked.Exchange(ref selectedGameBackgroundCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        /// <summary>
        /// Loads only the currently selected game's detail surface. The caller token now stops
        /// the transport wait as soon as selection/workspace changes; the generation token is
        /// still the UI safety boundary for a response that was already accepted by Worker.
        /// This path deliberately does not toggle IsBusy, allowing a fast picker sequence to
        /// converge on the latest selection while a normal command is still running.
        /// </summary>
        private async Task LoadSelectionDetailsAsync(string playniteId)
        {
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref detailsLoadCancellation, next);
            previous?.Cancel();
            previous?.Dispose();
            var generation = Interlocked.Increment(ref detailsLoadGeneration);
            try
            {
                await LoadDetailsAsync(false, next.Token, generation, playniteId).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref detailsLoadCancellation, null, next), next))
                    next.Dispose();
            }
        }

        private void CancelDetailsLoad()
        {
            Interlocked.Increment(ref detailsLoadGeneration);
            Interlocked.Increment(ref mediaPageGeneration);
            CancelMediaPageRequest();
            var cancellation = Interlocked.Exchange(ref detailsLoadCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private CancellationTokenSource BeginMediaPageRequest()
        {
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref mediaPageRequestCancellation, next);
            if (previous == null) return next;
            try { previous.Cancel(); }
            finally { previous.Dispose(); }
            return next;
        }

        private void EndMediaPageRequest(CancellationTokenSource requestCancellation)
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref mediaPageRequestCancellation, null, requestCancellation), requestCancellation))
                requestCancellation.Dispose();
        }

        private void CancelMediaPageRequest()
        {
            var cancellation = Interlocked.Exchange(ref mediaPageRequestCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private CancellationTokenSource BeginMediaInboxRequest()
        {
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref mediaInboxRequestCancellation, next);
            if (previous == null) return next;
            try { previous.Cancel(); }
            finally { previous.Dispose(); }
            return next;
        }

        private CancellationTokenSource BeginCloudTransferRequest()
        {
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref cloudTransferRequestCancellation, next);
            if (previous == null) return next;
            try { previous.Cancel(); }
            finally { previous.Dispose(); }
            return next;
        }

        private void EndCloudTransferRequest(CancellationTokenSource requestCancellation)
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref cloudTransferRequestCancellation, null, requestCancellation), requestCancellation))
                requestCancellation.Dispose();
        }

        private void CancelCloudTransferRequest()
        {
            Interlocked.Increment(ref cloudTransferLoadGeneration);
            var cancellation = Interlocked.Exchange(ref cloudTransferRequestCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private CancellationTokenSource BeginMediaClassificationHistoryRequest()
        {
            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref mediaClassificationHistoryRequestCancellation, next);
            if (previous == null) return next;
            try { previous.Cancel(); }
            finally { previous.Dispose(); }
            return next;
        }

        private void EndMediaClassificationHistoryRequest(CancellationTokenSource requestCancellation)
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref mediaClassificationHistoryRequestCancellation, null, requestCancellation), requestCancellation))
                requestCancellation.Dispose();
        }

        private void CancelMediaClassificationHistoryRequest()
        {
            Interlocked.Increment(ref mediaClassificationHistoryLoadGeneration);
            var cancellation = Interlocked.Exchange(ref mediaClassificationHistoryRequestCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private void EndMediaInboxRequest(CancellationTokenSource requestCancellation)
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref mediaInboxRequestCancellation, null, requestCancellation), requestCancellation))
                requestCancellation.Dispose();
        }

        private void CancelMediaInboxRequest()
        {
            var cancellation = Interlocked.Exchange(ref mediaInboxRequestCancellation, null);
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private async Task PersistGamePickerStateAsync(CancellationToken token)
        {
            try
            {
                await Task.Delay(500, token).ConfigureAwait(false);
                if (token.IsCancellationRequested) return;
                ApplyOnUi(() =>
                {
                    if (!token.IsCancellationRequested) SaveGamePickerSettings();
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.Error(ex, "GameSaveCenter could not persist global game picker state."); }
        }

        private void SaveGamePickerSettings()
        {
            try { plugin.SavePluginSettings(plugin.Settings); }
            catch (Exception ex) { Logger.Error(ex, "GameSaveCenter could not save global game picker settings on the UI dispatcher."); }
        }

        private void SaveUiStateSettings()
        {
            try
            {
                if (persistTaskFilterState)
                {
                    plugin.Settings.TaskStatusFilterState = TaskStatusFilter;
                    plugin.Settings.TaskGameFilterState = TaskGameFilter;
                    plugin.Settings.TaskTypeFilterState = TaskTypeFilter;
                    plugin.Settings.TaskSearchTextState = TaskSearchText;
                    plugin.Settings.TaskHistoryScopeState = TaskHistoryScope;
                    plugin.Settings.TaskHistoryRangeState = TaskHistoryRange;
                }
                plugin.Settings.MediaFilterState = MediaFilter;
                plugin.Settings.MediaSearchTextState = MediaSearchText;
                plugin.SavePluginSettings(plugin.Settings);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter could not save UI state settings.");
            }
        }

        private static bool Contains(string value, string query)
            => !string.IsNullOrWhiteSpace(value) && value.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private static bool IsAttention(GameStatusDto game)
            => string.Equals(game.HealthState, "Attention", StringComparison.OrdinalIgnoreCase)
               || string.Equals(game.HealthState, "Risk", StringComparison.OrdinalIgnoreCase)
               || string.Equals(game.HealthState, "Warning", StringComparison.OrdinalIgnoreCase)
               || string.Equals(game.HealthState, "LudusaviUnavailable", StringComparison.OrdinalIgnoreCase);

        private void ClearSelectedGameDetails()
        {
            ApplyOnUi(() =>
            {
                TraceHostedGameSelectionPhase("clear-details-ui-enter");
                InvalidateMediaDetailsContext();
                ResetBackupHistorySearch();
                ResetBackupCalendar();
                ResetBackupGallery();
                ResetPlaySessionHistory();
                ClearHistoryComparisonPins(restoreDefault: false);
                ResetBackupArrivals();
                ResetSaveDetailsState();
                Backups.Clear();
                TraceHostedGameSelectionPhase("clear-details-save-reset");
                Media.Clear();
                TraceHostedGameSelectionPhase("clear-details-media-collection-cleared");
                mediaPageAccumulator.Clear();
                MediaSources.Clear();
                SaveCandidates.Clear();
                ResetCandidatePage();
                ClearManagedRules();
                GameTools.Clear();
                SelectedGameTool = null!;
                SelectedGameToolVersion = null!;
                SelectedBackup = null!;
                SelectedCandidate = null!;
                BackupPreview = new BackupPreviewDto();
                ManualBackupSucceeded = false;
                ManualBackupRunning = false;
                BackupResult = new BackupResultDto();
                SelectedMedia = null!;
                MediaSummary = new MediaStorageSummaryDto();
                Interlocked.Increment(ref mediaDuplicateLoadGeneration);
                MediaDuplicateInspection = new MediaDuplicateInspectionDto();
                SelectedMediaDuplicateGroup = null;
                ResetMediaPageState();
                TraceHostedGameSelectionPhase("clear-details-selection-and-collections-reset");
            });
        }

        private void RaiseCommandStates()
        {
            if (commandRefreshScheduled) return;
            commandRefreshScheduled = true;
            try
            {
                plugin.PlayniteApi.MainView.UIDispatcher.BeginInvoke(
                    DispatcherPriority.DataBind,
                    new Action(RaiseCommandStatesCore));
            }
            catch (Exception)
            {
                // A closing Playnite dispatcher must not leave commands stale; fall back to
                // an immediate refresh so the view can still evaluate CanExecute locally.
                commandRefreshScheduled = false;
                RaiseCommandStatesCore();
            }
        }

        private void RaiseCommandStatesCore()
        {
            commandRefreshScheduled = false;
            OnPropertyChanged(nameof(BackupSelectedHint));
            OnPropertyChanged(nameof(BackupAllHint));
            OnPropertyChanged(nameof(PreviewBackupHint));
            foreach (var command in new[]
            {
                RefreshCommand, BackupSelectedCommand, BackupAllCommand, SyncMediaCommand,
                PreviewBackupCommand, RetrySelectedGameCloudUploadCommand,
                DetectPathsCommand, ValidateCommand, RestoreCommand,
                PreviewRestorePlanMappingCommand, SaveRestorePlanDraftCommand, DeleteRestorePlanDraftCommand,
                PreviewRestorePlanDraftExportCommand, ExportRestorePlanDraftCommand,
                ValidateRestoreReadinessCommand, UndoRestoreCommand, LoadDetailsCommand, SavePolicyCommand, CancelPolicyDraftCommand,
                CreatePolicyTemplateCommand, SavePolicyTemplateCommand, ApplyPolicyTemplateCommand, ApplyPolicyTemplateBatchCommand, RetryPolicyTemplateBatchItemCommand, DeletePolicyTemplateCommand,
                UpdateBackupMetadataCommand, CancelBackupMetadataCommand, CompareBackupCommand, SwapCompareBackupCommand, LoadMoreDiffPathsCommand, ClearDiffPathFiltersCommand, PreviewRetentionCommand,
                ClearBackupHistoryRangeCommand, ClearBackupHistoryFiltersCommand, JumpToRecentBackupCommand, JumpToEarlierBackupCommand,
                LoadMoreBackupHistoryCommand,
                AddManagedRuleCommand, RefreshManagedRulesCommand, EnableManagedRuleCommand, DisableManagedRuleCommand, RemoveManagedRuleCommand,
                AddMediaSourceCommand, PreviewMediaSourceCommand, AcceptCandidateCommand, RejectCandidateCommand,
                RestoreIgnoredCandidateCommand, ToggleIgnoredCandidatesCommand, TogglePendingCandidatesCommand, PreviousCandidatesCommand, NextCandidatesCommand, ReassignMediaCommand,
                UpdateMediaMetadataCommand, FavoriteSelectedMediaCommand, UnfavoriteSelectedMediaCommand, CommentSelectedMediaCommand,
                OpenSelectedMediaCommand,RevealSelectedMediaCommand,PreviousMediaCommand,NextMediaCommand,
                LoadMoreMediaCommand, ReloadMediaWindowCommand, ReloadMediaDuplicateGroupsCommand, AddSelectedMediaToComparisonCommand, ClearMediaComparisonCommand, ToggleMediaComparisonWorkspaceCommand, PreviousMediaComparisonCandidateCommand, NextMediaComparisonCandidateCommand, MarkMediaComparisonToKeepCommand, MarkMediaComparisonToReviewCommand, ClearMediaComparisonOpinionCommand, CreateMediaComparisonClassificationPreviewCommand, ApplyMediaFilterPresetCommand, SaveMediaFilterPresetCommand, RenameMediaFilterPresetCommand, DeleteMediaFilterPresetCommand, OpenCloudQueueCommand, OpenMediaWorkspaceCommand, OpenActivityCommand, OpenRecentAccessCommand, OpenSelectedFindingNavigationCommand, RefreshCloudTransfersCommand, LoadMoreCloudTransfersCommand, ClearCloudTransferFiltersCommand, VerifyCloudTransferCommand, RetryCloudUploadCommand,
                AddSelectedBackupToWorklistCommand, AddSelectedMediaToWorklistCommand, AddSelectedTaskToWorklistCommand, AddSelectedFindingToWorklistCommand,
                OpenWorklistBrowserCommand, CloseWorklistBrowserCommand, PreviewWorklistExportCommand, CloseWorklistExportPreviewCommand, RefreshWorklistReferencesCommand, ContinueSelectedWorklistItemCommand, ToggleSelectedWorklistManualCompletionCommand, MoveWorklistItemUpCommand, MoveWorklistItemDownCommand, RemoveSelectedWorklistItemsCommand,
                AssignInboxMediaCommand, IgnoreInboxMediaCommand, AssignInboxMediaBatchCommand, IgnoreInboxMediaBatchCommand, RestoreIgnoredMediaBatchCommand,
                PreviewMediaClassificationCommand, ApplyMediaClassificationCommand, UndoMediaClassificationCommand,
                RefreshMediaClassificationHistoryCommand, LoadMoreMediaClassificationHistoryCommand,
                LoadMoreMediaInboxCommand, ReloadMediaInboxCommand,
                CancelTaskCommand, RetryTaskCommand, RetryAllTasksCommand, LoadMoreTasksCommand, ClearMediaFiltersCommand, ApplyTaskFilterPresetCommand, SaveTaskFilterPresetCommand, RenameTaskFilterPresetCommand, DeleteTaskFilterPresetCommand, CopyTaskErrorCommand, CopyPathCommand, OpenSelectedTaskGameCommand, OpenSelectedTaskSourceCommand, ReturnToNavigationSourceCommand, ClearTaskNavigationContextCommand, OpenStorageGameCommand, OpenStorageBackupCommand, RefreshDiagnosticsCommand, RunMaintenanceActionCommand, LoadMoreRetentionQuarantineCommand, DiagnoseGameCommand, SyncGameDescriptorCommand, RetryGameMatchCommand, ClearGamePickerFiltersCommand, SyncDeviceStatesCommand, SaveDeviceDecisionCommand, ExitSafeModeCommand,
                StageRemoteBackupCommand,RestoreStagedRemoteBackupCommand,CancelRemoteBackupStageCommand,CopyDiagnosticsCommand,CreateDiagnosticsPackageCommand,RunIntegrityCheckCommand,RunHealthInspectionCommand,CreateMetadataBackupCommand,RestoreMetadataBackupCommand,RebuildRepositoryCommand,RunPathRemapCommand,ReconcileTasksCommand,RefreshStorageAnalysisCommand,RefreshRetentionSimulationCommand,CompareRetentionScenarioCommand,CancelRetentionScenarioComparisonCommand,SaveRetentionScenarioDraftCommand,CopyRetentionScenarioDraftCommand,RenameRetentionScenarioDraftCommand,DeleteRetentionScenarioDraftCommand,HandoffRetentionScenarioToPolicyTemplateCommand,ApplyRetentionSimulationCommand,RefreshLocalMirrorStatusCommand,SyncLocalMirrorCommand,CopyMaintenanceReportCommand,ExportMaintenanceReportCommand,
                SaveProcessMappingCommand,DeleteProcessMappingCommand,RunEnvironmentCheckCommand,SkipOnboardingCommand,CompleteOnboardingCommand,OnboardingTestBackupCommand,
                OpenDataDirectoryCommand, OpenBackupDirectoryCommand, OpenMediaDirectoryCommand, OpenWorkerLogCommand
                ,ImportTrainerCommand,ImportCheatTableCommand,ImportCustomLaunchItemCommand,ImportToolFolderCommand,SaveGameToolCommand,LaunchGameToolCommand,
                ConfirmGameToolImportCommand,CancelGameToolImportCommand,
                OpenGameToolDirectoryCommand,DeleteGameToolCommand,RelocateGameToolCommand,SyncTrainerCatalogCommand,SearchTrainerCatalogCommand,ApplyRecommendedProtectionCommand,
                 LoadTrainerReleasesCommand,DownloadTrainerCommand,CancelTrainerDownloadCommand,
                 RefreshNotificationInboxCommand, MarkSelectedNotificationReadCommand, MarkVisibleNotificationsReadCommand, ClearReadNotificationRecordsCommand,
                 OpenSelectedNotificationGameCommand, OpenSelectedNotificationTaskCommand, OpenSelectedNotificationFirstTaskCommand,
                SearchAllBackupHistoryCommand, ChooseBackupCoverCommand,
                BrowseAllBackupCoverCandidatesCommand, LoadMoreBackupCoverCandidatesCommand, SetBackupCoverCommand, ClearBackupCoverCommand,
                ListMediaBackupLinksCommand, LoadMoreMediaBackupLinksCommand, OpenMediaLinkedBackupCommand, ClearLinkedBackupFocusCommand,
                PinHistoryComparisonACommand, PinHistoryComparisonBCommand, ClearHistoryComparisonPinsCommand, OpenPinnedHistoryComparisonCommand,
                ToggleBackupCalendarCommand, PreviousBackupCalendarMonthCommand, NextBackupCalendarMonthCommand, SelectBackupCalendarDayCommand,
                RefreshBackupGalleryCommand, LoadMoreBackupGalleryCommand, OpenBackupGalleryVersionCommand, OpenHistoryFromBackupGalleryCommand,
                PreviewProgressRecapCommand, SaveProgressRecapCommand,
                MoveProgressRecapItemUpCommand, MoveProgressRecapItemDownCommand, RemoveProgressRecapItemCommand,
                OpenReportedProtectionBackupCommand, ToggleBackupLineageGraphCommand, CompareLineageGraphNodeCommand,
                RefreshPlaySessionHistoryCommand, LoadMorePlaySessionHistoryCommand, OpenPlaySessionTaskCommand, OpenPlaySessionResultCommand
            }.OfType<RelayCommand>())
            {
                command.RaiseCanExecuteChanged();
            }
            if (PreviewWorklistExportCommand is CreateWorklistExportPreviewCommand previewCommand)
                previewCommand.RaiseCanExecuteChanged();
        }

        private void ApplyOnUi(Action action)
        {
            if (action == null) return;
            var dispatcher = plugin.PlayniteApi.MainView.UIDispatcher;
            if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;
            try
            {
                if (dispatcher.CheckAccess())
                {
                    action();
                    return;
                }

                // Task event listeners may be on a Worker continuation. Retain synchronous
                // ordering for collection/filter updates, but never invoke a closing Playnite UI.
                dispatcher.Invoke(action, DispatcherPriority.DataBind);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                Logger.Error(ex, "GameSaveCenter skipped a Dashboard UI collection update because the callback failed or the dispatcher is unavailable.");
            }
        }
        private static bool Replace<T>(ObservableCollection<T> target, IEnumerable<T> source, Func<T, T, bool>? areSame = null)
        {
            if (target is BatchObservableCollection<T> batch)
            {
                return batch.ReplaceAll(source, areSame);
            }

            var incoming = (source ?? Enumerable.Empty<T>()).ToList();
            var existing = target.ToList();
            if (existing.SequenceEqual(incoming))
                return false;

            // Avoid Clear()+Add for large virtualized DataGrids. Replacing the backing
            // collection in one Reset keeps WPF's item extent and recycled row range in sync.
            target.Clear();
            foreach (var item in incoming)
                target.Add(item);
            return true;
        }
        private static string EmptyAsUnset(string value) => string.IsNullOrWhiteSpace(value) ? "（未配置）" : value;
    }
}

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed class GameToolRunningOption
    {
        public GameToolIfAlreadyRunning Value { get; }
        public string Display { get; }
        public GameToolRunningOption(GameToolIfAlreadyRunning value, string display) { Value=value; Display=display; }
    }
    public sealed class GameToolRiskOption
    {
        public GameToolRiskCategory Value { get; }
        public string Display { get; }
        public GameToolRiskOption(GameToolRiskCategory value, string display) { Value=value; Display=display; }
    }
    public sealed class BackupAnomalyProtectionOption
    {
        public BackupAnomalyProtectionLevel Value { get; }
        public string Display { get; }
        public BackupAnomalyProtectionOption(BackupAnomalyProtectionLevel value, string display) { Value=value; Display=display; }
    }
}
