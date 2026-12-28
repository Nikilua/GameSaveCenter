using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    public partial class OverviewLibraryPanel : UserControl
    {
        public static readonly DependencyProperty SnapshotProperty = DependencyProperty.Register(
            nameof(Snapshot), typeof(DashboardSnapshotDto), typeof(OverviewLibraryPanel),
            new PropertyMetadata(null, (owner, _) => ((OverviewLibraryPanel)owner).UpdateSnapshot()));

        public DashboardSnapshotDto? Snapshot
        {
            get => (DashboardSnapshotDto?)GetValue(SnapshotProperty);
            set => SetValue(SnapshotProperty, value);
        }

        public static readonly DependencyProperty IsSnapshotLoadedProperty = RegisterSnapshotFlag(nameof(IsSnapshotLoaded));
        public static readonly DependencyProperty IsSnapshotStaleProperty = RegisterSnapshotFlag(nameof(IsSnapshotStale));
        public static readonly DependencyProperty IsWorkerOfflineProperty = RegisterSnapshotFlag(nameof(IsWorkerOffline));

        public bool IsSnapshotLoaded
        {
            get => (bool)GetValue(IsSnapshotLoadedProperty);
            set => SetValue(IsSnapshotLoadedProperty, value);
        }

        public bool IsSnapshotStale
        {
            get => (bool)GetValue(IsSnapshotStaleProperty);
            set => SetValue(IsSnapshotStaleProperty, value);
        }

        public bool IsWorkerOffline
        {
            get => (bool)GetValue(IsWorkerOfflineProperty);
            set => SetValue(IsWorkerOfflineProperty, value);
        }

        private static DependencyProperty RegisterSnapshotFlag(string name)
            => DependencyProperty.Register(name, typeof(bool), typeof(OverviewLibraryPanel),
                new PropertyMetadata(false, (owner, _) => ((OverviewLibraryPanel)owner).UpdatePresentation()));

        internal void PlacePriorityAfterGame(FrameworkElement content)
        {
            if (ReferenceEquals(content.Parent, HeaderFlow)) return;
            if (content.Parent is Panel previousOwner) previousOwner.Children.Remove(content);
            void ArrangeHeader()
            {
                var wide = ActualWidth >= 1000;
                TodayColumn.Width = new GridLength(wide ? 1 : 0, GridUnitType.Star);
                Grid.SetColumn(content, wide ? 1 : 0);
                Grid.SetRow(content, wide ? 0 : 1);
                content.Margin = wide ? new Thickness(14, 0, 0, 0) : new Thickness(0, 8, 0, 0);
            }
            SizeChanged += (_, __) => ArrangeHeader();
            ArrangeHeader();
            Grid.SetColumnSpan(content, 1);
            HeaderFlow.Children.Add(content);
        }

        private GameStatusDto[] recent = Array.Empty<GameStatusDto>();
        private int visibleRecentGames = 1;

        public OverviewLibraryPanel()
        {
            InitializeComponent();
            UpdateSnapshot();
            SizeChanged += (_, __) =>
            {
                // This is the usable page width after the sidebar and scroll gutter.
                // Four 225-DIP cells fit at 900 DIP; a 1280-DIP shell provides about 950.
                var metricColumns = ActualWidth >= 900 ? 4 : ActualWidth >= 480 ? 2 : 1;
                Totals.Columns = metricColumns;
                var recentLimit = ActualWidth >= 960 ? 4 : ActualWidth >= 680 ? 2 : 1;
                if (recentLimit == visibleRecentGames) return;
                visibleRecentGames = recentLimit;
                ShowRecentGames();
            };
        }

        internal void SetViewportHeight(double height) => GameBanner.SetViewportHeight(height);

        private void UpdateSnapshot()
        {
            var snapshot = Snapshot;
            var totals = snapshot?.LibraryBackupTotals;
            BackedUpGames.Text = totals?.BackedUpGames.ToString("N0") ?? string.Empty;
            Versions.Text = totals?.Versions.ToString("N0") ?? string.Empty;
            IndexedBytes.Text = totals == null ? string.Empty : ByteSizeFormatter.Format(totals.IndexedBytes);
            Candidates.Text = totals?.CandidatesToReview.ToString("N0") ?? string.Empty;
            recent = snapshot?.Games?.Where(game => game.LastPlayedUtc.HasValue && !string.IsNullOrWhiteSpace(game.PlayniteId))
                .OrderByDescending(game => game.LastPlayedUtc).ThenBy(game => game.PlayniteId, StringComparer.OrdinalIgnoreCase)
                .Take(4).ToArray() ?? Array.Empty<GameStatusDto>();
            ShowRecentGames();
            var events = snapshot == null ? null : LibraryActivity.Recent(snapshot);
            RecentEvents.ItemsSource = events;
            NoRecentEvents.Visibility = events?.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdatePresentation();
        }

        private bool HasOfflineEvidence
            => OverviewSnapshotDisplay.HasOfflineEvidence(IsSnapshotLoaded, IsWorkerOffline);

        private void UpdatePresentation()
        {
            var state = OverviewSnapshotDisplay.TotalsState(Snapshot?.LibraryBackupTotals != null,
                IsSnapshotLoaded, IsSnapshotStale, HasOfflineEvidence);
            var hasTotals = state == OverviewTotalsState.Ready || state == OverviewTotalsState.Stale;
            TotalsCard.Visibility = hasTotals ? Visibility.Visible : Visibility.Collapsed;
            TotalsUnavailableCard.Visibility = hasTotals ? Visibility.Collapsed : Visibility.Visible;
            RetryTotals.Visibility = state == OverviewTotalsState.Unavailable ? Visibility.Visible : Visibility.Collapsed;
            TotalsStateLabel.Text = state == OverviewTotalsState.Loading
                ? "正在读取全库统计…"
                : OverviewSnapshotDisplay.TotalsUnavailableNotice(IsSnapshotLoaded, HasOfflineEvidence);
            NoRecentGames.Text = EmptySectionText("暂无游玩记录", "上次快照无游玩记录");
            NoRecentEvents.Text = EmptySectionText("暂无活动", "上次快照无活动");
        }

        private string EmptySectionText(string empty, string staleEmpty)
        {
            if (IsSnapshotStale || HasOfflineEvidence)
                return IsSnapshotLoaded ? staleEmpty : "暂无可用快照";
            return IsSnapshotLoaded || Snapshot?.WorkerHealthy == true ? empty : "正在读取…";
        }

        private void ShowRecentGames()
        {
            RecentGames.ItemsSource = recent.Take(visibleRecentGames).ToArray();
            NoRecentGames.Visibility = recent.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
