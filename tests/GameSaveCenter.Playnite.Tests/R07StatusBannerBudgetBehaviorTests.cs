using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Views;
using Xunit;
using WpfButton = System.Windows.Controls.Button;

namespace GameSaveCenter.Playnite.Tests;

public sealed class R07StatusBannerBudgetBehaviorTests
{
    [Fact]
    public void FooterWaitsForTheFirstSnapshotBeforeReportingUnavailableServices()
    {
        RunSta(() =>
        {
            var shell = new AcrylicProductionShellView();
            var footer = (StackPanel)shell.FindName("FooterStatusPanel");
            var window = Show(shell, 760, 540);
            try
            {
                string ReadStatus(bool loaded, bool stale, bool healthy)
                {
                    footer.DataContext = new
                    {
                        IsDashboardSnapshotLoaded = loaded,
                        IsLibrarySnapshotStale = stale,
                        Snapshot = new DashboardSnapshotDto { WorkerHealthy = healthy, LudusaviAvailable = healthy }
                    };
                    PumpLayout(window);
                    return string.Join(" ", FindVisualChildren<TextBlock>(footer)
                        .Where(text => text.IsVisible).Select(text => text.Text));
                }

                Assert.Equal("Worker 与 Ludusavi · 检查中", ReadStatus(false, false, false));
                Assert.Equal("Worker 与 Ludusavi · 状态未确认", ReadStatus(false, true, false));
                Assert.Equal("Worker · 正常 Ludusavi · 可用", ReadStatus(true, false, true));
                Assert.Equal("Worker · 不可用 Ludusavi · 不可用", ReadStatus(true, true, false));
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData("Empty")]
    [InlineData("FilterEmpty")]
    public void ShortTaskPageShowsStateTitleBelowTheHeaderBeforeScrolling(string state)
    {
        RunSta(() =>
        {
            var view = new TaskCenterView { DataContext = new TaskBannerContext { StateOverride = state } };
            var window = Show(view, 405, 326);
            try
            {
                view.ApplyResponsiveLayout(405, 326);
                PumpLayout(window);
                var presenter = FindVisualChildren<WorkspaceStatePresenter>(view).Single(item => item.State == state);
                var title = FindVisualChildren<TextBlock>(presenter).Single(text => text.Text == presenter.Title);
                var grid = (DataGrid)view.FindName("TaskGrid");
                var header = FindVisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid)
                    .First(column => column.IsVisible && column.ActualWidth > 0);
                Assert.True(title.IsVisible && title.ActualHeight > 0);
                Assert.InRange(title.TranslatePoint(new Point(), view).Y,
                    header.TranslatePoint(new Point(0, header.ActualHeight), view).Y, view.ActualHeight - title.ActualHeight);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TaskEmptyFilterEmptyAndErrorUseDistinctActionsWithoutRefreshingOnClear()
    {
        RunSta(() =>
        {
            var state = new TaskBannerContext { StateOverride = "Empty" };
            var view = new TaskCenterView { DataContext = state };
            var window = Show(view, 1000, 700);
            try
            {
                view.ApplyResponsiveLayout(1000, 700);
                PumpLayout(window);
                var surfaces = FindVisualChildren<WorkspaceStatePresenter>(view).ToArray();
                var empty = surfaces.Single(item => item.State == "Empty");
                var filtered = surfaces.Single(item => item.State == "FilterEmpty");
                var error = surfaces.Single(item => item.State == "Error");
                Assert.Equal(Visibility.Visible, empty.Visibility);
                Assert.Equal(Visibility.Collapsed, filtered.Visibility);
                Assert.Equal(Visibility.Collapsed, error.Visibility);
                Assert.Null(empty.RetryCommand);
                state.StateOverride = "FilterEmpty";
                state.NotifyState(); PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, empty.Visibility);
                Assert.Equal(Visibility.Visible, filtered.Visibility);
                Assert.Contains("筛选", filtered.Title);
                Assert.Same(state.ClearTaskFiltersCommand, filtered.RetryCommand);
                var clear = (WpfButton)filtered.Template!.FindName("RetryButton", filtered)!;
                Assert.Equal(1, InvokeButton(clear));
                Assert.Equal(1, state.ClearTaskFiltersCommand.ExecuteCount);
                Assert.Equal(0, state.RefreshCommand.ExecuteCount);
                state.StateOverride = "Error";
                state.NotifyState(); PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, filtered.Visibility);
                Assert.Equal(Visibility.Visible, error.Visibility);
                Assert.Same(state.RefreshCommand, error.RetryCommand);
                Assert.Equal(1, InvokeButton((WpfButton)error.Template!.FindName("RetryButton", error)!));
                Assert.Equal(1, state.RefreshCommand.ExecuteCount);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TaskFailureWithRetainedRowsKeepsRetryBannerAndTableViewport()
    {
        RunSta(() =>
        {
            var state = new TaskBannerContext
            {
                TaskPageLoadFailed = true,
                TaskPageErrorMessage = "Worker 读取任务记录失败；保留旧数据供只读检查。"
            };
            state.Tasks.Add(new TaskStatusDto
            {
                TaskId = "r07-banner-task",
                TaskType = "Validation",
                GameName = "横幅预算测试",
                State = TaskState.Failed,
                ErrorCode = "R07-BANNER",
                ErrorMessage = "旧任务记录仍可查看。"
            });

            var view = new TaskCenterView { DataContext = state };
            var window = Show(view, 1000, 700);
            try
            {
                view.ApplyResponsiveLayout(1000, 700);
                PumpLayout(window);

                var banner = (Border)view.FindName("TaskStaleDataBanner")!;
                var grid = (DataGrid)view.FindName("TaskGrid")!;
                var queue = (Border)view.FindName("TaskQueuePanel")!;
                var retry = FindVisualChildren<WpfButton>(banner).Single(button => Equals(button.Content, "重试"));

                Assert.Single(FindVisualChildren<WpfButton>(banner));
                Assert.Equal(Visibility.Visible, banner.Visibility);
                Assert.Same(state.RefreshCommand, retry.Command);
                Assert.True(banner.ActualHeight > 0);
                Assert.True(grid.MinHeight >= 236);
                Assert.True(grid.ActualHeight >= grid.MinHeight - 1);
                Assert.True(queue.ActualHeight >= banner.ActualHeight + grid.MinHeight);
                Assert.True(retry.IsEnabled);
                Assert.True(retry.IsVisible);
                Assert.Equal(1, InvokeButton(retry));
                Assert.Equal(1, state.RefreshCommand.ExecuteCount);

                state.IsTaskPageLoading = true;
                state.TaskPageLoadFailed = false;
                state.NotifyState();
                PumpLayout(window);
                Assert.Equal(Visibility.Visible, banner.Visibility);
                Assert.True(grid.ActualHeight >= grid.MinHeight - 1);

                state.IsTaskPageLoading = false;
                state.NotifyState();
                PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, banner.Visibility);
                Assert.True(grid.ActualHeight >= grid.MinHeight - 1);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void EmptyTaskFailureKeepsTheFailurePresenterReachable()
    {
        RunSta(() =>
        {
            var state = new TaskBannerContext
            {
                TaskPageLoadFailed = true,
                TaskPageErrorMessage = "Worker 没有返回任务列表。"
            };
            var view = new TaskCenterView { DataContext = state };
            var window = Show(view, 1000, 700);
            try
            {
                view.ApplyResponsiveLayout(1000, 700);
                PumpLayout(window);

                var banner = (Border)view.FindName("TaskStaleDataBanner")!;
                var errorPresenter = FindVisualChildren<WorkspaceStatePresenter>(view)
                    .Single(presenter => presenter.State == "Error");

                Assert.Equal(Visibility.Collapsed, banner.Visibility);
                Assert.Equal(Visibility.Visible, errorPresenter.Visibility);
                Assert.Same(state.RefreshCommand, errorPresenter.RetryCommand);
                Assert.Contains("任务记录暂时无法读取", errorPresenter.Message);
                Assert.DoesNotContain("Worker", errorPresenter.Message);
                var retry = (WpfButton)errorPresenter.Template!.FindName("RetryButton", errorPresenter)!;
                Assert.Equal(Visibility.Visible, retry.Visibility);
                Assert.Equal(1, InvokeButton(retry));
                Assert.Equal(1, state.RefreshCommand.ExecuteCount);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SaveStaleBannerKeepsRetryAndHistoryTableFloor()
    {
        RunSta(() =>
        {
            var state = new SaveBannerContext();
            state.Backups.Add(new BackupVersionDto { BackupId = "r07-save", FileCount = 1 });
            var view = new SaveCenterView { DataContext = state };
            var window = Show(view, 1040, 700);
            try
            {
                view.ApplyResponsiveLayout(1040, 700);
                PumpLayout(window);

                var banner = (Border)view.FindName("SaveDetailsStaleBanner")!;
                var frame = (Border)view.FindName("SaveHistoryTableFrame")!;
                var layout = (Grid)view.FindName("SaveHistoryLayout")!;
                var summary = (Border)view.FindName("SaveHistorySummaryCard")!;
                var summaryGrid = (Grid)view.FindName("SaveHistorySummaryGrid")!;
                var summaryContent = (StackPanel)view.FindName("SaveHistorySummaryContentStack")!;
                var pageScroll = (ScrollViewer)view.FindName("SaveHistoryPageScrollViewer")!;
                var grid = (DataGrid)view.FindName("SaveHistoryGrid")!;
                var retry = FindVisualChildren<WpfButton>(banner).Single(button => Equals(button.Content, "重试"));

                Assert.Single(FindVisualChildren<WpfButton>(banner));
                Assert.Equal(Visibility.Visible, banner.Visibility);
                Assert.True(banner.ActualHeight > 0,
                    $"Save stale banner has no arranged area: actual={banner.ActualHeight:0.##}, visible={banner.IsVisible}, visibility={banner.Visibility}, summary={summary.ActualHeight:0.##}, summaryGrid={summaryGrid.ActualHeight:0.##}, stack={summaryContent.ActualHeight:0.##}, layout={layout.ActualHeight:0.##}/{layout.MinHeight:0.##}, frame={frame.ActualHeight:0.##}, page={pageScroll.ActualHeight:0.##}");
                Assert.Same(state.LoadDetailsCommand, retry.Command);
                Assert.True(grid.MinHeight >= 236);
                Assert.True(grid.ActualHeight >= grid.MinHeight - 1,
                    $"Save history table floor: grid={grid.ActualHeight:0.##}/{grid.MinHeight:0.##}, frame={frame.ActualHeight:0.##}, page={pageScroll.ActualHeight:0.##}, viewport={pageScroll.ViewportHeight:0.##}, extent={pageScroll.ExtentHeight:0.##}, banner={banner.ActualHeight:0.##}");
                Assert.True(retry.IsEnabled, $"Save retry button disabled: type={retry.GetType().FullName}, visible={retry.IsVisible}, loaded={retry.IsLoaded}, canExecute={retry.Command?.CanExecute(retry.CommandParameter)}");
                Assert.True(retry.IsVisible, $"Save retry button not visible: type={retry.GetType().FullName}, enabled={retry.IsEnabled}, loaded={retry.IsLoaded}");
                Assert.Equal(1, InvokeButton(retry));
                Assert.Equal(1, state.LoadDetailsCommand.ExecuteCount);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void MaintenanceStaleBannerAndSafeModeKeepExplicitRecoveryActions()
    {
        RunSta(() =>
        {
            var state = new MaintenanceBannerContext();
            state.Findings.Add(new ValidationFindingDto
            {
                PlayniteId = "r07-maintenance",
                GameName = "维护预算测试",
                Severity = FindingSeverity.Warning,
                Code = "R07-MAINTENANCE",
                Title = "保留旧诊断",
                Detail = "本次刷新失败，保留上次诊断供只读查看。"
            });
            state.SelectedFinding = state.Findings[0];

            var view = new MaintenanceView { DataContext = state };
            var window = Show(view, 1040, 700);
            try
            {
                var tabs = (TabControl)view.FindName("MaintenanceTabControl")!;
                tabs.SelectedIndex = 4;
                view.ApplyResponsiveLayout(1040, 700);
                PumpLayout(window);

                var banner = (Border)view.FindName("MaintenanceStaleBanner")!;
                var grid = (DataGrid)view.FindName("MaintenanceAuditFindingsGrid")!;
                var retry = FindVisualChildren<WpfButton>(banner).Single(button => Equals(button.Content, "重试"));
                Assert.Single(FindVisualChildren<WpfButton>(banner));
                Assert.Equal(Visibility.Visible, banner.Visibility);
                Assert.Same(state.RefreshDiagnosticsCommand, retry.Command);
                Assert.True(grid.MinHeight >= 260);
                Assert.True(grid.ActualHeight >= grid.MinHeight - 1);
                Assert.Equal(1, InvokeButton(retry));
                Assert.Equal(1, state.RefreshDiagnosticsCommand.ExecuteCount);

                tabs.SelectedIndex = 0;
                var subTabs = (TabControl)view.FindName("MaintenanceDiagnosticsSubTabs")!;
                subTabs.SelectedIndex = 1;
                var moreActions = (Expander)view.FindName("MaintenanceActionsDisclosure")!;
                moreActions.IsExpanded = true;
                PumpLayout(window);
                var safeModeText = FindVisualChildren<TextBlock>(view)
                    .Single(text => text.Text != null && text.Text.IndexOf("安全模式已开启", StringComparison.Ordinal) >= 0);
                var safeModeBorder = FindVisualAncestor<Border>(safeModeText);
                var exit = FindVisualChildren<WpfButton>(safeModeBorder!).Single(button => Equals(button.Content, "恢复正常模式"));
                Assert.Single(FindVisualChildren<WpfButton>(safeModeBorder!));
                Assert.Equal(Visibility.Visible, safeModeBorder!.Visibility);
                Assert.Same(state.ExitSafeModeCommand, exit.Command);
                Assert.Equal(1, InvokeButton(exit));
                Assert.Equal(1, state.ExitSafeModeCommand.ExecuteCount);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window Show(UserControl view, double width, double height)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            Content = view,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            Opacity = 0.01
        };
        window.Show();
        return window;
    }

    private static void RunSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception caught) { exception = caught; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(exception);
    }

    private static void PumpLayout(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        window.UpdateLayout();
    }

    private static int InvokeButton(WpfButton button)
    {
        var clickCount = 0;
        RoutedEventHandler clicked = (_, _) => clickCount++;
        button.Click += clicked;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
        Assert.NotNull(peer);
        var invoke = Assert.IsAssignableFrom<IInvokeProvider>(peer!.GetPattern(PatternInterface.Invoke));
        invoke.Invoke();
        button.Dispatcher.Invoke(DispatcherPriority.Background, new Action(button.UpdateLayout));
        button.Click -= clicked;
        return clickCount;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root)
        where T : DependencyObject
    {
        if (root == null) yield break;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var nested in FindVisualChildren<T>(child)) yield return nested;
        }
    }

    private static T? FindVisualAncestor<T>(DependencyObject node)
        where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(node); current != null; current = VisualTreeHelper.GetParent(current))
            if (current is T match) return match;
        return null;
    }

    private sealed class TaskBannerContext : INotifyPropertyChanged
    {
        public ObservableCollection<TaskStatusDto> Tasks { get; } = new ObservableCollection<TaskStatusDto>();
        public ICollectionView TasksView { get; }
        public TaskStatusDto? SelectedTask { get; set; }
        public bool IsTaskPageLoading { get; set; }
        public bool TaskPageLoadFailed { get; set; }
        public string TaskPageErrorMessage { get; set; } = string.Empty;
        public bool TaskPageHasItems => Tasks.Count > 0;
        public string? StateOverride { get; set; }
        public string TaskPageState => StateOverride ?? (TaskPageLoadFailed ? (TaskPageHasItems ? "ErrorWithData" : "Error") : "Ready");
        public string TaskPageStatusSummary => TaskPageLoadFailed
            ? (TaskPageHasItems ? "读取失败，已保留旧数据。" : "读取任务失败，请重试。")
            : IsTaskPageLoading ? "正在刷新，已保留旧数据。" : "最近更新：合成时间";
        public TestCommand RefreshCommand { get; } = new TestCommand();
        public TestCommand ClearTaskFiltersCommand { get; } = new TestCommand();
        public int TaskTotalCount => Tasks.Count;
        public string TaskTotalCountLabel => "任务总数";
        public int RunningTaskCount => 0;
        public string TaskWaitingSummary => string.Empty;
        public int RetryableTaskCount => 0;
        public string TaskRetrySummary => string.Empty;
        public int CompletedTaskCount => 0;
        public string TaskLoadedSummary => "合成数据";
        public string TaskActiveFiltersSummary => string.Empty;
        public bool TaskHasActiveFilters => false;
        public bool TaskHistoryHasMore => false;
        public bool IsCancellingTask => false;

        public TaskBannerContext()
        {
            TasksView = new ListCollectionView((IList)Tasks);
            Tasks.CollectionChanged += (_, __) => NotifyState();
        }

        public void NotifyState()
        {
            foreach (var name in new[]
            {
                nameof(IsTaskPageLoading), nameof(TaskPageLoadFailed), nameof(TaskPageErrorMessage),
                nameof(TaskPageHasItems), nameof(TaskPageState), nameof(TaskPageStatusSummary), nameof(TaskTotalCount)
            })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class SaveBannerContext
    {
        public ObservableCollection<BackupVersionDto> Backups { get; } = new ObservableCollection<BackupVersionDto>();
        public ObservableCollection<SavePathCandidateDto> SaveCandidates { get; } = new ObservableCollection<SavePathCandidateDto>();
        public int SaveTabIndex { get; set; }
        public object? SelectedGame => null;
        public object? SelectedBackup { get; set; }
        public object? SelectedCandidate { get; set; }
        public TestCommand LoadDetailsCommand { get; } = new TestCommand();
        public string SaveDetailsState => "Stale";
        public string SaveDetailsPresenterState => "Degraded";
        public string SaveDetailsStateTitle => "存档列表显示已过期";
        public string SaveDetailsStateMessage => "仍保留上次成功读取的内容。";
        public string SaveDetailsStateDetail => "本次刷新失败，保留上次成功读取的内容。";
        public bool SaveHistoryStateOverlayVisible => false;
        public bool SaveCandidateStateOverlayVisible => false;
        public bool SaveDetailsStaleVisible => true;
        public string SaveCandidateEmptyText => "暂无待处理候选。";
    }

    private sealed class MaintenanceBannerContext
    {
        public ObservableCollection<ValidationFindingDto> Findings { get; } = new ObservableCollection<ValidationFindingDto>();
        public ObservableCollection<object> Audit { get; } = new ObservableCollection<object>();
        public ValidationFindingDto? SelectedFinding { get; set; }
        public int MaintenanceTabIndex { get; set; } = 0;
        public string MaintenanceState => "Stale";
        public string MaintenancePresenterState => "Degraded";
        public string MaintenanceStateTitle => "维护信息显示已过期";
        public string MaintenanceStateMessage => "仍保留上次成功读取的诊断信息。";
        public string MaintenanceStateDetail => "本次刷新失败，保留上次成功读取的诊断信息。";
        public bool MaintenanceStateOverlayVisible => false;
        public bool MaintenanceStaleVisible => true;
        public bool IsWorkerOffline => false;
        public bool IsCloudDegraded => false;
        public WorkerSettingsSnapshotDto Snapshot { get; } = new WorkerSettingsSnapshotDto { SafeModeEnabled = true };
        public TestCommand RefreshDiagnosticsCommand { get; } = new TestCommand();
        public TestCommand ExitSafeModeCommand { get; } = new TestCommand();
    }

    private sealed class TestCommand : ICommand
    {
        public int ExecuteCount { get; private set; }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => ExecuteCount++;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
