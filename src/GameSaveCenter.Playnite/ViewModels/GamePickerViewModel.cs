using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.ViewModels
{
    /// <summary>
    /// Shared local game-picker state. Search and filtering are intentionally local and
    /// debounced; this type never calls the Worker while the user is typing.
    /// </summary>
    public sealed class GamePickerViewModel : INotifyPropertyChanged, IDisposable
    {
        private static readonly TimeSpan SearchDebounceDelay = TimeSpan.FromMilliseconds(20);
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly SynchronizationContext? synchronizationContext;
        private readonly Dispatcher? owningDispatcher;
        private CancellationTokenSource? refreshCancellation;
        private GamePickerItem? selectedItem;
        private string searchText = string.Empty;
        private string normalizedSearchText = string.Empty;
        private string statusFilter = "已安装";
        private string platformFilter = "全部";
        private string sortMode = "名称";
        private int filteredCount;
        private bool disposed;
        private readonly Dictionary<string, GamePickerItem> itemCache = new Dictionary<string, GamePickerItem>(StringComparer.OrdinalIgnoreCase);
        private int currentFilterEvaluationCount;
        private bool refreshingFilter;

        internal GamePickerPerformanceDiagnostics PerformanceDiagnostics { get; } = new GamePickerPerformanceDiagnostics
        {
            SearchDebounceDelay = SearchDebounceDelay
        };

        public GamePickerViewModel()
        {
            synchronizationContext = SynchronizationContext.Current;
            owningDispatcher = Thread.CurrentThread.GetApartmentState() == ApartmentState.STA
                ? Dispatcher.CurrentDispatcher
                : null;
            ItemsView = CollectionViewSource.GetDefaultView(Items);
            ItemsView.Filter = FilterItem;
            Items.CollectionChanged += OnItemsChanged;
            RebuildSortDescriptions();
            ClearSearchCommand = new RelayCommand(_ => SearchText = string.Empty);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
            ShowSelectedGameCommand = new RelayCommand(_ => ShowSelectedGame());
        }

        public ObservableCollection<GamePickerItem> Items { get; } = new BatchObservableCollection<GamePickerItem>();
        public ICollectionView ItemsView { get; }
        public IReadOnlyList<string> StatusFilterOptions { get; } = new[] { "全部", "已安装", "已匹配", "有备份", "可备份", "需处理", "未匹配" };
        public IReadOnlyList<string> SortOptions { get; } = new[] { "名称", "最近游玩", "最近备份" };
        public ObservableCollection<string> PlatformFilterOptions { get; } = new ObservableCollection<string> { "全部" };
        public ICommand ClearSearchCommand { get; }
        public ICommand ClearFiltersCommand { get; }
        public ICommand ShowSelectedGameCommand { get; }

        public GamePickerItem? SelectedItem
        {
            get => selectedItem;
            set
            {
                // WPF clears the bound ListBox selection when filtering hides its row.
                // The game is still in the library and remains the target until confirmed.
                if (refreshingFilter && value == null) return;
                if (ReferenceEquals(selectedItem, value)) return;
                selectedItem = value;
                OnPropertyChanged(nameof(SelectedItem));
                OnPropertyChanged(nameof(SelectedGame));
                OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public GameStatusDto? SelectedGame => SelectedItem?.Game;
        public bool SelectedGameHiddenByFilter => SelectedItem != null && !ItemsView.Contains(SelectedItem);

        public string SearchText
        {
            get => searchText;
            set
            {
                value ??= string.Empty;
                if (string.Equals(searchText, value, StringComparison.Ordinal)) return;
                searchText = value;
                normalizedSearchText = value.Trim();
                OnPropertyChanged(nameof(SearchText));
                OnPropertyChanged(nameof(HasActiveFilters));
                OnPropertyChanged(nameof(ActiveFiltersSummary));
                ScheduleRefresh();
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string StatusFilter
        {
            get => statusFilter;
            set
            {
                value = string.IsNullOrWhiteSpace(value) ? "已安装" : value;
                if (!StatusFilterOptions.Contains(value)) value = "已安装";
                if (string.Equals(statusFilter, value, StringComparison.Ordinal)) return;
                statusFilter = value;
                OnPropertyChanged(nameof(StatusFilter));
                OnPropertyChanged(nameof(HasActiveFilters));
                OnPropertyChanged(nameof(ActiveFiltersSummary));
                RefreshNow();
                OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string PlatformFilter
        {
            get => platformFilter;
            set
            {
                value = string.IsNullOrWhiteSpace(value) ? "全部" : value;
                if (string.Equals(platformFilter, value, StringComparison.Ordinal)) return;
                platformFilter = value;
                OnPropertyChanged(nameof(PlatformFilter));
                OnPropertyChanged(nameof(HasActiveFilters));
                OnPropertyChanged(nameof(ActiveFiltersSummary));
                RefreshNow();
                OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SortMode
        {
            get => sortMode;
            set
            {
                value = string.IsNullOrWhiteSpace(value) ? "名称" : value;
                if (string.Equals(sortMode, value, StringComparison.Ordinal)) return;
                sortMode = value;
                OnPropertyChanged(nameof(SortMode));
                RebuildSortDescriptions();
                RefreshNow();
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int FilteredCount
        {
            get => filteredCount;
            private set
            {
                if (filteredCount == value) return;
                filteredCount = value;
                OnPropertyChanged(nameof(FilteredCount));
            }
        }

        public bool HasActiveFilters
            => !string.IsNullOrWhiteSpace(SearchText)
               || !string.Equals(StatusFilter, "全部", StringComparison.Ordinal)
               || !string.Equals(PlatformFilter, "全部", StringComparison.Ordinal);

        public string ActiveFiltersSummary
            => FilterConditionSummary.GamePicker(SearchText, StatusFilter, PlatformFilter);

        public event PropertyChangedEventHandler? PropertyChanged;
        public event EventHandler? StateChanged;

        public void ApplyPersistedState(string? search, string? status, string? platform, string? sort)
        {
            searchText = search ?? string.Empty;
            normalizedSearchText = searchText.Trim();
            statusFilter = string.IsNullOrWhiteSpace(status) || !StatusFilterOptions.Contains(status) ? "已安装" : status!;
            platformFilter = string.IsNullOrWhiteSpace(platform) ? "全部" : platform!;
            sortMode = string.IsNullOrWhiteSpace(sort) ? "名称" : sort!;
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(StatusFilter));
            OnPropertyChanged(nameof(PlatformFilter));
            OnPropertyChanged(nameof(SortMode));
            OnPropertyChanged(nameof(HasActiveFilters));
            OnPropertyChanged(nameof(ActiveFiltersSummary));
            RebuildSortDescriptions();
            RefreshNow();
            OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
        }

        internal bool IsApplyingSnapshot { get; private set; }

        public bool SetItems(IEnumerable<GameStatusDto> games, string? preferredGameId = null)
        {
            var previous = IsApplyingSnapshot;
            IsApplyingSnapshot = true;
            try { return ApplySnapshot(games, preferredGameId); }
            finally { IsApplyingSnapshot = previous; }
        }

        private bool ApplySnapshot(IEnumerable<GameStatusDto> games, string? preferredGameId)
        {
            if (disposed) return false;
            var timer = Stopwatch.StartNew();
            var previousId = preferredGameId ?? SelectedGame?.PlayniteId;
            var gameList = (games ?? Enumerable.Empty<GameStatusDto>()).ToList();
            var unchanged = Items.Count == gameList.Count;
            if (unchanged)
            {
                for (var i = 0; i < Items.Count; i++)
                {
                    if (!SnapshotComparers.Game(Items[i].Game, gameList[i]))
                    {
                        unchanged = false;
                        break;
                    }
                }
            }
            if (!unchanged)
            {
                // A dashboard refresh can replace hundreds or thousands of lightweight
                // summaries. Batch the collection notifications so WPF does not repeatedly
                // measure and filter the same list for every item. A ListCollectionView cannot
                // safely process ObservableCollection changes while DeferRefresh is active, so
                // the collection itself suppresses intermediate notifications and emits one
                // Reset after the replacement is complete.
                var batch = Items as BatchObservableCollection<GamePickerItem>;
                batch?.BeginUpdate();
                try
                {
                    if (itemCache.Count > Math.Max(1024, gameList.Count * 2 + 100))
                        itemCache.Clear();
                    Items.Clear();
                    foreach (var game in gameList)
                    {
                        var item = itemCache.TryGetValue(game.PlayniteId, out var cached)
                            ? cached
                            : new GamePickerItem(game);
                        item.UpdateGame(game);
                        itemCache[game.PlayniteId] = item;
                        Items.Add(item);
                    }
                    RebuildPlatformOptions();
                }
                finally
                {
                    batch?.EndUpdate();
                }
                RefreshNow();
            }
            timer.Stop();
            Logger.Debug($"[PERF] GamePicker setItems={timer.ElapsedMilliseconds}ms games={Items.Count}");
            // Keep the selected game even when a filter hides it. The picker presents a
            // recovery affordance instead of silently replacing the user's context.
            var previousSelectedItem = SelectedItem;
            var candidate = Items.FirstOrDefault(x => string.Equals(x.PlayniteId, previousId, StringComparison.OrdinalIgnoreCase))
                            ?? ItemsView.Cast<GamePickerItem>().FirstOrDefault()
                            ?? null;
            SelectedItem = candidate;
            if (ReferenceEquals(previousSelectedItem, candidate))
                OnPropertyChanged(nameof(SelectedGame));
            OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
            return !unchanged;
        }

        public void SelectGame(GameStatusDto? game)
        {
            var item = game == null ? null : Items.FirstOrDefault(x => string.Equals(x.PlayniteId, game.PlayniteId, StringComparison.OrdinalIgnoreCase));
            SelectedItem = item;
        }

        private void ShowSelectedGame()
        {
            if (SelectedItem == null) return;
            ClearFilters();
        }

        public void RefreshNow()
        {
            if (disposed) return;
            CancelPendingRefresh();
            ApplyViewRefresh();
        }

        /// <summary>Notifies cached rows after a page-activation runtime-state overlay.</summary>
        public void RefreshGameStates()
        {
            if (disposed) return;
            foreach (var item in Items)
                item.RefreshBindings();
            RefreshNow();
        }

        /// <summary>Stops a pending debounce when the owning WPF view is unloaded.</summary>
        public void CancelPendingRefresh()
        {
            var pending = refreshCancellation;
            refreshCancellation = null;
            if (pending == null) return;
            pending.Cancel();
            pending.Dispose();
        }

        public bool MatchesCurrentFilter(GamePickerItem item) => FilterItem(item);

        /// <summary>
        /// Returns the same individual reasons used by <see cref="FilterItem"/>. Keeping
        /// this beside the predicate makes the maintenance diagnosis truthful when a game
        /// is hidden by a platform, search or status filter.
        /// </summary>
        public IReadOnlyList<string> GetFilterExclusionReasons(GameStatusDto game)
            => game == null
                ? new[] { "当前没有可诊断的游戏状态。" }
                : GetFilterExclusionReasons(new GamePickerItem(game));

        public IReadOnlyList<string> GetFilterExclusionReasons(GamePickerItem game)
        {
            var reasons = new List<string>();
            if (!string.Equals(PlatformFilter, "全部", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(game.PlatformDisplay, PlatformFilter, StringComparison.OrdinalIgnoreCase))
                reasons.Add($"平台筛选为“{PlatformFilter}”，游戏平台为“{game.PlatformDisplay}”。");

            var query = normalizedSearchText;
            if (!game.MatchesSearch(query))
                reasons.Add($"搜索“{query}”未命中名称、匹配名、平台、健康或云端状态，也不匹配完整 Playnite ID。");

            switch (StatusFilter)
            {
                case "已安装" when !game.IsInstalled:
                    reasons.Add("状态筛选为“已安装”，但当前游戏判定为未安装。");
                    break;
                case "已匹配" when !game.IsMatched:
                    reasons.Add("状态筛选为“已匹配”，但当前没有 Ludusavi 匹配。");
                    break;
                case "有备份" when !game.HasBackups:
                    reasons.Add("状态筛选为“有备份”，但当前没有备份版本。");
                    break;
                case "可备份" when !game.CanBackup:
                    reasons.Add("状态筛选为“可备份”，但当前没有已匹配且无本地备份的游戏。");
                    break;
                case "需处理" when !game.NeedsAttention:
                    reasons.Add("状态筛选为“需处理”，但当前健康状态不属于需处理范围。");
                    break;
                case "未匹配" when game.IsMatched:
                    reasons.Add("状态筛选为“未匹配”，但当前已有 Ludusavi 匹配。");
                    break;
            }
            return reasons;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CancelPendingRefresh();
            Items.CollectionChanged -= OnItemsChanged;
            itemCache.Clear();
        }

        private bool FilterItem(object item)
        {
            currentFilterEvaluationCount++;
            PerformanceDiagnostics.TotalFilterEvaluationCount++;
            var game = item as GamePickerItem;
            if (game == null) return false;

            // Filtering runs once per item on every keystroke. Do not allocate the
            // diagnostic reason list on this hot path; the public diagnostic method
            // still builds the user-facing explanations on demand.
            if (!string.Equals(PlatformFilter, "全部", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(game.PlatformDisplay, PlatformFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!game.MatchesSearch(normalizedSearchText))
                return false;

            switch (StatusFilter)
            {
                case "已安装" when !game.IsInstalled:
                case "已匹配" when !game.IsMatched:
                case "有备份" when !game.HasBackups:
                case "可备份" when !game.CanBackup:
                case "需处理" when !game.NeedsAttention:
                case "未匹配" when game.IsMatched:
                    return false;
            }
            return true;
        }

        private void ClearFilters()
        {
            if (searchText.Length == 0 && !HasActiveFilters) return;
            searchText = normalizedSearchText = string.Empty;
            statusFilter = platformFilter = "全部";
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(StatusFilter));
            OnPropertyChanged(nameof(PlatformFilter));
            OnPropertyChanged(nameof(HasActiveFilters));
            OnPropertyChanged(nameof(ActiveFiltersSummary));
            RefreshNow();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RebuildSortDescriptions()
        {
            ItemsView.SortDescriptions.Clear();
            if (string.Equals(SortMode, "最近游玩", StringComparison.OrdinalIgnoreCase))
                ItemsView.SortDescriptions.Add(new SortDescription(nameof(GamePickerItem.RecentActivityUtc), ListSortDirection.Descending));
            else if (string.Equals(SortMode, "最近备份", StringComparison.OrdinalIgnoreCase))
                ItemsView.SortDescriptions.Add(new SortDescription(nameof(GamePickerItem.LastBackupUtc), ListSortDirection.Descending));
            ItemsView.SortDescriptions.Add(new SortDescription(nameof(GamePickerItem.Name), ListSortDirection.Ascending));
        }

        private void RebuildPlatformOptions()
        {
            var fingerprint = ComputePlatformFingerprint(Items);
            if (fingerprint == lastPlatformFingerprint)
                return;
            lastPlatformFingerprint = fingerprint;

            var current = PlatformFilter;
            PlatformFilterOptions.Clear();
            PlatformFilterOptions.Add("全部");
            foreach (var platform in Items.Select(x => x.PlatformDisplay).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
                PlatformFilterOptions.Add(platform);
            if (!PlatformFilterOptions.Contains(current)) platformFilter = "全部";
            OnPropertyChanged(nameof(PlatformFilter));
        }

        private long lastPlatformFingerprint;

        private static long ComputePlatformFingerprint(IEnumerable<GamePickerItem> items)
        {
            unchecked
            {
                long hash = 17;
                var count = 0;
                foreach (var item in items)
                {
                    count++;
                    hash = hash * 31 + (item.PlatformDisplay?.GetHashCode() ?? 0);
                }
                return hash * 31 + count;
            }
        }

        private void ScheduleRefresh()
        {
            CancelPendingRefresh();
            refreshCancellation = new CancellationTokenSource();
            var token = refreshCancellation.Token;
            _ = DebouncedRefreshAsync(token);
        }

        private async Task DebouncedRefreshAsync(CancellationToken token)
        {
            try
            {
                // The picker filter is local and synchronous once scheduled. Keep the
                // coalescing window below the 100 ms hot-input budget so typing feels
                // immediate without refreshing once per key in a large library.
                await Task.Delay(SearchDebounceDelay, token).ConfigureAwait(false);
                if (token.IsCancellationRequested || disposed) return;
                if (synchronizationContext != null)
                {
                    synchronizationContext.Post(_ =>
                    {
                        if (!token.IsCancellationRequested && !disposed) ApplyViewRefresh();
                    }, null);
                    return;
                }

                if (owningDispatcher == null)
                {
                    ApplyViewRefresh();
                    return;
                }

                if (owningDispatcher.HasShutdownStarted || owningDispatcher.HasShutdownFinished) return;
                try
                {
                    _ = owningDispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
                    {
                        if (!token.IsCancellationRequested && !disposed) ApplyViewRefresh();
                    }));
                }
                catch (InvalidOperationException) when (owningDispatcher.HasShutdownStarted || owningDispatcher.HasShutdownFinished)
                {
                    // The owning WPF loop is closing; an unloaded picker has no view to refresh.
                }
            }
            catch (OperationCanceledException) { }
        }

        private void ApplyViewRefresh()
        {
            if (disposed) return;
            var timer = Stopwatch.StartNew();
            currentFilterEvaluationCount = 0;
            refreshingFilter = true;
            try
            {
                ItemsView.Refresh();
            }
            finally
            {
                refreshingFilter = false;
            }
            FilteredCount = ItemsView.Cast<object>().Count();
            OnPropertyChanged(nameof(SelectedGameHiddenByFilter));
            timer.Stop();
            PerformanceDiagnostics.RefreshCount++;
            PerformanceDiagnostics.LastFilterEvaluationCount = currentFilterEvaluationCount;
            PerformanceDiagnostics.LastFilteredCount = FilteredCount;
            PerformanceDiagnostics.LastRefreshMilliseconds = timer.Elapsed.TotalMilliseconds;
            PerformanceDiagnostics.LastSearchText = normalizedSearchText;
            Logger.Debug($"[PERF] GamePicker refresh={timer.ElapsedMilliseconds}ms filtered={FilteredCount} games={Items.Count}");
        }

        private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) { }
        private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        /// <summary>
        /// Keeps a large game-picker replacement from raising one WPF collection change per
        /// game. The public type remains ObservableCollection for binding compatibility.
        /// </summary>
        private sealed class BatchObservableCollection<T> : ObservableCollection<T>
        {
            private bool batching;
            private bool collectionChanged;
            private bool propertyChanged;

            public void BeginUpdate()
            {
                batching = true;
                collectionChanged = false;
                propertyChanged = false;
            }

            public void EndUpdate()
            {
                if (!batching) return;
                batching = false;
                if (propertyChanged)
                {
                    base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
                    base.OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
                }
                if (collectionChanged)
                    base.OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
                collectionChanged = false;
                propertyChanged = false;
            }

            protected override void OnPropertyChanged(PropertyChangedEventArgs e)
            {
                if (batching)
                {
                    propertyChanged = true;
                    return;
                }
                base.OnPropertyChanged(e);
            }

            protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
            {
                if (batching)
                {
                    collectionChanged = true;
                    return;
                }
                base.OnCollectionChanged(e);
            }
        }
    }
}
