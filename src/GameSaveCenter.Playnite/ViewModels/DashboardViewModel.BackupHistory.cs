using System;
using System.Collections.Specialized;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private const int BackupHistoryPageSize = 100;
        private const string BackupSearchCancelled = "已停止等待历史查询。点击“搜索全部历史”可按原条件重试。";
        private static readonly IReadOnlyList<KeyValuePair<BackupHistoryTypeFilter, string>> HistoryTypes =
            Enum.GetValues(typeof(BackupHistoryTypeFilter)).Cast<BackupHistoryTypeFilter>()
                .Select(type => new KeyValuePair<BackupHistoryTypeFilter, string>(type, BackupVersionDto.BackupHistoryTypeDisplay(type)))
                .ToArray();
        private string backupHistoryRange = BackupHistoryDateRange.All;
        private BackupHistoryTypeFilter backupHistoryType;
        private string backupHistorySearchText = string.Empty;
        private int backupHistoryTotalCount;
        private bool backupHistoryHasMore;
        private bool isLoadingMoreBackupHistory;
        private string backupHistoryCursorCreatedUtcKey = string.Empty;
        private string backupHistoryCursorBackupId = string.Empty;
        private BackupLineageDisplay selectedBackupLineage = new BackupLineageDisplay();

        private ICollectionView loadedBackupHistoryView = null!;
        private ICollectionView searchedBackupHistoryView = null!;
        private BatchObservableCollection<BackupVersionDto> backupSearchResults = null!;
        private CancellationTokenSource? backupSearchRequest;
        private string? backupSearchGameId;
        private BackupVersionPageDto? backupSearchPage;
        private (DateTime? FromUtc, DateTime? BeforeUtc) backupSearchBounds;
        private string backupSearchStatus = string.Empty;
        private ReadWaitFeedback? backupSearchWait;

        public ReadWaitFeedback BackupSearchWait => backupSearchWait ??= new ReadWaitFeedback(
            () => OnPropertyChanged(nameof(BackupHistoryRangeSummary)));

        public ICollectionView BackupHistoryView => backupSearchPage == null ? loadedBackupHistoryView : searchedBackupHistoryView;
        public ICommand SearchAllBackupHistoryCommand { get; private set; } = null!;

        public IReadOnlyList<string> BackupHistoryRangeOptions => BackupHistoryDateRange.Options;
        public IReadOnlyList<KeyValuePair<BackupHistoryTypeFilter, string>> BackupHistoryTypeOptions => HistoryTypes;
        public bool BackupHistoryCanSearchIndex => backupHistoryCalendarDay.HasValue
            || !string.IsNullOrWhiteSpace(BackupHistorySearchText)
            || BackupHistoryType != BackupHistoryTypeFilter.All;

        public BackupHistoryTypeFilter BackupHistoryType
        {
            get => backupHistoryType;
            set
            {
                if (backupHistoryType == value || !HistoryTypes.Any(option => option.Key == value)) return;
                var hadIndexedQuery = !IsShowingFocusedHistoryBackup
                    && (backupSearchPage != null || backupSearchRequest != null);
                backupHistoryType = value;
                ResetBackupHistorySearch();
                OnPropertyChanged(nameof(BackupHistoryType));
                OnPropertyChanged(nameof(BackupHistoryCanSearchIndex));
                RefreshBackupHistoryView();
                OnPropertyChanged(nameof(BackupHistoryRangeSummary));
                OnPropertyChanged(nameof(BackupHistoryHasActiveFilters));
                OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                RaiseCommandStates();
                if (backupHistoryCalendarDay.HasValue || (hadIndexedQuery && BackupHistoryCanSearchIndex))
                    Observe(SearchBackupHistoryAsync(loadMore: false));
            }
        }

        public int BackupHistoryTotalCount => Math.Max(backupHistoryTotalCount, Backups?.Count ?? 0);
        public bool BackupHistoryHasMore => backupHistoryHasMore;
        public bool IsLoadingMoreBackupHistory => isLoadingMoreBackupHistory;
        public string SelectedBackupLineageSummary => selectedBackupLineage?.Summary ?? string.Empty;
        public IReadOnlyList<string> SelectedBackupLineageItems => selectedBackupLineage?.Items ?? Array.Empty<string>();

        /// <summary>
        /// Filters only metadata already present in Backups. This never requests a new
        /// page or reads archive contents, so typing remains a view-only operation.
        /// </summary>
        public string BackupHistorySearchText
        {
            get => backupHistorySearchText;
            set
            {
                var normalized = value ?? string.Empty;
                if (string.Equals(backupHistorySearchText, normalized, StringComparison.Ordinal)) return;

                backupHistorySearchText = normalized;
                ResetBackupHistorySearch();
                OnPropertyChanged(nameof(BackupHistorySearchText));
                OnPropertyChanged(nameof(BackupHistoryCanSearchIndex));
                RefreshBackupHistoryView();
                OnPropertyChanged(nameof(BackupHistoryRangeSummary));
                OnPropertyChanged(nameof(BackupHistoryHasActiveFilters));
                OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                RaiseCommandStates();
                if (backupHistoryCalendarDay.HasValue)
                    Observe(SearchBackupHistoryAsync(loadMore: false, fromTyping: !string.IsNullOrWhiteSpace(normalized)));
            }
        }

        public string BackupHistoryRange
        {
            get => backupHistoryRange;
            set
            {
                var normalized = BackupHistoryDateRange.Options.Contains(value)
                    ? value
                    : BackupHistoryDateRange.All;
                if (string.Equals(backupHistoryRange, normalized, StringComparison.Ordinal)) return;
                var hadIndexedQuery = !IsShowingFocusedHistoryBackup
                    && (backupSearchPage != null || backupSearchRequest != null);
                ClearBackupCalendarSelection();

                backupHistoryRange = normalized;
                ResetBackupHistorySearch();
                OnPropertyChanged(nameof(BackupHistoryRange));
                RefreshBackupHistoryView();
                OnPropertyChanged(nameof(BackupHistoryHasActiveRange));
                OnPropertyChanged(nameof(BackupHistoryRangeSummary));
                OnPropertyChanged(nameof(BackupHistoryHasActiveFilters));
                OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                RaiseCommandStates();
                if (hadIndexedQuery && BackupHistoryCanSearchIndex)
                    Observe(SearchBackupHistoryAsync(loadMore: false));
            }
        }

        public bool BackupHistoryHasActiveRange
            => backupHistoryCalendarDay.HasValue || !string.Equals(BackupHistoryRange, BackupHistoryDateRange.All, StringComparison.Ordinal);

        public bool BackupHistoryHasActiveFilters
            => BackupHistoryCanSearchIndex || BackupHistoryHasActiveRange;

        public bool BackupHistoryHasNoFilterResults
        {
            get
            {
                if (!BackupHistoryHasActiveFilters
                    || backupSearchRequest != null
                    || backupSearchWait is { Text.Length: > 0 }
                    || !string.IsNullOrEmpty(backupSearchStatus)
                    || saveDetailsState is not (WorkspaceDataState.Ready or WorkspaceDataState.Stale))
                    return false;

                if (backupSearchPage != null)
                    return backupSearchResults.Count == 0;

                return Backups.Count > 0 && !BackupHistoryView.Cast<BackupVersionDto>().Any();
            }
        }

        public string BackupHistoryRangeSummary
        {
            get
            {
                var calendarRange = backupHistoryCalendarDay.HasValue ? $"本地日期 {backupHistoryCalendarDay:yyyy-MM-dd}" : null;
                var range = calendarRange ?? BackupHistoryDateRange.Describe(BackupHistoryRange, DateTime.Now);
                var type = BackupHistoryType == BackupHistoryTypeFilter.All
                    ? string.Empty : $" · {BackupVersionDto.BackupHistoryTypeDisplay(BackupHistoryType)}";
                var search = BackupHistorySearchText.Trim();
                var searchSummary = search.Length == 0 ? string.Empty : $" · 搜索“{TruncateSearchSummary(search)}”";
                var statusPrefix = BackupHistoryHasActiveFilters ? range + type + searchSummary + " · " : string.Empty;
                if (backupSearchWait is { Text.Length: > 0 }) return statusPrefix + backupSearchWait.Text;
                if (!string.IsNullOrEmpty(backupSearchStatus)) return statusPrefix + backupSearchStatus;
                if (backupSearchPage != null && backupSearchBounds.FromUtc is DateTime from &&
                    backupSearchBounds.BeforeUtc is DateTime before)
                {
                    // Paging retains the original date window even across local midnight.
                    var first = from.ToLocalTime().Date;
                    var last = before.ToLocalTime().Date.AddDays(-1);
                    range = first == last ? $"本地日期 {first:yyyy-MM-dd}" : $"本地日期 {first:yyyy-MM-dd} 至 {last:yyyy-MM-dd}";
                }
                if (backupSearchPage != null)
                    return FormatHistorySummary(range + type, search, backupSearchResults.Count, backupSearchResults.Count,
                        backupSearchPage.TotalCount, true);

                var loaded = Backups.Count;
                var visible = BackupHistoryView is CollectionView view ? view.Count
                    : BackupHistoryView?.Cast<BackupVersionDto>().Count() ?? loaded;
                return FormatHistorySummary(range + type, search, visible, loaded, BackupHistoryTotalCount, false);
            }
        }

        internal static string FormatHistorySummary(string range, string search, int visible, int loaded, int total, bool remote)
        {
            var scope = search.Length == 0 ? range : $"{range} · 搜索“{TruncateSearchSummary(search)}”";
            if (remote)
                return loaded < total ? $"{scope} · 匹配 {total} 个版本，已载入 {loaded} 个"
                    : $"{scope} · 匹配 {total} 个版本";
            var filtered = search.Length > 0 || range != BackupHistoryDateRange.All;
            if (loaded < total)
                return filtered ? $"{scope} · 已载入 {loaded}/{total} 个版本，其中匹配 {visible} 个"
                    : $"{scope} · 已载入 {loaded}/{total} 个版本";
            return filtered ? $"{scope} · 匹配 {visible}/{loaded} 个版本" : $"{scope} · 共 {total} 个版本";
        }

        public ICommand ClearBackupHistoryRangeCommand { get; private set; } = null!;
        public ICommand ClearBackupHistoryFiltersCommand { get; private set; } = null!;
        public ICommand JumpToRecentBackupCommand { get; private set; } = null!;
        public ICommand JumpToEarlierBackupCommand { get; private set; } = null!;
        public ICommand LoadMoreBackupHistoryCommand { get; private set; } = null!;

        partial void OnBackupHistoryInitialize()
        {
            InitializeBackupCoverCommands();
            InitializeMediaBackupLinksCommands();
            InitializeHistoryComparisonCommands();
            InitializeBackupCalendarCommands();
            InitializeBackupGalleryCommands();
            InitializePlaySessionHistory();
            InitializeProgressRecapCommands();
            InitializeLineageGraphCommands();
            pendingBackupArrivals = Array.Empty<BackupVersionDto>();
            recentBackupArrivals = Array.Empty<BackupVersionDto>();
            // The dashboard owns these views even when history has no active binding.
            // Keep collection notifications connected across gallery and focused-history navigation.
            loadedBackupHistoryView = new ListCollectionView(Backups);
            loadedBackupHistoryView.Filter = FilterBackupHistory;
            backupSearchResults = new BatchObservableCollection<BackupVersionDto>();
            searchedBackupHistoryView = new ListCollectionView(backupSearchResults);
            Backups.CollectionChanged += OnBackupHistoryCollectionChanged;
            ClearBackupHistoryRangeCommand = new RelayCommand(
                _ => ClearBackupHistoryRange(),
                _ => !IsBusy && BackupHistoryHasActiveRange);
            ClearBackupHistoryFiltersCommand = new RelayCommand(
                _ => ClearBackupHistoryFilters(),
                _ => BackupHistoryHasActiveFilters);
            JumpToRecentBackupCommand = new RelayCommand(
                _ => JumpToBackup(true),
                _ => !IsBusy && CanJumpBackupHistory());
            JumpToEarlierBackupCommand = new RelayCommand(
                _ => JumpToBackup(false),
                _ => !IsBusy && CanJumpBackupHistory());
            LoadMoreBackupHistoryCommand = new RelayCommand(
                _ =>
                {
                    if (backupSearchPage != null) Observe(SearchBackupHistoryAsync(loadMore: true));
                    else Run(LoadMoreBackupHistoryAsync);
                },
                _ => !IsBusy && !IsLoadingMoreBackupHistory && backupSearchRequest == null
                    && (backupSearchPage?.HasMore ?? BackupHistoryHasMore) && SelectedGame != null);
            SearchAllBackupHistoryCommand = new RelayCommand(
                _ => Observe(SearchBackupHistoryAsync(loadMore: false)),
                _ => !IsBusy && CurrentWorkspace == WorkspaceKind.Saves && SelectedGame != null
                    && BackupHistoryCanSearchIndex);
            RefreshSelectedBackupLineage();
        }

        private bool FilterBackupHistory(object item)
        {
            if (!(item is BackupVersionDto backup)
                || (BackupHistoryType != BackupHistoryTypeFilter.All && backup.BackupHistoryType != BackupHistoryType)
                || !BackupHistoryDateRange.Matches(backup, BackupHistoryRange, DateTime.Now))
                return false;
            if (backupHistoryCalendarDay.HasValue && (backup.CreatedUtc == DateTime.MinValue
                || BackupHistoryDateRange.ConvertUtcToLocal(backup.CreatedUtc, TimeZoneInfo.Local).Date != backupHistoryCalendarDay.Value))
                return false;

            var search = BackupHistorySearchText.Trim();
            if (search.Length == 0) return true;

            return ContainsBackupHistoryText(backup.BackupId, search)
                || ContainsBackupHistoryText(backup.LudusaviName, search)
                || ContainsBackupHistoryText(backup.Comment, search)
                || ContainsBackupHistoryText(backup.SourceDevice, search)
                || ContainsBackupHistoryText(backup.OperatingSystem, search)
                || ContainsBackupHistoryText(backup.BackupTypeDisplay, search)
                || ContainsBackupHistoryText(backup.RetentionProtectionDisplay, search)
                || ContainsBackupHistoryText(backup.RestoreReadinessStatusDisplay, search);
        }

        private static bool ContainsBackupHistoryText(string? value, string search)
            => value != null
               && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string TruncateSearchSummary(string value)
        {
            if (value.Length <= 28) return value;
            var starts = System.Globalization.StringInfo.ParseCombiningCharacters(value);
            return starts.Length <= 28 ? value : value.Substring(0, starts[27]) + "…";
        }

        private void OnBackupHistoryCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            OnPropertyChanged(nameof(BackupHistoryRangeSummary));
            OnPropertyChanged(nameof(BackupHistoryTotalCount));
            OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
            OnPropertyChanged(nameof(SaveHistoryHasNoRecords));
            RefreshSelectedBackupLineage();
            RaiseCommandStates();
        }

        private void RefreshBackupHistoryView()
        {
            loadedBackupHistoryView?.Refresh();
        }

        private void ResetBackupHistorySearch()
        {
            var request = backupSearchRequest;
            backupSearchRequest = null;
            backupSearchGameId = null;
            request?.Cancel();
            backupSearchWait?.Reset();
            var hadResults = backupSearchPage != null;
            backupSearchPage = null;
            backupSearchStatus = string.Empty;
            if (isShowingFocusedHistoryBackup)
            {
                isShowingFocusedHistoryBackup = false;
                OnPropertyChanged(nameof(IsShowingFocusedHistoryBackup));
            }
            if (hadResults) OnPropertyChanged(nameof(BackupHistoryView));
            if (hadResults) backupSearchResults.Clear();
            OnPropertyChanged(nameof(BackupHistoryRangeSummary));
            OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
        }

        private async Task SearchBackupHistoryAsync(bool loadMore, bool fromTyping = false)
        {
            var gameId = SelectedGame?.PlayniteId;
            var term = BackupHistorySearchText.Trim();
            var type = BackupHistoryType;
            if (string.IsNullOrWhiteSpace(gameId) || !BackupHistoryCanSearchIndex) return;

            backupSearchRequest?.Cancel();
            using var request = new CancellationTokenSource();
            backupSearchRequest = request;
            backupSearchGameId = gameId;
            var cursor = loadMore ? backupSearchPage : null;
            (DateTime? FromUtc, DateTime? BeforeUtc) bounds = loadMore ? backupSearchBounds : backupHistoryCalendarDay.HasValue
                ? ((DateTime?)backupHistoryCalendarDay.Value.ToUniversalTime(), (DateTime?)backupHistoryCalendarDay.Value.AddDays(1).ToUniversalTime())
                : BackupHistoryDateRange.GetUtcBounds(BackupHistoryRange, DateTime.Now);
            backupSearchStatus = string.Empty;
            if (fromTyping)
            {
                // Keep filtering loaded rows immediately. Only the indexed day query waits.
                OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                RaiseCommandStates();
                try { await Task.Delay(240, request.Token); }
                catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
                if (request.IsCancellationRequested || !ReferenceEquals(backupSearchRequest, request)) return;
            }
            BackupSearchWait.Begin(loadMore ? "正在加载更多匹配版本…" : "正在读取匹配的历史版本…",
                BackupSearchCancelled, request.Cancel);
            OnPropertyChanged(nameof(BackupHistoryRangeSummary));
            OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
            RaiseCommandStates();
            try
            {
                var page = await plugin.RequestAsync<BackupVersionPageDto>(
                    MessageTypes.ListBackupHistoryPage,
                    new BackupHistoryPageQueryDto
                    {
                        PlayniteId = gameId!,
                        Limit = BackupHistoryPageSize,
                        SearchText = term,
                        VersionType = type,
                        CreatedFromUtc = bounds.FromUtc,
                        CreatedBeforeUtc = bounds.BeforeUtc,
                        BeforeCreatedUtcKey = cursor?.NextCreatedUtcKey ?? string.Empty,
                        BeforeBackupId = cursor?.NextBackupId ?? string.Empty
                    },
                    cancellationToken: request.Token).ConfigureAwait(false);
                ApplyOnUi(() =>
                {
                    if (!ReferenceEquals(backupSearchRequest, request) || request.IsCancellationRequested
                        || !IsSelectedGame(gameId!) || CurrentWorkspace != WorkspaceKind.Saves) return;

                    var previousSelection = SelectedBackup?.BackupId;
                    if (loadMore)
                    {
                        var knownIds = new HashSet<string>(backupSearchResults.Select(item => item.BackupId), StringComparer.Ordinal);
                        foreach (var item in page.Items)
                            if (knownIds.Add(item.BackupId)) backupSearchResults.Add(item);
                    }
                    else
                    {
                        backupSearchResults.ReplaceAll(page.Items, SnapshotComparers.Backup);
                    }
                    var changedView = backupSearchPage == null;
                    backupSearchPage = page;
                    backupSearchBounds = bounds;
                    backupSearchStatus = string.Empty;
                    if (changedView) OnPropertyChanged(nameof(BackupHistoryView));
                    if (previousSelection != null)
                        SelectedBackup = backupSearchResults.FirstOrDefault(item => item.BackupId == previousSelection)!;
                });
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception ex)
            {
                ApplyOnUi(() =>
                {
                    if (!ReferenceEquals(backupSearchRequest, request) || request.IsCancellationRequested) return;
                    backupSearchStatus = "历史查询失败。点击“搜索全部历史”可按原条件重试。";
                    OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                    ReportDashboardFailure(ex, true);
                });
            }
            finally
            {
                ApplyOnUi(() =>
                {
                    if (!ReferenceEquals(backupSearchRequest, request)) return;
                    backupSearchRequest = null;
                    backupSearchWait?.End();
                    OnPropertyChanged(nameof(BackupHistoryRangeSummary));
                    OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
                    RaiseCommandStates();
                });
            }
        }

        private void CancelBackupSearchForNavigation()
        {
            var request = backupSearchRequest;
            if (request == null) return;
            backupSearchRequest = null;
            backupSearchStatus = BackupSearchCancelled;
            backupSearchWait?.Reset();
            request.Cancel();
            OnPropertyChanged(nameof(BackupHistoryRangeSummary));
            OnPropertyChanged(nameof(BackupHistoryHasNoFilterResults));
            RaiseCommandStates();
        }

        private void ClearBackupHistoryRange()
        {
            var hadIndexedQuery = backupSearchPage != null || backupSearchRequest != null;
            var hadExactDay = backupHistoryCalendarDay.HasValue;
            ClearBackupCalendarSelection();
            BackupHistoryRange = BackupHistoryDateRange.All;
            if (hadExactDay && hadIndexedQuery && BackupHistoryCanSearchIndex)
                Observe(SearchBackupHistoryAsync(loadMore: false));
            StatusMessage = BackupHistoryCanSearchIndex
                ? "已清空历史日期范围；搜索和类型条件仍保留。"
                : "已清空历史日期范围，恢复显示全部版本。";
        }

        private void ClearBackupHistoryFilters()
        {
            var hadDay = backupHistoryCalendarDay.HasValue;
            var hadRange = backupHistoryRange != BackupHistoryDateRange.All;
            var hadText = !string.IsNullOrEmpty(backupHistorySearchText);
            var hadType = backupHistoryType != BackupHistoryTypeFilter.All;
            if (!hadDay && !hadRange && !hadText && !hadType)
            {
                ResetBackupHistorySearch();
                return;
            }

            // Apply the complete predicate before switching back from indexed results.
            backupHistoryCalendarDay = null;
            backupHistoryRange = BackupHistoryDateRange.All;
            backupHistorySearchText = string.Empty;
            backupHistoryType = BackupHistoryTypeFilter.All;
            RefreshBackupHistoryView();
            ResetBackupHistorySearch();
            if (hadDay) UpdateBackupCalendarDayStates();
            if (hadRange) OnPropertyChanged(nameof(BackupHistoryRange));
            if (hadText) OnPropertyChanged(nameof(BackupHistorySearchText));
            if (hadType) OnPropertyChanged(nameof(BackupHistoryType));
            if (hadDay || hadRange) OnPropertyChanged(nameof(BackupHistoryHasActiveRange));
            if (hadDay || hadText || hadType) OnPropertyChanged(nameof(BackupHistoryCanSearchIndex));
            OnPropertyChanged(nameof(BackupHistoryHasActiveFilters));
            RaiseCommandStates();
        }

        private void SetBackupHistoryPageState(BackupVersionPageDto page)
        {
            backupHistoryTotalCount = Math.Max(0, page.TotalCount);
            backupHistoryHasMore = page.HasMore;
            backupHistoryCursorCreatedUtcKey = page.NextCreatedUtcKey ?? string.Empty;
            backupHistoryCursorBackupId = page.NextBackupId ?? string.Empty;
            OnPropertyChanged(nameof(BackupHistoryTotalCount));
            OnPropertyChanged(nameof(BackupHistoryHasMore));
            OnPropertyChanged(nameof(BackupHistoryRangeSummary));
            RefreshSelectedBackupLineage();
            RaiseCommandStates();
        }

        private void RefreshSelectedBackupLineage()
        {
            selectedBackupLineage = BackupLineageDisplayBuilder.Build(
                SelectedBackup,
                Backups ?? new BatchObservableCollection<BackupVersionDto>(),
                BackupHistoryTotalCount);
            OnPropertyChanged(nameof(SelectedBackupLineageSummary));
            OnPropertyChanged(nameof(SelectedBackupLineageItems));
            RefreshBackupLineageGraph();
        }

        private async Task LoadMoreBackupHistoryAsync()
        {
            var game = SelectedGame;
            if (game == null || !BackupHistoryHasMore || Backups.Count == 0) return;

            var gameId = game.PlayniteId;
            var requestGeneration = Interlocked.Read(ref detailsLoadGeneration);
            var requestWorkspace = CurrentWorkspace;
            isLoadingMoreBackupHistory = true;
            OnPropertyChanged(nameof(IsLoadingMoreBackupHistory));
            RaiseCommandStates();
            try
            {
                var page = await plugin.RequestAsync<BackupVersionPageDto>(
                    MessageTypes.ListBackupHistoryPage,
                    new BackupHistoryPageQueryDto
                    {
                        PlayniteId = gameId,
                        Limit = BackupHistoryPageSize,
                        BeforeCreatedUtcKey = backupHistoryCursorCreatedUtcKey,
                        BeforeBackupId = backupHistoryCursorBackupId
                    }).ConfigureAwait(false);

                if (!IsCurrentDetailsLoad(gameId, CancellationToken.None, requestGeneration, requestWorkspace)
                    || requestWorkspace != WorkspaceKind.Saves)
                {
                    return;
                }

                ApplyOnUi(() =>
                {
                    if (!IsCurrentDetailsLoad(gameId, CancellationToken.None, requestGeneration, requestWorkspace)) return;
                    var selectedId = SelectedBackup?.BackupId;
                    var knownIds = new HashSet<string>(Backups.Select(item => item.BackupId), StringComparer.OrdinalIgnoreCase);
                    Backups.ApplyBatch(() =>
                    {
                        foreach (var item in page.Items)
                        {
                            if (knownIds.Add(item.BackupId)) Backups.Add(item);
                        }
                    });
                    if (!string.IsNullOrWhiteSpace(selectedId))
                        SelectedBackup = Backups.FirstOrDefault(item => string.Equals(item.BackupId, selectedId, StringComparison.OrdinalIgnoreCase))!;
                    SetBackupHistoryPageState(page);
                    MarkRestorePlanDraftsForSnapshot(
                        gameId,
                        SelectedGame,
                        Backups,
                        !page.HasMore && Backups.Count >= page.TotalCount);
                });
            }
            finally
            {
                ApplyOnUi(() =>
                {
                    isLoadingMoreBackupHistory = false;
                    OnPropertyChanged(nameof(IsLoadingMoreBackupHistory));
                    RaiseCommandStates();
                });
            }
        }

        private async Task<BackupVersionPageDto> LoadBackupHistoryPagesAsync(
            string playniteId,
            bool forceRefresh,
            string? targetBackupId,
            CancellationToken cancellationToken)
        {
            var page = await plugin.RequestAsync<BackupVersionPageDto>(
                MessageTypes.ListBackupHistoryPage,
                new BackupHistoryPageQueryDto
                {
                    PlayniteId = playniteId,
                    Limit = BackupHistoryPageSize,
                    ForceRefresh = forceRefresh
                },
                cancellationToken: cancellationToken).ConfigureAwait(false);
            var items = new List<BackupVersionDto>(page.Items);

            while (!string.IsNullOrWhiteSpace(targetBackupId)
                && !items.Any(item => string.Equals(item.BackupId, targetBackupId, StringComparison.OrdinalIgnoreCase))
                && page.HasMore
                && items.Count < 500)
            {
                page = await plugin.RequestAsync<BackupVersionPageDto>(
                    MessageTypes.ListBackupHistoryPage,
                    new BackupHistoryPageQueryDto
                    {
                        PlayniteId = playniteId,
                        Limit = Math.Min(BackupHistoryPageSize, 500 - items.Count),
                        BeforeCreatedUtcKey = page.NextCreatedUtcKey,
                        BeforeBackupId = page.NextBackupId
                    },
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                items.AddRange(page.Items);
            }

            page.Items = items;
            return page;
        }

        private bool CanJumpBackupHistory()
            => BackupHistoryView != null && BackupHistoryView.Cast<BackupVersionDto>().Any();

        private void JumpToBackup(bool recentFirst)
        {
            var target = BackupHistoryDateRange.OrderForNavigation(
                    BackupHistoryView.Cast<BackupVersionDto>(), recentFirst)
                .FirstOrDefault();
            if (target == null)
            {
                StatusMessage = $"当前{BackupHistoryRange}没有可跳转的历史版本。";
                return;
            }

            SelectedBackup = target;
            StatusMessage = BuildBackupJumpStatusMessage(target, recentFirst);
            StatusMessageFullDisplay = BuildBackupJumpStatusFullDisplay(target, recentFirst);
        }

        internal static string BuildBackupJumpStatusMessage(BackupVersionDto target, bool recentFirst)
            => recentFirst
                ? $"已跳到最近版本：{target.CreatedRelativeDisplay}。"
                : $"已跳到较早版本：{target.CreatedRelativeDisplay}。";

        internal static string BuildBackupJumpStatusFullDisplay(BackupVersionDto target, bool recentFirst)
            => recentFirst
                ? $"已跳到最近版本：{target.CreatedFullDisplay}。"
                : $"已跳到较早版本：{target.CreatedFullDisplay}。";
    }
}
