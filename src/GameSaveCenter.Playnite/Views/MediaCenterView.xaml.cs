using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    public partial class MediaCenterView : UserControl
    {
        private double responsiveWidth;
        private double responsiveHeight;
        private bool isApplyingLayout;
        private readonly ResponsiveDetailBreakpointLatch detailBreakpoint = new ResponsiveDetailBreakpointLatch();
        private bool mediaInspectorOpen;
        private bool mediaInboxInspectorOpen;
        private bool mediaInboxHistoryOpen;
        private bool inboxSuggestionOpen;
        private int lastInboxSelectionCount;
        private string? pendingInboxResultMode;
        private int pendingInboxResultIndex;
        private bool mediaComparisonWorkspaceUserOverride;
        private bool mediaDenseFirstScreen;
        private bool mediaFramesShareViewport;
        private bool mediaCurrentFooterStacked;
        private readonly Thickness mediaCurrentFooterMargin;
        private double minimumReadableMediaFrameHeight;
        private bool inboxSmallPage;
        private bool inboxSizeUpdateQueued;
        private bool mediaComparisonWipeMode;
        private bool mediaComparisonWipeDragging;
        private bool mediaSelectionTransitionQueued;
        private readonly DataTemplate mediaTileTemplate;
        private int mediaLayoutGeneration;
        private int mediaColumnCount = 1;
        private FrameworkElement? mediaSelectionRing;
        private FrameworkElement? mediaHoverOverlay;
        private bool uiAnimationsEnabled;
        private double mediaComparisonWipePosition = 0.5d;
        private readonly MediaComparisonViewportState mediaComparisonViewportState = new MediaComparisonViewportState();
        private bool suppressMediaComparisonScrollSync;
        private ScrollViewer? mediaComparisonPanViewer;
        private Point mediaComparisonPanStart;
        private double mediaComparisonPanStartHorizontal;
        private double mediaComparisonPanStartVertical;
        private DashboardViewModel? attachedViewModel;
        private readonly HashSet<string> selectedMediaIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<string>> selectedInboxIdsByMode = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly WrapPanelRowGapController mediaFilterPresetRowGap;
        private readonly WrapPanelRowGapController mediaCurrentBatchActionRowGap;
        private readonly WrapPanelRowGapController mediaInboxActionRowGap;
        private readonly WrapPanelRowGapController mediaInboxSecondaryActionRowGap;
        private ScrollAnchor? pendingMediaAnchor;
        private ScrollAnchor? pendingInboxAnchor;
        private string? pendingInboxAnchorMode;
        private bool restoringSelection;
        private bool selectionRestoreQueued;
        private long anchorRestoreGeneration;
        private string anchorDiagnostic = "none";
        private readonly DispatcherTimer pendingAnchorExpiryTimer;
        private DataGridColumnLayoutController? inboxColumnLayout;
        private DataGridStableSortController? inboxSort;

        public MediaCenterView()
        {
            InitializeComponent();
            mediaTileTemplate = MediaGrid.ItemTemplate;
            mediaCurrentFooterMargin = MediaCurrentActionRow.Margin;
            MediaCurrentTableFrame.SizeChanged += (_, e) =>
            {
                if (e.WidthChanged) ApplyMediaCurrentFooterLayout();
            };
            MediaCompactComparisonAddButton.IsVisibleChanged += (_, _) => ApplyMediaCurrentFooterLayout();
            MediaGridMode.Checked += OnMediaDisplayModeChanged;
            MediaListMode.Checked += OnMediaDisplayModeChanged;
            MediaLibraryClear.IsVisibleChanged += (_, _) => ApplyMediaLibraryHeaderLayout(MediaLibraryHeader.ActualWidth);
            MediaGrid.Loaded += (_, _) => ResizeMediaCards();
            MediaGrid.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnLibraryScrollChanged));
            MediaCurrentPageScrollViewer.ScrollChanged += OnMediaCurrentPageScrollChanged;
            MediaComparisonWorkspace.IsVisibleChanged += (_, _) => Reveal(MediaComparisonWorkspace, GscMotion.Transition);
            MediaComparisonStrip.IsVisibleChanged += OnMediaInspectorIsVisibleChanged;
            MediaComparisonFirstImage.PreviewStateChanged += OnMediaComparisonPreviewStateChanged;
            MediaComparisonSecondImage.PreviewStateChanged += OnMediaComparisonPreviewStateChanged;
            mediaFilterPresetRowGap = new WrapPanelRowGapController(MediaFilterPresetRow);
            mediaCurrentBatchActionRowGap = new WrapPanelRowGapController(MediaCurrentBatchActions);
            mediaInboxActionRowGap = new WrapPanelRowGapController(MediaInboxBatchActionRow);
            MediaInboxBatchActionRow.SizeChanged += (_, __) => UpdateMediaInboxBatchIntroduction();
            mediaInboxSecondaryActionRowGap = new WrapPanelRowGapController(MediaInboxSecondaryActions);
            DataGridScrollDiagnostics.Attach(MediaInboxGrid, "MediaInboxGrid", GetScrollDiagnosticContext);
            MediaInspectorScrollViewer.IsVisibleChanged += OnMediaInspectorIsVisibleChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
            pendingAnchorExpiryTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(15)
            };
            pendingAnchorExpiryTimer.Tick += OnPendingAnchorExpiry;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            AttachViewModel(DataContext as DashboardViewModel);
            MediaSelectedPreviewImage.UiAnimationsEnabled = uiAnimationsEnabled;
            AttachColumnLayout();
            UpdateMediaSelectionSummary();
            if (responsiveWidth > 0 && ActualHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, ActualHeight);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            ResetLibraryMotion();
            mediaLayoutGeneration++;
            StopMediaComparisonPan();
            StopMediaComparisonWipeDrag();
            InvalidatePendingAnchorRestore();
            pendingAnchorExpiryTimer.Stop();
            inboxColumnLayout?.Dispose();
            inboxSort?.Dispose();
            inboxColumnLayout = null;
            inboxSort = null;
            DetachViewModel();
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            AttachViewModel(e.NewValue as DashboardViewModel);
            if (IsLoaded)
            {
                inboxColumnLayout?.Dispose();
                inboxSort?.Dispose();
                inboxColumnLayout = null;
                inboxSort = null;
                AttachColumnLayout();
            }
        }

        private void AttachColumnLayout()
        {
            if (inboxColumnLayout != null || !(DataContext is DashboardViewModel viewModel)) return;
            inboxColumnLayout = new DataGridColumnLayoutController(
                MediaInboxGrid,
                "media-inbox",
                new[] { "captured-time", "type", "source", "file", "reason" },
                viewModel.PluginSettings,
                viewModel.PersistUiPreference);
            inboxSort = ProductionDataGridSortProfiles.AttachMediaInbox(MediaInboxGrid);
        }

        private void AttachViewModel(DashboardViewModel? viewModel)
        {
            if (ReferenceEquals(attachedViewModel, viewModel)) return;
            InvalidatePendingAnchorRestore();
            DetachViewModel();
            attachedViewModel = viewModel;
            if (viewModel == null) return;

            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.Media.CollectionChanged += OnMediaCollectionChanged;
            viewModel.MediaComparisonItems.CollectionChanged += OnMediaComparisonItemsChanged;
            viewModel.UnassignedMedia.CollectionChanged += OnInboxCollectionChanged;
            viewModel.IgnoredMedia.CollectionChanged += OnInboxCollectionChanged;
        }

        private void DetachViewModel()
        {
            if (attachedViewModel == null) return;
            attachedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            attachedViewModel.Media.CollectionChanged -= OnMediaCollectionChanged;
            attachedViewModel.MediaComparisonItems.CollectionChanged -= OnMediaComparisonItemsChanged;
            attachedViewModel.UnassignedMedia.CollectionChanged -= OnInboxCollectionChanged;
            attachedViewModel.IgnoredMedia.CollectionChanged -= OnInboxCollectionChanged;
            attachedViewModel = null;
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (MediaInboxPageSurface.IsVisible && sender is DashboardViewModel inbox)
            {
                if (e.PropertyName == nameof(DashboardViewModel.MediaClassificationPreview)
                    && inbox.MediaClassificationPreview != null && MediaInboxGrid.SelectedItem != null)
                    OpenInboxSuggestions(inbox);
                if (e.PropertyName == nameof(DashboardViewModel.HasMediaInboxBatchFailures))
                {
                    pendingInboxResultMode = inbox.MediaInboxMode;
                    pendingInboxResultIndex = MediaInboxGrid.SelectedIndex;
                }
                if (e.PropertyName == nameof(DashboardViewModel.IsBusy) && !inbox.IsBusy && pendingInboxResultMode != null)
                    RestoreInboxResultFocus(inbox);
            }

            if (string.Equals(e.PropertyName, nameof(DashboardViewModel.MediaComparisonWorkspaceOpen), StringComparison.Ordinal)
                && !mediaComparisonWorkspaceUserOverride
                && responsiveHeight > 0
                && responsiveHeight < 680d
                && sender is DashboardViewModel comparisonViewModel
                && comparisonViewModel.MediaComparisonWorkspaceOpen)
            {
                // Keep the media list readable in short hosts. The user can still open
                // the comparison manually; larger hosts open it as soon as a pair forms.
                comparisonViewModel.SetMediaComparisonWorkspaceOpen(false);
            }

            if (string.IsNullOrEmpty(e.PropertyName)
                || string.Equals(e.PropertyName, nameof(DashboardViewModel.SelectedGame), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(DashboardViewModel.CurrentWorkspace), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(DashboardViewModel.MediaInboxMode), StringComparison.Ordinal))
            {
                InvalidatePendingAnchorRestore();
            }

            if (string.Equals(e.PropertyName, nameof(DashboardViewModel.SelectedMedia), StringComparison.Ordinal))
            {
                ResetSelectedVideoPreview();
                QueueSelectedMediaIntoView();
                QueueMediaSelectionTransition();
            }

            if (string.Equals(e.PropertyName, nameof(DashboardViewModel.MediaSearchText), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(DashboardViewModel.MediaFilter), StringComparison.Ordinal)
                || string.Equals(e.PropertyName, nameof(DashboardViewModel.MediaLoadedSummary), StringComparison.Ordinal))
            {
                Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(UpdateMediaSelectionSummary));
            }
        }

        private void OnMediaComparisonItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            var count = attachedViewModel?.MediaComparisonItems.Count ?? 0;
            if (count == 0)
            {
                mediaComparisonWorkspaceUserOverride = false;
                mediaComparisonViewportState.FitBoth();
            }
            else if (count == 2)
            {
                mediaComparisonViewportState.FitBoth();
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateMediaComparisonViewports));
            }
        }

        private void OnCompactComparisonAddClick(object sender, RoutedEventArgs e)
        {
            if (!MediaCompactComparisonAddButton.IsKeyboardFocusWithin) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                // A successful add restores the full comparison strip and hides this
                // shortcut. Hand off focus after the command/binding update.
                var focused = Keyboard.FocusedElement;
                if (!MediaCompactComparisonAddButton.IsVisible && MediaComparisonAddButton.IsVisible
                    && (focused == null || ReferenceEquals(focused, MediaCompactComparisonAddButton)
                        || ReferenceEquals(focused, MediaGrid)))
                    FocusElement(MediaComparisonAddButton);
            }));
        }

        private void OnMediaComparisonWorkspaceToggleClick(object sender, RoutedEventArgs e)
        {
            mediaComparisonWorkspaceUserOverride = true;
        }

        private void InvalidatePendingAnchorRestore()
        {
            unchecked { anchorRestoreGeneration++; }
            anchorDiagnostic = $"invalidated:generation={anchorRestoreGeneration}";
            pendingMediaAnchor = null;
            pendingInboxAnchor = null;
            pendingInboxAnchorMode = null;
            selectionRestoreQueued = false;
            pendingAnchorExpiryTimer.Stop();
        }

        private void OnPendingAnchorExpiry(object? sender, EventArgs e)
        {
            InvalidatePendingAnchorRestore();
        }

        private void ArmPendingAnchorExpiry()
        {
            pendingAnchorExpiryTimer.Stop();
            pendingAnchorExpiryTimer.Start();
        }

        private void OnMediaInspectorIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (isApplyingLayout || !IsLoaded || responsiveWidth <= 0 || responsiveHeight <= 0)
                return;

            ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
        }

        private void OnInboxPageUnloaded(object sender, RoutedEventArgs e)
        {
            pendingInboxResultMode = null;
            inboxSuggestionOpen = false;
            GscMotion.Normalize(MediaInboxSecondaryActions);
            GscMotion.Normalize(MediaInboxSuggestionCard);
        }

        private bool InboxMotionAllowed => IsVisible && MediaInboxPageSurface.IsVisible
            && Window.GetWindow(this)?.WindowState != WindowState.Minimized && GscMotion.IsEnabled(UiAnimationsEnabled);

        private void OpenInboxSuggestions(DashboardViewModel inbox)
        {
            var preview = inbox.MediaClassificationPreview;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (attachedViewModel != inbox || inbox.MediaClassificationPreview != preview
                    || !MediaInboxPageSurface.IsVisible || MediaInboxGrid.SelectedItem == null) return;
                mediaInboxHistoryOpen = false;
                mediaInboxInspectorOpen = true;
                inboxSuggestionOpen = true;
                ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
                FocusElement(MediaInboxInspectorScrollViewer);
                MediaInboxSuggestionCard.BringIntoView();
                if (InboxMotionAllowed)
                    GscMotion.AnimateEntrance(MediaInboxSuggestionCard, 16, 0, GscMotion.Normal, GscMotion.Normal);
            }));
        }

        private void RestoreInboxResultFocus(DashboardViewModel inbox)
        {
            var mode = pendingInboxResultMode;
            pendingInboxResultMode = null;
            if (mode != inbox.MediaInboxMode || !MediaInboxPageSurface.IsVisible) return;
            var failures = new HashSet<string>(inbox.MediaInboxBatchFailures.Select(item => item.MediaId), StringComparer.OrdinalIgnoreCase);
            var remaining = MediaInboxGrid.Items.OfType<MediaItemDto>().Where(item => failures.Contains(item.MediaId)).ToList();
            // The refreshed list owns new DTOs. Restore by stable ID only, never
            // by index or file name, and do not silently select a replacement.
            if (remaining.Count > 0)
            {
                MediaInboxGrid.SelectedItems.Clear();
                foreach (var item in remaining) MediaInboxGrid.SelectedItems.Add(item);
            }
            if (!IsKeyboardFocusWithin || MediaInboxGrid.Items.Count == 0) return;
            var next = remaining.FirstOrDefault() ?? MediaInboxGrid.Items[Math.Max(0, Math.Min(pendingInboxResultIndex, MediaInboxGrid.Items.Count - 1))];
            MediaInboxGrid.ScrollIntoView(next);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (attachedViewModel == inbox && mode == inbox.MediaInboxMode && MediaInboxGrid.IsVisible && IsKeyboardFocusWithin
                    && MediaInboxGrid.ItemContainerGenerator.ContainerFromItem(next) is DataGridRow row)
                    FocusElement(row);
            }));
        }

        private void OnInboxCheckPointer(object sender, MouseButtonEventArgs e)
        {
            // Let the DataGrid remain the only selection model. Intercept before
            // the enclosing cell clears a previous extended selection.
            if (e.ChangedButton != MouseButton.Left) return;
            ToggleInboxRow((CheckBox)sender);
            e.Handled = true;
        }

        private void OnInboxCheckClick(object sender, RoutedEventArgs e)
        {
            ToggleInboxRow((CheckBox)sender);
            e.Handled = true;
        }

        private void ToggleInboxRow(CheckBox check)
        {
            if (!(check.DataContext is MediaItemDto item) || !MediaInboxGrid.Items.Contains(item)) return;
            if (MediaInboxGrid.SelectedItems.Contains(item)) MediaInboxGrid.SelectedItems.Remove(item);
            else MediaInboxGrid.SelectedItems.Add(item);
        }

        private void OnMediaInboxSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MediaInboxGrid == null || MediaInboxBatchSelectionSummary == null)
                return;
            if (!restoringSelection && !selectionRestoreQueued)
                UpdateSelectionDelta(GetInboxSelectionSet(), e);
            // A new row is a new inspection context. Do not reopen the previous
            // compact drawer implicitly after a collection refresh or a mode switch;
            // the user must explicitly request details for the newly selected item.
            mediaInboxInspectorOpen = false;
            inboxSuggestionOpen = false;
            UpdateMediaInboxSelectionSummary();
            UpdateMediaSelectionSummary();
            CommandManager.InvalidateRequerySuggested();
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
        }

        private void OnClearMediaInboxSelectionClick(object sender, RoutedEventArgs e)
        {
            restoringSelection = true;
            try
            {
                MediaInboxGrid.SelectedItems.Clear();
                GetInboxSelectionSet().Clear();
            }
            finally
            {
                restoringSelection = false;
            }

            UpdateMediaInboxSelectionSummary();
            CommandManager.InvalidateRequerySuggested();
            e.Handled = true;
        }

        private void OnResetColumnLayoutClick(object sender, RoutedEventArgs e)
        {
            inboxColumnLayout?.ResetToDefaults();
            e.Handled = true;
        }

        private void UpdateMediaInboxSelectionSummary()
        {
            var visibleCount = MediaInboxGrid.SelectedItems.Count;
            var totalCount = GetInboxSelectionSet().Count;
            var unavailableCount = Math.Max(0, totalCount - visibleCount);
            var ignored = string.Equals(attachedViewModel?.MediaInboxMode, "已忽略", StringComparison.Ordinal);

            MediaInboxBatchSelectionSummary.Text = totalCount == 0
                ? "未选择媒体 · Ctrl / Shift 多选"
                : unavailableCount > 0
                    ? $"已选 {totalCount} 项 · 当前窗口 {visibleCount} 项可操作 · 另 {unavailableCount} 项暂不可见"
                    : ignored
                        ? $"已选 {totalCount} 项 · 可恢复到待归类"
                        : $"已选 {totalCount} 项 · 可批量处理";
            // Avoid repeating the ordinary selection summary below the table.
            // Retain a full-width warning when a scoped batch excludes hidden picks.
            MediaInboxHiddenSelectionNotice.Visibility = unavailableCount > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            if (lastInboxSelectionCount == 0 && totalCount > 0 && InboxMotionAllowed)
                GscMotion.AnimateEntrance(MediaInboxSecondaryActions, 6, GscMotion.Selection, GscMotion.Selection);
            else if (totalCount == 0)
                GscMotion.Normalize(MediaInboxSecondaryActions);
            lastInboxSelectionCount = totalCount;
            MediaInboxClearSelectionButton.Visibility = totalCount > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void OnMediaCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateMediaSelectionSummary();
            if (pendingMediaAnchor == null) return;
            var anchor = pendingMediaAnchor;
            pendingMediaAnchor = null;
            pendingAnchorExpiryTimer.Stop();
            selectionRestoreQueued = true;
            QueueRestore(MediaGrid, anchor, selectedMediaIds, isInbox: false, mode: null, generation: anchorRestoreGeneration);
        }

        private void OnInboxCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            QueueInboxSmallPageLayout();
            if (pendingInboxAnchor == null || attachedViewModel == null) return;
            var mode = pendingInboxAnchorMode;
            if (mode == null) return;
            if (!string.Equals(mode, attachedViewModel.MediaInboxMode, StringComparison.Ordinal))
            {
                InvalidatePendingAnchorRestore();
                return;
            }
            var anchor = pendingInboxAnchor;
            pendingInboxAnchor = null;
            pendingInboxAnchorMode = null;
            pendingAnchorExpiryTimer.Stop();
            selectionRestoreQueued = true;
            MarkAnchorDiagnostic(MediaInboxGrid, $"queued:inbox:{e.Action}:mode={mode}");
            QueueRestore(MediaInboxGrid, anchor, GetInboxSelectionSet(mode), isInbox: true, mode: mode, generation: anchorRestoreGeneration);
        }

        private void OnLoadMoreMediaClick(object sender, RoutedEventArgs e)
        {
            if (attachedViewModel == null) return;
            CaptureSelection(MediaGrid.SelectedItems, selectedMediaIds);
            pendingMediaAnchor = CaptureAnchor(MediaGrid);
            ArmPendingAnchorExpiry();
            UpdateMediaSelectionSummary();
        }

        private void OnLoadMoreMediaInboxClick(object sender, RoutedEventArgs e)
        {
            if (attachedViewModel == null) return;
            DataGridScrollDiagnostics.MarkTrigger(MediaInboxGrid, "加载更多");
            var mode = attachedViewModel.MediaInboxMode;
            var selection = GetInboxSelectionSet(mode);
            CaptureSelection(MediaInboxGrid.SelectedItems, selection);
            pendingInboxAnchorMode = mode;
            pendingInboxAnchor = CaptureAnchor(MediaInboxGrid);
            ArmPendingAnchorExpiry();
        }

        private string GetScrollDiagnosticContext()
            => (attachedViewModel?.GetMediaScrollDiagnosticContext() ?? "vm=none")
                + $",anchorGen={anchorRestoreGeneration},anchor={anchorDiagnostic},pendingMedia={pendingMediaAnchor != null},pendingInbox={pendingInboxAnchor != null},selectionRestoreQueued={selectionRestoreQueued}";

        private void OnMediaInboxModeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            InvalidatePendingAnchorRestore();
            mediaInboxInspectorOpen = false;
            mediaInboxHistoryOpen = false;
            OnMediaInboxSelectionChanged(sender,e);
        }

        private void OnMediaClassificationHistoryStateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || DataContext is not DashboardViewModel viewModel)
                return;
            if (viewModel.RefreshMediaClassificationHistoryCommand.CanExecute(null))
                viewModel.RefreshMediaClassificationHistoryCommand.Execute(null);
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

        public Border MediaSummaryPanelElement => MediaSummaryPanel;
        public UniformGrid MediaSourceFieldsElement => MediaSourceFields;
        public Grid MediaSourceLayoutElement => MediaSourceLayout;
        public ScrollViewer MediaSourceFormScrollerElement => MediaSourceFormScroller;
        public Border MediaInspectorPanelElement => MediaInspectorPanel;
        public Border MediaPreviewPanelElement => MediaPreviewPanel;
        public StackPanel MediaMetadataPanelElement => MediaMetadataPanel;
        public ScrollViewer MediaInspectorScrollViewerElement => MediaInspectorScrollViewer;
        public Border MediaInspectorFrameElement => MediaInspectorFrame;

        public bool UiAnimationsEnabled
        {
            get => uiAnimationsEnabled;
            set
            {
                uiAnimationsEnabled = value;
                if (MediaSelectedPreviewImage != null)
                    MediaSelectedPreviewImage.UiAnimationsEnabled = value;
                if (!value && MediaInspectorFrame != null)
                    ResetLibraryMotion();
            }
        }

        private void ResetLibraryMotion()
        {
            if (mediaSelectionRing != null) GscMotion.Normalize(mediaSelectionRing);
            if (mediaHoverOverlay != null) GscMotion.Normalize(mediaHoverOverlay);
            mediaSelectionRing = mediaHoverOverlay = null;
            GscMotion.Normalize(MediaComparisonWorkspace);
        }

        private void Reveal(FrameworkElement element, TimeSpan duration)
        {
            GscMotion.Normalize(element);
            if (element.IsVisible && Window.GetWindow(this)?.WindowState != WindowState.Minimized &&
                GscMotion.IsEnabled(UiAnimationsEnabled && AdaptiveThemePaletteFactory.GetMotionEnabledActive(this)))
                GscMotion.AnimateEntrance(element, 0, duration, duration);
        }

        private void OnMediaCardHover(object sender, MouseEventArgs e)
        {
            if (sender is not ListBoxItem row || !row.IsLoaded || VisualTreeHelper.GetChildrenCount(row) == 0 ||
                row.Template?.FindName("MediaHover", row) is not FrameworkElement overlay)
                return;
            if (mediaHoverOverlay != null) GscMotion.Normalize(mediaHoverOverlay);
            mediaHoverOverlay = row.IsMouseOver ? overlay : null;
            if (mediaHoverOverlay != null) Reveal(mediaHoverOverlay, GscMotion.Hover);
        }

        private void OnFilterFavorites(object sender, RoutedEventArgs e)
        {
            if (DataContext is DashboardViewModel vm)
                vm.MediaFilter = vm.MediaFilter == "收藏" ? "全部" : "收藏";
        }

        private void OnMediaLibraryHeaderSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.WidthChanged) ApplyMediaLibraryHeaderLayout(e.NewSize.Width);
        }

        private void ApplyMediaLibraryHeaderLayout(double headerWidth)
        {
            if (headerWidth <= 0) return;
            const double compactFilterWidth = 240d;
            // Keep the search, category, mode and favorite controls on one line only
            // when they have room. Clearing active filters keeps its original row.
            var modeWidth = Math.Max(178d, MediaModeActions.DesiredSize.Width + 10d);
            var oneLineCompact = mediaDenseFirstScreen && headerWidth < 600d
                && headerWidth >= modeWidth + compactFilterWidth && MediaLibraryClear.Visibility != Visibility.Visible;
            var narrow = headerWidth < 600d && !oneLineCompact;
            MediaLibraryHeader.ColumnDefinitions[1].MinWidth = oneLineCompact ? compactFilterWidth : 300d;
            MediaLibraryFilters.ColumnDefinitions[0].MinWidth = oneLineCompact ? 128d : 160d;
            MediaLibraryFilters.ColumnDefinitions[1].Width = new GridLength(oneLineCompact ? 112d : 140d);
            Grid.SetColumnSpan(MediaModeActions, narrow ? 3 : 1);
            Grid.SetRow(MediaLibraryFilters, narrow ? 1 : 0);
            Grid.SetColumn(MediaLibraryFilters, narrow ? 0 : 1);
            Grid.SetColumnSpan(MediaLibraryFilters, narrow ? 2 : 1);
            Grid.SetRow(MediaLibraryClear, narrow ? 1 : 0);
            MediaModeActions.Margin = narrow ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 10, 0);
        }

        private void OnMediaDisplayModeChanged(object sender, RoutedEventArgs e)
        {
            // Gallery card height depends on viewport width. An auto scrollbar can
            // make a nearly full last row fit, disappear, then make that row too tall
            // again. Keep the existing gallery gutter stable even when it cannot scroll.
            // Fixed-height list rows have no such feedback and retain automatic scrolling.
            var list = MediaListMode.IsChecked == true;
            MediaGrid.SetCurrentValue(ScrollViewer.VerticalScrollBarVisibilityProperty,
                list ? ScrollBarVisibility.Auto : ScrollBarVisibility.Visible);
            // No requery, collection swap or selection reset: both layouts use the same generator.
            MediaGrid.ItemTemplate = list
                ? (DataTemplate)MediaGrid.FindResource("MediaLibraryListTemplate")
                : mediaTileTemplate;
            ResizeMediaCards();
        }

        private void OnLibraryScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ViewportWidthChange != 0) ResizeMediaCards();
        }

        private void OnMediaCurrentPageScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Use the outer page's measured reflow, not an item viewport report or a wheel step.
            if (ReferenceEquals(e.OriginalSource, MediaCurrentPageScrollViewer) && e.ViewportHeightChange != 0)
                ApplyMediaSideBySideFrameBounds();
        }

        private void ApplyMediaSideBySideFrameBounds()
        {
            var viewportHeight = MediaCurrentPageScrollViewer.ViewportHeight;
            var fits = mediaFramesShareViewport && viewportHeight > 0 && !double.IsInfinity(viewportHeight)
                && viewportHeight >= minimumReadableMediaFrameHeight;
            var alignment = fits ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            var maximum = fits ? viewportHeight : double.PositiveInfinity;

            // Both current-game frames start at the outer page's leading edge and have
            // their own Auto action row. Constrain the frames, not MediaGrid/card geometry:
            // excess data then scrolls in the existing middle surfaces, above real actions.
            // If the measured viewport cannot fit the readable floor, keep the page fallback.
            MediaCurrentTableFrame.MaxHeight = maximum;
            MediaCurrentTableFrame.VerticalAlignment = alignment;
            MediaInspectorFrame.VerticalAlignment = alignment;
            if (mediaFramesShareViewport)
                MediaInspectorFrame.MaxHeight = maximum;
        }

        private void ApplyMediaCurrentFooterLayout()
        {
            // The Auto batch column can make the footer arrange wider than its clipping slot.
            // Use the independent left cell allocated by the outer media layout instead.
            var padding = MediaCurrentTableFrame.Padding;
            var border = MediaCurrentTableFrame.BorderThickness;
            var availableWidth = MediaCurrentLayout.ColumnDefinitions[0].ActualWidth
                - padding.Left - padding.Right - border.Left - border.Right
                - mediaCurrentFooterMargin.Left - mediaCurrentFooterMargin.Right;
            // Keep the full authored summary (250 + 10 margin) and 120-DIP buttons
            // with their 8-DIP spacing, including the optional compact comparison action.
            const double summaryWidth = 250d + 10d;
            const double buttonWidth = 120d + 8d;
            var inlineWidth = summaryWidth + buttonWidth * (MediaCompactComparisonAddButton.Visibility == Visibility.Visible ? 4 : 3);
            var narrowBesideInspector = mediaFramesShareViewport && availableWidth > 0 && availableWidth < inlineWidth;
            var summaryHost = narrowBesideInspector ? MediaCurrentActionHint : MediaCurrentBatchActions;
            if (MediaCurrentBatchSelectionSummary.Parent is Panel previousHost && !ReferenceEquals(previousHost, summaryHost))
            {
                // Move only the existing read-only summary, not any controls or commands.
                previousHost.Children.Remove(MediaCurrentBatchSelectionSummary);
                summaryHost.Children.Insert(0, MediaCurrentBatchSelectionSummary);
            }

            var twoRows = mediaCurrentFooterStacked || narrowBesideInspector;
            MediaCurrentActionRow.RowDefinitions[1].Height = twoRows ? GridLength.Auto : new GridLength(0);
            Grid.SetRow(MediaCurrentActionHint, 0);
            Grid.SetColumn(MediaCurrentActionHint, 0);
            Grid.SetColumnSpan(MediaCurrentActionHint, twoRows ? 2 : 1);
            Grid.SetRow(MediaCurrentBatchActions, twoRows ? 1 : 0);
            Grid.SetColumn(MediaCurrentBatchActions, twoRows ? 0 : 1);
            Grid.SetColumnSpan(MediaCurrentBatchActions, narrowBesideInspector ? 2 : 1);
            MediaCurrentBatchActions.HorizontalAlignment = twoRows ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
            MediaCurrentActionRow.Margin = narrowBesideInspector
                ? new Thickness(mediaCurrentFooterMargin.Left, Math.Min(4d, mediaCurrentFooterMargin.Top),
                    mediaCurrentFooterMargin.Right, mediaCurrentFooterMargin.Bottom)
                : mediaCurrentFooterMargin;
        }

        private void ResizeMediaCards()
        {
            var panel = FindDescendant<VirtualizingWrapPanel>(MediaGrid);
            if (panel == null || !panel.IsVisible || panel.ViewportWidth < 1) return;
            var width = Math.Floor(panel.ViewportWidth);
            var list = MediaListMode.IsChecked == true;
            const double gap = 12;
            var columns = list ? 1 : Math.Max(1, (int)Math.Floor((width + gap) / (180 + gap)));
            var cardWidth = list ? width : Math.Min(260, Math.Floor((width + gap) / columns) - gap);
            var cardHeight = list ? 72 : Math.Round(cardWidth * 9d / 16d) + 56;
            var rowGap = list ? 8 : gap;
            if (panel.ItemWidth == cardWidth && panel.ItemHeight == cardHeight && panel.VerticalSpacing == rowGap) return;

            // Capture the previous first row in O(1), before invalidating panel measure.
            // A page load or game/filter change owns its own restore and always takes priority.
            var oldStep = panel.ItemHeight + panel.VerticalSpacing;
            var oldRow = (int)Math.Floor(panel.VerticalOffset / oldStep);
            var firstIndex = oldRow * mediaColumnCount;
            var firstId = firstIndex < MediaGrid.Items.Count ? GetMediaId(MediaGrid.Items[firstIndex]) : null;
            var fraction = (panel.VerticalOffset - oldRow * oldStep) / oldStep;
            var layout = ++mediaLayoutGeneration;
            var context = anchorRestoreGeneration;
            mediaColumnCount = columns;
            panel.ItemWidth = cardWidth;
            panel.ItemHeight = cardHeight;
            panel.HorizontalSpacing = list ? 0 : gap;
            panel.VerticalSpacing = rowGap;

            if (string.IsNullOrEmpty(firstId) || selectionRestoreQueued || pendingMediaAnchor != null) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!panel.IsVisible || layout != mediaLayoutGeneration || context != anchorRestoreGeneration ||
                    selectionRestoreQueued || pendingMediaAnchor != null) return;
                var index = firstIndex < MediaGrid.Items.Count && GetMediaId(MediaGrid.Items[firstIndex]) == firstId
                    ? firstIndex : FindItemIndex(MediaGrid, firstId!);
                if (index >= 0)
                    panel.SetVerticalOffset((index / columns + fraction) * (cardHeight + rowGap));
            }));
        }

        private void OnMediaThumbnailSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is not MediaThumbnailPreview thumbnail || e.NewSize.Width <= 0) return;
            // Small buckets avoid a fresh asynchronous decode for every pixel of a resize.
            var pixels = e.NewSize.Width * VisualTreeHelper.GetDpi(thumbnail).DpiScaleX;
            var decodeWidth = Math.Min(544, Math.Max(96, (int)Math.Ceiling(pixels / 32d) * 32));
            if (thumbnail.PreviewWidth != decodeWidth) thumbnail.PreviewWidth = decodeWidth;
        }

        private void OnMediaPreviewSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!e.WidthChanged || e.NewSize.Width <= 0) return;
            MediaPreviewPanel.Height = Math.Max(120, Math.Min(290, e.NewSize.Width * 9d / 16d));
            var pixels = e.NewSize.Width * VisualTreeHelper.GetDpi(MediaPreviewPanel).DpiScaleX;
            MediaSelectedPreviewImage.PreviewWidth = Math.Min(1280, Math.Max(320, (int)Math.Ceiling(pixels / 64d) * 64));
        }

        private void OnMediaComparisonWorkspaceSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyMediaComparisonWorkspaceLayout(e.NewSize.Width);
        }

        private void OnMediaComparisonWipeToggleClick(object sender, RoutedEventArgs e)
        {
            mediaComparisonWipeMode = MediaComparisonWipeToggle.IsChecked == true;
            ApplyMediaComparisonWorkspaceLayout(MediaComparisonWorkspaceGrid.ActualWidth);
        }

        private void ApplyMediaComparisonWorkspaceLayout(double width)
        {
            if (MediaComparisonWorkspaceGrid == null || MediaComparisonSecondCard == null)
                return;

            // Keep the two source previews loaded under the wipe surface. The wipe
            // presenters bind to their already-decoded BitmapSources and do not start
            // another decode or replace the bounded thumbnail-loading path.
            var stacked = !mediaComparisonWipeMode && width < 560d;
            MediaComparisonWorkspaceGrid.ColumnDefinitions[1].Width = stacked
                ? new GridLength(0)
                : new GridLength(1, GridUnitType.Star);
            MediaComparisonWorkspaceGrid.RowDefinitions[2].Height = stacked
                ? GridLength.Auto
                : new GridLength(0);
            Grid.SetRow(MediaComparisonSecondCard, stacked ? 2 : 1);
            Grid.SetColumn(MediaComparisonSecondCard, stacked ? 0 : 1);
            MediaComparisonFirstCard.Margin = stacked
                ? new Thickness(0, 0, 0, 5)
                : new Thickness(0, 0, 5, 0);
            MediaComparisonSecondCard.Margin = stacked
                ? new Thickness(0, 5, 0, 0)
                : new Thickness(5, 0, 0, 0);
            MediaComparisonFirstCard.Opacity = mediaComparisonWipeMode ? 0d : 1d;
            MediaComparisonSecondCard.Opacity = mediaComparisonWipeMode ? 0d : 1d;
            MediaComparisonFirstCard.IsHitTestVisible = !mediaComparisonWipeMode;
            MediaComparisonSecondCard.IsHitTestVisible = !mediaComparisonWipeMode;
            MediaComparisonFirstCard.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonSecondCard.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonSyncToggle.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonFitButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonOneToOneButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonFirstZoomOutButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonFirstZoomInButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonSecondZoomOutButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonSecondZoomInButton.IsEnabled = !mediaComparisonWipeMode;
            MediaComparisonWipeCard.Visibility = mediaComparisonWipeMode ? Visibility.Visible : Visibility.Collapsed;
            UpdateMediaComparisonWipeReveal();
            UpdateMediaComparisonZoomStatus();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateMediaComparisonViewports));
        }

        private void OnMediaComparisonWipeCanvasSizeChanged(object sender, SizeChangedEventArgs e)
            => UpdateMediaComparisonWipeReveal();

        private void OnMediaComparisonWipeHandleMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            mediaComparisonWipeDragging = true;
            MediaComparisonWipeHandle.Focus();
            MediaComparisonWipeHandle.CaptureMouse();
            SetMediaComparisonWipePosition(e.GetPosition(MediaComparisonWipeCanvas).X);
            e.Handled = true;
        }

        private void OnMediaComparisonWipeHandleMouseMove(object sender, MouseEventArgs e)
        {
            if (!mediaComparisonWipeDragging || !MediaComparisonWipeHandle.IsMouseCaptured
                || e.LeftButton != MouseButtonState.Pressed)
                return;
            SetMediaComparisonWipePosition(e.GetPosition(MediaComparisonWipeCanvas).X);
            e.Handled = true;
        }

        private void OnMediaComparisonWipeHandleMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!mediaComparisonWipeDragging || e.ChangedButton != MouseButton.Left) return;
            StopMediaComparisonWipeDrag();
            e.Handled = true;
        }

        private void OnMediaComparisonWipeHandleLostMouseCapture(object sender, MouseEventArgs e)
            => mediaComparisonWipeDragging = false;

        private void StopMediaComparisonWipeDrag()
        {
            mediaComparisonWipeDragging = false;
            if (MediaComparisonWipeHandle.IsMouseCaptured)
                MediaComparisonWipeHandle.ReleaseMouseCapture();
        }

        private void OnMediaComparisonWipePreviewKeyDown(object sender, KeyEventArgs e)
        {
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 0.1d : 0.02d;
            switch (e.Key)
            {
                case Key.Left:
                    SetMediaComparisonWipePosition(MediaComparisonWipeCanvas.ActualWidth * (mediaComparisonWipePosition - step));
                    break;
                case Key.Right:
                    SetMediaComparisonWipePosition(MediaComparisonWipeCanvas.ActualWidth * (mediaComparisonWipePosition + step));
                    break;
                case Key.Home:
                    SetMediaComparisonWipePosition(0d);
                    break;
                case Key.End:
                    SetMediaComparisonWipePosition(MediaComparisonWipeCanvas.ActualWidth);
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        private void SetMediaComparisonWipePosition(double x)
        {
            var width = MediaComparisonWipeCanvas.ActualWidth;
            if (width <= 0d) return;
            mediaComparisonWipePosition = Math.Max(0d, Math.Min(1d, x / width));
            UpdateMediaComparisonWipeReveal();
        }

        private void UpdateMediaComparisonWipeReveal()
        {
            if (MediaComparisonWipeCanvas == null || MediaComparisonWipeReveal == null) return;
            var width = Math.Max(0d, MediaComparisonWipeCanvas.ActualWidth);
            MediaComparisonWipeReveal.Width = width * mediaComparisonWipePosition;
            MediaComparisonWipeHandle.Margin = new Thickness(
                width * mediaComparisonWipePosition - MediaComparisonWipeHandle.Width / 2d,
                0,
                0,
                0);
            if (MediaComparisonWipePositionText != null)
                MediaComparisonWipePositionText.Text = $"{mediaComparisonWipePosition:P0} · 拖动或用方向键调整";
        }

        private void OnMediaComparisonPreviewStateChanged(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, MediaComparisonSecondImage)
                && (MediaComparisonSecondImage.PreviewState == "Failed" || MediaComparisonSecondImage.PreviewState == "Missing"))
            {
                var candidateId = attachedViewModel?.MediaComparisonItems.ElementAtOrDefault(1)?.MediaId;
                attachedViewModel?.HandleMediaComparisonCandidatePreviewFailure(candidateId);
            }

            UpdateMediaComparisonViewports();
        }

        private void OnMediaComparisonViewportSizeChanged(object sender, SizeChangedEventArgs e)
            => UpdateMediaComparisonViewports();

        private void OnMediaComparisonSyncClick(object sender, RoutedEventArgs e)
        {
            mediaComparisonViewportState.SetSynchronized(MediaComparisonSyncToggle.IsChecked == true);
            UpdateMediaComparisonViewports();
        }

        private void OnMediaComparisonFitClick(object sender, RoutedEventArgs e)
        {
            mediaComparisonViewportState.FitBoth();
            UpdateMediaComparisonViewports();
        }

        private void OnMediaComparisonOneToOneClick(object sender, RoutedEventArgs e)
        {
            mediaComparisonViewportState.SetOneToOne();
            UpdateMediaComparisonViewports();
        }

        private void OnMediaComparisonFirstZoomOutClick(object sender, RoutedEventArgs e)
            => AdjustMediaComparisonZoom(MediaComparisonPane.First, -1);

        private void OnMediaComparisonFirstZoomInClick(object sender, RoutedEventArgs e)
            => AdjustMediaComparisonZoom(MediaComparisonPane.First, 1);

        private void OnMediaComparisonSecondZoomOutClick(object sender, RoutedEventArgs e)
            => AdjustMediaComparisonZoom(MediaComparisonPane.Second, -1);

        private void OnMediaComparisonSecondZoomInClick(object sender, RoutedEventArgs e)
            => AdjustMediaComparisonZoom(MediaComparisonPane.Second, 1);

        private void AdjustMediaComparisonZoom(MediaComparisonPane pane, int direction)
        {
            var image = GetMediaComparisonImage(pane);
            var viewer = GetMediaComparisonScroller(pane);
            if (image.Source == null) return;
            mediaComparisonViewportState.AdjustZoom(pane, direction, GetMediaComparisonFitZoom(viewer, image));
            UpdateMediaComparisonViewports();
            viewer.Focus();
        }

        private void UpdateMediaComparisonViewports()
        {
            if (!IsLoaded || !MediaComparisonWorkspace.IsVisible) return;
            suppressMediaComparisonScrollSync = true;
            try
            {
                UpdateMediaComparisonViewport(MediaComparisonPane.First);
                UpdateMediaComparisonViewport(MediaComparisonPane.Second);
            }
            finally
            {
                suppressMediaComparisonScrollSync = false;
            }
            UpdateMediaComparisonZoomStatus();
        }

        private void UpdateMediaComparisonViewport(MediaComparisonPane pane)
        {
            if (!IsLoaded || !MediaComparisonWorkspace.IsVisible) return;
            var viewer = GetMediaComparisonScroller(pane);
            var content = pane == MediaComparisonPane.First
                ? MediaComparisonFirstViewportContent
                : MediaComparisonSecondViewportContent;
            var image = GetMediaComparisonImage(pane);
            var viewportWidth = Math.Max(0d, viewer.ViewportWidth);
            var viewportHeight = Math.Max(0d, viewer.ViewportHeight);
            if (viewportWidth <= 0d || viewportHeight <= 0d) return;

            var bitmap = image.Source as System.Windows.Media.Imaging.BitmapSource;
            if (bitmap == null)
            {
                content.Width = viewportWidth;
                content.Height = viewportHeight;
                image.Width = double.NaN;
                image.Height = double.NaN;
                return;
            }

            var fitZoom = GetMediaComparisonFitZoom(viewer, image);
            var zoom = mediaComparisonViewportState.GetZoom(pane, fitZoom);
            var displayWidth = bitmap.PixelWidth * zoom;
            var displayHeight = bitmap.PixelHeight * zoom;
            content.Width = Math.Max(viewportWidth, displayWidth);
            content.Height = Math.Max(viewportHeight, displayHeight);
            image.Width = displayWidth;
            image.Height = displayHeight;
            image.HorizontalAlignment = displayWidth > viewportWidth ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            image.VerticalAlignment = displayHeight > viewportHeight ? VerticalAlignment.Top : VerticalAlignment.Center;
            viewer.UpdateLayout();

            viewer.ScrollToHorizontalOffset(MediaComparisonViewportState.GetOffset(
                mediaComparisonViewportState.GetCenterX(pane), viewer.ViewportWidth, viewer.ExtentWidth));
            viewer.ScrollToVerticalOffset(MediaComparisonViewportState.GetOffset(
                mediaComparisonViewportState.GetCenterY(pane), viewer.ViewportHeight, viewer.ExtentHeight));
        }

        private static double GetMediaComparisonFitZoom(ScrollViewer viewer, AsyncThumbnailImage image)
        {
            var bitmap = image.Source as System.Windows.Media.Imaging.BitmapSource;
            if (bitmap == null || bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0
                || viewer.ViewportWidth <= 0d || viewer.ViewportHeight <= 0d)
                return 1d;
            return Math.Min(viewer.ViewportWidth / bitmap.PixelWidth, viewer.ViewportHeight / bitmap.PixelHeight);
        }

        private AsyncThumbnailImage GetMediaComparisonImage(MediaComparisonPane pane)
            => pane == MediaComparisonPane.First ? MediaComparisonFirstImage : MediaComparisonSecondImage;

        private ScrollViewer GetMediaComparisonScroller(MediaComparisonPane pane)
            => pane == MediaComparisonPane.First ? MediaComparisonFirstScroller : MediaComparisonSecondScroller;

        private void UpdateMediaComparisonZoomStatus()
        {
            if (MediaComparisonZoomStatusText == null) return;
            if (mediaComparisonWipeMode)
            {
                MediaComparisonZoomStatusText.Text = "拖动分隔线 · 方向键微调 · 人工视觉比较";
                return;
            }
            var firstZoom = mediaComparisonViewportState.GetZoom(
                MediaComparisonPane.First,
                GetMediaComparisonFitZoom(MediaComparisonFirstScroller, MediaComparisonFirstImage));
            var secondZoom = mediaComparisonViewportState.GetZoom(
                MediaComparisonPane.Second,
                GetMediaComparisonFitZoom(MediaComparisonSecondScroller, MediaComparisonSecondImage));
            MediaComparisonZoomStatusText.Text = mediaComparisonViewportState.IsFit(MediaComparisonPane.First)
                && mediaComparisonViewportState.IsFit(MediaComparisonPane.Second)
                    ? "适应窗口 · 最高解码长边 2048 px"
                    : $"左 {firstZoom:P0} · 右 {secondZoom:P0} · 最高解码长边 2048 px";
        }

        private void OnMediaComparisonFirstScrollChanged(object sender, ScrollChangedEventArgs e)
            => OnMediaComparisonScrollChanged(MediaComparisonPane.First, e);

        private void OnMediaComparisonSecondScrollChanged(object sender, ScrollChangedEventArgs e)
            => OnMediaComparisonScrollChanged(MediaComparisonPane.Second, e);

        private void OnMediaComparisonScrollChanged(MediaComparisonPane pane, ScrollChangedEventArgs e)
        {
            if (suppressMediaComparisonScrollSync) return;
            var viewer = GetMediaComparisonScroller(pane);
            if (Math.Abs(e.ExtentWidthChange) > 0.01d || Math.Abs(e.ExtentHeightChange) > 0.01d
                || Math.Abs(e.ViewportWidthChange) > 0.01d || Math.Abs(e.ViewportHeightChange) > 0.01d)
            {
                ApplyMediaComparisonCenter(pane);
                return;
            }

            var centerX = viewer.ScrollableWidth > 0.01d
                ? MediaComparisonViewportState.GetNormalizedCenter(viewer.HorizontalOffset, viewer.ViewportWidth, viewer.ExtentWidth)
                : mediaComparisonViewportState.GetCenterX(pane);
            var centerY = viewer.ScrollableHeight > 0.01d
                ? MediaComparisonViewportState.GetNormalizedCenter(viewer.VerticalOffset, viewer.ViewportHeight, viewer.ExtentHeight)
                : mediaComparisonViewportState.GetCenterY(pane);
            if (!mediaComparisonViewportState.SetCenter(pane, centerX, centerY)
                || !mediaComparisonViewportState.IsSynchronized)
                return;

            ApplyMediaComparisonCenter(pane == MediaComparisonPane.First ? MediaComparisonPane.Second : MediaComparisonPane.First);
        }

        private void ApplyMediaComparisonCenter(MediaComparisonPane pane)
        {
            var viewer = GetMediaComparisonScroller(pane);
            suppressMediaComparisonScrollSync = true;
            try
            {
                viewer.ScrollToHorizontalOffset(MediaComparisonViewportState.GetOffset(
                    mediaComparisonViewportState.GetCenterX(pane), viewer.ViewportWidth, viewer.ExtentWidth));
                viewer.ScrollToVerticalOffset(MediaComparisonViewportState.GetOffset(
                    mediaComparisonViewportState.GetCenterY(pane), viewer.ViewportHeight, viewer.ExtentHeight));
            }
            finally
            {
                suppressMediaComparisonScrollSync = false;
            }
        }

        private void OnMediaComparisonPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            var pane = ReferenceEquals(sender, MediaComparisonFirstScroller)
                ? MediaComparisonPane.First
                : MediaComparisonPane.Second;
            AdjustMediaComparisonZoom(pane, e.Delta > 0 ? 1 : -1);
            e.Handled = true;
        }

        private void OnMediaComparisonPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var viewer = sender as ScrollViewer;
            if (viewer == null || e.ChangedButton != MouseButton.Left
                || viewer.ScrollableWidth <= 0.01d && viewer.ScrollableHeight <= 0.01d
                || IsMediaComparisonScrollBar(e.OriginalSource as DependencyObject))
                return;

            mediaComparisonPanViewer = viewer;
            mediaComparisonPanStart = e.GetPosition(viewer);
            mediaComparisonPanStartHorizontal = viewer.HorizontalOffset;
            mediaComparisonPanStartVertical = viewer.VerticalOffset;
            viewer.Focus();
            viewer.CaptureMouse();
            viewer.Cursor = Cursors.Hand;
            e.Handled = true;
        }

        private void OnMediaComparisonPreviewMouseMove(object sender, MouseEventArgs e)
        {
            var viewer = mediaComparisonPanViewer;
            if (viewer == null || !viewer.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var current = e.GetPosition(viewer);
            viewer.ScrollToHorizontalOffset(mediaComparisonPanStartHorizontal + mediaComparisonPanStart.X - current.X);
            viewer.ScrollToVerticalOffset(mediaComparisonPanStartVertical + mediaComparisonPanStart.Y - current.Y);
            e.Handled = true;
        }

        private void OnMediaComparisonPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (mediaComparisonPanViewer == null) return;
            StopMediaComparisonPan();
            e.Handled = true;
        }

        private void StopMediaComparisonPan()
        {
            var viewer = mediaComparisonPanViewer;
            mediaComparisonPanViewer = null;
            if (viewer == null) return;
            viewer.Cursor = Cursors.Arrow;
            if (viewer.IsMouseCaptured) viewer.ReleaseMouseCapture();
        }

        private void OnMediaComparisonPreviewKeyDown(object sender, KeyEventArgs e)
        {
            var viewer = sender as ScrollViewer;
            if (viewer == null) return;
            var pane = ReferenceEquals(viewer, MediaComparisonFirstScroller)
                ? MediaComparisonPane.First
                : MediaComparisonPane.Second;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                if (e.Key == Key.Add || e.Key == Key.OemPlus)
                    AdjustMediaComparisonZoom(pane, 1);
                else if (e.Key == Key.Subtract || e.Key == Key.OemMinus)
                    AdjustMediaComparisonZoom(pane, -1);
                else if (e.Key == Key.D0 || e.Key == Key.NumPad0)
                    OnMediaComparisonFitClick(this, new RoutedEventArgs());
                else if (e.Key == Key.D1 || e.Key == Key.NumPad1)
                    OnMediaComparisonOneToOneClick(this, new RoutedEventArgs());
                else
                    return;
                e.Handled = true;
                return;
            }

            const double panStep = 48d;
            switch (e.Key)
            {
                case Key.Left: viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset - panStep); break;
                case Key.Right: viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset + panStep); break;
                case Key.Up: viewer.ScrollToVerticalOffset(viewer.VerticalOffset - panStep); break;
                case Key.Down: viewer.ScrollToVerticalOffset(viewer.VerticalOffset + panStep); break;
                default: return;
            }
            e.Handled = true;
        }

        private static bool IsMediaComparisonScrollBar(DependencyObject? source)
        {
            var current = source;
            while (current != null)
            {
                if (current is ScrollBar) return true;
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        private void UpdateMediaInboxBatchIntroduction()
        {
            // The inspector column settles after the outer layout pass. Recheck on
            // the action row's own SizeChanged using its actual available width.
            var width = MediaInboxBatchActionRow.ActualWidth;
            var actionWidth = 0d;
            foreach (UIElement child in MediaInboxBatchActionRow.Children)
            {
                if (!ReferenceEquals(child, MediaInboxBatchIntroduction)
                    && child.Visibility != Visibility.Collapsed)
                    actionWidth += child.DesiredSize.Width;
            }
            var introductionWidth = MediaInboxBatchSelectionSummary.Width
                + MediaInboxBatchIntroduction.Margin.Left + MediaInboxBatchIntroduction.Margin.Right;
            var keepActionsTogether = width > 0 && actionWidth > 0
                && actionWidth <= width && introductionWidth + actionWidth > width;
            MediaInboxBatchIntroduction.Width = keepActionsTogether
                ? Math.Max(0, width - MediaInboxBatchIntroduction.Margin.Left - MediaInboxBatchIntroduction.Margin.Right)
                : double.NaN;
            var wraps = width > 0 && actionWidth > 0
                && (actionWidth > width || introductionWidth + actionWidth > width);
            // Short inbox pages need the same 36-DIP action targets without the
            // large normal-height breathing space between the wrapped rows.
            var wrappedGap = IsShortInbox ? 6d : ResponsiveLayoutCoordinator.CompactActionRowGap;
            mediaInboxActionRowGap.SetRowGap(wraps ? wrappedGap : 0d);
        }

        private bool IsShortInbox => responsiveHeight > 0 && responsiveHeight <= 520d;
        private bool IsSmallInboxPage => MediaInboxGrid.Items.Count <= MediaInboxGeometry.MinimumCompleteRows;

        private void QueueInboxSmallPageLayout()
        {
            if (inboxSizeUpdateQueued || !IsLoaded || !MediaInboxPageSurface.IsVisible)
                return;
            inboxSizeUpdateQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                inboxSizeUpdateQueued = false;
                // WPF can deliver the collection notification before its Items view has
                // settled. Reallocate only when crossing the existing readable row floor.
                if (IsLoaded && MediaInboxPageSurface.IsVisible && responsiveWidth > 0 && responsiveHeight > 0
                    && IsSmallInboxPage != inboxSmallPage)
                    ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
            }));
        }

        public void ApplyResponsiveLayout(double width, double height)
        {
            if (isApplyingLayout) return;
            isApplyingLayout = true;
            try
            {
                var pageViewportHeight = MediaCurrentPageScrollViewer.ViewportHeight > 0
                    ? MediaCurrentPageScrollViewer.ViewportHeight
                    : Math.Max(0, height);
                var mediaTableChromeHeight = WorkspaceTableViewportPolicy.MeasureChromeHeight(
                    MediaCurrentTableFrame.ActualHeight,
                    MediaGrid.ActualHeight,
                    fallbackHeight: 340d);
                responsiveWidth = width;
                responsiveHeight = height;
                var denseFirstScreen = width >= 420d && width <= 580d && height > 0d && height <= 520d;
                if (mediaDenseFirstScreen != denseFirstScreen)
                {
                    mediaDenseFirstScreen = denseFirstScreen;
                    ApplyMediaLibraryHeaderLayout(MediaLibraryHeader.ActualWidth);
                }
                if (height > 0
                    && height < 680d
                    && !mediaComparisonWorkspaceUserOverride
                    && attachedViewModel?.MediaComparisonWorkspaceOpen == true)
                {
                    attachedViewModel.SetMediaComparisonWorkspaceOpen(false);
                }
                // The filter preset controls wrap below the measured 720 DIP page width.
                // Add room between wrapped rows and restore authored margins once they fit.
                mediaFilterPresetRowGap.SetRowGap(width < 720d ? ResponsiveLayoutCoordinator.CompactActionRowGap : 0d);
                // The available panel width and visible actions determine wrapping.
                // Restore authored margins automatically when the actions fit on one row.
                mediaInboxSecondaryActionRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);
                MediaInboxPageSurface.Margin = new Thickness(0, IsShortInbox ? 4d : 12d, 0, 0);
                MediaInboxBatchActionRow.Margin = new Thickness(0, 0, 0, IsShortInbox ? 4d : 10d);
                MediaInboxTableFrame.Padding = IsShortInbox
                    ? new Thickness(14, 6, 14, 12) : new Thickness(14, 12, 14, 12);
                UpdateMediaInboxBatchIntroduction();
                // Keep the Demo's four metrics in one continuous strip. The page viewer
                // carries excess height while each table and inspector keeps a finite
                // inner scrolling surface.
                MediaSummaryPanel.Visibility = Visibility.Visible;
                // A themed 1366x768 host has less content height after shell chrome than
                // the raw window number suggests. Keep the primary inbox grid at its
                // four-row reading floor by entering the compact metric treatment before
                // the table star row has to surrender a row.
                var compactHeight = height > 0 && height < 800;
                var compactMetrics = (MediaSummaryPanel.ActualWidth > 0 ? MediaSummaryPanel.ActualWidth : width) >= 420d;
                MediaSummaryPanel.MinHeight = compactMetrics ? 38d : compactHeight ? 58d : 70d;
                MediaSummaryPanel.Padding = compactMetrics || compactHeight
                    ? new Thickness(6, 4, 6, 4)
                    : new Thickness(6, 8, 6, 8);
                MediaSummaryPanel.Margin = new Thickness(0, 0, 0, compactMetrics ? 8d : 12d);
                ApplyMediaMetricDensity(compactMetrics);
                // Keep the existing short-host fallback for the compare command.
                MediaComparisonStatusText.Tag = denseFirstScreen;
                // The page-level metric strip already supplies the inbox count. At the
                // short heights used by the production shell, the second title/count band
                // was duplicate context that pushed batch actions and five table rows below
                // the fold. Keep it for normal-height orientation, but release that space
                // before using the whole-page overflow fallback.
                // The inbox band repeats the metric strip's count/title. The themed
                // 1366x768 content host is only 528 DIP tall, so keeping that duplicate
                // band would reduce the virtualized table below its four-row floor.
                var compactInbox = compactHeight;
                MediaInboxInfoBand.Visibility = compactInbox ? Visibility.Collapsed : Visibility.Visible;
                MediaInboxInfoBand.Padding = compactHeight
                    ? new Thickness(10, 6, 10, 6)
                    : new Thickness(12, 6, 12, 6);
                // The description's XAML trigger distinguishes empty pending from
                // populated/ignored; the responsive parent handles the compact case.
                // The left page carries the toolbar/footer overflow. Wide inspectors
                // are siblings of this viewer; compact drawers move into its content.
                MediaInboxPageScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                MediaInboxPageScrollViewer.VerticalContentAlignment = VerticalAlignment.Top;
                MediaInboxScrollSurface.VerticalAlignment = VerticalAlignment.Top;
                var sourceStack = width < 900;
                MediaSourceFields.Columns = sourceStack ? 1 : 2;
                MediaSourceLayout.ColumnDefinitions[1].Width = sourceStack ? new GridLength(0) : new GridLength(14);
                MediaSourceFormRow.Height = sourceStack ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
                MediaSourceRulesRow.Height = sourceStack ? GridLength.Auto : new GridLength(0);
                Grid.SetColumn(MediaSourceFormScroller, 0);
                Grid.SetColumnSpan(MediaSourceFormScroller, sourceStack ? 3 : 1);
                Grid.SetRow(MediaSourceFormScroller, 0);
                Grid.SetColumn(MediaSourceRulesFrame, sourceStack ? 0 : 2);
                Grid.SetColumnSpan(MediaSourceRulesFrame, sourceStack ? 3 : 1);
                Grid.SetRow(MediaSourceRulesFrame, sourceStack ? 1 : 0);
                MediaSourceFormScroller.MaxHeight = sourceStack
                    ? Math.Max(260, Math.Min(520, height * 0.60))
                    : double.PositiveInfinity;
                MediaSourceFormScroller.VerticalScrollBarVisibility = sourceStack
                    ? ScrollBarVisibility.Auto
                    : ScrollBarVisibility.Disabled;
                MediaSourceRulesFrame.Margin = sourceStack
                    ? new Thickness(0, 10, 0, 0)
                    : new Thickness(0);
                MediaSourceRulesFrame.MaxHeight = sourceStack
                    ? Math.Max(240, Math.Min(520, height * 0.60))
                    : 520;

                // The inbox inspector is useful, but it must not consume the list's
                // minimum readable width. Calculate the breakpoint from the table and
                // inspector budgets rather than from the outer window size. In a narrow
                // pane the inspector becomes an explicit, keyboard-reachable details
                // action; opening it moves the same inspector below the table.
                var inboxInspectorWidth = MediaInboxLayout.TryFindResource("GscWorkspaceInspectorWidth") is GridLength inboxLength
                    ? inboxLength
                    : new GridLength(1, GridUnitType.Star);
                var inboxAvailableWidth = MediaInboxLayout.ActualWidth > 0
                    ? MediaInboxLayout.ActualWidth
                    : width;
                // The batch toolbar needs more than the grid's minimum reading width:
                // its target summary and action buttons must not split into misaligned
                // rows while the inspector occupies the matching half of the workspace.
                const double inboxTableMinimumWidth = 800;
                const double inboxInspectorMinimumWidth = 420;
                var inboxStack = inboxAvailableWidth < inboxTableMinimumWidth + inboxInspectorMinimumWidth + 14;
                var hasInboxSelection = MediaInboxGrid.SelectedItem != null;
                var showInboxInspector = inboxStack
                    ? mediaInboxHistoryOpen || (mediaInboxInspectorOpen && hasInboxSelection)
                    : hasInboxSelection || mediaInboxHistoryOpen;
                MediaInboxLayout.ColumnDefinitions[1].Width = inboxStack || !showInboxInspector
                    ? new GridLength(0)
                    : new GridLength(14);
                MediaInboxLayout.ColumnDefinitions[2].Width = inboxStack || !showInboxInspector
                    ? new GridLength(0)
                    : inboxInspectorWidth;
                MediaInboxLayout.RowDefinitions[1].Height = new GridLength(0);
                // The wide inspector stays outside the left page's overflow channel so
                // its rounded viewport cannot scroll offscreen with the table footer.
                // The same frame moves into the full-width page only in drawer mode.
                var inboxInspectorParent = inboxStack ? MediaInboxScrollSurface : MediaInboxLayout;
                if (!ReferenceEquals(MediaInboxInspectorFrame.Parent, inboxInspectorParent))
                {
                    if (MediaInboxInspectorFrame.Parent is Panel previousParent)
                        previousParent.Children.Remove(MediaInboxInspectorFrame);
                    inboxInspectorParent.Children.Add(MediaInboxInspectorFrame);
                }
                Grid.SetColumnSpan(MediaInboxPageScrollViewer, inboxStack ? 3 : 1);
                Grid.SetColumn(MediaInboxInspectorFrame, inboxStack ? 0 : 2);
                Grid.SetColumnSpan(MediaInboxInspectorFrame, 1);
                Grid.SetRow(MediaInboxInspectorFrame, inboxStack ? 1 : 0);
                MediaInboxInspectorFrame.Margin = inboxStack && showInboxInspector
                    ? new Thickness(0, 10, 0, 0)
                    : new Thickness(0);
                MediaInboxInspectorFrame.Visibility = showInboxInspector
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                MediaInboxInspectorScrollViewer.Visibility = showInboxInspector
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                var inboxInspectorMaxHeight = Math.Max(220, height - (compactHeight ? 190 : 230));
                var inboxInspectorFrameMaxHeight = inboxStack && showInboxInspector
                    ? Math.Min(520, inboxInspectorMaxHeight)
                    : inboxInspectorMaxHeight;
                MediaInboxInspectorFrame.MaxHeight = showInboxInspector
                    ? (inboxStack ? inboxInspectorFrameMaxHeight : double.PositiveInfinity)
                    : double.PositiveInfinity;
                MediaInboxInspectorScrollViewer.MaxHeight = showInboxInspector
                    ? (inboxStack ? Math.Max(0, inboxInspectorFrameMaxHeight - 30) : double.PositiveInfinity)
                    : double.PositiveInfinity;
                MediaInboxSelectionDetails.Visibility = hasInboxSelection
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                MediaInboxNoSelectionHint.Visibility = hasInboxSelection
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                MediaInboxCompactDetailsButton.Visibility = inboxStack && hasInboxSelection
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                MediaInboxCompactDetailsButton.Content = mediaInboxInspectorOpen
                    ? "收起详情 ›"
                    : "查看详情 ›";
                System.Windows.Automation.AutomationProperties.SetName(
                    MediaInboxCompactDetailsButton,
                    mediaInboxInspectorOpen ? "收起所选媒体详情" : "查看所选媒体预览与归类");

                // The inbox table is the star-sized row inside MediaInboxTableFrame. Its
                // floor is derived from the measured table chrome, not a stale single
                // constant: the header, four complete rows, and a possible horizontal
                // scrollbar all have to fit inside the DataGrid before page overflow is
                // used. The frame floor adds only its actual padding and border.
                var readableGridHeight = GetMediaInboxReadableGridHeight();
                var readableFrameHeight = MediaInboxGeometry.CalculateReadableFrameHeight(
                    readableGridHeight,
                    MediaInboxTableFrame.Padding,
                    MediaInboxTableFrame.BorderThickness);
                MediaInboxGrid.MinHeight = readableGridHeight;
                MediaInboxLayout.MinHeight = 0;
                MediaInboxTableFrame.MinHeight = readableFrameHeight;
                // The outer page viewer can measure its content with infinite height.
                // Give the inner grid an explicit finite viewport in every layout;
                // otherwise Standard row virtualization is defeated and every retained
                // inbox row becomes a live DataGridRow. The short-host fallback belongs
                // to the page surface and must never enlarge the DataGrid into its footer.
                // The footer now owns the filter preset, availability, summary,
                // secondary-action and failure rows. The old 220 DIP budget was
                // calibrated before those rows moved below the table and lets a
                // large page request more grid height than its table frame can
                // visibly expose. Reserve the current non-table chrome budget;
                // compact/fallback layouts still use the page surface below.
                const double inboxNonTableHeightBudget = 360d;
                inboxSmallPage = IsSmallInboxPage;
                var finiteInboxHeight = Math.Max(readableGridHeight, height - inboxNonTableHeightBudget);
                if (inboxSmallPage)
                    finiteInboxHeight = readableGridHeight;
                MediaInboxGrid.Height = finiteInboxHeight;
                MediaInboxGrid.MaxHeight = finiteInboxHeight;
                MediaCurrentScrollSurface.MinHeight = pageViewportHeight;
                // The old 154 DIP allocation clipped the bottom of the first tile
                // inside the nested gallery viewer, even with outer space available.
                // Keep the entire 16:9 tile and metadata; let the lower actions scroll.
                if (denseFirstScreen && MediaComparisonStrip.Visibility == Visibility.Collapsed)
                    MediaGrid.MinHeight = 200d;
                else
                    MediaGrid.MinHeight = 154d;
                var galleryMinHeight = MediaGrid.MinHeight;

                // Match the demo: the media table and its inspector share the main
                // work area on wide hosts; on compact hosts the inspector is a drawer
                // behind the compact details button instead of consuming the list row.
                // The normal Playnite workspace is narrower than the complete
                // window because of the sidebar. Keep the Demo's grid and inspector
                // side by side until the compact breakpoint instead of hiding the
                // inspector at ordinary 1040 DIP layouts.
                var wasWideDetailLayout = detailBreakpoint.IsInitialized && !detailBreakpoint.IsCompact;
                // Keep the shared hysteresis around the content-space 960 DIP breakpoint.
                var stack = detailBreakpoint.Evaluate(width + ResponsiveLayoutCoordinator.DetailCompactThreshold - 960d);
                // The current-game batch summary and three actions wrap in compact
                // workspaces below 700 DIP; restore authored margins once they fit.
                mediaCurrentBatchActionRowGap.SetRowGap(width < 700d
                    ? ResponsiveLayoutCoordinator.CompactActionRowGap
                    : 0d);
                if (wasWideDetailLayout && stack
                    && MediaGrid.SelectedItem != null
                    && MediaInspectorFrame.IsKeyboardFocusWithin)
                {
                    // Preserve keyboard focus while moving the existing editor into a drawer.
                    mediaInspectorOpen = true;
                }
                if (stack)
                {
                    Grid.SetRow(MediaCompactDetailsButton, 1);
                    Grid.SetColumn(MediaCompactDetailsButton, 1);
                    MediaCompactDetailsButton.HorizontalAlignment = HorizontalAlignment.Right;

                    var hasMediaSelection = MediaGrid.SelectedItem != null;
                    if (hasMediaSelection)
                    {
                        MediaInspectorScrollViewer.Visibility = mediaInspectorOpen
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        MediaCompactDetailsButton.Content = mediaInspectorOpen
                            ? "收起媒体详情 ›"
                            : "查看媒体详情 ›";
                        MediaCompactDetailsButton.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        MediaCompactDetailsButton.Visibility = Visibility.Collapsed;
                        mediaInspectorOpen = false;
                    }
                }
                else
                {
                    Grid.SetRow(MediaCompactDetailsButton, 0);
                    Grid.SetColumn(MediaCompactDetailsButton, 1);
                    MediaCompactDetailsButton.HorizontalAlignment = HorizontalAlignment.Right;

                    MediaCompactDetailsButton.Visibility = Visibility.Collapsed;
                    // A compact layout temporarily collapses the inspector to make room
                    // for the list. When the host grows back to the wide layout, restore
                    // the inspector for the still-selected media item instead of leaving
                    // the right column permanently measured as 0x0.
                    if (MediaGrid.SelectedItem != null)
                        MediaInspectorScrollViewer.Visibility = Visibility.Visible;
                }
                if (MediaGrid.SelectedItem == null)
                    MediaInspectorScrollViewer.Visibility = Visibility.Collapsed;
                var showInspector = MediaInspectorScrollViewer.Visibility == Visibility.Visible;
                MediaInspectorFrame.Visibility = showInspector ? Visibility.Visible : Visibility.Collapsed;
                var drawer = showInspector && stack;
                var drawerWidth = MediaCurrentLayout.TryFindResource("GscMediaCurrentInspectorWidth") is GridLength gl && gl.IsAbsolute
                    ? gl.Value : 400;
                MediaCurrentLayout.ColumnDefinitions[1].Width = new GridLength(showInspector && !stack ? 16 : 0);
                // Keep the 400-DIP preview rail stable and give any extra space to
                // thumbnails, while the compact overlay uses the same width token.
                MediaCurrentLayout.ColumnDefinitions[2].Width = showInspector && !stack
                    ? new GridLength(drawerWidth) : new GridLength(0);
                MediaCurrentLayout.RowDefinitions[1].Height = drawer ? GridLength.Auto : new GridLength(0);
                Grid.SetColumn(MediaInspectorFrame, stack ? 0 : 2);
                Grid.SetColumnSpan(MediaInspectorFrame, stack ? 3 : 1);
                MediaInspectorFrame.HorizontalAlignment = drawer && width >= 680 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
                MediaInspectorFrame.Width = drawer && width >= 680 ? drawerWidth : double.NaN;
                MediaInspectorBack.Visibility = drawer ? Visibility.Visible : Visibility.Collapsed;
                MediaCurrentTableFrame.IsEnabled = !drawer;
                MediaCurrentTableFrame.Visibility = drawer && width < 680 ? Visibility.Hidden : Visibility.Visible;

                // In a short viewport keep both scroll channels finite. The underlying library
                // retains its scroll anchor; the drawer's header and actions never scroll away.
                var shortDrawer = drawer && height <= 600;
                var mediaInspectorHeight = shortDrawer
                    ? Math.Min(220, Math.Max(0, pageViewportHeight * 0.30))
                    : Math.Max(180, pageViewportHeight - 130);
                var mediaInspectorBudget = shortDrawer ? mediaInspectorHeight + 30 : 0;
                var mediaTableViewportHeight = WorkspaceTableViewportPolicy.CalculateTableHeight(
                    pageViewportHeight,
                    galleryMinHeight,
                    mediaTableChromeHeight,
                    mediaInspectorBudget);
                var mediaPageContentHeight = WorkspaceTableViewportPolicy.CalculatePageContentHeight(
                    pageViewportHeight,
                    mediaTableChromeHeight,
                    mediaTableViewportHeight,
                    mediaInspectorBudget);
                MediaGrid.Height = double.NaN;
                MediaGrid.MaxHeight = double.PositiveInfinity;
                MediaCurrentScrollSurface.Height = mediaPageContentHeight;
                MediaCurrentLayout.Height = mediaPageContentHeight;
                MediaInspectorFrame.MaxHeight = showInspector && stack
                    ? Math.Max(280, pageViewportHeight)
                    : double.PositiveInfinity;
                MediaInspectorScrollViewer.MaxHeight = showInspector && stack
                    ? Math.Max(0, mediaInspectorHeight)
                    : double.PositiveInfinity;
                mediaFramesShareViewport = showInspector && !stack;
                mediaCurrentFooterStacked = stack;
                ApplyMediaCurrentFooterLayout();
                minimumReadableMediaFrameHeight = mediaTableChromeHeight + galleryMinHeight;
                ApplyMediaSideBySideFrameBounds();
                MediaPreviewPanel.Margin = new Thickness(0, 14, 0, 14);
            }
            finally
            {
                isApplyingLayout = false;
            }
        }

        private void ApplyMediaMetricDensity(bool dense)
        {
            foreach (var metric in MediaSummaryMetrics.Children.OfType<StackPanel>())
            {
                if (metric.Children.Count != 3 || metric.Children[0] is not TextBlock value
                    || metric.Children[1] is not TextBlock caption || metric.Children[2] is not TextBlock compactCaption)
                    continue;
                metric.Orientation = dense ? Orientation.Horizontal : Orientation.Vertical;
                metric.Margin = dense ? new Thickness(6, 0, 6, 0) : new Thickness(14, 2, 14, 0);
                metric.VerticalAlignment = dense ? VerticalAlignment.Center : VerticalAlignment.Stretch;
                value.FontSize = dense ? 17d : 26d;
                value.VerticalAlignment = dense ? VerticalAlignment.Center : VerticalAlignment.Stretch;
                caption.Visibility = dense ? Visibility.Collapsed : Visibility.Visible;
                compactCaption.Visibility = dense ? Visibility.Visible : Visibility.Collapsed;

            }
        }

        private double GetMediaInboxReadableGridHeight()
        {
            var headerHeight = MediaInboxGrid.ColumnHeaderHeight;
            if (double.IsNaN(headerHeight) || double.IsInfinity(headerHeight) || headerHeight <= 0)
                headerHeight = ReadDensityMetric("GscTableHeaderHeight", MediaInboxGeometry.DefaultHeaderHeight);

            var rowHeight = FindVisualDescendants(MediaInboxGrid)
                .OfType<DataGridRow>()
                .Where(row => row.Visibility == Visibility.Visible && row.ActualHeight > 0)
                .Select(row => row.ActualHeight)
                .FirstOrDefault();
            if (rowHeight <= 0)
                rowHeight = ReadDensityMetric("GscTableRowHeight", MediaInboxGeometry.DefaultRowHeight);

            var horizontalScrollBarHeight = FindVisualDescendants(MediaInboxGrid)
                .OfType<ScrollBar>()
                .Where(scrollBar => scrollBar.Orientation == Orientation.Horizontal
                    && scrollBar.Visibility == Visibility.Visible
                    && scrollBar.ActualHeight > 0)
                .Select(scrollBar => scrollBar.ActualHeight)
                .FirstOrDefault();
            if (horizontalScrollBarHeight <= 0
                && MediaInboxGrid.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled)
            {
                // Auto scrollbars are created after the first arrange. Reserve the
                // system metric on the first pass so a narrow table cannot briefly
                // surrender its fourth row before the scrollbar is realized.
                horizontalScrollBarHeight = SystemParameters.HorizontalScrollBarHeight;
                if (horizontalScrollBarHeight <= 0)
                    horizontalScrollBarHeight = MediaInboxGeometry.DefaultHorizontalScrollBarHeight;
            }

            return MediaInboxGeometry.CalculateReadableGridHeight(
                headerHeight,
                rowHeight,
                horizontalScrollBarHeight);
        }

        private double ReadDensityMetric(string key, double fallback)
        {
            var value = TryFindResource(key);
            if (value == null) return fallback;
            try
            {
                var metric = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
                return double.IsNaN(metric) || double.IsInfinity(metric) || metric <= 0 ? fallback : metric;
            }
            catch (InvalidCastException)
            {
                return fallback;
            }
            catch (FormatException)
            {
                return fallback;
            }
        }

        private void OnMediaSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!restoringSelection && !selectionRestoreQueued)
                UpdateSelectionDelta(selectedMediaIds, e);
            UpdateMediaSelectionSummary();
            if (!MediaInspectorFrame.IsKeyboardFocusWithin || MediaGrid.SelectedItem == null)
                mediaInspectorOpen = false;
            ResetSelectedVideoPreview();
            QueueSelectedMediaIntoView();
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
            QueueMediaSelectionTransition();
        }

        private void QueueMediaSelectionTransition()
        {
            if (mediaSelectionTransitionQueued || !IsLoaded)
                return;

            mediaSelectionTransitionQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
            {
                mediaSelectionTransitionQueued = false;
                if (mediaSelectionRing != null) GscMotion.Normalize(mediaSelectionRing);
                mediaSelectionRing = null;
                if (!IsLoaded || MediaGrid.SelectedIndex < 0 ||
                    MediaGrid.ItemContainerGenerator.ContainerFromIndex(MediaGrid.SelectedIndex) is not ListBoxItem row ||
                    !row.IsLoaded || VisualTreeHelper.GetChildrenCount(row) == 0 ||
                    row.Template?.FindName("MediaSelection", row) is not FrameworkElement ring) return;
                mediaSelectionRing = ring;
                Reveal(ring, GscMotion.Selection);
            }));
        }

        private void UpdateMediaSelectionSummary()
        {
            if (MediaGrid == null || MediaCurrentBatchSelectionSummary == null)
                return;

            var visibleCount = MediaGrid.SelectedItems.Count;
            var totalCount = selectedMediaIds.Count;
            var hiddenCount = Math.Max(0, totalCount - visibleCount);
            var resultCount = MediaGrid.Items.Count;
            MediaCurrentBatchSelectionSummary.Text = totalCount == 0
                ? $"当前结果 {resultCount} 项 · 未选择媒体 · Ctrl / Shift 多选"
                : hiddenCount > 0
                    ? $"已选 {totalCount} 项 · 当前结果 {resultCount} 项 · 当前窗口 {visibleCount} 项可操作 · 另 {hiddenCount} 项暂不可见"
                    : $"已选 {totalCount} 项 · 当前结果 {resultCount} 项 · 可批量处理";
        }

        private void QueueSelectedMediaIntoView()
        {
            if (!IsLoaded || MediaGrid == null)
                return;

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                var selected = attachedViewModel?.SelectedMedia;
                if (selected == null || MediaGrid.Items.IndexOf(selected) < 0)
                    return;

                MediaGrid.ScrollIntoView(selected);
                MediaGrid.UpdateLayout();
                (MediaGrid.ItemContainerGenerator.ContainerFromItem(selected) as FrameworkElement)?.BringIntoView();
            }));
        }

        private void ResetSelectedVideoPreview()
        {
            if (MediaSelectedVideoFallback == null)
                return;

            MediaSelectedVideoFallback.Visibility = Visibility.Collapsed;
            MediaSelectedVideo?.ClearValue(UIElement.VisibilityProperty);
            var selected = attachedViewModel?.SelectedMedia;
            if (selected?.Kind != MediaKind.VideoClip)
                return;

            var path = selected.ArchivePath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || !IsSupportedVideoPath(path))
            {
                MediaSelectedVideoFallback.Visibility = Visibility.Visible;
                if (MediaSelectedVideo != null)
                    MediaSelectedVideo.Visibility = Visibility.Collapsed;
            }
        }

        private void OnSelectedMediaVideoFailed(object sender, ExceptionRoutedEventArgs e)
        {
            MediaSelectedVideo.Visibility = Visibility.Collapsed;
            MediaSelectedVideoFallback.Visibility = Visibility.Visible;
        }

        private static bool IsSupportedVideoPath(string path)
        {
            var extension = Path.GetExtension(path);
            return string.Equals(extension, ".mp4", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".m4v", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".wmv", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".avi", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".mov", StringComparison.OrdinalIgnoreCase);
        }

        private void OnReloadMediaWindowClick(object sender, RoutedEventArgs e)
        {
            pendingMediaAnchor = null;
            HideAnchorNotice(isInbox: false);
        }

        private void OnReloadMediaInboxClick(object sender, RoutedEventArgs e)
        {
            pendingInboxAnchor = null;
            pendingInboxAnchorMode = null;
            HideAnchorNotice(isInbox: true);
        }

        private HashSet<string> GetInboxSelectionSet(string? mode = null)
        {
            var key = mode ?? attachedViewModel?.MediaInboxMode ?? "待归类";
            if (!selectedInboxIdsByMode.TryGetValue(key, out var selection))
            {
                selection = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                selectedInboxIdsByMode[key] = selection;
            }
            return selection;
        }

        private static void UpdateSelectionDelta(HashSet<string> selection, SelectionChangedEventArgs args)
        {
            foreach (var item in args.RemovedItems)
            {
                var id = GetMediaId(item);
                if (!string.IsNullOrWhiteSpace(id)) selection.Remove(id!);
            }
            foreach (var item in args.AddedItems)
            {
                var id = GetMediaId(item);
                if (!string.IsNullOrWhiteSpace(id)) selection.Add(id!);
            }
        }

        private static void CaptureSelection(System.Collections.IList selectedItems, HashSet<string> selection)
        {
            selection.Clear();
            foreach (var item in selectedItems)
            {
                var id = GetMediaId(item);
                if (!string.IsNullOrWhiteSpace(id)) selection.Add(id!);
            }
        }

        private void QueueRestore(ItemsControl itemsControl, ScrollAnchor anchor, HashSet<string> selection, bool isInbox, string? mode, long generation)
        {
            MarkAnchorDiagnostic(itemsControl, $"queued:id={anchor.ItemId}:generation={generation}");
            Dispatcher.BeginInvoke(
                DispatcherPriority.Loaded,
                new Action(() => RestoreAnchor(itemsControl, anchor, selection, isInbox, mode, generation, 0)));
        }

        private void RestoreAnchor(
            ItemsControl itemsControl,
            ScrollAnchor anchor,
            HashSet<string> selection,
            bool isInbox,
            string? mode,
            long generation,
            int attempt)
        {
            if (!IsCurrentAnchorRestore(generation, isInbox, mode))
            {
                MarkAnchorDiagnostic(itemsControl, $"skipped:stale-generation={generation}");
                return;
            }

            RestoreSelection(itemsControl, selection);
            var itemIndex = FindItemIndex(itemsControl, anchor.ItemId);
            if (itemIndex < 0)
            {
                MarkAnchorDiagnostic(itemsControl, $"failed:item-not-found:id={anchor.ItemId}");
                ShowAnchorNotice(isInbox, selection.Count);
                return;
            }

            var viewer = FindScrollViewer(itemsControl);
            if (viewer == null)
            {
                MarkAnchorDiagnostic(itemsControl, $"retry:scrollviewer-missing:attempt={attempt}");
                RetryRestore(itemsControl, anchor, selection, isInbox, mode, generation, attempt);
                return;
            }

            MarkAnchorDiagnostic(itemsControl, $"executing:{anchor.Mode}:attempt={attempt}:reason=collection-refresh");
            if (itemsControl is DataGrid dataGrid)
                dataGrid.ScrollIntoView(itemsControl.Items[itemIndex]);
            else if (itemsControl is ListBox listBox)
                listBox.ScrollIntoView(itemsControl.Items[itemIndex]);
            itemsControl.UpdateLayout();

            var container = itemsControl.ItemContainerGenerator.ContainerFromIndex(itemIndex) as FrameworkElement;
            if (container == null)
            {
                MarkAnchorDiagnostic(itemsControl, $"retry:container-missing:attempt={attempt}");
                RetryRestore(itemsControl, anchor, selection, isInbox, mode, generation, attempt);
                return;
            }

            if (anchor.Mode == ScrollAnchorMode.LogicalItems)
            {
                // This branch is only entered when the actual visual tree contains a
                // VirtualizingStackPanel and ScrollUnit=Item. CanContentScroll by itself
                // is not proof that VerticalOffset is an item index.
                var remainder = anchor.LogicalOffset - anchor.ItemIndex;
                viewer.ScrollToVerticalOffset(itemIndex + Math.Max(0, remainder));
            }
            else
            {
                // Wrap panels and pixel-based ScrollInfo use DIP geometry. Keep the row at
                // the captured position relative to the real content presenter, rather
                // than comparing its Y coordinate with a logical ViewportHeight.
                var currentTop = GetRelativeTop(container, viewer);
                viewer.ScrollToVerticalOffset(viewer.VerticalOffset + currentTop - anchor.RelativeTop);
            }

            HideAnchorNotice(isInbox);
            MarkAnchorDiagnostic(itemsControl, $"completed:{anchor.Mode}:reason=collection-refresh");
            selectionRestoreQueued = false;
        }

        private bool IsCurrentAnchorRestore(long generation, bool isInbox, string? mode)
            => IsLoaded
                && generation == anchorRestoreGeneration
                && (!isInbox
                    || attachedViewModel == null
                    || string.Equals(attachedViewModel.MediaInboxMode, mode, StringComparison.Ordinal));

        private void RetryRestore(
            ItemsControl itemsControl,
            ScrollAnchor anchor,
            HashSet<string> selection,
            bool isInbox,
            string? mode,
            long generation,
            int attempt)
        {
            if (attempt >= 4)
            {
                MarkAnchorDiagnostic(itemsControl, $"failed:retry-exhausted:{anchor.Mode}");
                ShowAnchorNotice(isInbox, selection.Count);
                return;
            }

            Dispatcher.BeginInvoke(
                DispatcherPriority.ContextIdle,
                new Action(() => RestoreAnchor(itemsControl, anchor, selection, isInbox, mode, generation, attempt + 1)));
        }

        private void MarkAnchorDiagnostic(ItemsControl itemsControl, string state)
        {
            anchorDiagnostic = string.IsNullOrWhiteSpace(state) ? "unknown" : state;
            if (itemsControl is DataGrid dataGrid)
                DataGridScrollDiagnostics.MarkTrigger(dataGrid, "锚点恢复:" + anchorDiagnostic);
        }

        private void RestoreSelection(ItemsControl itemsControl, HashSet<string> selection)
        {
            restoringSelection = true;
            try
            {
                var selectedItems = GetSelectedItems(itemsControl);
                selectedItems.Clear();
                foreach (var item in itemsControl.Items.Cast<object>())
                {
                    if (selection.Contains(GetMediaId(item) ?? string.Empty))
                        selectedItems.Add(item);
                }
            }
            finally
            {
                restoringSelection = false;
            }
        }

        private static System.Collections.IList GetSelectedItems(ItemsControl itemsControl)
            => itemsControl switch
            {
                DataGrid dataGrid => dataGrid.SelectedItems,
                ListBox listBox => listBox.SelectedItems,
                _ => throw new NotSupportedException($"不支持的多选控件：{itemsControl.GetType().Name}")
            };

        private void ShowAnchorNotice(bool isInbox, int trackedSelectionCount)
        {
            selectionRestoreQueued = false;
            var notice = isInbox ? MediaInboxWindowAnchorNotice : MediaWindowAnchorNotice;
            var button = isInbox ? ReloadMediaInboxButton : ReloadMediaWindowButton;
            var suffix = trackedSelectionCount > 0
                ? $"；已选择 {trackedSelectionCount} 项中仅当前保留项参与操作"
                : string.Empty;
            notice.Text = $"列表窗口已前移，当前位置不可恢复{suffix}";
            notice.Visibility = Visibility.Visible;
            button.Visibility = Visibility.Visible;
        }

        private void HideAnchorNotice(bool isInbox)
        {
            (isInbox ? MediaInboxWindowAnchorNotice : MediaWindowAnchorNotice).Visibility = Visibility.Collapsed;
            (isInbox ? ReloadMediaInboxButton : ReloadMediaWindowButton).Visibility = Visibility.Collapsed;
        }

        private static int FindItemIndex(ItemsControl itemsControl, string itemId)
        {
            for (var index = 0; index < itemsControl.Items.Count; index++)
            {
                if (string.Equals(GetMediaId(itemsControl.Items[index]), itemId, StringComparison.OrdinalIgnoreCase))
                    return index;
            }
            return -1;
        }

        private static ScrollAnchor? CaptureAnchor(ItemsControl itemsControl)
        {
            var viewer = FindScrollViewer(itemsControl);
            if (viewer == null || itemsControl.Items.Count == 0) return null;

            var mode = GetScrollAnchorMode(itemsControl, viewer);
            var viewport = GetContentViewport(viewer);
            if (viewport.IsEmpty || viewport.Height <= 0)
                return null;

            var firstIndex = -1;
            var firstTop = double.MaxValue;
            for (var index = 0; index < itemsControl.Items.Count; index++)
            {
                if (itemsControl.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement container)
                    continue;
                var top = GetRelativeTop(container, viewer);
                var bottom = top + Math.Max(1, container.ActualHeight);
                if (bottom <= viewport.Top || top >= viewport.Bottom)
                    continue;
                if (top < firstTop)
                {
                    firstTop = top;
                    firstIndex = index;
                }
            }

            if (firstIndex < 0)
                return null;

            var itemId = GetMediaId(itemsControl.Items[firstIndex]);
            return string.IsNullOrWhiteSpace(itemId)
                ? null
                : new ScrollAnchor(itemId!, firstIndex, firstTop, viewer.VerticalOffset, mode);
        }

        private static ScrollAnchorMode GetScrollAnchorMode(ItemsControl itemsControl, ScrollViewer viewer)
        {
            if (FindDescendant<VirtualizingWrapPanel>(itemsControl) != null)
                return ScrollAnchorMode.Pixels;

            var scrollUnit = VirtualizingPanel.GetScrollUnit(itemsControl);
            var hasVirtualizingStackPanel = FindVisualDescendants(viewer)
                .OfType<VirtualizingStackPanel>()
                .Any();
            var canContentScroll = ScrollViewer.GetCanContentScroll(itemsControl) && viewer.CanContentScroll;
            return canContentScroll && scrollUnit == ScrollUnit.Item && hasVirtualizingStackPanel
                ? ScrollAnchorMode.LogicalItems
                : ScrollAnchorMode.Pixels;
        }

        private static Rect GetContentViewport(ScrollViewer viewer)
        {
            var presenter = FindDescendant<ScrollContentPresenter>(viewer);
            if (presenter != null)
            {
                var rect = presenter.TransformToAncestor(viewer).TransformBounds(
                    new Rect(0, 0, presenter.ActualWidth, presenter.ActualHeight));
                if (!rect.IsEmpty && rect.Width > 0 && rect.Height > 0)
                    return rect;
            }

            return new Rect(0, 0, viewer.ViewportWidth, viewer.ViewportHeight);
        }

        private static double GetRelativeTop(FrameworkElement element, Visual ancestor)
            => element.TransformToAncestor(ancestor).Transform(new Point(0, 0)).Y;

        private static string? GetMediaId(object? item) => (item as MediaItemDto)?.MediaId;

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                if (child is T match) return match;
                var nested = FindDescendant<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private static ScrollViewer? FindScrollViewer(ItemsControl itemsControl)
            => FindVisualDescendants(itemsControl)
                .OfType<ScrollViewer>()
                .OrderByDescending(viewer => FindDescendant<DataGridRowsPresenter>(viewer) != null)
                .ThenByDescending(viewer => viewer.ViewportHeight)
                .ThenByDescending(viewer => viewer.ViewportWidth)
                .FirstOrDefault();

        private static IEnumerable<DependencyObject> FindVisualDescendants(DependencyObject root)
        {
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                yield return child;
                foreach (var nested in FindVisualDescendants(child))
                    yield return nested;
            }
        }

        private enum ScrollAnchorMode
        {
            Pixels,
            LogicalItems
        }

        private sealed class ScrollAnchor
        {
            public ScrollAnchor(string itemId, int itemIndex, double relativeTop, double logicalOffset)
                : this(itemId, itemIndex, relativeTop, logicalOffset, ScrollAnchorMode.Pixels)
            {
            }

            public ScrollAnchor(string itemId, int itemIndex, double relativeTop, double logicalOffset, ScrollAnchorMode mode)
            {
                ItemId = itemId;
                ItemIndex = itemIndex;
                RelativeTop = relativeTop;
                LogicalOffset = logicalOffset;
                Mode = mode;
            }

            public string ItemId { get; }
            public int ItemIndex { get; }
            public double RelativeTop { get; }
            public double LogicalOffset { get; }
            public ScrollAnchorMode Mode { get; }
        }

        private void OnMediaCompactDetailsClick(object sender, RoutedEventArgs e)
        {
             if (MediaGrid.SelectedItem == null) return;
             mediaInspectorOpen = !mediaInspectorOpen;
             ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth, responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            if (mediaInspectorOpen)
                FocusElement(MediaInspectorScrollViewer);
            else
                FocusSelectedMediaRow();
        }

        private void OnMediaInboxCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (MediaInboxGrid.SelectedItem == null) return;
            mediaInboxInspectorOpen = !mediaInboxInspectorOpen;
            ApplyResponsiveLayout(
                responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusElement(mediaInboxInspectorOpen ? MediaInboxInspectorScrollViewer : MediaInboxCompactDetailsButton);
        }

        private void OnMediaInspectorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !mediaInspectorOpen)
                return;

            mediaInspectorOpen = false;
             ApplyResponsiveLayout(
                 responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                 responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusSelectedMediaRow();
             e.Handled = true;
         }

        private void FocusSelectedMediaRow()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                var selected = attachedViewModel?.SelectedMedia;
                if (selected == null || MediaGrid.Items.IndexOf(selected) < 0)
                    return;

                MediaGrid.ScrollIntoView(selected);
                MediaGrid.UpdateLayout();
                if (MediaGrid.ItemContainerGenerator.ContainerFromItem(selected) is UIElement row)
                    FocusElement(row);
            }));
        }

        private void OnMediaInboxInspectorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            if (inboxSuggestionOpen)
            {
                inboxSuggestionOpen = mediaInboxInspectorOpen = false;
                GscMotion.Normalize(MediaInboxSuggestionCard);
                ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
                FocusElement(MediaInboxPreviewSuggestionsButton);
                e.Handled = true;
                return;
            }

            var closedHistory = false;
            if (mediaInboxHistoryOpen)
            {
                mediaInboxHistoryOpen = false;
                closedHistory = true;
            }
            else if (mediaInboxInspectorOpen)
                mediaInboxInspectorOpen = false;
            else
                return;

            ApplyResponsiveLayout(
                responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusElement(closedHistory ? MediaInboxHistoryButton : MediaInboxCompactDetailsButton);
            e.Handled = true;
        }

        private void OnMediaInboxFooterAccessClick(object sender, RoutedEventArgs e)
        {
            // Navigate to the real actions rather than proxying (or invoking) commands.
            // A partial failure goes straight to the existing failed-only retry control.
            UIElement target = MediaInboxHistoryButton;
            if (MediaInboxFailureBand.IsVisible)
                target = MediaInboxRetryFailedButton.IsEnabled ? (UIElement)MediaInboxRetryFailedButton : MediaInboxFailureBand;
            else if (MediaInboxRestoreIgnoredButton.IsVisible && MediaInboxRestoreIgnoredButton.IsEnabled)
                target = MediaInboxRestoreIgnoredButton;
            else if (MediaInboxPreviewSuggestionsButton.IsVisible && MediaInboxPreviewSuggestionsButton.IsEnabled)
                target = MediaInboxPreviewSuggestionsButton;

            if (target is FrameworkElement action && action.IsVisible)
            {
                action.BringIntoView();
                FocusElement(action);
            }
            e.Handled = true;
        }

        private void OnMediaInboxHistoryClick(object sender, RoutedEventArgs e)
        {
            inboxSuggestionOpen = false;
            mediaInboxHistoryOpen = !mediaInboxHistoryOpen;
            ApplyResponsiveLayout(
                responsiveWidth > 0 ? responsiveWidth : ActualWidth,
                responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusElement(mediaInboxHistoryOpen ? MediaInboxInspectorScrollViewer : MediaInboxHistoryButton);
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
