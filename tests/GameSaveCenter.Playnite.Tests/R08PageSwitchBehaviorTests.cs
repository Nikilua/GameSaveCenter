using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;
using Xunit.Abstractions;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R08ProductionMotionWpf")]
public sealed class R08PageSwitchBehaviorTests
{
    private readonly ITestOutputHelper output;

    public R08PageSwitchBehaviorTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    [Fact]
    public void CachedProductionPagesPreserveBindingSelectionAndScrollAcrossNavigation()
    {
        Exception? exception = null;
        var samples = new List<NavigationSample>();

        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var shell = new AcrylicProductionShellView();
                shell.MotionEnabledProvider = () => false;
                shell.SystemMotionEnabledProviderForAudit = () => true;
                var initialized = 0;
                shell.InitializeWorkspaceAppearance = _ => initialized++;
                Assert.Empty(shell.WorkspaceViews);
                var firstPage = shell.GetPage(WorkspaceKind.Overview);
                Assert.Same(firstPage, Assert.Single(shell.WorkspaceViews));
                Assert.Null(shell.GetWorkspaceView(WorkspaceKind.Tasks));
                Assert.Same(firstPage, shell.GetPage(WorkspaceKind.Overview));
                Assert.Equal(1, initialized);
                foreach (WorkspaceKind workspaceToCache in Enum.GetValues(typeof(WorkspaceKind)))
                    shell.GetPage(workspaceToCache);
                Assert.Equal(7, initialized);

                var viewModel = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
                typeof(DashboardViewModel)
                    .GetField("gamePicker", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(viewModel, new GamePickerViewModel());
                typeof(DashboardViewModel)
                    .GetField("navigationHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(viewModel, new WorkspaceNavigationStack());
                typeof(AcrylicProductionShellView)
                    .GetField("viewModel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(shell, viewModel);

                // Keep page construction real while preventing an uninitialized VM
                // from starting any business subscriptions in the page Loaded hooks.
                foreach (var page in shell.WorkspaceViews)
                    page.DataContext = new object();

                var taskPage = shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks)!;
                var taskGrid = (DataGrid)typeof(TaskCenterView)
                    .GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var tasks = Enumerable.Range(0, 96)
                    .Select(index => new TaskStatusDto
                    {
                        TaskId = "r08-05-task-" + index,
                        TaskType = "Validation",
                        GameName = "合成游戏 " + index,
                        State = TaskState.Succeeded,
                        Message = "合成任务完成"
                    })
                    .ToList();
                taskGrid.ItemsSource = tasks;

                window = new Window
                {
                    Content = shell,
                    Width = 1366,
                    Height = 900,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    WindowStyle = WindowStyle.None,
                    Opacity = 0.01
                };

                shell.NavigateTo(WorkspaceKind.Tasks);
                window.Show();
                FlushLayout(window);
                taskGrid.SelectedItem = tasks[55];
                FlushLayout(window);

                var gridScrollViewer = FindVisualChild<ScrollViewer>(taskGrid);
                if (gridScrollViewer == null || gridScrollViewer.ScrollableHeight <= 0)
                    throw new InvalidOperationException("The synthetic task grid did not expose a finite scroll viewport.");

                var targetOffset = Math.Min(10d, gridScrollViewer.ScrollableHeight);
                gridScrollViewer.ScrollToVerticalOffset(targetOffset);
                FlushLayout(window);
                var offsetBefore = gridScrollViewer.VerticalOffset;
                var selectedBefore = taskGrid.SelectedItem;
                var dataContextBefore = taskPage.DataContext;
                var taskPageReference = taskPage;
                var measureBeforeSwitch = shell.MeasurePassesForAudit;
                var arrangeBeforeSwitch = shell.ArrangePassesForAudit;

                shell.NavigateTo(WorkspaceKind.Media);
                FlushLayout(window);
                var measureAfterMedia = shell.MeasurePassesForAudit;
                var arrangeAfterMedia = shell.ArrangePassesForAudit;

                shell.NavigateTo(WorkspaceKind.Tasks);
                FlushLayout(window);
                var measureAfterTasks = shell.MeasurePassesForAudit;
                var arrangeAfterTasks = shell.ArrangePassesForAudit;
                var offsetAfter = gridScrollViewer.VerticalOffset;

                Assert.Same(taskPageReference, shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks));
                Assert.Same(taskPageReference, ((ContentControl)shell.PageHostForAudit).Content);
                Assert.Same(dataContextBefore, taskPage.DataContext);
                Assert.Same(tasks, taskGrid.ItemsSource);
                Assert.Same(selectedBefore, taskGrid.SelectedItem);
                Assert.InRange(Math.Abs(offsetAfter - offsetBefore), 0, 0.1);
                Assert.True(measureAfterMedia > measureBeforeSwitch, "Replacing the active page should cause a measurable host layout pass.");
                Assert.True(arrangeAfterMedia > arrangeBeforeSwitch, "Replacing the active page should cause a measurable host arrange pass.");
                Assert.True(measureAfterTasks > measureAfterMedia, "Returning to the cached page should complete a measurable host layout pass.");
                Assert.True(arrangeAfterTasks > arrangeAfterMedia, "Returning to the cached page should complete a measurable host arrange pass.");

                var measureBeforeSamePage = shell.MeasurePassesForAudit;
                var arrangeBeforeSamePage = shell.ArrangePassesForAudit;
                shell.NavigateTo(WorkspaceKind.Tasks);
                FlushLayout(window);
                Assert.Equal(measureBeforeSamePage, shell.MeasurePassesForAudit);
                Assert.Equal(arrangeBeforeSamePage, shell.ArrangePassesForAudit);

                var pageHost = (FrameworkElement)shell.PageHostForAudit;
                Assert.Equal(1, pageHost.Opacity);
                Assert.Null(pageHost.Effect);
                Assert.True(pageHost.RenderTransform == null || pageHost.RenderTransform == Transform.Identity);

                samples.Add(new NavigationSample(
                    offsetBefore,
                    offsetAfter,
                    measureAfterMedia - measureBeforeSwitch,
                    arrangeAfterMedia - arrangeBeforeSwitch,
                    measureAfterTasks - measureAfterMedia,
                    arrangeAfterTasks - arrangeAfterMedia,
                    taskPageReference == shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks),
                    ReferenceEquals(selectedBefore, taskGrid.SelectedItem)));
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Single(samples);
        output.WriteLine(samples[0].ToString());
    }

    [Fact]
    public void ResponsiveLayoutUpdatesOnlyTheHostedPageAndRefreshesItOnActivation()
    {
        Exception? exception = null;
        var observation = string.Empty;
        var thread = new Thread(() =>
        {
            try
            {
                var shell = new AcrylicProductionShellView();
                foreach (WorkspaceKind workspaceToCache in Enum.GetValues(typeof(WorkspaceKind)))
                    shell.GetPage(workspaceToCache);

                foreach (var page in shell.WorkspaceViews)
                    page.DataContext = new object();

                var taskPage = shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks)!;
                var mediaPage = shell.GetWorkspaceView<MediaCenterView>(WorkspaceKind.Media)!;
                var pageHost = (ContentControl)shell.PageHostForAudit;

                pageHost.Content = taskPage;
                shell.ApplyResponsiveLayout(1366, 900);
                var taskWidthAtWide = ReadResponsiveWidth(taskPage);
                var mediaWidthWhileDetached = ReadResponsiveWidth(mediaPage);

                pageHost.Content = mediaPage;
                shell.ApplyResponsiveLayout(1040, 700);
                var mediaWidthAtStandard = ReadResponsiveWidth(mediaPage);
                var taskWidthWhileDetached = ReadResponsiveWidth(taskPage);

                pageHost.Content = taskPage;
                shell.ApplyResponsiveLayout(980, 640);
                var taskWidthAtCompact = ReadResponsiveWidth(taskPage);

                Assert.Equal(1366d, taskWidthAtWide);
                Assert.Equal(0d, mediaWidthWhileDetached);
                Assert.Equal(1040d, mediaWidthAtStandard);
                Assert.Equal(1366d, taskWidthWhileDetached);
                Assert.Equal(980d, taskWidthAtCompact);
                observation = $"task=1366→980, media=0→1040, detached widths unchanged";
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.False(string.IsNullOrWhiteSpace(observation));
        output.WriteLine(observation);

        static double ReadResponsiveWidth(UserControl page)
        {
            var field = page.GetType().GetField("responsiveWidth", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (double)field!.GetValue(page)!;
        }
    }

    [Fact]
    public void CachedWorkspacePagesRestoreTabsAndTaskFiltersWithoutRefreshing()
    {
        Exception? exception = null;
        var summary = string.Empty;
        var thread = new Thread(() =>
        {
            var phase = "initialize cached pages";
            Window? window = null;
            try
            {
                var shell = new AcrylicProductionShellView();
                foreach (WorkspaceKind workspaceToCache in Enum.GetValues(typeof(WorkspaceKind)))
                    shell.GetPage(workspaceToCache);

                var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
                typeof(DashboardViewModel)
                    .GetField("gamePicker", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, new GamePickerViewModel());
                typeof(DashboardViewModel)
                    .GetField("navigationHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, new WorkspaceNavigationStack());
                typeof(AcrylicProductionShellView)
                    .GetField("viewModel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(shell, dashboard);

                // Bind production controls to a state-only fixture. No worker, repository,
                // Playnite profile, or query service is attached to these synthetic pages.
                var state = new NavigationViewState();
                foreach (var page in shell.WorkspaceViews)
                    page.DataContext = state;

                var taskPage = shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks)!;
                var mediaPage = shell.GetWorkspaceView<MediaCenterView>(WorkspaceKind.Media)!;
                var savePage = shell.GetWorkspaceView<SaveCenterView>(WorkspaceKind.Saves)!;
                var maintenancePage = shell.GetWorkspaceView<MaintenanceView>(WorkspaceKind.Maintenance)!;
                var taskGrid = (DataGrid)typeof(TaskCenterView)
                    .GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var tasks = Enumerable.Range(0, 96)
                    .Select(index => new TaskStatusDto
                    {
                        TaskId = "q11-07-task-" + index,
                        TaskType = "媒体归类",
                        GameName = "失败保留 合成游戏 " + index,
                        State = TaskState.Failed,
                        Message = "保留筛选和选择"
                    })
                    .ToList();
                taskGrid.ItemsSource = tasks;

                window = new Window
                {
                    Content = shell,
                    Width = 1366,
                    Height = 900,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    WindowStyle = WindowStyle.None,
                    Opacity = 0.01
                };

                shell.NavigateTo(WorkspaceKind.Tasks);
                window.Show();
                FlushLayout(window);

                var search = (TextBox)typeof(TaskCenterView)
                    .GetField("TaskSearchTextBox", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var status = (ComboBox)typeof(TaskCenterView)
                    .GetField("TaskStatusFilterComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var type = (ComboBox)typeof(TaskCenterView)
                    .GetField("TaskTypeFilterComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var scope = (ComboBox)typeof(TaskCenterView)
                    .GetField("TaskHistoryScopeComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;
                var range = (ComboBox)typeof(TaskCenterView)
                    .GetField("TaskHistoryRangeComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(taskPage)!;

                phase = "verify initial task filter values";
                Assert.True(object.Equals(state.TaskSearchText, search.Text), $"TaskSearchText: source='{state.TaskSearchText ?? "<null>"}', control='{search.Text ?? "<null>"}'.");
                Assert.True(object.Equals(state.TaskStatusFilter, status.SelectedItem), $"TaskStatusFilter: source='{state.TaskStatusFilter ?? "<null>"}', control='{status.SelectedItem ?? "<null>"}'.");
                Assert.True(object.Equals(state.TaskTypeFilter, type.SelectedItem), $"TaskTypeFilter: source='{state.TaskTypeFilter ?? "<null>"}', control='{type.SelectedItem ?? "<null>"}'.");
                Assert.True(object.Equals(state.TaskHistoryScope, scope.SelectedItem), $"TaskHistoryScope: source='{state.TaskHistoryScope ?? "<null>"}', control='{scope.SelectedItem ?? "<null>"}'.");
                Assert.True(object.Equals(state.TaskHistoryRange, range.SelectedItem), $"TaskHistoryRange: source='{state.TaskHistoryRange ?? "<null>"}', control='{range.SelectedItem ?? "<null>"}'.");

                search.Text = "失败保留";
                status.SelectedItem = "失败";
                type.SelectedItem = "媒体归类";
                scope.SelectedItem = "全部历史";
                range.SelectedItem = "近30天";
                FlushLayout(window);
                Assert.Equal("失败保留", state.TaskSearchText);
                Assert.Equal("失败", state.TaskStatusFilter);
                Assert.Equal("媒体归类", state.TaskTypeFilter);
                Assert.Equal("全部历史", state.TaskHistoryScope);
                Assert.Equal("近30天", state.TaskHistoryRange);

                taskGrid.SelectedItem = tasks[55];
                FlushLayout(window);
                var taskScrollViewer = FindVisualChild<ScrollViewer>(taskGrid)
                    ?? throw new InvalidOperationException("The synthetic task grid did not expose its scroll viewer.");
                if (taskScrollViewer.ScrollableHeight <= 0)
                    throw new InvalidOperationException("The synthetic task grid did not expose a finite scroll viewport.");
                taskScrollViewer.ScrollToVerticalOffset(Math.Min(18d, taskScrollViewer.ScrollableHeight));
                FlushLayout(window);
                var taskOffsetBefore = taskScrollViewer.VerticalOffset;
                var taskSelectionBefore = taskGrid.SelectedItem;
                var taskItemsBefore = taskGrid.ItemsSource;
                var taskPageBefore = taskPage;
                var mediaPageBefore = mediaPage;
                var savePageBefore = savePage;
                var maintenancePageBefore = maintenancePage;
                var taskDataContextBefore = taskPage.DataContext;

                shell.NavigateTo(WorkspaceKind.Media);
                FlushLayout(window);
                var mediaTabs = (TabControl)typeof(MediaCenterView)
                    .GetField("MediaTabControl", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(mediaPage)!;
                mediaTabs.SelectedIndex = 2;
                FlushLayout(window);
                Assert.Equal(state.MediaTabIndex, mediaTabs.SelectedIndex);
                Assert.Equal(2, state.MediaTabIndex);

                shell.NavigateTo(WorkspaceKind.Saves);
                FlushLayout(window);
                var saveTabs = FindVisualChild<TabControl>(savePage)
                    ?? throw new InvalidOperationException("The production save page did not expose its workspace tabs.");
                saveTabs.SelectedIndex = 3;
                FlushLayout(window);
                Assert.Equal(state.SaveTabIndex, saveTabs.SelectedIndex);
                Assert.Equal(3, state.SaveTabIndex);

                shell.NavigateTo(WorkspaceKind.Maintenance);
                FlushLayout(window);
                var maintenanceTabs = (TabControl)typeof(MaintenanceView)
                    .GetField("MaintenanceTabControl", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(maintenancePage)!;
                maintenanceTabs.SelectedIndex = 5;
                FlushLayout(window);
                Assert.Equal(state.MaintenanceTabIndex, maintenanceTabs.SelectedIndex);
                Assert.Equal(5, state.MaintenanceTabIndex);

                shell.NavigateTo(WorkspaceKind.Overview);
                FlushLayout(window);
                shell.NavigateTo(WorkspaceKind.Tasks);
                FlushLayout(window);

                phase = "verify task filter values after page round trip";
                Assert.Same(taskPageBefore, shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks));
                Assert.Same(taskDataContextBefore, taskPage.DataContext);
                Assert.Same(taskItemsBefore, taskGrid.ItemsSource);
                Assert.Same(taskSelectionBefore, taskGrid.SelectedItem);
                Assert.InRange(Math.Abs(taskOffsetBefore - taskScrollViewer.VerticalOffset), 0, 0.1);
                Assert.Equal("失败", status.SelectedItem);
                Assert.Equal("媒体归类", type.SelectedItem);
                Assert.Equal("全部历史", scope.SelectedItem);
                Assert.Equal("近30天", range.SelectedItem);
                Assert.Equal("失败保留", search.Text);

                shell.NavigateTo(WorkspaceKind.Media);
                FlushLayout(window);
                Assert.Same(mediaPageBefore, shell.GetWorkspaceView<MediaCenterView>(WorkspaceKind.Media));
                Assert.Equal(state.MediaTabIndex, mediaTabs.SelectedIndex);

                shell.NavigateTo(WorkspaceKind.Saves);
                FlushLayout(window);
                Assert.Same(savePageBefore, shell.GetWorkspaceView<SaveCenterView>(WorkspaceKind.Saves));
                Assert.Same(saveTabs, FindVisualChild<TabControl>(savePage));
                Assert.Equal(state.SaveTabIndex, saveTabs.SelectedIndex);

                shell.NavigateTo(WorkspaceKind.Maintenance);
                FlushLayout(window);
                Assert.Same(maintenancePageBefore, shell.GetWorkspaceView<MaintenanceView>(WorkspaceKind.Maintenance));
                Assert.Equal(state.MaintenanceTabIndex, maintenanceTabs.SelectedIndex);
                Assert.Same(dashboard, typeof(AcrylicProductionShellView)
                    .GetField("viewModel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(shell));
                Assert.Equal(0, state.RefreshCommand.ExecutionCount);
                Assert.Equal(96, taskGrid.Items.Count);

                summary = $"task filters retained; tabs media/save/maintenance={mediaTabs.SelectedIndex}/{saveTabs.SelectedIndex}/{maintenanceTabs.SelectedIndex}; "
                    + $"task selection={((TaskStatusDto)taskGrid.SelectedItem).TaskId}; scroll={taskOffsetBefore:0.##}->{taskScrollViewer.VerticalOffset:0.##}; "
                    + $"cached pages retained; refresh executions={state.RefreshCommand.ExecutionCount}";

                var visualOutputRoot = Environment.GetEnvironmentVariable("GSC_Q11_07_VISUAL_OUTPUT");
                if (!string.IsNullOrWhiteSpace(visualOutputRoot))
                {
                    Directory.CreateDirectory(visualOutputRoot);
                    var reportPath = Path.Combine(visualOutputRoot, "q11-07-workspace-return-captures.txt");
                    File.WriteAllText(
                        reportPath,
                        "RenderTargetBitmap of the cached production shell/pages with synthetic navigation state at 96 DPI; not a screen capture, Playnite host, or physical-DPI measurement."
                            + Environment.NewLine);

                    var pages = new[]
                    {
                        (Kind: WorkspaceKind.Tasks, Name: "TaskCenter", Page: (UserControl)taskPage,
                            State: $"filters={search.Text}/{status.SelectedItem}/{type.SelectedItem}/{scope.SelectedItem}/{range.SelectedItem}; selected={((TaskStatusDto)taskGrid.SelectedItem).TaskId}; scroll={taskScrollViewer.VerticalOffset.ToString("0.##", CultureInfo.InvariantCulture)} DIP"),
                        (Kind: WorkspaceKind.Media, Name: "MediaCenter", Page: (UserControl)mediaPage,
                            State: $"selectedTab={mediaTabs.SelectedIndex}; stateIndex={state.MediaTabIndex}"),
                        (Kind: WorkspaceKind.Saves, Name: "SaveCenter", Page: (UserControl)savePage,
                            State: $"selectedTab={saveTabs.SelectedIndex}; stateIndex={state.SaveTabIndex}"),
                        (Kind: WorkspaceKind.Maintenance, Name: "Maintenance", Page: (UserControl)maintenancePage,
                            State: $"selectedTab={maintenanceTabs.SelectedIndex}; stateIndex={state.MaintenanceTabIndex}")
                    };

                    foreach (var theme in new[] { GameSaveCenterThemeMode.Light, GameSaveCenterThemeMode.Dark })
                    {
                        ApplyTheme(shell, theme);
                        foreach (var capture in pages)
                        {
                            phase = $"capture {capture.Name} {theme}";
                            shell.NavigateTo(capture.Kind);
                            FlushLayout(window);
                            Assert.Same(capture.Page, ((ContentControl)shell.PageHostForAudit).Content);
                            Assert.True(capture.Page.IsVisible && capture.Page.ActualWidth > 0 && capture.Page.ActualHeight > 0,
                                $"{capture.Name}/{theme}: cached production page was not visibly laid out for capture.");
                            CaptureQ1107WorkspaceState(
                                visualOutputRoot,
                                reportPath,
                                shell,
                                window,
                                capture.Page,
                                capture.Name,
                                theme,
                                capture.State);
                        }
                    }

                    phase = "verify state after themed visual captures";
                    Assert.Equal("失败保留", search.Text);
                    Assert.Equal("失败", status.SelectedItem);
                    Assert.Equal("媒体归类", type.SelectedItem);
                    Assert.Equal("全部历史", scope.SelectedItem);
                    Assert.Equal("近30天", range.SelectedItem);
                    Assert.Same(taskSelectionBefore, taskGrid.SelectedItem);
                    Assert.InRange(Math.Abs(taskOffsetBefore - taskScrollViewer.VerticalOffset), 0, 0.1);
                    Assert.Equal(2, mediaTabs.SelectedIndex);
                    Assert.Equal(3, saveTabs.SelectedIndex);
                    Assert.Equal(5, maintenanceTabs.SelectedIndex);
                    Assert.Equal(0, state.RefreshCommand.ExecutionCount);
                }
            }
            catch (Exception caught)
            {
                exception = new InvalidOperationException($"Page navigation verification failed during: {phase}.", caught);
            }
            finally
            {
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.True(exception == null, exception?.ToString());
        Assert.False(string.IsNullOrWhiteSpace(summary));
        output.WriteLine(summary);
    }

    [Fact]
    public void RapidNavigationUpdatesPageTitleSelectionAndKeepsFocusOnTheChosenNavigationItem()
    {
        Exception? exception = null;
        var observation = string.Empty;
        RuntimeMotionEvidence? motionEvidence = null;

        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var shell = new AcrylicProductionShellView();
                shell.MotionEnabledProvider = () => true;
                shell.SystemMotionEnabledProviderForAudit = () => true;
                foreach (WorkspaceKind workspaceToCache in Enum.GetValues(typeof(WorkspaceKind)))
                    shell.GetPage(workspaceToCache);

                var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
                var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
                typeof(DashboardViewModel)
                    .GetField("plugin", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, plugin);
                typeof(DashboardViewModel)
                    .GetField("gamePicker", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, new GamePickerViewModel());
                typeof(DashboardViewModel)
                    .GetField("navigationHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, new WorkspaceNavigationStack());
                typeof(AcrylicProductionShellView)
                    .GetField("viewModel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(shell, dashboard);

                // Production views remain real, but state-only DataContexts prevent Loaded
                // hooks from attaching a Worker/repository or issuing business queries.
                foreach (var page in shell.WorkspaceViews)
                    page.DataContext = new object();

                window = new Window
                {
                    Content = shell,
                    Width = 1366,
                    Height = 900,
                    ShowInTaskbar = false,
                    ShowActivated = true,
                    WindowStyle = WindowStyle.None,
                    Opacity = 0.01
                };

                shell.NavigateTo(WorkspaceKind.Overview);
                window.Show();
                window.Activate();
                FlushLayout(window);

                var overviewNavigation = (RadioButton)shell.FindName("NavOverview")!;
                var tasksNavigation = (RadioButton)shell.FindName("NavTasks")!;
                var navigationItems = new[]
                {
                    overviewNavigation,
                    (RadioButton)shell.FindName("NavSaves")!,
                    (RadioButton)shell.FindName("NavTrainers")!,
                    (RadioButton)shell.FindName("NavMedia")!,
                    tasksNavigation,
                    (RadioButton)shell.FindName("NavMaintenance")!
                };
                var pageHost = (ContentControl)shell.PageHostForAudit;
                motionEvidence = new RuntimeMotionEvidence("page-navigation");
                var title = (TextBlock)shell.FindName("PageTitleText")!;
                var route = new[]
                {
                    (WorkspaceKind.Tasks, tasksNavigation, "任务中心"),
                    (WorkspaceKind.Overview, overviewNavigation, "首页"),
                    (WorkspaceKind.Tasks, tasksNavigation, "任务中心"),
                    (WorkspaceKind.Overview, overviewNavigation, "首页"),
                    (WorkspaceKind.Tasks, tasksNavigation, "任务中心"),
                    (WorkspaceKind.Overview, overviewNavigation, "首页"),
                    (WorkspaceKind.Tasks, tasksNavigation, "任务中心")
                };

                var completedRoutes = 0;
                var help = (System.Windows.Controls.Primitives.Popup)shell.FindName("KeyboardShortcutHelpPopup")!;
                var helpButton = (Button)shell.FindName("HeaderKeyboardHelpButton")!;
                var taskView = shell.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks)!;
                taskView.UiAnimationsEnabled = true;
                taskView.SystemMotionEnabledProviderForAudit = () => true;
                var taskGrid = (DataGrid)taskView.FindName("TaskGrid")!;
                System.Windows.Data.BindingOperations.ClearBinding(taskGrid, DataGrid.SelectedItemProperty);
                taskGrid.ItemsSource = Enumerable.Range(0, 8).Select(_ => new object()).ToArray();
                var inspector = (Border)taskView.FindName("TaskDetailInspectorFrame")!;
                var detailsOpen = (Button)taskView.FindName("TaskCompactDetailsButton")!;
                var detailsClose = (Button)taskView.FindName("TaskCompactCloseDetailsButton")!;
                window.Width = 1040;
                window.Height = 700;
                foreach (var (workspace, navigation, expectedTitle) in Enumerable.Range(0, 5).SelectMany(index => index == 0 ? route : route.Skip(1)))
                {
                    ApplyTheme(shell, completedRoutes % 2 == 0 ? GameSaveCenterThemeMode.Light : GameSaveCenterThemeMode.Dark);
                    helpButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.True(help.IsOpen, $"Help did not open at route {completedRoutes}/{workspace}");
                    var focusRequestAccepted = navigation.Focus();
                    var keyboardFocus = Keyboard.Focus(navigation);
                    if (!ReferenceEquals(Keyboard.FocusedElement, navigation))
                    {
                        var focusedType = Keyboard.FocusedElement?.GetType().FullName ?? "null";
                        var requestedType = keyboardFocus?.GetType().FullName ?? "null";
                        throw new InvalidOperationException(
                            $"Could not establish keyboard focus on {workspace} navigation; " +
                            $"windowActive={window.IsActive}; loaded={navigation.IsLoaded}; visible={navigation.IsVisible}; " +
                            $"enabled={navigation.IsEnabled}; focusable={navigation.Focusable}; tabStop={navigation.IsTabStop}; " +
                            $"focusRequestAccepted={focusRequestAccepted}; requested={requestedType}; focused={focusedType}.");
                    }

                    // Changing IsChecked raises the real RadioButton Checked route and
                    // reaches production OnNavChecked; only Overview/Tasks are used so
                    // the isolated fixture cannot start game-scoped loads.
                    if (completedRoutes == 0)
                        motionEvidence.Track("overview-to-tasks", pageHost);
                    else if (completedRoutes == 1)
                        motionEvidence.Track("rapid-reverse-to-overview", pageHost);
                    navigation.IsChecked = true;

                    Assert.False(help.IsOpen);
                    Assert.Equal(workspace, dashboard.CurrentWorkspace);
                    Assert.Same(shell.GetWorkspaceView(workspace), pageHost.Content);
                    Assert.Equal(expectedTitle, title.Text);
                    Assert.Single(navigationItems, item => item.IsChecked == true);
                    Assert.True(navigation.IsChecked, $"Navigation not selected at route {completedRoutes}/{workspace}");
                    Assert.Same(navigation, Keyboard.FocusedElement);
                    Assert.Null(pageHost.Effect);
                    if (completedRoutes == 0)
                    {
                        FlushLayout(window);
                        var opacitySource = DependencyPropertyHelper.GetValueSource(pageHost, UIElement.OpacityProperty);
                        Assert.True(opacitySource.IsAnimated,
                            $"Page entrance was not active after {workspace}: opacity={pageHost.Opacity:0.###}, source={opacitySource.BaseValueSource}, motionEnabled={shell.SidebarMotionEnabledForAudit}, loaded={pageHost.IsLoaded}, fast={GscMotion.Fast.TotalMilliseconds:0.###}ms.");
                        Assert.IsType<TranslateTransform>(pageHost.RenderTransform);
                    }
                    if (workspace == WorkspaceKind.Tasks)
                    {
                        FlushLayout(window);
                        taskGrid.SelectedIndex = 0;
                        taskView.ApplyResponsiveLayout(960, 640);
                        detailsOpen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert.Equal(Visibility.Visible, inspector.Visibility);
                        Assert.True(inspector.IsHitTestVisible);
                        detailsClose.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert.False(inspector.IsHitTestVisible);
                        // The next navigation interrupts this exit. It must revoke the
                        // old clock without changing the synthetic task selection.
                        navigation.Focus();
                    }
                    else
                    {
                        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                        Assert.False(DependencyPropertyHelper.GetValueSource(inspector, UIElement.OpacityProperty).IsAnimated);
                        // A detached page can inherit an effective false hit-test value;
                        // verify its own lock is cleared, then verify effective hit testing
                        // again when the next Tasks route actually displays the inspector.
                        Assert.Equal(true, inspector.ReadLocalValue(UIElement.IsHitTestVisibleProperty));
                        Assert.False((bool)typeof(TaskCenterView).GetField("taskInspectorClosing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(taskView)!);
                    }
                    if (motionEvidence.Enabled && completedRoutes == 0)
                        PumpDispatcherFor(TimeSpan.FromMilliseconds(95));
                    else if (motionEvidence.Enabled && completedRoutes == 1)
                    {
                        PumpDispatcherFor(TimeSpan.FromMilliseconds(240));
                        motionEvidence.Track("rapid-reverse-settled", pageHost);
                        motionEvidence.Stop();
                    }
                    completedRoutes++;
                }

                FlushLayout(window);
                PumpDispatcherFor(TimeSpan.FromMilliseconds(260));
                FlushLayout(window);
                var entranceDeadline = DateTime.UtcNow.AddSeconds(2);
                while (DependencyPropertyHelper.GetValueSource(pageHost, UIElement.OpacityProperty).IsAnimated &&
                       DateTime.UtcNow < entranceDeadline)
                {
                    // A hidden desktop may deliver the final composition tick later
                    // than the nominal duration. Keep pumping until the real clock
                    // completes, with a bounded failure if it never settles.
                    PumpDispatcherFor(TimeSpan.FromMilliseconds(16));
                    FlushLayout(window);
                }
                Assert.Same(shell.GetWorkspaceView(WorkspaceKind.Tasks), pageHost.Content);
                Assert.Equal("任务中心", title.Text);
                Assert.Same(tasksNavigation, Keyboard.FocusedElement);
                Assert.False(DependencyPropertyHelper.GetValueSource(pageHost, UIElement.OpacityProperty).IsAnimated,
                    "Rapid navigation should settle its latest page entrance within the bounded wait.");
                Assert.Equal(1, pageHost.Opacity);
                Assert.Null(pageHost.Effect);
                var pageTranslation = Assert.IsType<TranslateTransform>(pageHost.RenderTransform);
                Assert.Equal(0, pageTranslation.Y);
                Assert.False(DependencyPropertyHelper.GetValueSource(pageHost, UIElement.OpacityProperty).IsAnimated);
                Assert.False(DependencyPropertyHelper.GetValueSource(pageTranslation, TranslateTransform.YProperty).IsAnimated);
                // Leave while the render-only entrance is active. Unload must close
                // native popups and revoke clocks without touching the dashboard state.
                GscMotion.AnimateEntrance(pageHost, 6, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
                helpButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(help.IsOpen);
                window.Content = null;
                FlushLayout(window);
                Assert.False(help.IsOpen);
                Assert.False(DependencyPropertyHelper.GetValueSource(pageHost, UIElement.OpacityProperty).IsAnimated);
                Assert.Equal(1, pageHost.Opacity);
                Assert.Equal(WorkspaceKind.Tasks, dashboard.CurrentWorkspace);
                observation = $"routes={completedRoutes}; final={dashboard.CurrentWorkspace}; title={title.Text}; focus=NavTasks; pageEffects=none";
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                motionEvidence?.Dispose();
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.False(string.IsNullOrWhiteSpace(observation));
        output.WriteLine(observation);
    }

    [Fact]
    public void ProductionPageHostUsesLightEntranceOnlyWhenContentChangesAndNeverBlurs()
    {
        var root = TestRepositoryContext.Root;
        var source = System.IO.File.ReadAllText(System.IO.Path.Combine(
            root, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml.cs"));
        var markup = System.IO.File.ReadAllText(System.IO.Path.Combine(
            root, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));

        Assert.Contains("var contentChanged = !ReferenceEquals(PageHost.Content, page);", source);
        Assert.Contains("if (contentChanged)", source);
        Assert.Contains("PageHost.Content = page;", source);
        Assert.Contains("GscMotion.AnimateEntrance(PageHost, 0, direction * 12, GscMotion.Transition, GscMotion.Normal);", source);
        Assert.Contains("GscMotion.Normalize(PageHost);", source);
        Assert.DoesNotContain("BlurEffect", markup);
        Assert.DoesNotContain("PageHost.Effect", source);
    }

    private static void ApplyTheme(FrameworkElement host, GameSaveCenterThemeMode mode)
    {
        var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(
            host,
            glassEnabled: true,
            strengthPercent: 78,
            themeMode: mode,
            highContrastOverride: false);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(
            host.Resources,
            palette,
            glassEnabled: true,
            motionEnabled: true);
        host.UpdateLayout();
    }

    private static void CaptureQ1107WorkspaceState(
        string outputRoot,
        string reportPath,
        AcrylicProductionShellView shell,
        Window window,
        UserControl page,
        string pageName,
        GameSaveCenterThemeMode theme,
        string state)
    {
        FlushLayout(window);
        Assert.True(shell.ActualWidth > 0 && shell.ActualHeight > 0,
            $"{pageName}/{theme}: production shell has no measured capture bounds.");

        var fileName = $"{pageName}-{theme.ToString().ToLowerInvariant()}-return.png";
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(shell.ActualWidth)),
            Math.Max(1, (int)Math.Ceiling(shell.ActualHeight)),
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(shell);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(Path.Combine(outputRoot, fileName)))
            encoder.Save(stream);

        var row = string.Join("|", new[]
        {
            pageName,
            theme.ToString(),
            $"shell={shell.ActualWidth.ToString("0.##", CultureInfo.InvariantCulture)}x{shell.ActualHeight.ToString("0.##", CultureInfo.InvariantCulture)} DIP",
            $"page={page.ActualWidth.ToString("0.##", CultureInfo.InvariantCulture)}x{page.ActualHeight.ToString("0.##", CultureInfo.InvariantCulture)} DIP",
            "renderDpi=96",
            state.Replace("|", " "),
            fileName
        });
        File.AppendAllText(reportPath, row + Environment.NewLine);
    }

    private static void FlushLayout(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
        window.UpdateLayout();
    }

    private static void PumpDispatcherFor(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = duration
        };
        timer.Tick += (_, __) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) return match;
            var descendant = FindVisualChild<T>(child);
            if (descendant != null) return descendant;
        }
        return null;
    }

    private sealed class NavigationSample
    {
        public NavigationSample(
            double offsetBefore,
            double offsetAfter,
            int measureToMedia,
            int arrangeToMedia,
            int measureBack,
            int arrangeBack,
            bool cachedPage,
            bool selectionPreserved)
        {
            OffsetBefore = offsetBefore;
            OffsetAfter = offsetAfter;
            MeasureToMedia = measureToMedia;
            ArrangeToMedia = arrangeToMedia;
            MeasureBack = measureBack;
            ArrangeBack = arrangeBack;
            CachedPage = cachedPage;
            SelectionPreserved = selectionPreserved;
        }

        public double OffsetBefore { get; }
        public double OffsetAfter { get; }
        public int MeasureToMedia { get; }
        public int ArrangeToMedia { get; }
        public int MeasureBack { get; }
        public int ArrangeBack { get; }
        public bool CachedPage { get; }
        public bool SelectionPreserved { get; }

        public override string ToString()
            => $"offset={OffsetBefore:0.###}->{OffsetAfter:0.###}; "
                + $"to-media measure/arrange={MeasureToMedia}/{ArrangeToMedia}; "
                + $"back measure/arrange={MeasureBack}/{ArrangeBack}; "
                + $"cached={CachedPage}; selection={SelectionPreserved}";
    }

    private sealed class NavigationViewState
    {
        private string taskSearchText = "初始搜索";
        private string taskStatusFilter = "全部";
        private string taskTypeFilter = "全部";
        private string taskGameFilter = "全部";
        private string taskHistoryScope = "最近任务";
        private string taskHistoryRange = "全部时间";

        public string TaskSearchText { get => taskSearchText; set => taskSearchText = value ?? string.Empty; }
        public string TaskStatusFilter { get => taskStatusFilter; set => taskStatusFilter = string.IsNullOrWhiteSpace(value) ? "全部" : value; }
        public string TaskTypeFilter { get => taskTypeFilter; set => taskTypeFilter = string.IsNullOrWhiteSpace(value) ? "全部" : value; }
        public string TaskGameFilter { get => taskGameFilter; set => taskGameFilter = string.IsNullOrWhiteSpace(value) ? "全部" : value; }
        public string TaskHistoryScope { get => taskHistoryScope; set => taskHistoryScope = value == "全部历史" ? "全部历史" : "最近任务"; }
        public string TaskHistoryRange { get => taskHistoryRange; set => taskHistoryRange = TaskHistoryRangeOptions.Contains(value) ? value : "全部时间"; }
        public int MediaTabIndex { get; set; }
        public int SaveTabIndex { get; set; }
        public int MaintenanceTabIndex { get; set; }
        public ExecutionCountCommand RefreshCommand { get; } = new ExecutionCountCommand();
        public ObservableCollection<string> TaskStatusFilterOptions { get; } = new ObservableCollection<string> { "全部", "失败", "成功" };
        public ObservableCollection<string> TaskTypeFilterOptions { get; } = new ObservableCollection<string> { "全部", "媒体归类", "Validation" };
        public ObservableCollection<string> TaskGameFilterOptions { get; } = new ObservableCollection<string> { "全部" };
        public ObservableCollection<string> TaskHistoryScopeOptions { get; } = new ObservableCollection<string> { "最近任务", "全部历史" };
        public ObservableCollection<string> TaskHistoryRangeOptions { get; } = new ObservableCollection<string> { "全部时间", "近30天" };
    }

    private sealed class ExecutionCountCommand : ICommand
    {
        public int ExecutionCount { get; private set; }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => ExecutionCount++;
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }
    }
}

[CollectionDefinition("R08ProductionMotionWpf", DisableParallelization = true)]
public sealed class R08ProductionMotionWpfCollection
{
}
