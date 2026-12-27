using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;
using MediaThumbnailPreview = GameSaveCenter.Playnite.Controls.MediaThumbnailPreview;

namespace GameSaveCenter.Playnite.Views
{
    public partial class SaveCenterView : UserControl
    {
        private double responsiveWidth;
        private double responsiveHeight;
        private double lastRequestedHeight;
        private bool isApplyingLayout;
        private readonly ResponsiveDetailBreakpointLatch detailBreakpoint = new ResponsiveDetailBreakpointLatch();
        private bool historyInspectorOpen;
        private object? historyWideInspectorCollapsedFor;
        private IInputElement? historyInspectorOrigin;
        private double? historyInspectorPageOffset;
        private double? historyInspectorGridOffset;
        private object? historyInspectorOriginItem;
        private bool candidateInspectorOpen;
        private bool historyInspectorClosing;
        private bool candidateInspectorClosing;
        private bool historySearchCompositionActive;
        private int historyInspectorTransitionGeneration;
        private int candidateInspectorTransitionGeneration;
        private bool? candidateViewControlsCompact;
        private DataGridColumnLayoutController? historyColumnLayout;
        private DataGridColumnLayoutController? candidateColumnLayout;
        private DataGridColumnVisibilityController? historyColumnVisibility;
        private DataGridColumnVisibilityController? candidateColumnVisibility;
        private DataGridStableSortController? historySort;
        private DataGridStableSortController? candidateSort;
        private DataGridViewConfigurationController? historyViewConfiguration;
        private DataGridViewConfigurationController? candidateViewConfiguration;
        private readonly WrapPanelRowGapController historyActionRowGap;
        private readonly WrapPanelRowGapController historyToolbarRowGap;
        private DashboardViewModel? backupArrivalModel;
        private INotifyCollectionChanged? recapOrderCollection;
        private NotifyCollectionChangedEventHandler? recapOrderCollectionChangedHandler;
        private IProgressRecapOrderInteractionSource? recapOrderInteractionSource;
        private EventHandler<ProgressRecapOrderMoveStartingEventArgs>? recapOrderMoveStartingHandler;
        private EventHandler<ProgressRecapOrderRemovalStartingEventArgs>? recapOrderRemovalStartingHandler;
        private ProgressRecapOrderMoveStartingEventArgs? pendingRecapOrderMove;
        private PendingProgressRecapOrderRemoval? pendingRecapOrderRemoval;
        private string? restoreStepMotionKey;
        private bool restoreCalendarToggleFocusOnClose;
        private bool backupCalendarViewportUpdateQueued;

        internal Action? PreferencePersistenceOverrideForBehaviorTest { get; set; }
        internal Func<bool>? SystemMotionEnabledProviderForBehaviorTest { get; set; }
        internal Func<TextBox, bool>? HistorySearchImeCompositionProviderForBehaviorTest { get; set; }

        public SaveCenterView()
        {
            InitializeComponent();
            IsVisibleChanged += (_, __) => { if (!IsVisible) StopSelectionFades(); };
            TextCompositionManager.AddPreviewTextInputStartHandler(SaveHistorySearchTextBox, OnHistorySearchCompositionStarted);
            TextCompositionManager.AddPreviewTextInputUpdateHandler(SaveHistorySearchTextBox, OnHistorySearchCompositionUpdated);
            TextCompositionManager.AddPreviewTextInputHandler(SaveHistorySearchTextBox, OnHistorySearchTextInput);
            TextCompositionManager.AddTextInputHandler(SaveHistorySearchTextBox, OnHistorySearchTextInput);
            SaveHistorySearchTextBox.LostKeyboardFocus += (_, __) => historySearchCompositionActive = false;
            SaveHistoryDeviceColumn.DisplayIndex = 1;
            SaveHistoryNoteColumn.DisplayIndex = 2;
            SaveHistoryStateColumn.DisplayIndex = 3;
            historyActionRowGap = new WrapPanelRowGapController(SaveHistorySummaryActions);
            historyActionRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);
            historyToolbarRowGap = new WrapPanelRowGapController(SaveHistoryToolbarActions);
            historyToolbarRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);
            SaveHistoryActionsScrollViewer.IsVisibleChanged += InspectorIsVisibleChanged;
            SaveCandidateInspectorScrollViewer.IsVisibleChanged += InspectorIsVisibleChanged;
            SaveHistoryPageScrollViewer.ScrollChanged += PageScrollViewerChanged;
            SaveHistoryPageScrollViewer.ScrollChanged += OnBackupHistoryViewportChanged;
            SaveHistoryGrid.IsVisibleChanged += (_, _) => UpdateBackupHistoryReadingPosition();
            SaveHistoryGrid.UnloadingRow += (_, e) =>
            {
                if (e.Row.HasAnimatedProperties) e.Row.BeginAnimation(Control.BackgroundProperty, null);
            };
            SaveCandidatePageScrollViewer.ScrollChanged += PageScrollViewerChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
        }

        private bool IsInspectorMotionEnabled
            => AdaptiveThemePaletteFactory.GetMotionEnabledActive(this)
               && (SystemMotionEnabledProviderForBehaviorTest?.Invoke() ?? GscMotion.IsEnabled(true));

        private void OnDiffDirectoryFilesLoaded(object sender, RoutedEventArgs e)
        {
            if (IsInspectorMotionEnabled && sender is FrameworkElement content)
                content.BeginAnimation(OpacityProperty, new DoubleAnimation(0.8, 1, GscMotion.GetDuration(content, GscMotion.MotionDurationKind.Fast))
                {
                    FillBehavior = FillBehavior.Stop
                });
        }

        private void OnDiffDirectoryFilesUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement content)
                content.BeginAnimation(OpacityProperty, null);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SaveHistoryChooseGameButton.Command = FindVisualParent<AcrylicProductionShellView>(this)?.OpenGamePickerCommand;
            GscMotion.Normalize(SaveHistoryInspectorFrame);
            GscMotion.Normalize(SaveCandidateInspectorFrame);
            AttachColumnLayouts();
            AttachBackupArrivalModel();
            AttachProgressRecapOrder();
            // The first ScrollChanged can precede Loaded when navigating into an
            // existing window. Recalculate once the tab and its toolbar are measured.
            if (responsiveWidth > 0 && ActualHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, ActualHeight);
        }

        private void OnBackupGalleryCardLayoutSizeChanged(object sender, SizeChangedEventArgs e)
        {
            const double stackedCardBreakpoint = 420;
            if (sender is not Grid layout || e.NewSize.Width <= 0)
                return;

            var compact = e.NewSize.Width < stackedCardBreakpoint;
            if (layout.Tag is bool previous && previous == compact)
                return;
            if (layout.ColumnDefinitions.Count != 2)
                return;

            var preview = layout.Children.OfType<MediaThumbnailPreview>().FirstOrDefault();
            var details = layout.Children.OfType<StackPanel>().FirstOrDefault(item => item.Name == "BackupGalleryCardDetails");
            if (preview == null || details == null)
                return;

            layout.Tag = compact;
            var imageColumn = layout.ColumnDefinitions[0];
            var detailsColumn = layout.ColumnDefinitions[1];
            if (compact)
            {
                imageColumn.Width = new GridLength(1, GridUnitType.Star);
                imageColumn.MinWidth = 0;
                imageColumn.MaxWidth = double.PositiveInfinity;
                detailsColumn.Width = new GridLength(1, GridUnitType.Star);
                detailsColumn.MinWidth = 0;
                detailsColumn.MaxWidth = double.PositiveInfinity;
                Grid.SetColumn(preview, 0);
                Grid.SetColumnSpan(preview, 2);
                Grid.SetRow(preview, 0);
                Grid.SetColumn(details, 0);
                Grid.SetColumnSpan(details, 2);
                Grid.SetRow(details, 1);
                details.Margin = new Thickness(0, 8, 0, 0);
            }
            else
            {
                imageColumn.Width = new GridLength(2, GridUnitType.Star);
                imageColumn.MinWidth = 144;
                imageColumn.MaxWidth = 264;
                detailsColumn.Width = new GridLength(5, GridUnitType.Star);
                detailsColumn.MinWidth = 220;
                detailsColumn.MaxWidth = double.PositiveInfinity;
                Grid.SetColumn(preview, 0);
                Grid.SetColumnSpan(preview, 1);
                Grid.SetRow(preview, 0);
                Grid.SetColumn(details, 1);
                Grid.SetColumnSpan(details, 1);
                Grid.SetRow(details, 0);
                details.Margin = new Thickness(10, 0, 0, 0);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            SaveHistoryChooseGameButton.Command = null;
            StopSelectionFades();
            CancelHistoryInspectorTransition();
            CancelCandidateInspectorTransition();
            DetachColumnLayouts();
            DetachBackupArrivalModel();
            DetachProgressRecapOrder(normalize: true);
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsLoaded) return;
            DetachColumnLayouts();
            if (!(DataContext is DashboardViewModel))
                SaveHistoryGrid.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("Backups"));
            AttachColumnLayouts();
            AttachBackupArrivalModel();
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(AttachProgressRecapOrder));
        }

        private void AttachProgressRecapOrder()
        {
            DetachProgressRecapOrder(normalize: false);
            if (!IsLoaded) return;
            recapOrderCollection = ProgressRecapOrderList.ItemsSource as INotifyCollectionChanged;
            if (recapOrderCollection != null)
            {
                recapOrderCollectionChangedHandler = OnProgressRecapOrderCollectionChanged;
                recapOrderCollection.CollectionChanged += recapOrderCollectionChangedHandler;
            }
            recapOrderInteractionSource = DataContext as IProgressRecapOrderInteractionSource;
            if (recapOrderInteractionSource != null)
            {
                recapOrderMoveStartingHandler = OnProgressRecapOrderMoveStarting;
                recapOrderInteractionSource.ProgressRecapOrderMoveStarting += recapOrderMoveStartingHandler;
                recapOrderRemovalStartingHandler = OnProgressRecapOrderRemovalStarting;
                recapOrderInteractionSource.ProgressRecapOrderRemovalStarting += recapOrderRemovalStartingHandler;
            }
            ProgressRecapOrderList.UpdateLayout();
        }

        private void DetachProgressRecapOrder(bool normalize)
        {
            if (recapOrderCollection != null && recapOrderCollectionChangedHandler != null)
                recapOrderCollection.CollectionChanged -= recapOrderCollectionChangedHandler;
            recapOrderCollection = null;
            recapOrderCollectionChangedHandler = null;
            if (recapOrderInteractionSource != null && recapOrderMoveStartingHandler != null)
                recapOrderInteractionSource.ProgressRecapOrderMoveStarting -= recapOrderMoveStartingHandler;
            if (recapOrderInteractionSource != null && recapOrderRemovalStartingHandler != null)
                recapOrderInteractionSource.ProgressRecapOrderRemovalStarting -= recapOrderRemovalStartingHandler;
            recapOrderInteractionSource = null;
            recapOrderMoveStartingHandler = null;
            recapOrderRemovalStartingHandler = null;
            pendingRecapOrderMove = null;
            pendingRecapOrderRemoval = null;
            if (!normalize) return;
            foreach (var item in ProgressRecapOrderList.Items)
            {
                if (ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container)
                    GscMotion.Normalize(container);
            }
        }

        private void OnProgressRecapOrderCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (e.Action == NotifyCollectionChangedAction.Remove)
            {
                RestoreProgressRecapRemovalFocus(e);
                return;
            }
            if (e.Action != NotifyCollectionChangedAction.Move) return;
            var moved = e.NewItems?.OfType<ProgressRecapOrderItemViewModel>().FirstOrDefault();
            if (moved == null) return;

            var move = pendingRecapOrderMove;
            pendingRecapOrderMove = null;
            var adjacent = move?.MovedItem == moved ? move.AdjacentItem : null;
            var motionEnabled = IsInspectorMotionEnabled;
            var movedOffsetY = move?.Direction < 0 ? 6 : -6;

            var focused = Keyboard.FocusedElement as FrameworkElement;
            var movedContainer = ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(moved) as DependencyObject;
            var focusFollowsMovedItem = focused != null && movedContainer != null && IsDescendantOrSelf(movedContainer, focused);
            var focusedAction = focused is ButtonBase focusedButton
                ? AutomationProperties.GetName(focusedButton).Split('，').LastOrDefault()
                : null;

            if ((!motionEnabled || adjacent == null) && !focusFollowsMovedItem) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!IsLoaded) return;
                ProgressRecapOrderList.UpdateLayout();
                if (motionEnabled && IsInspectorMotionEnabled)
                {
                    AnimateRecapOrderItem(moved, movedOffsetY);
                    if (adjacent != null)
                        AnimateRecapOrderItem(adjacent, -movedOffsetY);
                }

                if (!focusFollowsMovedItem
                    || ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(moved) is not DependencyObject movedPresenter)
                {
                    return;
                }
                if (!(focused is ButtonBase focusedButtonAfterMove && focusedButtonAfterMove.IsEnabled
                    && IsDescendantOrSelf(movedPresenter, focusedButtonAfterMove)))
                {
                    var movedButtons = FindVisualChildren<ButtonBase>(movedPresenter).Where(button => button.IsEnabled).ToArray();
                    var replacement = movedButtons.FirstOrDefault(button =>
                        !string.IsNullOrEmpty(focusedAction)
                        && AutomationProperties.GetName(button).EndsWith("，" + focusedAction, StringComparison.Ordinal))
                        ?? movedButtons.FirstOrDefault();
                    if (replacement != null) Keyboard.Focus(replacement);
                }
            }));
        }

        private void OnProgressRecapOrderMoveStarting(object? sender, ProgressRecapOrderMoveStartingEventArgs e)
            => pendingRecapOrderMove = e;

        private void OnProgressRecapOrderRemovalStarting(object? sender, ProgressRecapOrderRemovalStartingEventArgs e)
        {
            var focused = Keyboard.FocusedElement as DependencyObject;
            var removedContainer = ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(e.RemovedItem) as DependencyObject;
            pendingRecapOrderRemoval = new PendingProgressRecapOrderRemoval(
                e,
                focused != null && removedContainer != null && IsDescendantOrSelf(removedContainer, focused));
        }

        private void RestoreProgressRecapRemovalFocus(NotifyCollectionChangedEventArgs e)
        {
            var removedItem = e.OldItems?.OfType<ProgressRecapOrderItemViewModel>().FirstOrDefault();
            var pending = pendingRecapOrderRemoval;
            pendingRecapOrderRemoval = null;
            if (removedItem == null || pending == null || pending.EventArgs.RemovedItem != removedItem || !pending.RestoreFocus)
                return;

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!IsLoaded) return;
                ProgressRecapOrderList.UpdateLayout();
                var focusTarget = pending.EventArgs.FocusTargetItem;
                if (focusTarget != null
                    && ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(focusTarget) is FrameworkElement focusPresenter)
                {
                    focusPresenter.BringIntoView();
                    ProgressRecapOrderList.UpdateLayout();
                    var removeButton = FindVisualChildren<ButtonBase>(focusPresenter).FirstOrDefault(button =>
                        button.IsEnabled
                        && AutomationProperties.GetName(button).EndsWith("，移除", StringComparison.Ordinal));
                    if (removeButton != null && removeButton.Focus()) return;
                }

                FocusProgressRecapOrderEditorHeader();
            }));
        }

        private void FocusProgressRecapOrderEditorHeader()
        {
            var expander = FindVisualChildren<Expander>(this).FirstOrDefault(item =>
                string.Equals(AutomationProperties.GetName(item), "已选进度顺序编辑器", StringComparison.Ordinal));
            if (expander == null) return;
            var header = FindVisualChildren<ToggleButton>(expander).FirstOrDefault(button => button.Name == "HeaderSite");
            if (header == null || !header.Focus()) expander.Focus();
        }

        private sealed class PendingProgressRecapOrderRemoval
        {
            internal PendingProgressRecapOrderRemoval(ProgressRecapOrderRemovalStartingEventArgs eventArgs, bool restoreFocus)
            {
                EventArgs = eventArgs;
                RestoreFocus = restoreFocus;
            }

            internal ProgressRecapOrderRemovalStartingEventArgs EventArgs { get; }
            internal bool RestoreFocus { get; }
        }

        private void AnimateRecapOrderItem(ProgressRecapOrderItemViewModel item, double offsetY)
        {
            if (ProgressRecapOrderList.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement container)
                return;
            GscMotion.Normalize(container);
            GscMotion.GetMutableTranslateTransform(container).Y = offsetY;
            GscMotion.AnimateTranslate(container, 0, 0, GscMotion.MotionDurationKind.Transition);
        }

        private static bool IsDescendantOrSelf(DependencyObject ancestor, DependencyObject descendant)
        {
            var current = descendant;
            while (current != null)
            {
                if (ReferenceEquals(current, ancestor)) return true;
                current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }
            return false;
        }

        private static T? FindVisualParent<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T typed) return typed;
                current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }

            return null;
        }

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var child = VisualTreeHelper.GetChild(parent, index);
                if (child is T typed) yield return typed;
                foreach (var descendant in FindVisualChildren<T>(child)) yield return descendant;
            }
        }

        private void AttachBackupArrivalModel()
        {
            DetachBackupArrivalModel();
            backupArrivalModel = DataContext as DashboardViewModel;
            if (backupArrivalModel == null) return;
            backupArrivalModel.PropertyChanged += OnBackupArrivalModelChanged;
            UpdateBackupHistoryReadingPosition();
            UpdateRestoreStepMotion(animate: false);
            if (backupArrivalModel.IsShowingFocusedHistoryBackup) OpenLinkedHistoryInspector();
        }

        private void DetachBackupArrivalModel()
        {
            if (backupArrivalModel == null) return;
            backupArrivalModel.PropertyChanged -= OnBackupArrivalModelChanged;
            backupArrivalModel.IsReadingOlderBackups = true;
            backupArrivalModel = null;
            restoreStepMotionKey = null;
        }

        private void OnBackupHistoryViewportChanged(object sender, ScrollChangedEventArgs e)
            => UpdateBackupHistoryReadingPosition();

        private void UpdateBackupHistoryReadingPosition()
        {
            if (backupArrivalModel == null) return;
            var gridScroll = SaveHistoryGrid.Template?.FindName("DG_ScrollViewer", SaveHistoryGrid) as ScrollViewer;
            backupArrivalModel.IsReadingOlderBackups = !SaveHistoryGrid.IsVisible
                || (gridScroll?.VerticalOffset ?? 0) > 0
                || (SaveHistoryGrid.SelectedItem != null && SaveHistoryGrid.Items.Count > 0
                    && !ReferenceEquals(SaveHistoryGrid.SelectedItem, SaveHistoryGrid.Items[0]))
                || (SaveHistoryPageScrollViewer.IsAncestorOf(SaveHistoryGrid)
                    && SaveHistoryGrid.TranslatePoint(new Point(), SaveHistoryPageScrollViewer).Y < 0);
        }

        private void OnBackupArrivalModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DashboardViewModel.IsShowingFocusedHistoryBackup)
                && backupArrivalModel?.IsShowingFocusedHistoryBackup == true)
                OpenLinkedHistoryInspector();
            if (e.PropertyName == nameof(DashboardViewModel.RestoreWorkflowSteps))
                UpdateRestoreStepMotion(animate: true);
            if (e.PropertyName != nameof(DashboardViewModel.RecentBackupArrivals)
                || backupArrivalModel == null || !SaveHistoryGrid.IsVisible || !IsInspectorMotionEnabled) return;
            var arrivals = backupArrivalModel.RecentBackupArrivals;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!IsLoaded || !SaveHistoryGrid.IsVisible || !IsInspectorMotionEnabled
                    || !ReferenceEquals(arrivals, backupArrivalModel?.RecentBackupArrivals)
                    || TryFindResource("GscAccentTintBrush") is not Brush highlight) return;
                foreach (var arrival in arrivals)
                {
                    if (SaveHistoryGrid.ItemContainerGenerator.ContainerFromItem(arrival) is not DataGridRow row) continue;
                    var flash = new ObjectAnimationUsingKeyFrames
                    {
                        Duration = GscMotion.Slow,
                        FillBehavior = FillBehavior.Stop
                    };
                    flash.KeyFrames.Add(new DiscreteObjectKeyFrame(highlight, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    row.BeginAnimation(Control.BackgroundProperty, flash);
                }
            }));
        }

        private void UpdateRestoreStepMotion(bool animate)
        {
            var step = backupArrivalModel?.RestoreWorkflowSteps?.FirstOrDefault(
                item => item.Status == RestoreWorkflowStepStatus.Active);
            var key = step == null ? null : step.Key + "|" + step.Detail;
            if (string.Equals(key, restoreStepMotionKey, StringComparison.Ordinal)) return;
            restoreStepMotionKey = key;
            if (!animate || step == null || !SaveRestoreWorkflowSteps.IsVisible || !IsInspectorMotionEnabled) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!IsLoaded || !SaveRestoreWorkflowSteps.IsVisible || !IsInspectorMotionEnabled
                    || !string.Equals(key, restoreStepMotionKey, StringComparison.Ordinal)
                    || SaveRestoreWorkflowSteps.ItemContainerGenerator.ContainerFromItem(step) is not ContentPresenter presenter) return;
                var template = presenter.ContentTemplate;
                foreach (var name in new[] { "RestoreStepGlyph", "RestoreStepDetail", "RestoreStepStatus" })
                {
                    if (template?.FindName(name, presenter) is not TextBlock text) continue;
                    text.BeginAnimation(OpacityProperty, new DoubleAnimation(0.65, 1, GscMotion.Fast)
                    {
                        FillBehavior = FillBehavior.Stop
                    });
                }
            }));
        }

        private void OpenLinkedHistoryInspector()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (IsLoaded && SaveHistoryGrid.SelectedItem != null
                    && backupArrivalModel?.IsShowingFocusedHistoryBackup == true && !historyInspectorOpen)
                    OpenHistoryInspector();
            }));
        }

        private void OnRevealBackupArrivalsClick(object sender, RoutedEventArgs e)
        {
            var target = backupArrivalModel?.RevealBackupArrivals();
            if (target == null) return;
            SaveHistoryGrid.ScrollIntoView(target);
            SaveHistoryGrid.CurrentItem = target;
            SaveHistoryGrid.Focus();
            e.Handled = true;
        }

        private void AttachColumnLayouts()
        {
            if (historyColumnLayout != null || !(DataContext is DashboardViewModel viewModel)) return;
            var persistPreference = PreferencePersistenceOverrideForBehaviorTest ?? viewModel.PersistUiPreference;
            historyColumnLayout = new DataGridColumnLayoutController(
                SaveHistoryGrid,
                "save-history",
                new[] { "time", "type", "file-count", "size", "device", "note", "state" },
                viewModel.PluginSettings,
                persistPreference);
            candidateColumnLayout = new DataGridColumnLayoutController(
                SaveCandidateGrid,
                "save-candidates",
                new[] { "confidence", "status", "path", "reason" },
                viewModel.PluginSettings,
                persistPreference);
            historyColumnVisibility = new DataGridColumnVisibilityController(
                SaveHistoryGrid,
                SaveHistoryColumnVisibilityButton,
                "save-history",
                new[] { "time", "type", "file-count", "size", "device", "note", "state" },
                new[] { "time", "type", "state" },
                viewModel.PluginSettings,
                persistPreference,
                historyColumnLayout.RefreshResponsiveLayout);
            candidateColumnVisibility = new DataGridColumnVisibilityController(
                SaveCandidateGrid,
                SaveCandidateColumnVisibilityButton,
                "save-candidates",
                new[] { "confidence", "status", "path", "reason" },
                new[] { "status", "path" },
                viewModel.PluginSettings,
                persistPreference,
                candidateColumnLayout.RefreshResponsiveLayout);
            SaveHistoryGrid.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(DashboardViewModel.BackupHistoryView)));
            historySort = ProductionDataGridSortProfiles.AttachSaveHistory(SaveHistoryGrid);
            candidateSort = ProductionDataGridSortProfiles.AttachSaveCandidates(SaveCandidateGrid);
            historyViewConfiguration = CreateViewConfigurationController(
                viewModel, "save-history", historyColumnLayout, historyColumnVisibility, historySort,
                SaveHistoryViewConfigurationComboBox, SaveHistoryViewConfigurationNameBox,
                SaveHistoryViewConfigurationSaveButton, SaveHistoryViewConfigurationCopyButton,
                SaveHistoryViewConfigurationRenameButton, SaveHistoryViewConfigurationDeleteButton,
                SaveHistoryViewConfigurationDirtyStatusText, SaveHistoryViewConfigurationRestoreButton,
                SaveHistoryViewConfigurationResetButton);
            candidateViewConfiguration = CreateViewConfigurationController(
                viewModel, "save-candidates", candidateColumnLayout, candidateColumnVisibility, candidateSort,
                SaveCandidateViewConfigurationComboBox, SaveCandidateViewConfigurationNameBox,
                SaveCandidateViewConfigurationSaveButton, SaveCandidateViewConfigurationCopyButton,
                SaveCandidateViewConfigurationRenameButton, SaveCandidateViewConfigurationDeleteButton,
                SaveCandidateViewConfigurationDirtyStatusText, SaveCandidateViewConfigurationRestoreButton,
                SaveCandidateViewConfigurationResetButton);
        }

        private DataGridViewConfigurationController CreateViewConfigurationController(
            DashboardViewModel viewModel,
            string workspaceKey,
            DataGridColumnLayoutController layout,
            DataGridColumnVisibilityController visibility,
            DataGridStableSortController sort,
            ComboBox selector,
            TextBox nameBox,
            Button saveButton,
            Button copyButton,
            Button renameButton,
            Button deleteButton,
            TextBlock dirtyStatus,
            Button restoreButton,
            Button resetLayoutButton)
            => new DataGridViewConfigurationController(
                this, workspaceKey, viewModel.PluginSettings, layout, visibility, sort,
                selector, nameBox, saveButton, copyButton, renameButton, deleteButton,
                dirtyStatus, restoreButton, resetLayoutButton,
                PreferencePersistenceOverrideForBehaviorTest ?? viewModel.PersistUiPreference,
                null, null, null,
                null, null, null,
                viewModel.ConfirmViewConfigurationMutationAsync,
                viewModel.ReportViewConfigurationStatus);

        private void DetachColumnLayouts()
        {
            historyViewConfiguration?.Dispose();
            candidateViewConfiguration?.Dispose();
            candidateColumnVisibility?.Dispose();
            historyColumnVisibility?.Dispose();
            candidateColumnLayout?.Dispose();
            historyColumnLayout?.Dispose();
            candidateSort?.Dispose();
            historySort?.Dispose();
            candidateColumnLayout = null;
            historyColumnLayout = null;
            candidateColumnVisibility = null;
            historyColumnVisibility = null;
            candidateSort = null;
            historySort = null;
            historyViewConfiguration = null;
            candidateViewConfiguration = null;
        }

        private void InspectorIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (isApplyingLayout || !IsLoaded || responsiveWidth <= 0 || responsiveHeight <= 0)
                return;

            ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
        }

        private void PageScrollViewerChanged(object sender, ScrollChangedEventArgs e)
        {
            if (ReferenceEquals(sender, e.OriginalSource) && sender is ScrollViewer page
                && (e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0 || e.ExtentHeightChange != 0)
                && Keyboard.FocusedElement is ButtonBase action
                && (action == SaveHistoryChooseGameButton || action == SaveHistoryEmptyStateScanButton
                    || action == SaveHistoryClearFiltersButton || SaveHistoryStatePresenter.IsAncestorOf(action)
                    || SaveCandidateStatePresenter.IsAncestorOf(action))
                && page.IsAncestorOf(action))
            {
                var top = action.TranslatePoint(new Point(), page).Y;
                if (page.ViewportHeight >= action.ActualHeight && (top < 0 || top + action.ActualHeight > page.ViewportHeight))
                    action.BringIntoView();
            }

            if (isApplyingLayout || !IsLoaded || responsiveWidth <= 0
                || !(sender is ScrollViewer viewer) || !viewer.IsVisible || viewer.ViewportHeight <= 0)
                return;

            if (Math.Abs(e.ViewportHeightChange) < 0.1
                && Math.Abs(e.ViewportWidthChange) < 0.1
                && Math.Abs(e.ExtentHeightChange) < 0.1)
                return;

            ApplyResponsiveLayout(responsiveWidth, viewer.ViewportHeight);
            if (ReferenceEquals(viewer, SaveHistoryPageScrollViewer))
                ScheduleBackupCalendarViewportUpdate();
        }

        public void ApplyResponsiveLayout(double width, double height)
        {
            if (isApplyingLayout) return;
            isApplyingLayout = true;
            historyColumnLayout?.BeginLayoutPass();
            candidateColumnLayout?.BeginLayoutPass();
            try
            {
                responsiveWidth = width;
                // The shell gives the first-pass PageHost size. Once WPF measures the
                // selected tab, its ScrollViewer reports the settled viewport and this
                // method runs again with that value.
                var measuredViewportHeight = SaveCandidatePageScrollViewer.IsVisible
                    ? SaveCandidatePageScrollViewer.ViewportHeight
                    : SaveHistoryPageScrollViewer.ViewportHeight;
                var requestedHeight = height > 0 ? height : lastRequestedHeight;
                if (height > 0)
                    lastRequestedHeight = height;
                var pageViewportHeight = WorkspaceTableViewportPolicy.ResolvePageViewportHeight(
                    requestedHeight,
                    measuredViewportHeight);
                responsiveHeight = pageViewportHeight;
                LayoutHistoryIdentity(width);
                var tableMinHeight = TableDensityPolicy.CalculateMinimumGridHeight(this);
                SaveHistoryGrid.MinHeight = tableMinHeight;
                SaveCandidateGrid.MinHeight = tableMinHeight;
                var historyPageBudgetHeight = Math.Max(0,
                    pageViewportHeight - SaveHistoryPageContent.Margin.Top - SaveHistoryPageContent.Margin.Bottom
                        - SaveHistoryGameIdentity.ActualHeight
                        - SaveHistoryLayout.Margin.Top - SaveHistoryLayout.Margin.Bottom);
                var historyFrameChromeHeight = GetTableFrameChromeHeight(
                    SaveHistoryTableLayout,
                    SaveHistoryTableFrame,
                    tableRow: 2,
                    fallbackHeight: 168d,
                    transientExtentRow: Grid.GetRow(BackupCalendarScrollExtent));
                var candidateFrameChromeHeight = GetTableFrameChromeHeight(
                    SaveCandidateTableLayout,
                    SaveCandidateTableFrame,
                    tableRow: 0,
                    fallbackHeight: 52d);
                // Demo keeps the inspector beside the main surface at the normal
                // 1040x700 breakpoint.  The previous 1200 DIP cutoff pushed the
                // Playnite host into the drawer layout even when there was enough
                // room, which made the production page structurally different.
                var hadDetailBreakpoint = detailBreakpoint.IsInitialized;
                var wasCompactDetailLayout = hadDetailBreakpoint && detailBreakpoint.IsCompact;
                var wasWideDetailLayout = hadDetailBreakpoint && !wasCompactDetailLayout;
                var compact = detailBreakpoint.Evaluate(width);
                // Give device names and version IDs a useful editing width on a
                // two-column desktop while keeping every filter reachable on compact hosts.
                var shortHistoryToolbar = width < 565;
                SaveHistorySearchBoxHost.Width = shortHistoryToolbar ? 150d
                    : !compact && SaveHistoryGrid.SelectedItem != null ? 268d : 196d;
                LayoutHistoryViewConfiguration(shortHistoryToolbar);
                if (hadDetailBreakpoint && wasCompactDetailLayout != compact)
                {
                    CancelHistoryInspectorTransition();
                    CancelCandidateInspectorTransition();
                    if (!compact)
                    {
                        historyInspectorOpen = false;
                        candidateInspectorOpen = false;
                    }
                }
                if (!candidateViewControlsCompact.HasValue || candidateViewControlsCompact.Value != compact)
                {
                    candidateViewControlsCompact = compact;
                    if (compact) SaveCandidateViewConfigurationExpander.IsExpanded = false;
                }
                SaveHistoryRestoreAvailabilityHint.Visibility = compact
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                SaveHistoryInspectorAvailabilityHint.Visibility = compact
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                if (wasWideDetailLayout && compact)
                {
                    // The same inspector is already visible beside the selected row.
                    // Keep it open when the layout moves below the table so focus and
                    // its ScrollViewer offset remain attached to the selected object.
                    if (SaveHistoryGrid.SelectedItem != null
                        && SaveHistoryActionsScrollViewer.Visibility == Visibility.Visible)
                        historyInspectorOpen = true;
                    if (SaveCandidateGrid.SelectedItem != null
                        && SaveCandidateInspectorScrollViewer.Visibility == Visibility.Visible)
                        candidateInspectorOpen = true;
                }
                var ruleCardCompact = width < 700;
                if (SaveCurrentRuleCard != null)
                {
                    SaveCurrentRuleCard.Padding = compact
                        ? new Thickness(8, 0, 8, 0)
                        : new Thickness(12, 10, 12, 10);
                    SaveCandidatePageSurface.RowDefinitions[2].Height = compact
                        ? new GridLength(0)
                        : new GridLength(14);
                }
                var inspectorWidth = SaveHistoryLayout.TryFindResource("GscWorkspaceInspectorWidth") is GridLength gl
                    ? gl
                    : new GridLength(1, GridUnitType.Star);
                if (SaveCurrentRuleActions != null)
                {
                    SaveCurrentRuleActionsRow.Height = ruleCardCompact
                        ? GridLength.Auto
                        : new GridLength(0);
                    SaveCurrentRuleActionsColumn.Width = ruleCardCompact
                        ? new GridLength(0)
                        : GridLength.Auto;
                    Grid.SetRow(SaveCurrentRuleActions, ruleCardCompact ? 1 : 0);
                    Grid.SetColumn(SaveCurrentRuleActions, ruleCardCompact ? 0 : 3);
                    Grid.SetColumnSpan(SaveCurrentRuleActions, ruleCardCompact ? 4 : 1);
                    SaveCurrentRuleActions.Margin = ruleCardCompact
                        ? new Thickness(0, 12, 0, 0)
                        : new Thickness(14, 0, 0, 0);
                    SaveCurrentRuleActions.HorizontalAlignment = ruleCardCompact
                        ? HorizontalAlignment.Stretch
                        : HorizontalAlignment.Right;
                }
                var historyWideInspectorCollapsed = SaveHistoryGrid.SelectedItem != null
                    && ReferenceEquals(historyWideInspectorCollapsedFor, SaveHistoryGrid.SelectedItem);
                SaveHistoryWideDetailsButton.Visibility = !compact && historyWideInspectorCollapsed
                    ? Visibility.Visible : Visibility.Collapsed;
                // On compact hosts the selected-version inspector is a drawer, not a
                // permanent second row. The table keeps the finite star row by default;
                // every action remains one click away through the compact details button.
                if (compact)
                {
                    var hasHistorySelection = SaveHistoryGrid.SelectedItem != null;
                    if (hasHistorySelection)
                    {
                        SaveHistoryActionsScrollViewer.Visibility = historyInspectorOpen || historyInspectorClosing
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        SaveHistoryCompactDetailsButton.Content = historyInspectorOpen
                            ? "收起版本详情 ›"
                            : "查看版本详情 ›";
                        SaveHistoryCompactDetailsButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        SaveHistoryCompactDetailsButton.Visibility = Visibility.Collapsed;
                        historyInspectorOpen = false;
                    }

                    var hasCandidateSelection = SaveCandidateGrid.SelectedItem != null;
                    if (hasCandidateSelection)
                    {
                        SaveCandidateInspectorScrollViewer.Visibility = candidateInspectorOpen || candidateInspectorClosing
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        SaveCandidateCompactDetailsButton.Content = candidateInspectorOpen
                            ? "收起候选详情 ›"
                            : "查看候选详情 ›";
                        SaveCandidateCompactDetailsButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        SaveCandidateCompactDetailsButton.Visibility = Visibility.Collapsed;
                        candidateInspectorOpen = false;
                    }
                }
                else
                {
                    SaveHistoryCompactDetailsButton.Visibility = Visibility.Collapsed;
                    SaveCandidateCompactDetailsButton.Visibility = Visibility.Collapsed;
                    SaveHistoryActionsScrollViewer.Visibility = SaveHistoryGrid.SelectedItem != null && !historyWideInspectorCollapsed
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                    SaveCandidateInspectorScrollViewer.Visibility = SaveCandidateGrid.SelectedItem != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
            // The demo keeps the history table and the selected-version inspector
            // side by side when there is room. Compact pages stack the inspector;
            // their outer ScrollViewer keeps the complete finite table and detail card
            // reachable without letting either inner scrollbar escape its surface.
            var showHistoryInspector = SaveHistoryActionsScrollViewer.Visibility == Visibility.Visible;
            SaveHistoryInspectorFrame.Visibility = SaveHistoryActionsScrollViewer.Visibility;
            SaveHistoryCloseInspectorButton.Visibility = showHistoryInspector ? Visibility.Visible : Visibility.Collapsed;
            var historySideBySide = showHistoryInspector && !compact;
            SaveHistoryLayout.ColumnDefinitions[1].Width = historySideBySide ? new GridLength(14) : new GridLength(0);
            SaveHistoryLayout.ColumnDefinitions[2].Width = historySideBySide ? inspectorWidth : new GridLength(0);
            SaveHistoryLayout.RowDefinitions[1].Height = showHistoryInspector && compact ? new GridLength(1, GridUnitType.Auto) : new GridLength(0);
            Grid.SetColumn(SaveHistoryInspectorFrame, historySideBySide ? 2 : 0);
            Grid.SetColumnSpan(SaveHistoryInspectorFrame, compact ? 3 : 1);
            Grid.SetRow(SaveHistoryInspectorFrame, compact ? 1 : 0);
            SaveHistoryInspectorFrame.Margin = showHistoryInspector && compact ? new Thickness(0, 10, 0, 0) : new Thickness(0);
            var historyInspectorHeight = Math.Min(220, Math.Max(0, pageViewportHeight * 0.30));
            var historyTableMinimum = tableMinHeight;
            if (IsShowingHistory && showHistoryInspector && compact && width >= 900 && pageViewportHeight >= 600)
            {
                // A desktop-size host with its sidebar open can still stack the detail pane.
                // Keep one more real row in this spacious stacked mode, using the active table
                // density, and leave the full detail content reachable in its bounded scroller.
                var rowHeight = SaveHistoryGrid.RowHeight;
                historyTableMinimum += rowHeight > 0 && !double.IsInfinity(rowHeight)
                    ? rowHeight : TableDensityPolicy.DefaultRowHeight;
                historyInspectorHeight = Math.Min(historyInspectorHeight, 160);
            }
            var historyInspectorBudget = showHistoryInspector && compact
                ? historyInspectorHeight + 30 + SaveHistoryInspectorFrame.Margin.Top + SaveHistoryInspectorFrame.Margin.Bottom
                : 0;
            var historyTableBudget = WorkspaceTableViewportPolicy.CalculateTableHeight(
                historyPageBudgetHeight,
                historyTableMinimum,
                historyFrameChromeHeight,
                historyInspectorBudget);
            // Let the history grid use the complete height left by the current PageHost.
            // A fixed desktop-sized cap left large 4K workspaces with unused vertical space.
            var tableViewportHeight = Math.Max(historyTableMinimum, historyTableBudget);
            SaveHistoryGrid.Height = tableViewportHeight;
            SaveHistoryGrid.MaxHeight = tableViewportHeight;
            SaveHistoryInspectorFrame.MaxHeight = showHistoryInspector
                ? (compact ? historyInspectorHeight + 30 : tableViewportHeight + historyFrameChromeHeight)
                : double.PositiveInfinity;
            SaveHistoryActionsScrollViewer.MaxHeight = showHistoryInspector
                ? (compact ? historyInspectorHeight : Math.Max(0, tableViewportHeight + historyFrameChromeHeight - 30))
                : double.PositiveInfinity;
            var showCandidateInspector = SaveCandidateInspectorScrollViewer.Visibility == Visibility.Visible;
            SaveCandidateInspectorFrame.Visibility = SaveCandidateInspectorScrollViewer.Visibility;
            var candidateSideBySide = showCandidateInspector && !compact;
            SaveCandidateLayout.ColumnDefinitions[1].Width = candidateSideBySide ? new GridLength(14) : new GridLength(0);
            SaveCandidateLayout.ColumnDefinitions[2].Width = candidateSideBySide ? inspectorWidth : new GridLength(0);
            SaveCandidateLayout.RowDefinitions[1].Height = showCandidateInspector && compact ? new GridLength(1, GridUnitType.Auto) : new GridLength(0);
            Grid.SetColumn(SaveCandidateInspectorFrame, candidateSideBySide ? 2 : 0);
            Grid.SetColumnSpan(SaveCandidateInspectorFrame, compact ? 3 : 1);
            Grid.SetRow(SaveCandidateInspectorFrame, compact ? 1 : 0);
            SaveCandidateInspectorFrame.Margin = showCandidateInspector && compact ? new Thickness(0, 10, 0, 0) : new Thickness(0);
            // Even on short hosts leave scrolling room between the fixed path header and decisions.
            var candidateInspectorHeight = Math.Min(360, Math.Max(232, pageViewportHeight * 0.30));
            var candidateTopChromeHeight = SaveCandidatePageSurface.RowDefinitions[0].ActualHeight
                + SaveCandidatePageSurface.RowDefinitions[1].ActualHeight
                + SaveCandidatePageSurface.RowDefinitions[2].ActualHeight;
            var candidateInspectorBudget = showCandidateInspector && compact
                ? candidateInspectorHeight + 30 + SaveCandidateInspectorFrame.Margin.Top + SaveCandidateInspectorFrame.Margin.Bottom
                : 0;
            var candidateTableBudget = WorkspaceTableViewportPolicy.CalculateTableHeight(
                pageViewportHeight,
                tableMinHeight,
                candidateTopChromeHeight + candidateFrameChromeHeight,
                candidateInspectorBudget);
            var candidateTableViewportHeight = Math.Max(tableMinHeight, candidateTableBudget);
            SaveCandidateGrid.Height = candidateTableViewportHeight;
            SaveCandidateGrid.MaxHeight = candidateTableViewportHeight;
            SaveCandidateInspectorFrame.MaxHeight = showCandidateInspector
                ? (compact ? candidateInspectorHeight + 30 : candidateTableViewportHeight + candidateFrameChromeHeight)
                : double.PositiveInfinity;
            SaveCandidateInspectorScrollViewer.MaxHeight = showCandidateInspector
                ? (compact ? candidateInspectorHeight : Math.Max(0, candidateTableViewportHeight + candidateFrameChromeHeight - 30))
                : double.PositiveInfinity;
            // The first two related settings groups share a row in ordinary
            // windows; the template group has its own row until three fit.
            var policyColumns = width >= 980 ? 3 : width >= 710 ? 2 : 1;
            var twoOrMore = policyColumns >= 2;
            var three = policyColumns == 3;
            SavePolicyStack.Width = Math.Max(0, width - 4);
            SavePolicyCardsLayout.ColumnDefinitions[1].Width = new GridLength(twoOrMore ? 10 : 0);
            SavePolicyCardsLayout.ColumnDefinitions[2].Width = twoOrMore ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            SavePolicyCardsLayout.ColumnDefinitions[3].Width = new GridLength(three ? 10 : 0);
            SavePolicyCardsLayout.ColumnDefinitions[4].Width = three ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            SavePolicyCardsLayout.RowDefinitions[0].Height = GridLength.Auto;
            SavePolicyCardsLayout.RowDefinitions[1].Height = three ? new GridLength(0) : GridLength.Auto;
            SavePolicyCardsLayout.RowDefinitions[2].Height = twoOrMore ? new GridLength(0) : GridLength.Auto;
            SavePolicyCardsLayout.RowDefinitions[3].Height = new GridLength(0);

            Grid.SetColumn(SaveBackupAutomationCard, 0);
            Grid.SetColumnSpan(SaveBackupAutomationCard, twoOrMore ? 1 : 5);
            Grid.SetRow(SaveBackupAutomationCard, 0);

            Grid.SetColumn(SavePolicyMediaCard, twoOrMore ? 2 : 0);
            Grid.SetColumnSpan(SavePolicyMediaCard, twoOrMore ? 1 : 5);
            Grid.SetRow(SavePolicyMediaCard, twoOrMore ? 0 : 1);
            SavePolicyMediaCard.Margin = twoOrMore ? new Thickness(0) : new Thickness(0, 10, 0, 0);

            Grid.SetColumn(SavePolicyTemplatesCard, three ? 4 : 0);
            Grid.SetColumnSpan(SavePolicyTemplatesCard, three ? 1 : 5);
            Grid.SetRow(SavePolicyTemplatesCard, three ? 0 : twoOrMore ? 1 : 2);
            SavePolicyTemplatesCard.Margin = three ? new Thickness(0) : new Thickness(0, 10, 0, 0);

            // The Demo keeps comparison and retention as two peer cards inside one
            // horizontally scrollable canvas. Do not stack the cards into the same
            // narrow vertical flow: that was the source of the production page's
            // large-height/empty-column mismatch at small widths.
            SaveCompareLayout.ColumnDefinitions[1].Width = new GridLength(14);
            SaveCompareLayout.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
            SaveComparePageScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            SaveComparePageScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            SaveCompareRetentionScrollViewer.Margin = new Thickness(0, 10, 0, 0);
            SaveCompareRetentionScrollViewer.MaxHeight = double.PositiveInfinity;
            SaveCompareMainScrollViewer.MaxHeight = double.PositiveInfinity;
            SaveCompareMainScrollViewer.MinHeight = 0;
            }
            finally
            {
                candidateColumnLayout?.EndLayoutPass();
                historyColumnLayout?.EndLayoutPass();
                isApplyingLayout = false;
            }
        }

        private void LayoutHistoryIdentity(double width)
        {
            // Reserve independent space for a readable game name. The short viewport
            // retains its original preview location and a finite identity column.
            var inlineFacts = width >= 980;
            SaveHistoryIdentityFactsColumn.Width = inlineFacts ? new GridLength(1.35, GridUnitType.Star) : new GridLength(0);
            Grid.SetRow(SaveHistoryIdentityFacts, inlineFacts ? 0 : 1);
            Grid.SetColumn(SaveHistoryIdentityFacts, inlineFacts ? 1 : 0);
            Grid.SetColumnSpan(SaveHistoryIdentityFacts, inlineFacts ? 1 : 3);
            SaveHistoryIdentityFacts.Margin = inlineFacts ? new Thickness(12, 0, 8, 0) : new Thickness(0, 3, 0, 0);

            var shortIdentity = width < 565;
            var compactFilters = width < 720;
            if (compactFilters && !HistoryCompactFilterHost.IsVisible
                && SaveHistoryEmptyStateSurface.IsVisible && SaveHistoryToolbarSurface.IsKeyboardFocusWithin)
                HistoryEmptyFilters.IsChecked = true;
            HistoryCompactFilterHost.Visibility = compactFilters ? Visibility.Visible : Visibility.Collapsed;
            // The old top margin separated actions from the game title; that title is now
            // outside this card. Keep modest spacing at short widths without changing
            // enabled tools, filters or their interaction targets.
            SaveHistorySummaryActions.Margin = new Thickness(0, shortIdentity ? 4 : 12, 0, 0);
            SaveHistorySummaryCard.Margin = new Thickness(0, 0, 0, shortIdentity ? 4 : 8);
            SaveHistoryLayout.Margin = new Thickness(0, shortIdentity ? 2 : 4, 0, 0);

            // The very short stacked inspector has room for the ID beside the title.
            // Reclaim its separate row for the existing safety note, not another action.
            Grid.SetRow(SaveHistoryInspectorVersionId, shortIdentity ? 0 : 1);
            Grid.SetColumn(SaveHistoryInspectorVersionId, shortIdentity ? 1 : 0);
            Grid.SetColumnSpan(SaveHistoryInspectorVersionId, shortIdentity ? 1 : 2);
            SaveHistoryInspectorVersionId.Margin = shortIdentity ? new Thickness(8, 0, 0, 0) : new Thickness(0, 2, 0, 0);
            SaveHistoryInspectorHeaderRiskSlot.Visibility = shortIdentity ? Visibility.Visible : Visibility.Collapsed;
            SaveHistoryInspectorAvailabilityHint.Margin = new Thickness(0, shortIdentity ? 2 : 5, 0, 0);
            var riskVerticalPadding = shortIdentity ? 2 : 6;
            SaveHistoryInspectorAvailabilityHint.Padding = new Thickness(8, riskVerticalPadding, 8, riskVerticalPadding);

            Panel previewParent = shortIdentity ? SaveHistorySummaryActions : SaveHistoryIdentityActions;
            if (SaveHistoryPreviewBackupButton.Parent is not Panel old || ReferenceEquals(old, previewParent))
                return;
            var wasFocused = SaveHistoryPreviewBackupButton.IsKeyboardFocusWithin;
            old.Children.Remove(SaveHistoryPreviewBackupButton);
            // Keep the compact entry after the three tools and before the range text.
            previewParent.Children.Insert(ReferenceEquals(previewParent, SaveHistoryIdentityActions) ? 0 : 3,
                SaveHistoryPreviewBackupButton);
            if (wasFocused)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => FocusElement(SaveHistoryPreviewBackupButton)));
        }

        private void OnSaveHistoryGameIdentitySizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!e.HeightChanged || !IsLoaded || responsiveWidth <= 0 || !IsShowingHistory)
                return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!IsLoaded || !IsShowingHistory)
                    return;
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
                ScheduleBackupCalendarViewportUpdate();
            }));
        }

        private void LayoutHistoryViewConfiguration(bool compactToolbar)
        {
            var target = compactToolbar ? SaveHistoryFooterActions : SaveHistoryToolbarActions;
            if (SaveHistoryViewConfigurationExpander.Parent is not Panel oldParent || ReferenceEquals(oldParent, target))
                return;

            // Reuse the same view configuration controller and its controls.
            // On narrow history pages one extra toolbar row costs a visible record.
            var focused = SaveHistoryViewConfigurationExpander.IsKeyboardFocusWithin
                ? Keyboard.FocusedElement as UIElement : null;
            oldParent.Children.Remove(SaveHistoryViewConfigurationExpander);
            SaveHistoryViewConfigurationExpander.Margin = new Thickness(0, 0, 0, compactToolbar ? 4 : 6);
            target.Children.Add(SaveHistoryViewConfigurationExpander);
            if (focused != null)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => FocusElement(focused)));
        }

        private static double GetTableFrameChromeHeight(
            Grid tableLayout,
            Border tableFrame,
            int tableRow,
            double fallbackHeight,
            int transientExtentRow = -1)
        {
            var fixedRowsHeight = 0d;
            for (var index = 0; index < tableLayout.RowDefinitions.Count; index++)
            {
                // A calendar canvas does not measure its children. The explicit temporary
                // extent must grow the page rather than take height away from the table.
                if (index != tableRow && index != transientExtentRow)
                    fixedRowsHeight += tableLayout.RowDefinitions[index].ActualHeight;
            }

            fixedRowsHeight += tableFrame.Padding.Top + tableFrame.Padding.Bottom
                + tableFrame.BorderThickness.Top + tableFrame.BorderThickness.Bottom;
            return fixedRowsHeight > 0 ? fixedRowsHeight : Math.Max(0, fallbackHeight);
        }

        private void OnManualBackupResultUpdated(object sender, System.Windows.Data.DataTransferEventArgs e)
        {
            GscMotion.Normalize(SaveBackupResultCard);
            if (sender is TextBlock title && title.Tag is true && IsLoaded && IsVisible && IsInspectorMotionEnabled)
                GscMotion.AnimateEntrance(SaveBackupResultCard, 0, 6, GscMotion.Transition, GscMotion.Transition);
        }

        private void OnSaveHistorySelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateBackupHistoryReadingPosition();
            if (!ReferenceEquals(historyWideInspectorCollapsedFor, SaveHistoryGrid.SelectedItem))
                historyWideInspectorCollapsedFor = null;
            var wasVisible = SaveHistoryInspectorFrame.IsVisible;
            if (SaveHistoryGrid.SelectedItem == null || historyInspectorClosing)
            {
                historyInspectorOpen = false;
                CancelHistoryInspectorTransition();
            }
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
            if (!wasVisible && SaveHistoryInspectorFrame.IsVisible && IsInspectorMotionEnabled)
                GscMotion.AnimateEntrance(SaveHistoryInspectorFrame, 20, 0, GscMotion.Transition, GscMotion.Normal);
        }

        private void OnLineageGraphNodeChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (DataContext is DashboardViewModel model)
                model.SelectedLineageGraphNode = e.NewValue as BackupLineageGraphNode;
        }

        private void OnClearSaveHistorySearchClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement source && source.Tag is TextBox textBox)
            {
                textBox.Clear();
                textBox.Focus();
                Keyboard.Focus(textBox);
            }
            e.Handled = true;
        }

        private void OnClearBackupHistoryRangeClick(object sender, RoutedEventArgs e)
        {
            // The cleared affordance collapses after its command runs. Keep keyboard
            // users in the active filter group instead of losing focus with the button.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (IsLoaded && SaveHistoryRangeFilter.IsVisible) FocusElement(SaveHistoryRangeFilter);
            }));
        }

        private void OnClearBackupHistoryFiltersClick(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (IsLoaded && SaveHistoryGrid.IsVisible && SaveHistoryGrid.Items.Count > 0)
                {
                    SaveHistoryGrid.Focus();
                    Keyboard.Focus(SaveHistoryGrid);
                }
            }));
        }

        private void OnSaveHistorySearchPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Enter remains owned by TSF/IME. Candidate state is not consistently exposed
            // through WPF composition events across IMEs, so the global-history request is
            // intentionally explicit through its bound search button.
            if (historySearchCompositionActive
                || (sender is TextBox imeSearchBox && IsHistorySearchImeCompositionActive(imeSearchBox))
                || e.Key == Key.ImeProcessed
                || e.ImeProcessedKey != Key.None)
                return;
            if (e.Key != Key.Escape || !(sender is TextBox textBox) || textBox.Text.Length == 0)
                return;

            textBox.Clear();
            e.Handled = true;
        }

        private void OnBackupCalendarPanelIsVisibleChanged(object? sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is not true)
            {
                BackupCalendarScrollExtent.Height = 0;
                ScheduleBackupCalendarToggleFocusRestore();
                return;
            }

            var focusScope = FocusManager.GetFocusScope(BackupCalendarToggleButton);
            FocusManager.SetFocusedElement(focusScope, BackupCalendarToggleButton);

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateBackupCalendarPanelPlacement));

            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!BackupCalendarPanel.IsVisible) return;

                var days = DataContext is DashboardViewModel model
                    ? model.BackupCalendarDays
                    : null;
                var focusDay = days?.FirstOrDefault(day => day.Date.HasValue && day.IsSelected)
                    ?? days?.FirstOrDefault(day => day.Date.HasValue && day.IsToday)
                    ?? days?.FirstOrDefault(day => day.Date.HasValue);
                var container = focusDay == null
                    ? null
                    : BackupCalendarDayGrid.ItemContainerGenerator.ContainerFromItem(focusDay);
                var dayButton = container == null
                    ? null
                    : FindVisualChildren<ButtonBase>(container).FirstOrDefault(button => button.IsVisible && button.IsEnabled);

                if (dayButton == null)
                {
                    BackupCalendarToggleButton.Focus();
                    ScheduleBackupCalendarViewportUpdate();
                    return;
                }

                dayButton.Focus();
                ScheduleBackupCalendarViewportUpdate();
            }));
        }

        private void OnSaveHistoryTableLayoutLoaded(object sender, RoutedEventArgs e)
        {
            UpdateBackupCalendarPanelPlacement();
            ScheduleBackupCalendarViewportUpdate();
        }

        private void OnSaveHistoryTableLayoutSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateBackupCalendarPanelPlacement();
            ScheduleBackupCalendarViewportUpdate();
        }

        private void OnBackupCalendarPanelSizeChanged(object sender, SizeChangedEventArgs e)
            => ScheduleBackupCalendarViewportUpdate();

        private void ScheduleBackupCalendarViewportUpdate()
        {
            if (backupCalendarViewportUpdateQueued || !IsLoaded || BackupCalendarPanel?.IsVisible != true)
                return;

            // Coalesce geometry changes from the overlay, the responsive summary and the
            // scroll extent. Ordinary vertical scrolling does not request another pass.
            backupCalendarViewportUpdateQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                backupCalendarViewportUpdateQueued = false;
                if (!BackupCalendarPanel.IsVisible)
                    return;
                UpdateBackupCalendarPanelPlacement();
                // Measure the newly arranged canvas position, not its previous anchor.
                SaveHistoryFloatingOverlay.UpdateLayout();
                EnsureBackupCalendarPanelVisible();
            }));
        }

        private void OnBackupCalendarDismissPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!BackupCalendarPanel.IsVisible || e.ChangedButton != MouseButton.Left)
                return;

            var source = e.OriginalSource as DependencyObject;
            if (source != null
                && (IsDescendantOrSelf(BackupCalendarPanel, source)
                    || IsDescendantOrSelf(BackupCalendarToggleButton, source)))
                return;

            if (DataContext is DashboardViewModel model)
                model.IsBackupCalendarOpen = false;
            else
                BackupCalendarPanel.SetCurrentValue(VisibilityProperty, Visibility.Collapsed);
        }

        private void UpdateBackupCalendarPanelPlacement()
        {
            if (!IsLoaded || SaveHistoryFloatingOverlay.ActualWidth <= 0)
                return;

            try
            {
                var toggleBounds = BackupCalendarToggleButton
                    .TransformToAncestor(SaveHistoryTableLayout)
                    .TransformBounds(new Rect(new Point(0, 0), BackupCalendarToggleButton.RenderSize));
                const double trailingInset = 8;
                var availableWidth = SaveHistoryFloatingOverlay.ActualWidth;
                var panelWidth = Math.Min(380, availableWidth - trailingInset);
                if (panelWidth <= 0)
                    return;

                var panelLeft = Math.Max(0, Math.Min(toggleBounds.Left, availableWidth - panelWidth));
                BackupCalendarPanel.Width = panelWidth;
                Canvas.SetLeft(BackupCalendarPanel, panelLeft);
                Canvas.SetTop(BackupCalendarPanel, Math.Max(0, toggleBounds.Bottom + trailingInset));
            }
            catch (InvalidOperationException)
            {
                // The calendar is temporarily disconnected while the selected Playnite
                // workspace is being replaced. Its next layout pass will place the overlay.
            }
        }

        private void EnsureBackupCalendarPanelVisible()
        {
            // A new vertical scrollbar can wrap the toolbar and move the calendar.
            var width = SaveHistoryTableLayout.ActualWidth;
            FitBackupCalendarToViewport();
            if (Math.Abs(width - SaveHistoryTableLayout.ActualWidth) > 0.5)
                FitBackupCalendarToViewport();
        }

        private void FitBackupCalendarToViewport()
        {
            var scrollViewer = SaveHistoryPageScrollViewer;
            if (!BackupCalendarPanel.IsVisible
                || scrollViewer.ViewportHeight <= 0
                || BackupCalendarPanel.ActualHeight <= 0)
                return;

            try
            {
                for (var pass = 0; pass < 2; pass++)
                {
                    if (!BackupCalendarPanel.IsVisible || scrollViewer.ViewportHeight <= 0)
                        return;

                    var panelBounds = BackupCalendarPanel
                        .TransformToAncestor(scrollViewer)
                        .TransformBounds(new Rect(new Point(0, 0), BackupCalendarPanel.RenderSize));
                    var triggerBounds = BackupCalendarToggleButton
                        .TransformToAncestor(scrollViewer)
                        .TransformBounds(new Rect(new Point(0, 0), BackupCalendarToggleButton.RenderSize));
                    var currentOffset = scrollViewer.VerticalOffset;
                    var minimumPanelOffset = Math.Max(0, currentOffset + panelBounds.Bottom - scrollViewer.ViewportHeight);
                    var maximumTriggerOffset = Math.Max(0, currentOffset + triggerBounds.Top);
                    // Preserve the trigger when both fit. In a shorter viewport, still make
                    // the most of the actually reachable range for inspecting the calendar.
                    var targetOffset = minimumPanelOffset <= maximumTriggerOffset
                        ? Math.Min(Math.Max(currentOffset, minimumPanelOffset), maximumTriggerOffset)
                        : minimumPanelOffset;
                    var baseScrollableHeight = scrollViewer.ExtentHeight - scrollViewer.ViewportHeight
                        - BackupCalendarScrollExtent.ActualHeight;
                    var requiredSpacerHeight = minimumPanelOffset > 0
                        ? Math.Max(0, minimumPanelOffset - baseScrollableHeight)
                        : 0;
                    // The overlay and the scroll extent round independently. Reserve one device
                    // pixel only when the calendar actually needs extra scroll space.
                    if (requiredSpacerHeight > 0)
                        requiredSpacerHeight += 1 / VisualTreeHelper.GetDpi(scrollViewer).DpiScaleY;
                    if (Math.Abs(requiredSpacerHeight - BackupCalendarScrollExtent.Height) > 0.5)
                    {
                        BackupCalendarScrollExtent.Height = requiredSpacerHeight;
                        SaveHistoryTableLayout.UpdateLayout();
                        scrollViewer.UpdateLayout();
                        if (pass == 0)
                        {
                            // A newly visible scrollbar may wrap the toolbar and move the anchor.
                            // Settle and remeasure once without deferring the first scroll.
                            UpdateBackupCalendarPanelPlacement();
                            SaveHistoryFloatingOverlay.UpdateLayout();
                            continue;
                        }
                    }

                    // A rounded or constrained extent can still fall short.
                    var reachableOffset = Math.Min(targetOffset, scrollViewer.ScrollableHeight);
                    if (Math.Abs(reachableOffset - scrollViewer.VerticalOffset) > 0.5)
                    {
                        scrollViewer.ScrollToVerticalOffset(reachableOffset);
                        scrollViewer.UpdateLayout();
                    }
                    break;
                }
            }
            catch (InvalidOperationException)
            {
                // The selected tab can be detached while Playnite switches workspaces.
            }
        }

        private void OnBackupCalendarPanelPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!BackupCalendarPanel.IsVisible) return;

            if (e.Key == Key.Escape)
            {
                restoreCalendarToggleFocusOnClose = true;
                if (BackupCalendarToggleButton.IsVisible && BackupCalendarToggleButton.IsEnabled)
                {
                    BackupCalendarToggleButton.BringIntoView();
                    Keyboard.Focus(BackupCalendarToggleButton);
                }
                if (DataContext is DashboardViewModel model)
                    model.IsBackupCalendarOpen = false;
                else
                    BackupCalendarPanel.SetCurrentValue(VisibilityProperty, Visibility.Collapsed);
                ScheduleBackupCalendarToggleFocusRestore();

                e.Handled = true;
                return;
            }

            if (e.KeyboardDevice.Modifiers != ModifierKeys.None) return;

            var dayOffset = e.Key switch
            {
                Key.Left => -1,
                Key.Right => 1,
                Key.Up => -7,
                Key.Down => 7,
                _ => 0
            };
            if (dayOffset == 0) return;

            var focusedElement = e.OriginalSource as DependencyObject
                ?? Keyboard.FocusedElement as DependencyObject;
            var dayButton = FindVisualParent<ButtonBase>(focusedElement);
            if (dayButton?.DataContext is not BackupCalendarDay focusedDay || !focusedDay.Date.HasValue)
                return;

            // Keep arrow navigation inside the visible month. Month changes remain available
            // through the existing previous/next month buttons.
            e.Handled = true;
            if (DataContext is not DashboardViewModel calendarModel) return;

            var targetDate = focusedDay.Date.Value.Date.AddDays(dayOffset);
            var targetDay = calendarModel.BackupCalendarDays.FirstOrDefault(day => day.Date?.Date == targetDate);
            if (targetDay == null) return;

            var container = BackupCalendarDayGrid.ItemContainerGenerator.ContainerFromItem(targetDay);
            var targetButton = container == null
                ? null
                : FindVisualChildren<ButtonBase>(container)
                    .FirstOrDefault(button => button.IsVisible && button.IsEnabled && ReferenceEquals(button.DataContext, targetDay));
            if (targetButton?.Focusable == true)
                Keyboard.Focus(targetButton);
        }

        private void ScheduleBackupCalendarToggleFocusRestore()
        {
            if (!restoreCalendarToggleFocusOnClose) return;
            restoreCalendarToggleFocusOnClose = false;

            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (BackupCalendarToggleButton.Visibility != Visibility.Visible || !BackupCalendarToggleButton.IsEnabled)
                    return;

                BackupCalendarToggleButton.BringIntoView();
                var focusScope = FocusManager.GetFocusScope(BackupCalendarToggleButton);
                FocusManager.SetFocusedElement(focusScope, BackupCalendarToggleButton);
                BackupCalendarToggleButton.Focus();
                Keyboard.Focus(BackupCalendarToggleButton);
            }));
        }

        private void OnHistorySearchCompositionStarted(object sender, TextCompositionEventArgs e)
            => historySearchCompositionActive = true;

        private void OnHistorySearchCompositionUpdated(object sender, TextCompositionEventArgs e)
            => historySearchCompositionActive = IsHistorySearchCompositionActive(e.TextComposition);

        private void OnHistorySearchTextInput(object sender, TextCompositionEventArgs e)
            => historySearchCompositionActive = IsHistorySearchCompositionActive(e.TextComposition);

        private static bool IsHistorySearchCompositionActive(TextComposition composition)
        {
            var frameworkComposition = composition as FrameworkTextComposition;
            return IsHistorySearchCompositionActive(
                frameworkComposition?.CompositionLength ?? 0,
                composition.CompositionText);
        }

        private static bool IsHistorySearchCompositionActive(
            int compositionLength,
            string? compositionText)
        {
            // An IME can report committed result text and a still-active composition in the same event.
            // The composition range/text remains authoritative while the candidate is being converted.
            return compositionLength > 0 || !string.IsNullOrEmpty(compositionText);
        }

        private bool IsHistorySearchImeCompositionActive(TextBox textBox)
        {
            if (HistorySearchImeCompositionProviderForBehaviorTest is Func<TextBox, bool> testProvider)
                return testProvider(textBox);

            var source = PresentationSource.FromVisual(textBox) as HwndSource;
            if (source == null || source.Handle == IntPtr.Zero)
                return false;

            var inputContext = ImmGetContext(source.Handle);
            if (inputContext == IntPtr.Zero)
                return false;

            try
            {
                // TextComposition events can report an empty pre-edit at the same time that
                // Windows still owns an active candidate list. Read IMM's live composition
                // state at keydown so the first Enter reaches the candidate window.
                return ImmGetCompositionStringW(inputContext, GcsCompStr, IntPtr.Zero, 0) > 0;
            }
            finally
            {
                ImmReleaseContext(source.Handle, inputContext);
            }
        }

        private const uint GcsCompStr = 0x0008;

        [DllImport("imm32.dll", ExactSpelling = true)]
        private static extern IntPtr ImmGetContext(IntPtr windowHandle);

        [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionStringW", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int ImmGetCompositionStringW(IntPtr inputContext, uint index, IntPtr buffer, uint bufferLength);

        [DllImport("imm32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ImmReleaseContext(IntPtr windowHandle, IntPtr inputContext);

        private void OnSaveCandidateSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            candidateInspectorOpen = false;
            CancelCandidateInspectorTransition();
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
            FadeSelection(CandidateSelectionContent, e);
        }

        internal bool IsShowingHistory => SaveWorkspaceTabs.SelectedIndex == 0;

        internal TextBox? PrepareHistorySearch()
        {
            if (IsShowingHistory && HistoryEmptyFilters.IsVisible && !SaveHistoryToolbarSurface.IsVisible)
            {
                HistoryEmptyFilters.IsChecked = true;
                SaveHistoryToolbarSurface.UpdateLayout();
            }
            return HistorySearchTarget;
        }

        internal TextBox? HistorySearchTarget
            => IsShowingHistory && SaveHistorySearchTextBox.IsVisible
                ? SaveHistorySearchTextBox : null;

        private void OnSaveHistoryDisclosurePreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || sender is not Expander { IsExpanded: true } disclosure)
                return;
            disclosure.IsExpanded = false;
            disclosure.ApplyTemplate();
            if (disclosure.Template?.FindName("HeaderSite", disclosure) is UIElement header)
                FocusElement(header);
            e.Handled = true;
        }

        private void OnSaveHistoryGridPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || e.KeyboardDevice.Modifiers != ModifierKeys.None
                || !detailBreakpoint.IsCompact || historyInspectorOpen
                || SaveHistoryGrid.SelectedItem == null
                || FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject) == null)
                return;

            OpenHistoryInspector();
            e.Handled = true;
        }

        private void OnSaveHistoryCloseInspectorClick(object sender, RoutedEventArgs e)
            => BeginHistoryInspectorClose();

        private void OnSaveHistoryCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (SaveHistoryGrid.SelectedItem == null) return;
            if (historyInspectorOpen)
            {
                BeginHistoryInspectorClose();
                return;
            }

            OpenHistoryInspector();
        }

        private void OnSaveHistoryWideDetailsClick(object sender, RoutedEventArgs e)
        {
            if (detailBreakpoint.IsCompact || SaveHistoryGrid.SelectedItem == null
                || !ReferenceEquals(historyWideInspectorCollapsedFor, SaveHistoryGrid.SelectedItem))
                return;

            OpenHistoryInspector();
            SaveHistoryActionsScrollViewer.ScrollToTop();
            SaveHistoryInspectorFrame.UpdateLayout();
            FocusElement(SaveHistoryCloseInspectorButton);
        }

        private void OpenHistoryInspector()
        {
            historyWideInspectorCollapsedFor = null;
            var generation = ++historyInspectorTransitionGeneration;
            if (!historyInspectorClosing && detailBreakpoint.IsCompact)
            {
                historyInspectorOrigin = Keyboard.FocusedElement;
                historyInspectorOriginItem = SaveHistoryGrid.SelectedItem;
                historyInspectorPageOffset = SaveHistoryPageScrollViewer.VerticalOffset;
                historyInspectorGridOffset = GetHistoryGridScrollViewer()?.VerticalOffset;
            }
            historyInspectorClosing = false;
            historyInspectorOpen = true;
            ShowInspector(SaveHistoryInspectorFrame, SaveHistoryActionsScrollViewer,
                () => generation == historyInspectorTransitionGeneration);
        }

        private void OnSaveCandidateCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (SaveCandidateGrid.SelectedItem == null) return;
            // This button lives in the view-controls disclosure header. Keep its
            // action separate from expanding or collapsing the disclosure itself.
            e.Handled = true;
            if (candidateInspectorOpen)
            {
                BeginCandidateInspectorClose();
                return;
            }

            var generation = ++candidateInspectorTransitionGeneration;
            candidateInspectorClosing = false;
            candidateInspectorOpen = true;
            ShowInspector(SaveCandidateInspectorFrame, SaveCandidateInspectorScrollViewer,
                () => generation == candidateInspectorTransitionGeneration);
        }

        private void StopSelectionFades()
        {
            HistorySelectionContent?.BeginAnimation(OpacityProperty, null);
            CandidateSelectionContent?.BeginAnimation(OpacityProperty, null);
        }

        private void FadeSelection(FrameworkElement? content, SelectionChangedEventArgs change)
        {
            if (content == null) return;
            var previous = content.Opacity;
            content.BeginAnimation(OpacityProperty, null);
            if (!IsLoaded || !content.IsVisible || change.AddedItems.Count == 0 || !IsInspectorMotionEnabled
                || Window.GetWindow(this)?.WindowState == WindowState.Minimized) return;
            content.BeginAnimation(OpacityProperty, new DoubleAnimation(Math.Min(0.82, previous), 1,
                GscMotion.GetDuration(content, GscMotion.MotionDurationKind.Selection))
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = GscMotion.CreateEaseOut()
            }, HandoffBehavior.SnapshotAndReplace);
        }

        private void OnCandidateFooterPreviewKeyDown(object sender, KeyEventArgs e)
            => OnSaveInspectorPreviewKeyDown(SaveCandidateInspectorScrollViewer, e);

        private void OnSaveInspectorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            if (ReferenceEquals(sender, SaveHistoryActionsScrollViewer)
                && (historyInspectorOpen || (!detailBreakpoint.IsCompact && SaveHistoryInspectorFrame.IsVisible)))
            {
                BeginHistoryInspectorClose();
                e.Handled = true;
                return;
            }
            else if (ReferenceEquals(sender, SaveCandidateInspectorScrollViewer) && candidateInspectorOpen)
            {
                BeginCandidateInspectorClose();
                e.Handled = true;
                return;
            }
            else
                return;
        }

        internal void NormalizeInspectorMotionIfDisabled()
        {
            if (IsInspectorMotionEnabled)
                return;

            StopSelectionFades();
            var layoutChanged = historyInspectorClosing || candidateInspectorClosing;
            CancelHistoryInspectorTransition();
            CancelCandidateInspectorTransition();
            if (layoutChanged && IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
        }

        private void ShowInspector(Border frame, ScrollViewer target, Func<bool> isCurrent)
        {
            var history = ReferenceEquals(frame, SaveHistoryInspectorFrame);
            var offset = history && !detailBreakpoint.IsCompact ? 20d : 8d;
            // Do the expensive first layout before starting the clocks. Keeping
            // this in the current operation avoids a delayed entrance behind
            // other render work; an active reversal must not re-layout or reset.
            var fresh = detailBreakpoint.IsCompact && frame.Visibility == Visibility.Collapsed
                && IsLoaded && IsVisible && IsInspectorMotionEnabled;
            if (fresh)
            {
                frame.Opacity = 0;
                var transform = GscMotion.GetMutableTranslateTransform(frame);
                if (history && !detailBreakpoint.IsCompact) transform.X = offset;
                else transform.Y = offset;
            }

            frame.IsHitTestVisible = true;
            ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight > 0 ? responsiveHeight : ActualHeight);

            if (fresh && isCurrent())
            {
                FocusElement(target);
                frame.UpdateLayout();
            }

            // Focus or layout can invalidate the opening. The newer operation
            // then owns the visual state and must not be reset by this one.
            if (!isCurrent()) return;
            if (!IsLoaded || !frame.IsVisible || !frame.IsEnabled || !IsInspectorMotionEnabled)
            {
                GscMotion.Normalize(frame);
            }
            else
            {
                var duration = GscMotion.GetDuration(frame, GscMotion.MotionDurationKind.Selection);
                if (history && !detailBreakpoint.IsCompact)
                    GscMotion.AnimateEntrance(frame, offset, 0,
                        GscMotion.GetDuration(frame, GscMotion.MotionDurationKind.Transition),
                        GscMotion.GetDuration(frame, GscMotion.MotionDurationKind.Normal));
                else
                    GscMotion.AnimateEntrance(frame, 0, offset, duration, duration);
            }

            if (!fresh && isCurrent()) FocusElement(target);
        }

        private void BeginHistoryInspectorClose()
        {
            if (!detailBreakpoint.IsCompact)
            {
                if (!SaveHistoryInspectorFrame.IsVisible || SaveHistoryGrid.SelectedItem == null)
                    return;

                historyWideInspectorCollapsedFor = SaveHistoryGrid.SelectedItem;
                historyInspectorOpen = false;
                CancelHistoryInspectorTransition();
                ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                    lastRequestedHeight > 0 ? lastRequestedHeight : ActualHeight);
                SaveHistoryGrid.UpdateLayout();
                var selected = SaveHistoryGrid.SelectedItem;
                var cell = SaveHistoryGrid.Columns.Where(column => column.Visibility == Visibility.Visible)
                    .OrderBy(column => column.DisplayIndex)
                    .Select(column => column.GetCellContent(selected))
                    .Where(content => content != null)
                    .Select(content => FindVisualParent<DataGridCell>(content))
                    .FirstOrDefault(candidate => candidate?.IsVisible == true);
                FocusElement((UIElement?)cell ?? SaveHistoryGrid);
                return;
            }

            if (!historyInspectorOpen)
                return;

            historyInspectorOpen = false;
            historyInspectorClosing = true;
            var generation = ++historyInspectorTransitionGeneration;
            SaveHistoryInspectorFrame.IsHitTestVisible = false;
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
            if (!IsInspectorMotionEnabled)
            {
                CompleteHistoryInspectorClose(generation);
                return;
            }

            var duration = GscMotion.GetDuration(SaveHistoryInspectorFrame, GscMotion.MotionDurationKind.Selection);
            GscMotion.AnimateExit(SaveHistoryInspectorFrame, -6, duration, () => CompleteHistoryInspectorClose(generation));
        }

        private void CompleteHistoryInspectorClose(int generation)
        {
            if (generation != historyInspectorTransitionGeneration || !historyInspectorClosing)
                return;

            historyInspectorClosing = false;
            SaveHistoryInspectorFrame.IsHitTestVisible = true;
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);

            if (ReferenceEquals(historyInspectorOriginItem, SaveHistoryGrid.SelectedItem)
                && historyInspectorOrigin is UIElement origin && origin.IsVisible && origin.IsEnabled
                && SaveHistoryGrid.IsAncestorOf(origin))
                FocusElement(origin);
            else if (historyInspectorPageOffset > 0 || !SaveHistoryCompactDetailsButton.IsVisible)
                FocusElement(SaveHistoryGrid);
            else
                FocusElement(SaveHistoryCompactDetailsButton);

            if (historyInspectorPageOffset.HasValue)
                SaveHistoryPageScrollViewer.ScrollToVerticalOffset(historyInspectorPageOffset.Value);
            if (historyInspectorGridOffset.HasValue)
                GetHistoryGridScrollViewer()?.ScrollToVerticalOffset(historyInspectorGridOffset.Value);
            historyInspectorOrigin = null;
            historyInspectorOriginItem = null;
            historyInspectorPageOffset = null;
            historyInspectorGridOffset = null;
        }

        private ScrollViewer? GetHistoryGridScrollViewer()
            => SaveHistoryGrid.Template?.FindName("DG_ScrollViewer", SaveHistoryGrid) as ScrollViewer;

        private void BeginCandidateInspectorClose()
        {
            if (!candidateInspectorOpen || !detailBreakpoint.IsCompact)
                return;

            candidateInspectorOpen = false;
            candidateInspectorClosing = true;
            var generation = ++candidateInspectorTransitionGeneration;
            SaveCandidateInspectorFrame.IsHitTestVisible = false;
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
            FocusElement(SaveCandidateCompactDetailsButton);
            if (!IsInspectorMotionEnabled)
            {
                CompleteCandidateInspectorClose(generation);
                return;
            }

            var duration = GscMotion.GetDuration(SaveCandidateInspectorFrame, GscMotion.MotionDurationKind.Selection);
            GscMotion.AnimateExit(SaveCandidateInspectorFrame, -6, duration, () => CompleteCandidateInspectorClose(generation));
        }

        private void CompleteCandidateInspectorClose(int generation)
        {
            if (generation != candidateInspectorTransitionGeneration || !candidateInspectorClosing)
                return;

            candidateInspectorClosing = false;
            SaveCandidateInspectorFrame.IsHitTestVisible = true;
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, lastRequestedHeight > 0 ? lastRequestedHeight : responsiveHeight);
        }

        private void CancelHistoryInspectorTransition()
        {
            historyInspectorTransitionGeneration++;
            historyInspectorClosing = false;
            SaveHistoryInspectorFrame.IsHitTestVisible = true;
            GscMotion.Normalize(SaveHistoryInspectorFrame);
        }

        private void CancelCandidateInspectorTransition()
        {
            candidateInspectorTransitionGeneration++;
            candidateInspectorClosing = false;
            SaveCandidateInspectorFrame.IsHitTestVisible = true;
            GscMotion.Normalize(SaveCandidateInspectorFrame);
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
