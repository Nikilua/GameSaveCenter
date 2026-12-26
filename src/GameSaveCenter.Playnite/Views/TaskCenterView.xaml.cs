using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    /// <summary>Physical task-center workspace; it deliberately has no current-game picker.</summary>
    public partial class TaskCenterView : UserControl
    {
        internal const double CompactFilterBreakpoint = 1500d;

        private bool isApplyingLayout;
        private double responsiveWidth;
        private double responsiveHeight;
        private double lastRequestedHeight;
        private readonly ResponsiveDetailBreakpointLatch detailBreakpoint = new ResponsiveDetailBreakpointLatch();
        private readonly WrapPanelRowGapController taskFilterPresetRowGap;
        private bool taskInspectorOpen;
        private bool taskInspectorClosing;
        private int taskInspectorTransitionGeneration;
        private DataGridColumnLayoutController? columnLayout;
        private DataGridColumnVisibilityController? columnVisibility;
        private DataGridStableSortController? sortController;
        private DataGridViewConfigurationController? viewConfigurationController;
        private DashboardViewModel? lastConfigurationOwner;
        private string? lastUnloadedConfigurationId;
        private ScrollViewer? taskGridScrollViewer;
        private DashboardViewModel? navigationViewModel;
        private bool restoringTaskGridScroll;

        /// <summary>The dashboard supplies its persisted and system motion preference.</summary>
        public bool UiAnimationsEnabled
        {
            get => uiAnimationsEnabled;
            set
            {
                if (uiAnimationsEnabled == value) return;
                uiAnimationsEnabled = value;
                foreach (var bar in liveProgressBars)
                    UpdateProgressFill(bar, null, ReadProgressTask(bar));
            }
        }

        private bool uiAnimationsEnabled;
        private readonly HashSet<ProgressBar> liveProgressBars = new HashSet<ProgressBar>();
        private static readonly DependencyPropertyDescriptor ProgressTaskInput =
            DependencyPropertyDescriptor.FromProperty(FrameworkElement.TagProperty, typeof(ProgressBar));
        private TaskStatusDto? lastInspectorProgressTask;

        private static TaskStatusDto? ReadProgressTask(ProgressBar bar)
            => bar.Tag as TaskStatusDto ?? bar.DataContext as TaskStatusDto;

        private bool CanAnimateCell(FrameworkElement cell)
            => cell.IsLoaded && cell.IsVisible && IsInspectorMotionEnabled
                && Window.GetWindow(cell)?.WindowState != WindowState.Minimized;

        private static bool SameTask(TaskStatusDto before, TaskStatusDto after)
            => !string.IsNullOrEmpty(after.TaskId) && before.TaskId == after.TaskId;

        private void OnTaskStatusChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var badge = (Border)sender;
            GscMotion.Normalize(badge);
            if (e.OldValue is TaskStatusDto before && e.NewValue is TaskStatusDto after
                && SameTask(before, after) && before.State != after.State
                && (after.State == TaskState.Succeeded || after.State == TaskState.Failed || after.State == TaskState.Cancelled)
                && CanAnimateCell(badge))
                GscMotion.AnimateEntrance(badge, 0, GscMotion.Selection, GscMotion.Selection);
        }

        private void OnTaskProgressLoaded(object sender, RoutedEventArgs e)
        {
            var bar = (ProgressBar)sender;
            var added = liveProgressBars.Add(bar);
            if (added && ReferenceEquals(bar, TaskInspectorLiveProgress))
            {
                lastInspectorProgressTask = ReadProgressTask(bar);
                ProgressTaskInput.AddValueChanged(bar, OnInspectorProgressTaskChanged);
            }
            UpdateProgressFill(bar, null, ReadProgressTask(bar));
        }

        private void OnTaskProgressUnloaded(object sender, RoutedEventArgs e)
        {
            var bar = (ProgressBar)sender;
            var removed = liveProgressBars.Remove(bar);
            if (removed && ReferenceEquals(bar, TaskInspectorLiveProgress))
            {
                ProgressTaskInput.RemoveValueChanged(bar, OnInspectorProgressTaskChanged);
                lastInspectorProgressTask = null;
            }
            UpdateProgressFill(bar, null, null);
        }

        private void OnInspectorProgressTaskChanged(object? sender, EventArgs e)
        {
            if (sender is not ProgressBar bar) return;
            var prior = lastInspectorProgressTask;
            lastInspectorProgressTask = ReadProgressTask(bar);
            UpdateProgressFill(bar, prior, lastInspectorProgressTask);
        }

        private void OnTaskProgressChanged(object sender, DependencyPropertyChangedEventArgs e)
            => UpdateProgressFill((ProgressBar)sender, e.OldValue as TaskStatusDto, e.NewValue as TaskStatusDto);

        private void UpdateProgressFill(ProgressBar bar, TaskStatusDto? before, TaskStatusDto? after)
        {
            // The track's inner clip owns only the fill. Keep Value, the automation
            // peer and label synchronous; never animate the indeterminate sweep.
            bar.IsIndeterminate = after?.State == TaskState.Running && after.ProgressDisplay == "—"
                && !after.IsCancellationPending && bar.IsLoaded && IsInspectorMotionEnabled;
            if (VisualTreeHelper.GetChildrenCount(bar) == 0 || !(bar.Template?.FindName("PART_Indicator", bar) is FrameworkElement indicator)
                || !(indicator.Parent is Grid clip) || clip.Children.Count != 1) return;
            var scale = clip.RenderTransform as ScaleTransform;
            var previousScale = scale?.ScaleX ?? 1;
            scale?.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            if (before == null || after == null || !SameTask(before, after)
                || before.State != TaskState.Running || after.State != TaskState.Running
                || before.StageKey != after.StageKey || before.ProgressDisplay == "—"
                || after.IsCancellationPending || after.ProgressValue <= before.ProgressValue
                || !CanAnimateCell(bar)) return;
            if (scale == null)
            {
                if (!clip.RenderTransform.Value.IsIdentity) return;
                scale = new ScaleTransform();
                clip.RenderTransform = scale;
            }
            var from = previousScale * before.ProgressValue / after.ProgressValue;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(from, 1, GscMotion.Fast)
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            }, HandoffBehavior.SnapshotAndReplace);
        }

        // Instance-scoped override keeps reduced-motion behavior deterministic in STA tests.
        internal Func<bool>? SystemMotionEnabledProviderForAudit { get; set; }

        private bool IsInspectorMotionEnabled
            => UiAnimationsEnabled
               && (SystemMotionEnabledProviderForAudit?.Invoke() ?? GscMotion.IsEnabled(true));

        public TaskCenterView()
        {
            InitializeComponent();
            taskFilterPresetRowGap = new WrapPanelRowGapController(TaskFilterPresetRow);
            TaskPageScrollViewer.ScrollChanged += OnTaskPageScrollChanged;
            DataGridScrollDiagnostics.Attach(TaskGrid, "TaskGrid", GetScrollDiagnosticContext);
            TaskGrid.Loaded += OnTaskGridLoaded;
            TaskGrid.Unloaded += OnTaskGridUnloaded;
            TaskDetailScrollViewer.IsVisibleChanged += OnTaskDetailScrollViewerIsVisibleChanged;
            TaskMoreFiltersExpander.Expanded += OnTaskMoreFiltersChanged;
            TaskMoreFiltersExpander.Collapsed += OnTaskMoreFiltersChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SubscribeNavigationViewModel();
            if (ReferenceEquals(e.OriginalSource, this) && responsiveWidth > 0 && ActualHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, ActualHeight);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(TryRestoreTaskGridScroll));
            if (columnLayout != null || !(DataContext is DashboardViewModel viewModel)) return;
            columnLayout = new DataGridColumnLayoutController(
                TaskGrid,
                "tasks",
                new[] { "local-time", "task", "stage", "game", "state", "progress", "detail" },
                viewModel.PluginSettings,
                viewModel.PersistUiPreference);
            columnVisibility = new DataGridColumnVisibilityController(
                TaskGrid,
                TaskGridColumnVisibilityButton,
                "tasks",
                new[] { "local-time", "task", "stage", "game", "state", "progress", "detail" },
                new[] { "local-time", "task", "state" },
                viewModel.PluginSettings,
                viewModel.PersistUiPreference,
                columnLayout.RefreshResponsiveLayout);
            sortController = ProductionDataGridSortProfiles.AttachTasks(TaskGrid);
            // The shell caches the page and its VM when switching workspaces. Reattach
            // visual controllers, but don't replay an older persisted filter over live
            // criteria (or a named preset over edits made while that view was selected).
            var reattachingSameConfiguration = ReferenceEquals(lastConfigurationOwner, viewModel)
                && string.Equals(lastUnloadedConfigurationId,
                    viewModel.PluginSettings.GetActiveViewConfigurationId("tasks"), StringComparison.Ordinal);
            viewConfigurationController = new DataGridViewConfigurationController(
                this,
                "tasks",
                viewModel.PluginSettings,
                columnLayout,
                columnVisibility,
                sortController,
                TaskViewConfigurationComboBox,
                TaskViewConfigurationNameBox,
                TaskViewConfigurationSaveButton,
                TaskViewConfigurationCopyButton,
                TaskViewConfigurationRenameButton,
                TaskViewConfigurationDeleteButton,
                TaskViewConfigurationDirtyStatusText,
                TaskViewConfigurationRestoreButton,
                TaskQueueResetColumnWidthButton,
                viewModel.PersistUiPreference,
                viewModel.GetSelectedTaskFilterPresetId,
                viewModel.ApplyTaskFilterPresetById,
                viewModel.SetTaskViewConfigurationFilterPersistenceEnabled,
                viewModel,
                viewModel.CaptureTaskFilterStateFingerprint,
                viewModel.GetTaskFilterPresetFingerprint,
                viewModel.ConfirmViewConfigurationMutationAsync,
                viewModel.ReportViewConfigurationStatus,
                restoreAssociatedFilterOnAttach: !reattachingSameConfiguration);
            lastConfigurationOwner = viewModel;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            CancelTaskInspectorTransition();
            CaptureTaskGridScroll();
            DetachTaskGridScrollViewer();
            UnsubscribeNavigationViewModel();
            if (viewConfigurationController != null && lastConfigurationOwner != null)
                lastUnloadedConfigurationId = lastConfigurationOwner.PluginSettings.GetActiveViewConfigurationId("tasks");
            viewConfigurationController?.Dispose();
            columnVisibility?.Dispose();
            columnLayout?.Dispose();
            sortController?.Dispose();
            columnLayout = null;
            columnVisibility = null;
            viewConfigurationController = null;
            sortController = null;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            UnsubscribeNavigationViewModel();
            SubscribeNavigationViewModel();
            if (!IsLoaded) return;
            OnUnloaded(this, new RoutedEventArgs());
            OnLoaded(this, new RoutedEventArgs());
        }

        private string GetScrollDiagnosticContext()
            => DataContext is DashboardViewModel viewModel
                ? viewModel.GetTaskScrollDiagnosticContext()
                : "vm=none";

        private void OnTaskGridLoaded(object sender, RoutedEventArgs e)
        {
            AttachTaskGridScrollViewer();
            TryRestoreTaskGridScroll();
        }

        private void OnTaskGridUnloaded(object sender, RoutedEventArgs e)
        {
            CaptureTaskGridScroll();
            DetachTaskGridScrollViewer();
        }

        private void SubscribeNavigationViewModel()
        {
            if (navigationViewModel != null || !(DataContext is DashboardViewModel viewModel)) return;
            navigationViewModel = viewModel;
            navigationViewModel.PropertyChanged += OnNavigationViewModelPropertyChanged;
        }

        private void UnsubscribeNavigationViewModel()
        {
            if (navigationViewModel == null) return;
            navigationViewModel.PropertyChanged -= OnNavigationViewModelPropertyChanged;
            navigationViewModel = null;
        }

        private void OnNavigationViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DashboardViewModel.IsWorklistExportPreviewOpen))
            {
                if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                var restoreFocus = WorklistExportPreviewOverlay.IsKeyboardFocusWithin;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (navigationViewModel?.IsWorklistExportPreviewOpen == true)
                        FocusElement(WorklistExportPreviewTextBox);
                    else if (restoreFocus)
                        FocusElement(WorklistExportPreviewButton);
                }));
                return;
            }

            if (e.PropertyName != nameof(DashboardViewModel.PendingTaskGridScrollRestore)
                && e.PropertyName != nameof(DashboardViewModel.TaskPageState)) return;
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(TryRestoreTaskGridScroll));
        }

        private void AttachTaskGridScrollViewer()
        {
            if (taskGridScrollViewer != null) return;
            taskGridScrollViewer = FindVisualChild<ScrollViewer>(TaskGrid);
            if (taskGridScrollViewer != null)
                taskGridScrollViewer.ScrollChanged += OnTaskGridScrollChanged;
        }

        private void DetachTaskGridScrollViewer()
        {
            if (taskGridScrollViewer == null) return;
            taskGridScrollViewer.ScrollChanged -= OnTaskGridScrollChanged;
            taskGridScrollViewer = null;
        }

        private void OnTaskGridScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!restoringTaskGridScroll)
                navigationViewModel?.SetTaskGridScrollOffset(e.VerticalOffset);
        }

        private void CaptureTaskGridScroll()
        {
            if (taskGridScrollViewer != null)
                navigationViewModel?.SetTaskGridScrollOffset(taskGridScrollViewer.VerticalOffset);
        }

        private void TryRestoreTaskGridScroll()
        {
            var viewModel = navigationViewModel;
            var viewer = taskGridScrollViewer;
            var pending = viewModel?.PendingTaskGridScrollRestore;
            if (viewModel == null || viewer == null || !pending.HasValue) return;
            var target = Math.Max(0, pending.Value);
            if (target > 0 && viewer.ScrollableHeight <= 0) return;
            restoringTaskGridScroll = true;
            try
            {
                viewer.ScrollToVerticalOffset(Math.Min(target, viewer.ScrollableHeight));
                viewModel.CompleteTaskGridScrollRestore();
            }
            finally
            {
                restoringTaskGridScroll = false;
            }
        }

        private static T? FindVisualChild<T>(DependencyObject? parent) where T : DependencyObject
        {
            if (parent == null) return null;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var child = VisualTreeHelper.GetChild(parent, index);
                if (child is T match) return match;
                var nested = FindVisualChild<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private void OnClearSearchTextBoxClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement source && source.Tag is TextBox textBox)
            {
                textBox.Clear();
                textBox.Focus();
                Keyboard.Focus(textBox);
            }
            e.Handled = true;
        }

        private void OnWorklistBrowserSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is DashboardViewModel viewModel && WorklistBrowserGrid != null)
                viewModel.SetWorklistBrowserSelection(WorklistBrowserGrid.SelectedItems.Cast<WorklistBrowserEntry>());
        }

        private void OnTaskDetailScrollViewerIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (isApplyingLayout || !IsLoaded) return;
            ApplyResponsiveLayout(
                TaskPageScrollSurface.ActualWidth > 0 ? TaskPageScrollSurface.ActualWidth : TaskWorkspaceLayout.ActualWidth,
                lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight > 0 ? responsiveHeight : TaskWorkspaceLayout.ActualHeight);
        }

        private void OnTaskPageScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (isApplyingLayout || !IsLoaded || TaskPageScrollViewer.ViewportHeight <= 0)
                return;

            if (Math.Abs(e.ViewportHeightChange) < 0.1
                && Math.Abs(e.ViewportWidthChange) < 0.1
                && Math.Abs(e.ExtentHeightChange) < 0.1)
                return;

            ApplyResponsiveLayout(
                responsiveWidth > 0 ? responsiveWidth : TaskPageScrollSurface.ActualWidth,
                TaskPageScrollViewer.ViewportHeight);
        }

        private void OnTaskMoreFiltersChanged(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                    lastRequestedHeight > 0 ? lastRequestedHeight : ActualHeight)));
        }

        public Border TaskSummaryPanelElement => TaskSummaryPanel;
        public Border TaskDetailCardElement => TaskDetailCard;
        public ScrollViewer TaskDetailScrollViewerElement => TaskDetailScrollViewer;

        public void ApplyResponsiveLayout(double width, double height)
        {
            if (isApplyingLayout) return;
            var inspectorWasVisible = TaskDetailInspectorFrame.Visibility == Visibility.Visible;
            isApplyingLayout = true;
            try
            {
                responsiveWidth = width;
                const double compactInspectorMaxHeight = 136d;
                var wasWideDetailLayout = detailBreakpoint.IsInitialized && !detailBreakpoint.IsCompact;
                var stack = detailBreakpoint.Evaluate(width);
                // Use the shell size for the first pass. The page ScrollViewer reports its
                // settled viewport after measure and refines this value without feeding the
                // growing content extent back into the table budget.
                var requestedHeight = height > 0 ? height : lastRequestedHeight > 0 ? lastRequestedHeight : ActualHeight;
                if (height > 0)
                    lastRequestedHeight = height;
                if (!stack && taskInspectorClosing)
                    CancelTaskInspectorTransition();
                var availableHeight = WorkspaceTableViewportPolicy.ResolvePageViewportHeight(
                    requestedHeight,
                    TaskPageScrollViewer.ViewportHeight);
                responsiveHeight = availableHeight;
                var compactEmpty = availableHeight < 520;
                var emptyMargin = compactEmpty
                    ? new Thickness(0, (double)FindResource("GscTableHeaderHeight") + 4, 0, 0)
                    : new Thickness(0);
                TaskEmptyState.IsCompact = TaskFilterEmptyState.IsCompact = compactEmpty;
                TaskEmptyState.Margin = TaskFilterEmptyState.Margin = emptyMargin;
                TaskEmptyState.VerticalAlignment = TaskFilterEmptyState.VerticalAlignment =
                    compactEmpty ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                if (wasWideDetailLayout && stack
                    && TaskGrid.SelectedItem != null
                    && TaskDetailScrollViewer.Visibility == Visibility.Visible)
                {
                    // Preserve the selected task's existing inspector when the same
                    // ScrollViewer moves below the queue at the compact breakpoint.
                    taskInspectorOpen = true;
                }
                var tableMinHeight = TableDensityPolicy.CalculateMinimumGridHeight(this);
                TaskGrid.MinHeight = tableMinHeight;
                // Responsive stacking changes the page layout; the shared user density
                // remains the only source for table row height in every breakpoint.
                TaskGrid.ClearValue(DataGrid.RowHeightProperty);
                TaskGrid.RowStyle = (Style)FindResource(stack ? "TaskCompactDataGridRow" : "GscStableDataGridRow");
                // Keep the Demo's four metrics available at every width. Compact pages move
                // the summary into the collapsed overview disclosure, leaving the queue its
                // first viewport while the page viewer carries lower details.
                var shortHeight = availableHeight > 0 && availableHeight < 720;
                TaskSummaryPanel.Visibility = Visibility.Visible;
                TaskSummaryPanel.MinHeight = shortHeight ? 52 : 84;
                TaskSummaryPanel.Padding = shortHeight ? new Thickness(6, 5, 6, 5) : new Thickness(6, 14, 6, 14);
                // Keep the four count/action entry points, but move their explanatory
                // sublines out of a short first viewport. Toolbars retain their ToolTip
                // and filter semantics; this only frees vertical room for real task rows.
                TaskWaitingSummaryText.Visibility = shortHeight ? Visibility.Collapsed : Visibility.Visible;
                TaskRetrySummaryText.Visibility = shortHeight ? Visibility.Collapsed : Visibility.Visible;
                // The action row stays horizontal on all common compact widths; only a
                // genuinely narrow pane stacks the three commands vertically.
                TaskDetailActions.Orientation = width < 520 ? Orientation.Vertical : Orientation.Horizontal;

                // The primary toolbar is a finite Grid rather than a WrapPanel.
                // Compact layouts move secondary filters and view tools into the disclosure.
                // The full filter row needs enough room for its five fixed-width filters,
                // the refresh action, and a 420 DIP search field.  At narrower host widths
                // the Grid can still arrange its columns while the TextBox overflows its
                // search cell, hiding the right edge under the next filter.  Keep secondary
                // filters in the disclosure until the complete row fits.
                var compactFilters = width < CompactFilterBreakpoint;
                // The shared controller uses arranged rows, including changes to
                // text, visibility and host sizing, rather than a guessed breakpoint.
                taskFilterPresetRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);
                TaskMoreFiltersExpander.Visibility = compactFilters ? Visibility.Visible : Visibility.Collapsed;
                TaskFilterBar.Padding = compactFilters ? new Thickness(8, 6, 8, 6) : new Thickness(10, 8, 10, 8);
                TaskMoreFiltersExpander.Margin = compactFilters ? new Thickness(0, 0, 0, 4) : new Thickness(0, 0, 0, 8);
                TaskQueuePanel.Padding = stack ? new Thickness(6, 2, 6, 2) : new Thickness(6, 10, 6, 10);
                TaskQueueHeaderLayoutGrid.Margin = stack
                    ? new Thickness(8, 0, 8, 4)
                    : new Thickness(12, 2, 12, 8);
                TaskQueueLastUpdatedSummary.Visibility = stack ? Visibility.Collapsed : Visibility.Visible;
                SetCompactFilterPlacement(compactFilters);
                // The second row hosts the named filter presets. Keep it measurable
                // after every responsive pass; collapsing it would silently remove
                // the save/apply controls on the compact host path.
                TaskFiltersPanel.RowDefinitions[1].Height = GridLength.Auto;
                // In the smallest workspaces the preset row has moved into the
                // disclosure. Reuse that space so the clear button stays reachable.
                var stackSearch = width < 480;
                Grid.SetColumnSpan(TaskSearchBoxHost, stackSearch ? 3 : 1);
                TaskSearchBoxHost.Margin = stackSearch ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 10, 0);
                Grid.SetRow(TaskStatusFilterGroup, stackSearch ? 1 : 0);
                Grid.SetColumn(TaskStatusFilterGroup, stackSearch ? 0 : 1);
                Grid.SetColumnSpan(TaskStatusFilterGroup, stackSearch ? 2 : 1);
                Grid.SetRow(TaskRefreshButton, stackSearch ? 1 : 0);
                Grid.SetColumn(TaskRefreshButton, compactFilters ? 2 : 6);

                // Give the common desktop width a stable rhythm like the Demo's
                // search/status/type toolbar.  The old WrapPanel relied on each
                // control's theme default width, which made the search box collapse
                // to a sliver in the real Playnite host even though no elements
                // technically overlapped.
                if (!compactFilters)
                {
                    // Keep the merged search field visibly useful in the real
                    // Playnite host.  The host can measure the filter Grid with
                    // a smaller desired width than the available viewport; a
                    // responsive floor prevents the field from collapsing back
                    // to the old label-plus-sliver appearance.
                    TaskSearchBoxHost.MinWidth = 420;
                    TaskStatusFilterComboBox.Width = 140;
                    TaskTypeFilterComboBox.Width = 140;
                    TaskHistoryScopeComboBox.Width = 120;
                    TaskHistoryRangeComboBox.Width = 120;
                    TaskGameFilterComboBox.Width = 180;
                }
                else if (width >= 760)
                {
                    TaskSearchBoxHost.MinWidth = 300;
                    TaskStatusFilterComboBox.Width = double.NaN;
                    TaskTypeFilterComboBox.Width = double.NaN;
                    TaskHistoryScopeComboBox.Width = double.NaN;
                    TaskHistoryRangeComboBox.Width = double.NaN;
                    TaskGameFilterComboBox.Width = double.NaN;
                }
                else
                {
                    TaskSearchBoxHost.MinWidth = 180;
                    TaskStatusFilterComboBox.Width = double.NaN;
                    TaskTypeFilterComboBox.Width = double.NaN;
                    TaskHistoryScopeComboBox.Width = double.NaN;
                    TaskHistoryRangeComboBox.Width = double.NaN;
                    TaskGameFilterComboBox.Width = double.NaN;
                }

                // Match the demo's task workspace: the queue remains the primary
                // surface and the selected task is a right-side inspector. On compact
                // hosts the inspector is a drawer behind the compact details button.
                if (stack)
                {
                    var hasTaskSelection = TaskGrid.SelectedItem != null;
                    if (hasTaskSelection)
                    {
                        var showCompactInspector = taskInspectorOpen || taskInspectorClosing;
                        TaskDetailScrollViewer.Visibility = showCompactInspector
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        TaskCompactDetailsButton.Content = taskInspectorOpen
                            ? "收起任务详情 ›"
                            : "查看任务详情 ›";
                        TaskCompactDetailsButton.Visibility = taskInspectorOpen && !taskInspectorClosing
                            ? Visibility.Collapsed
                            : Visibility.Visible;
                        TaskCompactCloseDetailsButton.Visibility = taskInspectorOpen && !taskInspectorClosing
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                    }
                    else
                    {
                        if (taskInspectorClosing)
                            CancelTaskInspectorTransition();
                        TaskCompactDetailsButton.Visibility = Visibility.Collapsed;
                        TaskCompactCloseDetailsButton.Visibility = Visibility.Collapsed;
                        taskInspectorOpen = false;
                    }
                }
                else
                {
                    TaskCompactDetailsButton.Visibility = Visibility.Collapsed;
                    TaskCompactCloseDetailsButton.Visibility = Visibility.Collapsed;
                    TaskDetailScrollViewer.Visibility = TaskGrid.SelectedItem != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
                TaskDetailInspectorFrame.Visibility = TaskDetailScrollViewer.Visibility;
                TaskDetailInspectorFrame.IsHitTestVisible = !taskInspectorClosing;
                var showInspector = TaskDetailScrollViewer.Visibility == Visibility.Visible;
                var inspectorWidth = TaskWorkspaceLayout.TryFindResource("GscWorkspaceInspectorWidth") is GridLength gl
                    ? gl
                    : new GridLength(1, GridUnitType.Star);
                var pageWidth = TaskPageScrollViewer.ViewportWidth > 0
                    ? Math.Min(width, TaskPageScrollViewer.ViewportWidth) : width;
                // Give extra width to the queue. A stable inspector preserves the
                // table's readable columns at wide desktop sizes and during resize.
                TaskWorkspaceLayout.ColumnDefinitions[1].Width = showInspector && !stack ? new GridLength(14) : new GridLength(0);
                TaskWorkspaceLayout.ColumnDefinitions[2].Width = showInspector && !stack ? inspectorWidth : new GridLength(0);
                TaskWorkspaceLayout.RowDefinitions[4].Height = showInspector && stack
                    ? new GridLength(1, GridUnitType.Auto)
                    : new GridLength(0);
                Grid.SetColumn(TaskDetailInspectorFrame, stack ? 0 : 2);
                Grid.SetColumnSpan(TaskDetailInspectorFrame, stack ? 3 : 1);
                Grid.SetRow(TaskDetailInspectorFrame, stack ? 4 : 3);
                // A small bottom inset avoids the 0.8-DIP PageHost overflow produced
                // by the host's fractional layout rounding at the compact breakpoint.
                TaskDetailInspectorFrame.Margin = showInspector && stack ? new Thickness(0, 10, 0, 2) : new Thickness(0);
                // Keep the inspector finite beside or below the queue. The page viewer
                // owns any remaining vertical overflow, while the task grid stays in its
                // own bounded table frame.
                TaskDetailInspectorFrame.MaxHeight = showInspector
                    ? (stack ? compactInspectorMaxHeight + 30 : double.PositiveInfinity)
                    : double.PositiveInfinity;
                TaskDetailScrollViewer.MaxHeight = showInspector
                    ? (stack ? compactInspectorMaxHeight : double.PositiveInfinity)
                    : double.PositiveInfinity;
                // Measure the actual header controls at the current width. Subtracting
                // two arranged heights feeds stale star-row space back into this budget.
                var inspectorAllocatedWidth = WorkspaceInspectorWidthPolicy.ResolveWidth(pageWidth, inspectorWidth, 14);
                var queueInsets = TaskQueuePanel.Padding.Top + TaskQueuePanel.Padding.Bottom
                    + TaskQueuePanel.BorderThickness.Top + TaskQueuePanel.BorderThickness.Bottom;
                var frameInsets = TaskTableFrame.Padding.Top + TaskTableFrame.Padding.Bottom
                    + TaskTableFrame.BorderThickness.Top + TaskTableFrame.BorderThickness.Bottom;
                TaskTableFrame.MinHeight = tableMinHeight + frameInsets;
                var queueWidth = Math.Max(0, pageWidth - (showInspector && !stack ? inspectorAllocatedWidth + 14 : 0)
                    - TaskQueuePanel.Padding.Left - TaskQueuePanel.Padding.Right
                    - TaskQueuePanel.BorderThickness.Left - TaskQueuePanel.BorderThickness.Right);
                var queueChromeHeight = MeasureChromeElement(TaskQueueHeaderLayoutGrid, queueWidth)
                    + MeasureChromeElement(TaskStaleDataBanner, queueWidth) + queueInsets + frameInsets;
                var pageChromeHeight = (ReferenceEquals(TaskSummaryPanel.Parent, TaskWorkspaceLayout)
                        ? MeasureChromeElement(TaskSummaryPanel, pageWidth) : 0)
                    + MeasureChromeElement(TaskFilterBar, pageWidth)
                    + MeasureChromeElement(TaskMoreFiltersExpander, pageWidth) + queueChromeHeight;
                var stackedInspectorHeight = showInspector && stack
                    ? compactInspectorMaxHeight + 30 + TaskDetailInspectorFrame.Margin.Top + TaskDetailInspectorFrame.Margin.Bottom
                    : 0;
                var tableBudget = WorkspaceTableViewportPolicy.CalculateTableHeight(
                    availableHeight,
                    tableMinHeight,
                    pageChromeHeight,
                    stackedInspectorHeight);
                var tableViewportHeight = Math.Max(tableMinHeight, tableBudget);
                var pageContentHeight = WorkspaceTableViewportPolicy.CalculatePageContentHeight(
                    availableHeight, pageChromeHeight, tableViewportHeight, stackedInspectorHeight);
                // The finite page Grid owns the star row. A fixed child height is centered
                // by Stretch alignment whenever the frame receives more space than that
                // stale child budget; letting the grid fill the row removes both blank bands.
                TaskPageScrollSurface.Height = pageContentHeight;
                TaskWorkspaceLayout.Height = pageContentHeight;
                TaskGrid.Height = double.NaN;
                TaskGrid.MaxHeight = double.PositiveInfinity;

                if (!inspectorWasVisible && TaskDetailInspectorFrame.Visibility == Visibility.Visible)
                    AnimateTaskInspectorEntrance();
            }
            finally
            {
                isApplyingLayout = false;
            }
        }

        private void OnTaskSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            taskInspectorOpen = false;
            CancelTaskInspectorTransition();
            if (IsLoaded)
                ApplyLatestResponsiveLayout();
        }

        internal void NormalizeInspectorMotionIfDisabled()
        {
            if (IsInspectorMotionEnabled)
                return;

            var wasClosing = taskInspectorClosing;
            CancelTaskInspectorTransition();
            if (wasClosing)
                ApplyLatestResponsiveLayout();
        }

        private void AnimateTaskInspectorEntrance()
        {
            TaskDetailInspectorFrame.IsHitTestVisible = true;
            if (!IsInspectorMotionEnabled)
            {
                GscMotion.Normalize(TaskDetailInspectorFrame);
                return;
            }

            GscMotion.AnimateEntrance(
                TaskDetailInspectorFrame,
                8,
                GscMotion.GetDuration(TaskDetailInspectorFrame, GscMotion.MotionDurationKind.Fast),
                GscMotion.GetDuration(TaskDetailInspectorFrame, GscMotion.MotionDurationKind.Fast));
        }

        private void BeginTaskInspectorClose()
        {
            if (!taskInspectorOpen || TaskGrid.SelectedItem == null || !detailBreakpoint.IsCompact)
                return;

            taskInspectorOpen = false;
            taskInspectorClosing = true;
            var generation = ++taskInspectorTransitionGeneration;
            TaskDetailInspectorFrame.IsHitTestVisible = false;

            if (!IsInspectorMotionEnabled)
            {
                CompleteTaskInspectorClose(generation);
                FocusElement(TaskCompactDetailsButton);
                return;
            }

            // The inspector keeps its measured slot until the exit animation ends.
            // Update only the compact actions here; a full responsive measure pass
            // would repeat work without changing the inspector's geometry.
            TaskCompactDetailsButton.Content = "查看任务详情 ›";
            TaskCompactDetailsButton.Visibility = Visibility.Visible;
            TaskCompactCloseDetailsButton.Visibility = Visibility.Collapsed;

            GscMotion.AnimateExit(
                TaskDetailInspectorFrame,
                -6,
                GscMotion.GetDuration(TaskDetailInspectorFrame, GscMotion.MotionDurationKind.Fast),
                () => CompleteTaskInspectorClose(generation));
            FocusElement(TaskCompactDetailsButton);
        }

        private void CompleteTaskInspectorClose(int generation)
        {
            if (generation != taskInspectorTransitionGeneration || !taskInspectorClosing)
                return;

            taskInspectorClosing = false;
            TaskDetailInspectorFrame.IsHitTestVisible = true;
            ApplyLatestResponsiveLayout();
        }

        private void CancelTaskInspectorTransition()
        {
            taskInspectorTransitionGeneration++;
            taskInspectorClosing = false;
            GscMotion.Normalize(TaskDetailInspectorFrame);
            TaskDetailInspectorFrame.IsHitTestVisible = true;
        }

        private void ApplyLatestResponsiveLayout()
        {
            ApplyResponsiveLayout(
                TaskPageScrollSurface.ActualWidth > 0
                    ? TaskPageScrollSurface.ActualWidth
                    : responsiveWidth > 0 ? responsiveWidth : TaskWorkspaceLayout.ActualWidth,
                lastRequestedHeight > 0
                    ? lastRequestedHeight
                    : responsiveHeight > 0 ? responsiveHeight : TaskWorkspaceLayout.ActualHeight);
        }

        private void OnClearTaskFiltersClick(object sender, RoutedEventArgs e)
        {
            // The command performs the reset. Mark the click handled so the button
            // inside the disclosure header never toggles the Expander as a side effect.
            e.Handled = true;
        }

        private void SetCompactFilterPlacement(bool compact)
        {
            var alreadyCompact = ReferenceEquals(TaskSummaryPanel.Parent, TaskMoreFiltersHost);
            // These live controls inherit their DataContext from different parents
            // before and after the move. Snapshot their selections first so the
            // transient null inherited context cannot push the style's first item
            // back into the task filter state through the TwoWay bindings.
            var typeSelection = TaskTypeFilterComboBox.SelectedItem;
            var scopeSelection = TaskHistoryScopeComboBox.SelectedItem;
            var rangeSelection = TaskHistoryRangeComboBox.SelectedItem;
            var gameSelection = TaskGameFilterComboBox.SelectedItem;
            var presetSelection = TaskFilterPresetComboBox.SelectedItem;

            if (compact == alreadyCompact)
            {
                // The XAML starts with the overview in the main workspace, so the
                // first wide-layout pass still has to move the game filter out of
                // the collapsed disclosure and into the visible toolbar.
                if (!compact && !ReferenceEquals(TaskGameFilterGroup.Parent, TaskFiltersPanel))
                {
                    RemoveChild(TaskMoreFilterGroupsHost, TaskGameFilterGroup);
                    AddChild(TaskFiltersPanel, TaskGameFilterGroup);
                    Grid.SetColumn(TaskGameFilterGroup, 5);
                    Grid.SetColumn(TaskRefreshButton, 6);
                    SetCompactFilterGroupSpacing(bottom: 0d);
                    RestoreFilterSelection(TaskGameFilterComboBox, gameSelection);
                }
                return;
            }

            if (compact)
            {
                RemoveChild(TaskFiltersPanel, TaskGameFilterGroup);
                RemoveChild(TaskFiltersPanel, TaskTypeFilterGroup);
                RemoveChild(TaskFiltersPanel, TaskHistoryScopeFilterGroup);
                RemoveChild(TaskFiltersPanel, TaskHistoryRangeFilterGroup);
                RemoveChild(TaskFiltersPanel, TaskFilterPresetRow);
                RemoveChild(TaskFiltersPanel, TaskViewConfigurationRow);
                RemoveChild(TaskFiltersPanel, TaskNavigationSourceBanner);
                RemoveChild(TaskFiltersPanel, TaskLeavePageHint);
                RemoveChild(TaskWorkspaceLayout, TaskSummaryPanel);

                AddChild(TaskMoreFiltersHost, TaskSummaryPanel);
                Grid.SetRow(TaskSummaryPanel, 0);
                Grid.SetColumn(TaskSummaryPanel, 0);
                Grid.SetColumnSpan(TaskSummaryPanel, 1);
                TaskMoreFilterGroupsHost.Children.Clear();
                TaskMoreFilterGroupsHost.Children.Add(TaskTypeFilterGroup);
                TaskMoreFilterGroupsHost.Children.Add(TaskHistoryScopeFilterGroup);
                TaskMoreFilterGroupsHost.Children.Add(TaskHistoryRangeFilterGroup);
                TaskMoreFilterGroupsHost.Children.Add(TaskGameFilterGroup);
                AddCompactFilterHostChild(TaskFilterPresetRow, 2);
                AddCompactFilterHostChild(TaskViewConfigurationRow, 3);
                AddCompactFilterHostChild(TaskNavigationSourceBanner, 4);
                AddCompactFilterHostChild(TaskLeavePageHint, 5);
                TaskSummaryPanel.Margin = new Thickness(0, 0, 0, 8);
                SetCompactFilterGroupSpacing(bottom: 12d);
                RestoreFilterSelection(TaskTypeFilterComboBox, typeSelection);
                RestoreFilterSelection(TaskHistoryScopeComboBox, scopeSelection);
                RestoreFilterSelection(TaskHistoryRangeComboBox, rangeSelection);
                RestoreFilterSelection(TaskGameFilterComboBox, gameSelection);
                RestoreFilterSelection(TaskFilterPresetComboBox, presetSelection);
                return;
            }

            RemoveChild(TaskMoreFilterGroupsHost, TaskTypeFilterGroup);
            RemoveChild(TaskMoreFilterGroupsHost, TaskHistoryScopeFilterGroup);
            RemoveChild(TaskMoreFilterGroupsHost, TaskHistoryRangeFilterGroup);
            RemoveChild(TaskMoreFilterGroupsHost, TaskGameFilterGroup);
            RemoveChild(TaskMoreFiltersHost, TaskSummaryPanel);
            RemoveChild(TaskMoreFiltersHost, TaskFilterPresetRow);
            RemoveChild(TaskMoreFiltersHost, TaskViewConfigurationRow);
            RemoveChild(TaskMoreFiltersHost, TaskNavigationSourceBanner);
            RemoveChild(TaskMoreFiltersHost, TaskLeavePageHint);
            AddChild(TaskWorkspaceLayout, TaskSummaryPanel);
            Grid.SetColumn(TaskSummaryPanel, 0);
            Grid.SetColumnSpan(TaskSummaryPanel, 3);
            Grid.SetRow(TaskSummaryPanel, 0);
            AddChild(TaskFiltersPanel, TaskTypeFilterGroup);
            AddChild(TaskFiltersPanel, TaskHistoryScopeFilterGroup);
            AddChild(TaskFiltersPanel, TaskHistoryRangeFilterGroup);
            AddChild(TaskFiltersPanel, TaskGameFilterGroup);
            AddWideFilterHostChild(TaskFilterPresetRow, 1);
            AddWideFilterHostChild(TaskViewConfigurationRow, 2);
            AddWideFilterHostChild(TaskNavigationSourceBanner, 3);
            AddWideFilterHostChild(TaskLeavePageHint, 4);
            Grid.SetColumn(TaskGameFilterGroup, 5);
            Grid.SetColumn(TaskRefreshButton, 6);
            TaskSummaryPanel.Margin = new Thickness(0, 0, 0, 8);

            SetCompactFilterGroupSpacing(bottom: 0d);
            RestoreFilterSelection(TaskTypeFilterComboBox, typeSelection);
            RestoreFilterSelection(TaskHistoryScopeComboBox, scopeSelection);
            RestoreFilterSelection(TaskHistoryRangeComboBox, rangeSelection);
            RestoreFilterSelection(TaskGameFilterComboBox, gameSelection);
            RestoreFilterSelection(TaskFilterPresetComboBox, presetSelection);
        }

        private void SetCompactFilterGroupSpacing(double bottom)
        {
            var margin = new Thickness(0, 0, 10, bottom);
            TaskTypeFilterGroup.Margin = margin;
            TaskHistoryScopeFilterGroup.Margin = margin;
            TaskHistoryRangeFilterGroup.Margin = margin;
            // Compact groups get a shared row gap; the wide filter Grid does not
            // carry disclosure spacing beneath the game selector.
            TaskGameFilterGroup.Margin = new Thickness(0, 0, 10, bottom);
        }

        private static void RestoreFilterSelection(ComboBox comboBox, object? selectedItem)
        {
            if (selectedItem == null || comboBox.Items.Contains(selectedItem))
                comboBox.SetCurrentValue(ComboBox.SelectedItemProperty, selectedItem);
        }

        private static void RemoveChild(Panel parent, UIElement child)
        {
            if (parent.Children.Contains(child)) parent.Children.Remove(child);
        }

        private static double MeasureChromeElement(FrameworkElement element, double width)
        {
            if (element.Visibility == Visibility.Collapsed) return 0;
            element.Measure(new Size(Math.Max(0, width), double.PositiveInfinity));
            return element.DesiredSize.Height;
        }

        private static void AddChild(Panel parent, UIElement child)
        {
            if (!parent.Children.Contains(child)) parent.Children.Add(child);
        }

        private void AddCompactFilterHostChild(UIElement child, int row)
        {
            AddChild(TaskMoreFiltersHost, child);
            Grid.SetRow(child, row);
            Grid.SetColumn(child, 0);
            Grid.SetColumnSpan(child, 1);
        }

        private void AddWideFilterHostChild(UIElement child, int row)
        {
            AddChild(TaskFiltersPanel, child);
            Grid.SetRow(child, row);
            Grid.SetColumn(child, 0);
            Grid.SetColumnSpan(child, 6);
        }

        private void OnTaskCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (TaskGrid.SelectedItem == null) return;
            if (taskInspectorOpen)
            {
                BeginTaskInspectorClose();
                return;
            }

            var reversingClose = taskInspectorClosing;
            taskInspectorTransitionGeneration++;
            taskInspectorClosing = false;
            taskInspectorOpen = true;
            TaskDetailInspectorFrame.IsHitTestVisible = true;
            ApplyLatestResponsiveLayout();
            if (reversingClose)
                AnimateTaskInspectorEntrance();
            FocusElement(TaskDetailScrollViewer);
        }

        private void OnTaskDetailPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !taskInspectorOpen)
                return;

            BeginTaskInspectorClose();
            e.Handled = true;
        }

        private async void OnWorklistExportCopyClick(object sender, RoutedEventArgs e)
        {
            var target = sender as FrameworkElement ?? WorklistExportCopyButton;
            await WorklistExportClipboard.CopyAsync(WorklistExportPreviewTextBox.Text, target);
            e.Handled = true;
        }

        private void OnWorklistExportPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !(DataContext is DashboardViewModel viewModel)
                || !viewModel.IsWorklistExportPreviewOpen)
                return;

            viewModel.CloseWorklistExportPreviewCommand.Execute(null);
            FocusElement(WorklistExportPreviewButton);
            e.Handled = true;
        }

        private static void FocusElement(UIElement element)
        {
            if (!element.IsVisible || !element.IsEnabled)
                return;

            element.Focus();
            Keyboard.Focus(element);
        }

    }
}
