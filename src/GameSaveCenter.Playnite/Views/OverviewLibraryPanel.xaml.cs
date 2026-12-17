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
            Visibility = snapshot == null ? Visibility.Collapsed : Visibility.Visible;
            var totals = snapshot?.LibraryBackupTotals;
            const string unknown = "暂不可用";
            BackedUpGames.Text = totals?.BackedUpGames.ToString("N0") ?? unknown;
            Versions.Text = totals?.Versions.ToString("N0") ?? unknown;
            IndexedBytes.Text = totals == null ? unknown : ByteSizeFormatter.Format(totals.IndexedBytes);
            Candidates.Text = totals?.CandidatesToReview.ToString("N0") ?? unknown;
            recent = snapshot?.Games?.Where(game => game.LastPlayedUtc.HasValue && !string.IsNullOrWhiteSpace(game.PlayniteId))
                .OrderByDescending(game => game.LastPlayedUtc).ThenBy(game => game.PlayniteId, StringComparer.OrdinalIgnoreCase)
                .Take(4).ToArray() ?? Array.Empty<GameStatusDto>();
            ShowRecentGames();
            var events = snapshot == null ? null : LibraryActivity.Recent(snapshot);
            RecentEvents.ItemsSource = events;
            NoRecentEvents.Visibility = events?.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            NoRecentEvents.Text = snapshot?.WorkerHealthy == true ? "暂无活动" : unknown;
        }

        private void ShowRecentGames()
        {
            RecentGames.ItemsSource = recent.Take(visibleRecentGames).ToArray();
            NoRecentGames.Visibility = recent.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            NoRecentGames.Text = Snapshot?.WorkerHealthy == true ? "暂无游玩记录" : "暂不可用";
        }
    }
}
