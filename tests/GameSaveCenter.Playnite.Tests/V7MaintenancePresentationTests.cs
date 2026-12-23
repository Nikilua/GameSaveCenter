using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;
using GscButton = GameSaveCenter.Playnite.Controls.Button;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V7MaintenancePresentationTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture wpfFixture;
    public V7MaintenancePresentationTests(ReportedWorkspaceLayoutWpfFixture wpfFixture)
        => this.wpfFixture = wpfFixture;

    [Fact]
    public void ShortQueueUsesItsFiniteTableAndExplicitDetailsReplacesTheTableUntilClosed()
    {
        RunMountedSta(() =>
        {
            var fixture = new QueueFixture();
            var view = new MaintenanceView { DataContext = fixture };
            var tabs = Assert.IsType<TabControl>(view.FindName("MaintenanceTabControl"));

            // Fix the real client surface independently of the resizable native window frame.
            // Match a 620×500 logical client with 110 DIP and 158 DIP reserved for the shell.
            var bounds = new Grid
            {
                Width = 620,
                Height = 500,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            bounds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            bounds.ColumnDefinitions.Add(new ColumnDefinition());
            bounds.RowDefinitions.Add(new RowDefinition { Height = new GridLength(158) });
            bounds.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(view, 1);
            Grid.SetColumn(view, 1);
            bounds.Children.Add(view);
            var window = CreateWindow(bounds, 620, 500);
            window.SizeToContent = SizeToContent.WidthAndHeight;
            try
            {
                window.Show();
                Pump(window);
                Assert.Equal(1, tabs.SelectedIndex);
                Assert.Equal("云端队列", Assert.IsType<TabItem>(tabs.SelectedItem).Header);
                Assert.InRange(bounds.ActualWidth, 619, 621);
                Assert.InRange(bounds.ActualHeight, 499, 501);
                var clientSlot = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(bounds);
                Assert.True(clientSlot.Width + .5d >= bounds.ActualWidth && clientSlot.Height + .5d >= bounds.ActualHeight,
                    $"Mounted client slot {clientSlot.Width}×{clientSlot.Height} must contain the {bounds.ActualWidth}×{bounds.ActualHeight} DIP parent; outer window {window.ActualWidth}×{window.ActualHeight} DIP.");
                Assert.InRange(view.ActualWidth, 509, 511);
                Assert.InRange(view.ActualHeight, 341, 343);
                var frame = Assert.IsType<Border>(view.FindName("CloudTransferTableFrame"));
                var footer = Assert.IsType<Border>(view.FindName("CloudTransferPageFooter"));
                var table = Assert.IsType<DataGrid>(view.FindName("CloudTransferGrid"));
                Assert.True(table.IsVisible);
                var inspector = Assert.IsType<ScrollViewer>(view.FindName("CloudTransferInspector"));
                var details = Assert.IsType<GscButton>(view.FindName("CloudTransferCompactDetailsButton"));
                foreach (var theme in new[] { GameSaveCenterThemeMode.Dark, GameSaveCenterThemeMode.Light })
                {
                    ApplyTheme(view, theme);
                    view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
                    Pump(window);
                    Assert.True(frame.IsVisible);
                    Assert.False(footer.IsVisible);
                    Assert.Equal(5, table.Columns.Count);
                    Assert.True(VirtualizingPanel.GetIsVirtualizing(table));
                    Assert.Equal(VirtualizationMode.Recycling, VirtualizingPanel.GetVirtualizationMode(table));
                    Assert.True(ScrollViewer.GetCanContentScroll(table));
                    var row = Assert.IsType<DataGridRow>(table.ItemContainerGenerator.ContainerFromItem(fixture.CloudTransferItems.Single()));
                    Assert.True(row.IsVisible);
                    Assert.True(row.ActualHeight > 20);
                    var rowBottom = row.TranslatePoint(new Point(0, row.ActualHeight), frame).Y;
                    Assert.InRange(rowBottom, 1, frame.ActualHeight + .5d);

                    table.SelectedItem = fixture.CloudTransferItems.Single();
                    Pump(window);
                    Assert.True(details.IsVisible && details.Focusable);
                    Assert.False(inspector.IsVisible);
                    // The native button Click travels through the production handler; no Worker command or remote.
                    details.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Pump(window);
                    Assert.False(frame.IsVisible);
                    Assert.True(inspector.IsVisible);
                    Assert.True(inspector.ActualHeight > 120);
                    var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent
                    };
                    inspector.RaiseEvent(escape);
                    Pump(window);
                    Assert.True(escape.Handled);
                    Assert.True(frame.IsVisible);
                    Assert.False(inspector.IsVisible);
                    Assert.Same(fixture.CloudTransferItems.Single(), table.SelectedItem);
                    Assert.Equal("查看详情 ›", details.Content);
                    Assert.Equal(0, fixture.UploadCalls);
                    table.SelectedItem = null;
                }

                fixture.SetHasMore(true);
                Pump(window);
                Assert.True(footer.IsVisible);
                var loadMore = Descendants<GscButton>(footer).Single(button => AutomationProperties.GetName(button) == "加载更多云端队列");
                Assert.Same(fixture.LoadMoreCloudTransfersCommand, loadMore.Command);
                Assert.True(loadMore.IsEnabled);
                fixture.SetHasMore(false);
                Pump(window);
                Assert.False(footer.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void RoutineInspectionIsOneLineButFailureAndFullHistoryRemainDistinctAndScheduleStaysHiddenWhenOff()
    {
        RunMountedSta(() =>
        {
            var never = new HealthInspectionStateDto { Enabled = false, NextDueUtc = new DateTime(2045, 1, 21, 12, 0, 0, DateTimeKind.Utc) };
            var failed = new HealthInspectionStateDto
            {
                Enabled = false,
                LastStatus = "Failed",
                LastSummary = "合成巡检：读取失败。",
                LastCompletedUtc = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc)
            };
            var running = new HealthInspectionStateDto { LastStatus = "Ready", LastStartedUtc = DateTime.UtcNow };
            var unknown = new HealthInspectionStateDto { LastStatus = "Unrecorded" };
            Assert.True(DashboardViewModel.BuildHealthInspectionAction(never).IsRoutineHealthSummaryCompact);
            Assert.False(DashboardViewModel.BuildHealthInspectionAction(failed).IsRoutineHealthSummaryCompact);
            Assert.False(DashboardViewModel.BuildHealthInspectionAction(unknown).IsRoutineHealthSummaryCompact);
            Assert.Equal("巡检中", DashboardViewModel.BuildHealthInspectionAction(running).StatusDisplay);
            Assert.False(DashboardViewModel.BuildHealthInspectionAction(running).IsRoutineHealthSummaryCompact);

            var view = new MaintenanceView { DataContext = new HealthFixture(never) };
            var tabs = Assert.IsType<TabControl>(view.FindName("MaintenanceTabControl"));
            var diagnostics = Assert.IsType<TabControl>(view.FindName("MaintenanceDiagnosticsSubTabs"));
            var window = CreateWindow(view, 530, 650);
            try
            {
                window.Show();
                Pump(window);
                Assert.Equal(0, tabs.SelectedIndex);
                Assert.Equal("诊断", Assert.IsType<TabItem>(tabs.SelectedItem).Header);
                diagnostics.SetCurrentValue(TabControl.SelectedIndexProperty, 1);
                view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
                Pump(window);
                Assert.Equal(1, diagnostics.SelectedIndex);
                Assert.Equal("诊断概览", Assert.IsType<TabItem>(diagnostics.SelectedItem).Header);
                Assert.True(Assert.IsType<ScrollViewer>(view.FindName("MaintenanceDiagnosticsOverviewScrollSurface")).IsVisible);
                var row = Descendants<Border>(view).Single(element => element.Name == "MaintenanceActionRow");
                Assert.True(row.IsVisible);
                Assert.InRange(row.ActualHeight, 20, 45);
                Assert.Contains(Descendants<TextBlock>(row), text => text.IsVisible && text.Text == "尚未运行");
                var run = Descendants<GscButton>(row).Single(button => Equals(button.Content, "立即巡检"));
                Assert.True(run.IsVisible);
                Assert.Contains("不覆盖真实存档", run.ToolTip?.ToString() ?? string.Empty);

                var disclosure = Assert.IsType<Expander>(view.FindName("MaintenanceHealthInspectionDisclosure"));
                Assert.True(disclosure.IsVisible);
                Assert.False(disclosure.IsExpanded);
                var peer = UIElementAutomationPeer.CreatePeerForElement(disclosure);
                Assert.IsAssignableFrom<IExpandCollapseProvider>(peer!.GetPattern(PatternInterface.ExpandCollapse)).Expand();
                Pump(window);
                Assert.True(disclosure.IsExpanded);
                Assert.False(Assert.IsType<TextBlock>(view.FindName("MaintenanceInspectionNextPlan")).IsVisible);

                view.DataContext = new HealthFixture(failed);
                Pump(window);
                var failedRow = Descendants<Border>(view).Single(element => element.Name == "MaintenanceActionRow");
                Assert.Contains(Descendants<TextBlock>(failedRow), text => text.IsVisible && text.Text == "最近验证失败");
                Assert.Contains(Descendants<TextBlock>(failedRow), text => text.IsVisible && text.Text == failed.LastSummary);
                var completed = Descendants<TextBlock>(failedRow).Single(text => text.Name == "MaintenanceActionTiming");
                Assert.DoesNotContain("下轮计划", completed.Text);
                Assert.Contains("自动巡检已停用", completed.Text);
                Assert.Contains(failed.LastCompletedFullDisplay, AutomationProperties.GetHelpText(completed));

                view.DataContext = new HealthFixture(new HealthInspectionStateDto { Enabled = true });
                Pump(window);
                var next = Assert.IsType<TextBlock>(view.FindName("MaintenanceInspectionNextPlan"));
                Assert.True(next.IsVisible);
                Assert.Contains("待安排", next.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SimulationDistinguishesNeverComputedActualZeroAndFailedRefreshWithOlderResult()
    {
        var model = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        SetField(model, "retentionSimulation", new RetentionSimulationPreviewDto());
        Assert.False(model.HasMaintenanceRetentionSimulation);
        Assert.Equal("尚未生成全库清理预览。", model.MaintenanceRetentionSimulationStatus);
        InvokeFailure(model);
        Assert.False(model.HasMaintenanceRetentionSimulation);
        Assert.Contains("读取失败", model.MaintenanceRetentionSimulationStatus);

        SetField(model, "retentionSimulationRefreshFailed", false);
        var zero = new RetentionSimulationPreviewDto { PreviewId = "fixture-worker-preview-zero", DeleteCandidateCount = 0 };
        SetField(model, "retentionSimulation", zero);
        Assert.True(model.HasMaintenanceRetentionSimulation);
        Assert.Equal(0, model.RetentionSimulation.DeleteCandidateCount);
        Assert.Equal("0 B", model.RetentionSimulation.EstimatedReleaseDisplay);
        Assert.DoesNotContain("尚未", model.MaintenanceRetentionSimulationStatus);
        InvokeFailure(model);
        Assert.True(model.HasMaintenanceRetentionSimulation);
        Assert.Same(zero, model.RetentionSimulation);
        Assert.Contains("不是本次结果", model.MaintenanceRetentionSimulationStatus);
    }

    [Fact]
    public void GameRetentionResponseCannotPublishOutsideItsOriginalWorkspaceOrIntoSameNameGame()
    {
        RunSta(() =>
        {
            using var picker = new GamePickerViewModel();
            var a = new GameStatusDto { PlayniteId = "11111111-1111-1111-1111-111111111111", Name = "同名夹具" };
            var b = new GameStatusDto { PlayniteId = "22222222-2222-2222-2222-222222222222", Name = a.Name };
            picker.SetItems(new[] { a, b }, a.PlayniteId);
            var model = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
            SetField(model, "gamePicker", picker);
            SetField(model, "currentWorkspace", WorkspaceKind.Maintenance);
            // No Saves Backups collection was initialized: the read-only Maintenance
            // command must still be available directly for the selected game's ID.
            Assert.True(model.CanRequestRetentionPreview());
            Assert.True(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, a.PlayniteId));
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Saves, a.PlayniteId));
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, b.PlayniteId));
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, string.Empty));
            picker.SelectGame(b);
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, a.PlayniteId));
            Assert.True(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, b.PlayniteId));
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);
            Assert.True(model.CanPublishRetentionPreview(WorkspaceKind.Saves, b.PlayniteId));
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Maintenance, b.PlayniteId));
            SetField(model, "currentWorkspace", WorkspaceKind.Overview);
            Assert.False(model.CanRequestRetentionPreview());
            Assert.False(model.CanPublishRetentionPreview(WorkspaceKind.Overview, b.PlayniteId));
        });
    }

    private static void InvokeFailure(DashboardViewModel model) =>
        typeof(DashboardViewModel).GetMethod("NoteRetentionSimulationRefreshFailure", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(model, null);

    private static void SetField(DashboardViewModel model, string name, object value) =>
        typeof(DashboardViewModel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, value);

    private static void ApplyTheme(FrameworkElement view, GameSaveCenterThemeMode mode)
    {
        var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view,
            glassEnabled: true, strengthPercent: 78, themeMode: mode, highContrastOverride: false);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
    }

    private static Window CreateWindow(UIElement content, double width, double height) =>
        new() { Content = content, Width = width, Height = height, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Opacity = 0.01 };

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
        window.UpdateLayout();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject node) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); ++index)
        {
            var child = VisualTreeHelper.GetChild(node, index);
            if (child is T result) yield return result;
            foreach (var item in Descendants<T>(child)) yield return item;
        }
    }

    private void RunMountedSta(Action action)
    {
        var operation = wpfFixture.Dispatcher.InvokeAsync(() =>
        {
            var application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            wpfFixture.RegisterApplicationForShutdown(application);
            // Same host bootstrap as the existing mounted workspace and queue tests.
            if (!application.Resources.Contains("BaseTextBlockStyle"))
                application.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));
            action();
        });
        var completed = Task.WhenAny(operation.Task, Task.Delay(TimeSpan.FromSeconds(45))).GetAwaiter().GetResult();
        Assert.True(ReferenceEquals(completed, operation.Task), "The controlled Maintenance WPF test did not complete.");
        operation.Task.GetAwaiter().GetResult();
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = ExceptionDispatchInfo.Capture(exception); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(45)), "The controlled Maintenance WPF test did not shut down.");
        failure?.Throw();
    }

    private sealed class QueueFixture : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public int MaintenanceTabIndex { get; set; } = 1;
        public IReadOnlyList<CloudTransferStatusDto> CloudTransferItems { get; } = new[] {
            new CloudTransferStatusDto { TransferKey = "Backup:fixture-v7", Kind = CloudTransferKind.Backup, State = "Pending", GameName = "合成游戏" }
        };
        public CloudTransferStatusDto? SelectedCloudTransfer { get; set; }
        public string CloudTransferLoadedSummary => "全局 1 项 · 已加载全部 1 项";
        public CloudTransferSummaryDto CloudTransferViewSummary { get; } = new() { PendingCount = 1, TotalCount = 1 };
        public bool CloudTransferHasMore { get; private set; }
        public bool CloudTransferHasActiveFilters => false;
        public ICommand LoadMoreCloudTransfersCommand { get; } = new RelayCommand(_ => { });
        public void SetHasMore(bool value)
        {
            CloudTransferHasMore = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CloudTransferHasMore)));
        }
        public int UploadCalls { get; private set; }
        public ICommand RetryCloudUploadCommand => new RelayCommand(_ => UploadCalls++);
    }

    private sealed class HealthFixture
    {
        public HealthFixture(HealthInspectionStateDto health)
        {
            Snapshot = new DashboardSnapshotDto { HealthInspection = health };
            MaintenanceActionSections = new[] { new MaintenanceActionSection(MaintenanceActionGroup.Routine, "日常检查", "",
                new[] { DashboardViewModel.BuildHealthInspectionAction(health) }) };
        }
        public int MaintenanceTabIndex { get; set; }
        public DashboardSnapshotDto Snapshot { get; }
        public IReadOnlyList<MaintenanceActionSection> MaintenanceActionSections { get; }
        public IReadOnlyList<RetentionQuarantineEntryDto> PendingQuarantineEntries { get; } = Array.Empty<RetentionQuarantineEntryDto>();
        public bool RetentionQuarantineHasMore => false;
    }
}
