using System;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R23ProductionResourcesWpf")]
public sealed class V2OverviewFlowBehaviorTests
{
    [Theory]
    [InlineData(false, false, false, false, OverviewTotalsState.Loading)]
    [InlineData(false, true, false, false, OverviewTotalsState.Unavailable)]
    [InlineData(false, false, true, false, OverviewTotalsState.Unavailable)]
    [InlineData(false, false, false, true, OverviewTotalsState.Unavailable)]
    [InlineData(true, true, false, false, OverviewTotalsState.Ready)]
    [InlineData(true, true, true, true, OverviewTotalsState.Stale)]
    public void WholeMetricCohortDistinguishesRealDataFromNoReply(
        bool hasTotals, bool loaded, bool stale, bool offline, OverviewTotalsState expected)
        => Assert.Equal(expected, OverviewSnapshotDisplay.TotalsState(hasTotals, loaded, stale, offline));

    [Fact]
    public void FailedFirstRefreshIsUnavailableWithoutClaimingWorkerIsOffline()
    {
        var hasOfflineEvidence = OverviewSnapshotDisplay.HasOfflineEvidence(snapshotLoaded: false, workerOffline: true);
        Assert.False(hasOfflineEvidence);
        Assert.Equal(OverviewTotalsState.Unavailable,
            OverviewSnapshotDisplay.TotalsState(false, false, true, hasOfflineEvidence));
        var notice = OverviewSnapshotDisplay.TotalsUnavailableNotice(false, hasOfflineEvidence);
        Assert.Contains("尚未取得快照", notice);
        Assert.DoesNotContain("后台服务离线", notice);
        Assert.True(OverviewSnapshotDisplay.HasOfflineEvidence(snapshotLoaded: true, workerOffline: true));
        Assert.Contains("后台服务离线", OverviewSnapshotDisplay.TotalsUnavailableNotice(true, true));
    }

    [Fact]
    public void ExistingPriorityFollowsCurrentGameAndOneRetryReplacesMissingMetrics()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Window? window = null;
            try
            {
                app.Resources["BaseTextBlockStyle"] = new Style(typeof(TextBlock));
                var model = new HomeFixture();
                var view = new OverviewView { DataContext = model };
                var library = Assert.IsType<OverviewLibraryPanel>(view.FindName("Library"));
                var banner = Assert.IsType<BlueprintGameBanner>(library.FindName("GameBanner"));
                var title = Assert.IsType<TextBlock>(banner.FindName("Title"));
                var priority = Assert.IsType<Grid>(view.FindName("OverviewHeroAndGameRow"));
                var action = Assert.IsAssignableFrom<Button>(view.FindName("OverviewPriorityActionButton"));
                var totals = Assert.IsType<Border>(library.FindName("TotalsCard"));
                var unavailable = Assert.IsType<Border>(library.FindName("TotalsUnavailableCard"));
                var notice = Assert.IsType<TextBlock>(library.FindName("TotalsStateLabel"));
                var retry = Assert.IsAssignableFrom<Button>(library.FindName("RetryTotals"));

                window = new Window
                {
                    Content = view, Width = 980, Height = 640,
                    WindowStyle = WindowStyle.None, ShowInTaskbar = false, Opacity = 0.01
                };
                AutomationProperties.SetName(window, "首页真实布局和统计状态回归");
                window.Show();
                Settle();

                var header = Assert.IsType<Grid>(library.FindName("HeaderFlow"));
                Assert.Same(header, priority.Parent);
                Assert.Equal(1, Grid.GetRow(priority));
                Assert.Same(model.OverviewPriorityActionCommand, action.Command);
                Assert.Equal(model.SelectedGame.Name, title.Text);
                Assert.Equal(Visibility.Collapsed, priority.Visibility);
                Assert.False(action.IsVisible);
                Assert.True(unavailable.IsVisible);
                Assert.Equal(Visibility.Collapsed, totals.Visibility);
                Assert.Contains("正在读取", notice.Text);
                Assert.Equal(Visibility.Collapsed, retry.Visibility);

                model.Apply(new DashboardSnapshotDto(), false, true, "Worker");
                Settle();
                Assert.False(action.IsVisible);
                Assert.True(retry.IsVisible);
                Assert.Same(model.RefreshCommand, retry.Command);
                Assert.Contains("尚未取得快照", notice.Text);
                Assert.DoesNotContain("后台服务离线", notice.Text);

                model.Apply(new DashboardSnapshotDto { WorkerHealthy = true }, true, false, "Tasks");
                Settle();
                Assert.True(action.IsVisible);
                Assert.True(banner.TranslatePoint(new Point(0, banner.ActualHeight), library).Y
                    <= priority.TranslatePoint(new Point(), library).Y);
                Assert.True(priority.TranslatePoint(new Point(0, priority.ActualHeight), library).Y
                    < unavailable.TranslatePoint(new Point(), library).Y);
                Assert.True(retry.IsVisible);
                Assert.Same(model.RefreshCommand, retry.Command);
                Assert.True(retry.Command.CanExecute(null));
                retry.Command.Execute(null);
                Assert.Equal(1, model.RefreshInvocations);
                Assert.Equal("重试读取全库统计", AutomationProperties.GetName(retry));
                Assert.Equal(notice.Text, AutomationProperties.GetName(notice));
                Assert.Contains("未能读取全库统计", notice.Text);

                model.Apply(new DashboardSnapshotDto
                {
                    WorkerHealthy = true,
                    LibraryBackupTotals = new LibraryBackupTotalsDto()
                }, true, false, "Healthy");
                Settle();
                Assert.Equal(Visibility.Collapsed, priority.Visibility);
                Assert.Equal(Visibility.Collapsed, unavailable.Visibility);
                Assert.True(totals.IsVisible);
                Assert.Equal(0.ToString("N0", CultureInfo.CurrentCulture),
                    Assert.IsType<TextBlock>(library.FindName("Candidates")).Text);
                Assert.True(banner.IsVisible);

                model.Apply(new DashboardSnapshotDto
                {
                    WorkerHealthy = false,
                    LibraryBackupTotals = new LibraryBackupTotalsDto { BackedUpGames = 37 }
                }, true, true, "Worker");
                Settle();
                Assert.True(priority.IsVisible);
                Assert.True(action.IsVisible);
                Assert.True(totals.IsVisible);
                Assert.Equal(37.ToString("N0", CultureInfo.CurrentCulture),
                    Assert.IsType<TextBlock>(library.FindName("BackedUpGames")).Text);
                Assert.Equal(Visibility.Collapsed, retry.Visibility);

                void Settle()
                {
                    view.ApplyResponsiveColumns(stack: true);
                    view.ApplyResponsiveWidth(980);
                    view.ApplyResponsiveHeight(640, stack: true);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                    window.UpdateLayout();
                }
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                window?.Close();
                app.Shutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The overview dispatcher did not finish.");
        Assert.Null(failure);
    }

    private sealed class HomeFixture : INotifyPropertyChanged
    {
        public DashboardSnapshotDto Snapshot { get; private set; } = new();
        public bool IsDashboardSnapshotLoaded { get; private set; }
        public bool IsLibrarySnapshotStale { get; private set; }
        public bool IsWorkerOffline => !Snapshot.WorkerHealthy;
        public string OverviewPriorityKind { get; private set; } = "Loading";
        public string OverviewPriorityTitle => "当前操作提示";
        public string OverviewPriorityDescription => "受控布局验证；不读取个人数据。";
        public string OverviewPriorityActionText => "查看下一步";
        public string OverviewPriorityActionToolTip => OverviewPriorityDescription;
        public GameStatusDto SelectedGame { get; } = new()
        {
            PlayniteId = "synthetic-v2-home",
            Name = "合成首页测试游戏",
            LudusaviMatched = true,
            LastBackupUtc = new DateTime(2026, 12, 21, 12, 42, 0, DateTimeKind.Utc)
        };
        public ICommand BackupSelectedCommand { get; } = new RelayCommand(_ => { });
        public ICommand OverviewPriorityActionCommand { get; } = new RelayCommand(_ => { });
        public ICommand RefreshCommand { get; }
        public int RefreshInvocations { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public HomeFixture() => RefreshCommand = new RelayCommand(_ => RefreshInvocations++);

        public void Apply(DashboardSnapshotDto snapshot, bool loaded, bool stale, string priority)
        {
            Snapshot = snapshot;
            IsDashboardSnapshotLoaded = loaded;
            IsLibrarySnapshotStale = stale;
            OverviewPriorityKind = priority;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }
    }
}
