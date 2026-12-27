using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.Views
{
    public partial class DashboardView : UserControl
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly GameSaveCenterPlugin plugin;
        private readonly DispatcherTimer refreshTimer;
        private readonly Func<bool>? motionEnabledOverrideForBehaviorTest;
        private readonly Dictionary<Border, DispatcherTimer> toastTimers = new Dictionary<Border, DispatcherTimer>();
        private readonly Dictionary<Border, int> toastReflowGenerations = new Dictionary<Border, int>();
        private DashboardViewModel viewModel;
        private bool hasPlayedEntrance;
        private bool taskDetailTransitionQueued;
        private bool viewModelSubscribed;
        private bool visualSettingsSubscribed;
        private bool systemParametersSubscribed;
        private bool uiFeedbackSubscribed;
        private UiConfirmationEventArgs? activeConfirmation;
        private UiChoiceEventArgs? activeChoice;
        private bool dialogShowsResult;
        private bool choiceDialog;
        private readonly DialogLifecycleStateMachine dialogLifecycle = new DialogLifecycleStateMachine();
        private readonly DialogOverlayMotion dialogMotion;
        private string activeDialogDetailMessage = string.Empty;
        private UIElement? dialogReturnFocus;
        private bool responsiveLayoutPending;
        private bool compactGameBrowserOpen;
        private Size pendingResponsiveSize;
        private AdaptiveThemePalette? activePalette;
        private PlayniteThemeResourceWatcher? hostThemeWatcher;
        private bool activeGlassEnabled;

        public DashboardView(GameSaveCenterPlugin plugin)
            : this(plugin, null, false)
        {
        }

        internal DashboardView(
            GameSaveCenterPlugin plugin,
            Func<bool>? motionEnabledOverrideForBehaviorTest,
            bool useMinimalDialogBehaviorFixture)
        {
            this.plugin = plugin;
            this.motionEnabledOverrideForBehaviorTest = motionEnabledOverrideForBehaviorTest;
            refreshTimer = new DispatcherTimer(DispatcherPriority.Background);

            // Focus behavior tests exercise the production dialog handlers without
            // constructing a Playnite service graph or subscribing to host lifecycle events.
            if (useMinimalDialogBehaviorFixture)
            {
                InitializeDialogBehaviorFixture();
                dialogMotion = new DialogOverlayMotion(DialogOverlay, DialogCard);
                viewModel = null!;
                return;
            }

            InitializeComponent();
            dialogMotion = new DialogOverlayMotion(DialogOverlay, DialogCard);
            viewModel = new DashboardViewModel(plugin);
            ProductionShellView.InitializeWorkspaceAppearance = InitializeWorkspaceAppearance;
            DataContext = viewModel;
            ProductionShellView.FocusWorkspaceSearchRequested = FocusWorkspaceSearch;
            ProductionShellView.MotionEnabledProvider = () => MotionEnabled;
            ProductionShellView.SidebarCollapsedProvider = () => plugin.Settings.SidebarCollapsed;
            ProductionShellView.SidebarCollapsedChanged = value =>
            {
                if (plugin.Settings.SidebarCollapsed == value) return;
                plugin.Settings.SidebarCollapsed = value;
                plugin.SavePluginSettings(plugin.Settings);
            };
            ProductionShellView.CommandDirectoryPreferencesProvider = () =>
                new CommandDirectoryPreferenceSnapshot(
                    plugin.Settings.PinnedCommandIds,
                    plugin.Settings.RecentCommandIds);
            ProductionShellView.CommandDirectoryPreferencesSaver = preferences =>
            {
                var previousPinned = plugin.Settings.PinnedCommandIds.ToList();
                var previousRecent = plugin.Settings.RecentCommandIds.ToList();
                try
                {
                    plugin.Settings.PinnedCommandIds = preferences.PinnedCommandIds.ToList();
                    plugin.Settings.RecentCommandIds = preferences.RecentCommandIds.ToList();
                    plugin.SavePluginSettings(plugin.Settings);
                    return true;
                }
                catch (Exception ex)
                {
                    plugin.Settings.PinnedCommandIds = previousPinned;
                    plugin.Settings.RecentCommandIds = previousRecent;
                    Logger.Error(ex, "GameSaveCenter could not save command directory preferences.");
                    return false;
                }
            };
            ProductionShellView.SettingsRequested = () => plugin.PlayniteApi.MainView.OpenPluginSettings(plugin.Id);
            ProductionShellView.Attach(viewModel);

            refreshTimer.Tick += OnRefreshTimerTick;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsVisibleChanged += OnIsVisibleChanged;
            SizeChanged += OnSizeChanged;
            PreviewKeyDown += OnPreviewKeyDown;
        }

        private void InitializeDialogBehaviorFixture()
        {
            var root = new Grid();
            NameScope.SetNameScope(this, new NameScope());

            DialogOverlay = new Grid
            {
                Visibility = Visibility.Collapsed,
                Background = Brushes.Transparent
            };
            FocusManager.SetIsFocusScope(DialogOverlay, true);
            KeyboardNavigation.SetTabNavigation(DialogOverlay, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(DialogOverlay, KeyboardNavigationMode.Contained);

            DialogTitleText = new TextBlock();
            DialogMessageText = new TextBlock();
            DialogMessageScroll = new ScrollViewer { Content = DialogMessageText, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DialogRestoreFileList = new Expander();
            DialogRestoreDetailsPanel = new ScrollViewer { Content = DialogRestoreFileList, Visibility = Visibility.Collapsed };
            DialogCopyButton = new Button { Content = "复制详情", Visibility = Visibility.Collapsed };
            DialogNeverButton = new Button { Content = "不再提醒", Visibility = Visibility.Collapsed };
            DialogLaterButton = new Button { Content = "以后再说", Visibility = Visibility.Collapsed };
            DialogCancelButton = new Button { Content = "取消" };
            DialogConfirmButton = new Button { Content = "确认" };
            DialogCard = new Border
            {
                Width = 420,
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(DialogCopyButton);
            buttons.Children.Add(DialogNeverButton);
            buttons.Children.Add(DialogLaterButton);
            buttons.Children.Add(DialogCancelButton);
            buttons.Children.Add(DialogConfirmButton);

            var content = new StackPanel();
            content.Children.Add(DialogTitleText);
            content.Children.Add(DialogMessageScroll);
            content.Children.Add(DialogRestoreDetailsPanel);
            content.Children.Add(buttons);
            DialogCard.Child = content;
            DialogOverlay.Children.Add(DialogCard);
            root.Children.Add(DialogOverlay);
            Content = root;

            DialogCopyButton.Click += OnDialogCopyClick;
            DialogNeverButton.Click += OnDialogNeverClick;
            DialogLaterButton.Click += OnDialogLaterClick;
            DialogCancelButton.Click += OnDialogCancelClick;
            DialogConfirmButton.Click += OnDialogConfirmClick;

            RegisterName(nameof(DialogOverlay), DialogOverlay);
            RegisterName(nameof(DialogCard), DialogCard);
            RegisterName(nameof(DialogTitleText), DialogTitleText);
            RegisterName(nameof(DialogMessageText), DialogMessageText);
            RegisterName(nameof(DialogCopyButton), DialogCopyButton);
            RegisterName(nameof(DialogNeverButton), DialogNeverButton);
            RegisterName(nameof(DialogLaterButton), DialogLaterButton);
            RegisterName(nameof(DialogCancelButton), DialogCancelButton);
            RegisterName(nameof(DialogConfirmButton), DialogConfirmButton);
        }

        private bool MotionEnabled => motionEnabledOverrideForBehaviorTest?.Invoke()
            ?? GscMotion.IsEnabled(plugin.Settings.EnableUiAnimations);

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            hostThemeWatcher ??= new PlayniteThemeResourceWatcher(this, () =>
            {
                if (IsLoaded && plugin.Settings.ThemeMode == GameSaveCenterThemeMode.FollowPlaynite)
                    ApplyAdaptiveTheme();
            });
            SubscribeViewModel();
            if (!visualSettingsSubscribed)
            {
                plugin.VisualSettingsChanged += OnVisualSettingsChanged;
                visualSettingsSubscribed = true;
            }
            if (!systemParametersSubscribed)
            {
                SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
                systemParametersSubscribed = true;
            }
            if (!uiFeedbackSubscribed)
            {
                plugin.UiNotificationRequested += OnUiNotificationRequested;
                plugin.UiConfirmationRequested += OnUiConfirmationRequested;
                plugin.UiChoiceRequested += OnUiChoiceRequested;
                uiFeedbackSubscribed = true;
            }
            var version = typeof(DashboardView).Assembly.GetName().Version;
            SidebarVersionText.Text = version == null ? "开发预览" : "v" + version.ToString(3);
            ApplyAdaptiveTheme();
            UpdateWorkspacePresentation();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            RealHostUiAuditService.TryCaptureDashboard(this);
            refreshTimer.Interval = TimeSpan.FromSeconds(Math.Max(5, Math.Min(300, plugin.Settings.DashboardRefreshSeconds)));
            if (plugin.Settings.EnableDashboardAutoRefresh) refreshTimer.Start();
            viewModel.StartPlayniteGameStartedSubscription();
            viewModel.StartTaskEventSubscription();
            viewModel.SelectCurrentlyRunningGameOnViewActivation();
            viewModel.EnsureSelectedGameBackgroundLoaded();

            if (!hasPlayedEntrance)
            {
                hasPlayedEntrance = true;
                BeginUiSafely(PlayEntranceAnimation, DispatcherPriority.Loaded);
            }
            else
            {
                MainShell.Opacity = 1;
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            hostThemeWatcher?.Dispose();
            hostThemeWatcher = null;
            refreshTimer.Stop();
            viewModel.StopPlayniteGameStartedSubscription();
            viewModel.CancelDeferredUiWork();
            viewModel.StopTaskEventSubscription();
            // For very large libraries the notification feed is a convenience channel, not
            // the source of truth. Stop its hidden long-poll when Playnite detaches this
            // embedded page; reopening the sidebar starts it again after the Worker settles.
            if (plugin.IsLargeLibraryForUi)
                plugin.StopTaskNotificationMonitor();
            UnsubscribeViewModel();
            if (visualSettingsSubscribed)
            {
                plugin.VisualSettingsChanged -= OnVisualSettingsChanged;
                visualSettingsSubscribed = false;
            }
            if (systemParametersSubscribed)
            {
                SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
                systemParametersSubscribed = false;
            }
            if (uiFeedbackSubscribed)
            {
                plugin.UiNotificationRequested -= OnUiNotificationRequested;
                plugin.UiConfirmationRequested -= OnUiConfirmationRequested;
                plugin.UiChoiceRequested -= OnUiChoiceRequested;
                uiFeedbackSubscribed = false;
            }
            activeConfirmation?.Completion.TrySetResult(false);
            activeConfirmation = null;
            activeChoice?.Completion.TrySetResult(ProtectionPromptChoice.Later);
            activeChoice = null;
            dialogLifecycle.ForceClosed();
            dialogReturnFocus = null;
            responsiveLayoutPending = false;
            dialogMotion.ForceClosed();
            NormalizeDashboardMotion();
            ClearToasts();
        }

        internal GameSaveCenterPlugin PluginForAudit => plugin;

        /// <summary>
        /// Explicit capture origin for the real host audit. Sidebar-created dashboards are
        /// EmbeddedPlaynite; the dedicated audit-window fallback marks ControlledAuditWindow.
        /// </summary>
        internal RealHostUiAuditService.AuditHostKind AuditHostKind { get; set; } =
            RealHostUiAuditService.AuditHostKind.EmbeddedPlaynite;

        internal DashboardViewModel ViewModelForAudit => viewModel;

        internal TabControl? DetailsTabControlForAudit => DetailsTabControl;
        internal FrameworkElement SharedGamePickerForAudit => ProductionShellView.GameContextButtonForAudit;

        internal Controls.FeedbackToast ShowHistoryToastForAudit()
        {
            ShowToast("存档中心", "正在检查通知与版本详情按钮的间距。", UiNotificationKind.Information, "", false);
            return (Controls.FeedbackToast)ToastHost.Children[0];
        }

        internal void ApplyWorkspaceForAudit(WorkspaceKind workspace)
        {
            if (viewModel == null)
                return;
            viewModel.CurrentWorkspace = workspace;
            UpdateWorkspacePresentation();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            viewModel.RequestWorkspaceLoad();
        }

        private void SubscribeViewModel()
        {
            if (viewModelSubscribed) return;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.UiNotificationRequested += OnUiNotificationRequested;
            viewModel.AttentionCenterRequested += OnAttentionCenterRequested;
            viewModel.EnvironmentCheckRequested += OnEnvironmentCheckRequested;
            viewModel.GamePickerRequested += OnGamePickerRequested;
            viewModel.GamePicker.PlatformFilterOptions.CollectionChanged += OnGamePickerPlatformOptionsChanged;
            viewModelSubscribed = true;
        }

        private void UnsubscribeViewModel()
        {
            if (!viewModelSubscribed) return;
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.UiNotificationRequested -= OnUiNotificationRequested;
            viewModel.AttentionCenterRequested -= OnAttentionCenterRequested;
            viewModel.EnvironmentCheckRequested -= OnEnvironmentCheckRequested;
            viewModel.GamePickerRequested -= OnGamePickerRequested;
            viewModel.GamePicker.PlatformFilterOptions.CollectionChanged -= OnGamePickerPlatformOptionsChanged;
            viewModelSubscribed = false;
        }

        private void OnGamePickerPlatformOptionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // The production shell owns the visible picker. One post-bind restore is enough;
            // queuing both DataBind and Loaded duplicates selection work during every platform
            // list reset, especially noticeable with a large library.
            BeginUiSafely(RestoreGamePickerFilterDefaults, DispatcherPriority.Loaded);
        }

        private void RestoreGamePickerFilterDefaults()
        {
            if (viewModel?.GamePicker == null)
                return;
            UiFilterSelection.Synchronize(GamePickerStatusComboBox, viewModel.GamePicker.StatusFilter);
            UiFilterSelection.Synchronize(GamePickerPlatformComboBox, viewModel.GamePicker.PlatformFilter);
            UiFilterSelection.Synchronize(GamePickerSortComboBox, viewModel.GamePicker.SortMode);
        }

        private void OnGamePickerFilterDropDownClosed(object sender, EventArgs e)
        {
            if (viewModel?.GamePicker == null || !(sender is ComboBox combo) || !(combo.SelectedItem is string value))
                return;

            // Keep the visible and responsive picker copies from competing through WPF's
            // binding and ItemsSource notifications. Only a closed user dropdown is allowed
            // to update the shared filter state.
            if (ReferenceEquals(combo, GamePickerStatusComboBox))
                viewModel.GamePicker.StatusFilter = value;
            else if (ReferenceEquals(combo, GamePickerPlatformComboBox))
                viewModel.GamePicker.PlatformFilter = value;
            else if (ReferenceEquals(combo, GamePickerSortComboBox))
                viewModel.GamePicker.SortMode = value;
        }

        private void OnEnvironmentCheckRequested(object? sender, EventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded || viewModel.CurrentWorkspace != WorkspaceKind.Maintenance ||
                    viewModel.MaintenanceTabIndex != 0) return;
                UpdateWorkspacePresentation();
                ProductionShellView.GetWorkspaceView<MaintenanceView>(WorkspaceKind.Maintenance)?.ShowEnvironmentCheck();
            }, DispatcherPriority.Loaded);
        }

        private void OnAttentionCenterRequested(object? sender, EventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                UpdateWorkspacePresentation();
                var maintenance = ProductionShellView.GetWorkspaceView<MaintenanceView>(WorkspaceKind.Maintenance);
                if (maintenance == null) return;
                maintenance.FindingsGridElement.ScrollIntoView(viewModel.SelectedFinding);
                maintenance.FindingsGridElement.Focus();
                AnimateElement(ProductionShellView.PageHostForAudit, 10, 0);
            }, DispatcherPriority.Background);
        }

        private void OnGamePickerRequested(object? sender, EventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                ProductionShellView.NavigateTo(WorkspaceKind.Overview);
                ProductionShellView.OpenGamePicker();
                AnimateElement(ProductionShellView.PageHostForAudit, 10, 0);
            }, DispatcherPriority.Background);
        }

        private void OnVisualSettingsChanged(object sender, EventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                viewModel.ApplySelectedGameBackgroundPreference();
                ApplyAdaptiveTheme();
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
                refreshTimer.Interval = TimeSpan.FromSeconds(Math.Max(5, Math.Min(300, plugin.Settings.DashboardRefreshSeconds)));
                if (plugin.Settings.EnableDashboardAutoRefresh) refreshTimer.Start(); else refreshTimer.Stop();
            }, DispatcherPriority.Background);
        }

        private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
        {
            // High contrast, client-area animation and transparency preferences can change
            // while Playnite remains open. Rebuild the local palette without touching the host.
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                ApplyAdaptiveTheme();
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
            }, DispatcherPriority.Background);
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                ApplyAdaptiveTheme();
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
                viewModel.SelectCurrentlyRunningGameOnViewActivation();
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
            => QueueResponsiveLayout(e.NewSize);

        private void QueueResponsiveLayout(Size size)
        {
            pendingResponsiveSize = size;
            if (responsiveLayoutPending) return;
            responsiveLayoutPending = true;
            BeginUiSafely(() =>
            {
                responsiveLayoutPending = false;
                if (!IsLoaded) return;
                ApplyResponsiveLayout(pendingResponsiveSize.Width, pendingResponsiveSize.Height);
            }, DispatcherPriority.Render);
        }

        private void BeginUiSafely(Action action, DispatcherPriority priority)
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            try
            {
                // Dispatcher callbacks are invoked by Playnite's shared UI loop.  An
                // exception escaping one of these callbacks is treated as an extension
                // crash by Playnite, even when the fault is only a stale visual resource or
                // a closing window.  Keep the isolation at the callback boundary rather
                // than relying on every animation/layout helper to remember its own catch.
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try { action(); }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, "GameSaveCenter ignored a deferred Dashboard UI callback failure.");
                    }
                }), priority);
            }
            catch (InvalidOperationException ex)
            {
                Logger.Error(ex, "GameSaveCenter skipped a deferred Dashboard UI callback because the dispatcher is unavailable.");
            }
        }

        private void ApplyResponsiveLayout(double width, double height)
        {
            if (SidebarColumn == null || GameListColumn == null) return;

            // The companion demo starts at 1040x700 DIP. Keep its labeled sidebar and
            // one-row header at that common minimum; switching to the icon shell at 1080
            // made a normal window look like an undersized emergency layout.
            var layout = ResponsiveLayoutCoordinator.Calculate(width, height);
            var mode = layout.Mode;
            viewModel.LayoutMode = mode;

            // The demo shell already provides its complete outer spacing through the
            // 14-DIP Border margin/padding.  A second responsive margin here consumed a
            // surprising amount of the normal 1024/1280-DIP workspace and made the
            // extracted pages look like narrow centred islands. Keep the shell flush with
            // that inner padding at every breakpoint; workspace views own their local gaps.
            ResponsiveShell.Margin = new Thickness(0);
            // The selected-game identity, safety banner and policy controls belong to the
            // shared header/page model now. The workspace host itself must remain a flat
            // PageHost so each extracted page owns its own cards and scroll viewport.
            GameDetailCard.Padding = new Thickness(0);

            // The normal table viewport is intentionally generous, but a 700-DIP host must
            // not turn that token into a hard minimum that pushes the inspector below the
            // window. DynamicResource consumers resize together, while DataGrid keeps its own
            // internal scroll channel for the rows that no longer fit.
            // The table owns its finite star-row viewport.  A global 440–520 DIP minimum
            // makes short pages measure past their card and is what produced the scrollbar
            // leaking outside the frame and blank virtual rows at the bottom.  Keep only a
            // small readability floor; individual workspaces provide their own explicit
            // minimum when they genuinely need one.
            // Workspace DataGrids must be allowed to consume the finite star row.  A
            // permanent 220+ DIP minimum makes the parent TabControl grow past its
            // viewport during a resize; WPF then exposes the parent scroll channel and
            // virtualized rows appear as blank space below the real items.  Keep a small
            // readability floor only when there is enough vertical room, and let the
            // table's own Auto scrollbar handle the rest.
            var tableMinHeight = layout.TableMinHeight;
            var workspaceTableMinHeight = layout.WorkspaceTableMinHeight;
            Resources["GscTableMinHeight"] = tableMinHeight;
            Resources["GscWorkspaceTableMinHeight"] = workspaceTableMinHeight;
            // Keep a finite, generous viewport so each table shows a useful batch of rows
            // without allowing a DataGrid to consume the entire page measure. The outer page
            // ScrollViewer remains responsible for reaching action/inspector sections below it.
            var tableViewportHeight = layout.TableViewportHeight;
            Resources["GscTableViewportHeight"] = tableViewportHeight;
            foreach (var workspaceView in GetLegacyCompatibilityWorkspaceViews())
            {
                workspaceView.Resources["GscTableMinHeight"] = tableMinHeight;
                workspaceView.Resources["GscWorkspaceTableMinHeight"] = workspaceTableMinHeight;
                workspaceView.Resources["GscTableViewportHeight"] = tableViewportHeight;
                workspaceView.Resources["GscListViewportHeight"] = tableViewportHeight;
            }
            Resources["GscListViewportHeight"] = tableViewportHeight;

            var iconSidebar = layout.IsIconSidebar;
            // The game picker is a single global context entry. It is never a permanent
            // third column: all widths use the same top button and the same floating layer.
            // Tasks and maintenance remain global and intentionally have no game picker.
            var gameScopedWorkspace = viewModel.CurrentWorkspace != WorkspaceKind.Tasks
                && viewModel.CurrentWorkspace != WorkspaceKind.Maintenance
                && viewModel.CurrentWorkspace != WorkspaceKind.Notifications;
            var showCompactGameBrowser = gameScopedWorkspace && compactGameBrowserOpen;

            SidebarColumn.Width = new GridLength(layout.SidebarWidth);
            SidebarGutterColumn.Width = new GridLength(layout.SidebarGutterWidth);
            TopChromeSafetyColumn.Width = new GridLength(0);
            defaultToastMargin = new Thickness(0, layout.ToastTopMargin, layout.ToastRightMargin, 0);
            ToastHost.Margin = defaultToastMargin;
            SetSidebarLabelsVisible(!iconSidebar);
            SetToolbarLabelsVisible(layout.IsToolbarLabelsVisible);

            // Header layout is explicit at every breakpoint.  It never relies on wrapping the
            // title and action bar into the same measure slot, which prevents overlap at 125–200% DPI.
            Grid.SetRow(HeaderTitlePanel, 0);
            Grid.SetColumn(HeaderTitlePanel, 0);
            GameSwitcherHost.Visibility = gameScopedWorkspace
                ? Visibility.Visible
                : Visibility.Collapsed;
            var pickerOnTopBar = gameScopedWorkspace && layout.SupportsTopBarPicker;
            HeaderGamePickerColumn.Width = pickerOnTopBar
                ? GridLength.Auto
                : new GridLength(0);
            Grid.SetColumnSpan(HeaderTitlePanel, pickerOnTopBar ? 1 : mode >= LayoutMode.Compact ? 3 : 2);
            Grid.SetRow(GameSwitcherHost, pickerOnTopBar ? 0 : 1);
            Grid.SetColumn(GameSwitcherHost, pickerOnTopBar ? 1 : 0);
            Grid.SetColumnSpan(GameSwitcherHost, pickerOnTopBar ? 1 : 3);
            // The picker lives inside the same bordered header as the title and the
            // contextual actions.  Give it a finite width so its Auto columns cannot
            // measure beyond HeaderSurface at normal and high-DPI window sizes.
            var pickerWidth = layout.PickerWidth;
            GameSwitcherHost.Width = pickerOnTopBar ? pickerWidth : double.NaN;
            GameSwitcherHost.MaxWidth = pickerOnTopBar ? pickerWidth : double.PositiveInfinity;
            GameSwitcherHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            GameSwitcherHost.Margin = pickerOnTopBar
                ? new Thickness(0)
                : new Thickness(0, 8, 0, 0);

            if (mode == LayoutMode.Expanded)
            {
                HeaderCompactActionsRow.Height = new GridLength(0);
                Grid.SetRow(TopActionsScroller, 0);
                Grid.SetColumn(TopActionsScroller, 3);
                Grid.SetColumnSpan(TopActionsScroller, 1);
                TopActionsScroller.HorizontalAlignment = HorizontalAlignment.Right;
                TopActionsScroller.Margin = new Thickness(14, 0, 0, 0);
            }
            else if (mode == LayoutMode.Standard)
            {
                HeaderCompactActionsRow.Height = new GridLength(0);
                Grid.SetRow(TopActionsScroller, 0);
                Grid.SetColumn(TopActionsScroller, 3);
                Grid.SetColumnSpan(TopActionsScroller, 1);
                TopActionsScroller.HorizontalAlignment = HorizontalAlignment.Right;
                TopActionsScroller.Margin = new Thickness(14, 0, 0, 0);
            }
            else
            {
                HeaderCompactActionsRow.Height = GridLength.Auto;
                Grid.SetRow(TopActionsScroller, 2);
                Grid.SetColumn(TopActionsScroller, 0);
                Grid.SetColumnSpan(TopActionsScroller, 3);
                TopActionsScroller.HorizontalAlignment = HorizontalAlignment.Stretch;
                TopActionsScroller.Margin = new Thickness(0, 10, 0, 0);
            }

            // The selected-game context button is the only selector entry at every breakpoint.
            // It opens the same virtualized floating game browser.
            ToggleGameBrowserButton.Visibility = Visibility.Collapsed;

            // The complete game search/filter/sort surface now behaves like the demo handoff:
            // an in-host floating layer clipped by the Playnite page, never a WPF Popup and
            // never a layout row that pushes the current workspace into a different shape.
            var gameBrowserVisibility = showCompactGameBrowser
                ? Visibility.Visible
                : Visibility.Collapsed;
            GameBrowserPanel.Visibility = gameBrowserVisibility;
            GameBrowserScrim.Visibility = gameBrowserVisibility;
            if (gameBrowserVisibility == Visibility.Visible)
            {
                RestoreGamePickerFilterDefaults();
                BeginUiSafely(RestoreGamePickerFilterDefaults, DispatcherPriority.Loaded);
            }
            WorkspaceCompactBrowserRow.Height = new GridLength(0);
            WorkspaceDetailRow.Height = new GridLength(1, GridUnitType.Star);
            WorkspaceGutterColumn.Width = new GridLength(0);
            GameListColumn.Width = new GridLength(1, GridUnitType.Star);
            GameDetailColumn.Width = new GridLength(0);
            Grid.SetRow(GameBrowserPanel, 0);
            Grid.SetRowSpan(GameBrowserPanel, 2);
            Grid.SetColumn(GameBrowserPanel, 0);
            Grid.SetColumnSpan(GameBrowserPanel, 3);
            var workspaceWidth = WorkspaceGrid.ActualWidth > 0
                ? WorkspaceGrid.ActualWidth
                : Math.Max(420d, width - SidebarColumn.ActualWidth - SidebarGutterColumn.ActualWidth - 48d);
            var floatingPickerWidth = Math.Max(420d, Math.Min(720d, workspaceWidth - 28d));
            GameBrowserPanel.Width = layout.IsCompactGameBrowser ? double.NaN : floatingPickerWidth;
            GameBrowserPanel.MaxWidth = floatingPickerWidth;
            GameBrowserPanel.MaxHeight = double.PositiveInfinity;
            GameBrowserPanel.HorizontalAlignment = layout.IsCompactGameBrowser ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
            GameBrowserPanel.Margin = showCompactGameBrowser
                ? (layout.IsCompactGameBrowser ? new Thickness(0) : new Thickness(0, 0, 0, 0))
                : new Thickness(0);
            Grid.SetRow(GameDetailCard, 1);
            Grid.SetRowSpan(GameDetailCard, 1);
            Grid.SetColumn(GameDetailCard, 0);
            Grid.SetColumnSpan(GameDetailCard, 3);
            GameDetailCard.Margin = new Thickness(0);

            // The shell breakpoint is based on the complete Playnite page, but every
            // extracted workspace must make its inspector decision from the width it can
            // actually arrange. Passing the window width here made a 1280-DIP page behave
            // as if the table had 1280 DIP available even though the sidebar, gutter and
            // shell padding had already consumed several hundred DIP. Use the measured tab
            // host when available and a deterministic shell-aware fallback during the first
            // measure pass so the shared * + 14 + 360 layout remains truthful at every DPI.
            var sidebarWidth = SidebarColumn.ActualWidth > 0
                ? SidebarColumn.ActualWidth
                : SidebarColumn.Width.Value;
            var sidebarGutterWidth = SidebarGutterColumn.ActualWidth > 0
                ? SidebarGutterColumn.ActualWidth
                : SidebarGutterColumn.Width.Value;
            var shellHorizontalInset = DashboardDemoShell.Margin.Left
                + DashboardDemoShell.Margin.Right
                + DashboardDemoShell.Padding.Left
                + DashboardDemoShell.Padding.Right;
            var measuredWorkspaceWidth = WorkspaceGrid.ActualWidth > 0
                ? WorkspaceGrid.ActualWidth
                : Math.Max(320d, width - shellHorizontalInset - sidebarWidth - sidebarGutterWidth);
            var workspaceContentWidth = DetailsTabControl.ActualWidth > 0
                ? DetailsTabControl.ActualWidth
                : Math.Max(320d, measuredWorkspaceWidth);

            // Trainers and media have a local pill row below the selected-game header. Keep
            // that breathing room, but reclaim a few DIP in compact windows so the table's
            // star row remains the first thing that scrolls instead of disappearing below the
            // fold.
            var workspaceTopGap = layout.WorkspaceTopGap;
            DetailsTabControl.Margin = viewModel.CurrentWorkspace == WorkspaceKind.Trainers
                || viewModel.CurrentWorkspace == WorkspaceKind.Media
                ? new Thickness(0, workspaceTopGap, 0, 0)
                : new Thickness(0);

            // The page-level workspace ScrollViewer is the overflow channel. Keep the
            // contextual subtitle available at every height instead of silently removing
            // information when a user resizes a window or uses a high-DPI display.
            var comfortableHeight = layout.IsComfortableHeight;
            PageSubtitleText.Visibility = Visibility.Visible;
            PageSubtitleText.Opacity = comfortableHeight ? 1d : 0.92d;
            if (DemoFooter != null)
            {
                // Keep the Demo's footer hierarchy, but do not let its secondary note
                // consume the last few pixels on a short Playnite host.
                DemoFooter.Padding = layout.IsShortFooter ? new Thickness(10, 5, 10, 5) : new Thickness(12, 7, 12, 7);
                DemoFooterHint.Visibility = layout.IsFooterHintVisible ? Visibility.Visible : Visibility.Collapsed;
            }
            if (SelectedGameMetricPanel != null)
            {
                // The extracted workspaces already expose the shared GamePicker context.
                // Do not restore the legacy metric strip here: UpdateWorkspacePresentation
                // intentionally collapses it so the page header does not duplicate the
                // picker and consume the table viewport.
                // The selected-game header lives inside the measured workspace, not the
                // complete Playnite page. Using the shell width here kept five actions on
                // one row after the sidebar had already consumed 200+ DIP, which compressed
                // the identity and metric columns instead of following the Demo's readable
                // context-header rhythm.
                var stackGameHeaderActions = layout.ShouldStackGameHeader(workspaceContentWidth);
                Grid.SetRow(GameHeaderActions, stackGameHeaderActions ? 1 : 0);
                Grid.SetColumn(GameHeaderActions, stackGameHeaderActions ? 0 : 1);
                Grid.SetColumnSpan(GameHeaderActions, stackGameHeaderActions ? 2 : 1);
                GameHeaderActions.HorizontalAlignment = stackGameHeaderActions
                    ? HorizontalAlignment.Left
                    : HorizontalAlignment.Right;
                GameHeaderActions.Margin = stackGameHeaderActions
                    ? new Thickness(54, 8, 0, 0)
                    : new Thickness(16, 0, 0, 0);
            }

            // The visible production PageHost is the only responsive page coordinator.
            // The collapsed Dashboard tree remains as a compatibility surface, but its
            // duplicate page instances must not receive business layout decisions.
            ProductionShellView.ApplyResponsiveLayout(width, height);

            // Responsive behavior now belongs to each extracted workspace view.
            // The safety banner is actionable context, not decorative chrome. Keep it visible
            // for the Saves workspace at every height; its extracted Grid layout keeps the
            // warning and table actions reachable without a page-level scroll channel.
            RestoreSafetyBanner.Visibility = Visibility.Collapsed;
            BackupPolicyPanel.Visibility = Visibility.Collapsed;
        }

        private void SetToolbarLabelsVisible(bool visible)
        {
            if (TopBackupAllLabel == null || TopMediaSyncLabel == null
                || TopTrainerImportLabel == null || TopTrainerCatalogLabel == null
                || TopDiagnosticsLabel == null || ToggleGameBrowserLabel == null) return;

            var labelVisibility = visible ? Visibility.Visible : Visibility.Collapsed;
            TopBackupAllLabel.Visibility = labelVisibility;
            TopMediaSyncLabel.Visibility = labelVisibility;
            TopTrainerImportLabel.Visibility = labelVisibility;
            TopTrainerCatalogLabel.Visibility = labelVisibility;
            TopDiagnosticsLabel.Visibility = labelVisibility;
            ToggleGameBrowserLabel.Visibility = labelVisibility;

            var width = visible ? double.NaN : 44;
            foreach (var button in new[]
            {
                TopBackupAllButton, TopMediaSyncButton,
                TopTrainerImportButton, TopTrainerCatalogButton, TopDiagnosticsButton,
                ToggleGameBrowserButton
            })
            {
                button.Width = width;
                button.Padding = visible ? new Thickness(13, 7, 13, 7) : new Thickness(0);
            }
        }

        private async void OnRefreshTimerTick(object sender, EventArgs e)
        {
            if (viewModel == null) return;
            try
            {
                // DispatcherTimer invokes an async-void event boundary. The view-model normally
                // converts refresh failures into status text, but keep this final boundary
                // guarded so a future refresh path cannot tear down Playnite's Dispatcher.
                await viewModel.RequestBackgroundRefreshAsync();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter background refresh timer failed.");
            }
        }


        private void OnClearTextBoxClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement source) || !(source.Tag is TextBox textBox)) return;
            textBox.Clear();
            textBox.Focus();
            Keyboard.Focus(textBox);
            e.Handled = true;
        }

        private void OnNavigationChecked(object sender, RoutedEventArgs e)
        {
            if (viewModel == null || DetailsTabControl == null) return;
            var item = sender as RadioButton;
            if (item == null || item.Tag == null) return;
            if (!Enum.TryParse(item.Tag.ToString(), out WorkspaceKind workspace)) return;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            viewModel.CurrentWorkspace = workspace;
            UpdateWorkspaceHeader(workspace);
            if (compactGameBrowserOpen)
            {
                compactGameBrowserOpen = false;
                UpdateGameBrowserTooltip();
            }
            UpdateWorkspacePresentation();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            timer.Stop();
            Logger.Debug($"[PERF] WorkspaceSwitch workspace={workspace} layout={timer.ElapsedMilliseconds}ms");
            viewModel.RequestWorkspaceLoad();
            AnimateElement(ProductionShellView.PageHostForAudit, 10, 0);
        }

        private void UpdateWorkspaceHeader(WorkspaceKind workspace)
        {
            switch (workspace)
            {
                case WorkspaceKind.Saves:
                    PageTitleText.Text = "存档中心";
                    PageSubtitleText.Text = "历史版本、路径校验、游戏策略、比较与安全恢复";
                    break;
                case WorkspaceKind.Trainers:
                    PageTitleText.Text = "修改器中心";
                    PageSubtitleText.Text = "本地工具、导入确认、FLiNG 在线目录和下载版本";
                    break;
                case WorkspaceKind.Media:
                    PageTitleText.Text = "媒体中心";
                    PageSubtitleText.Text = "待归类、媒体库、批量操作与来源规则";
                    break;
                case WorkspaceKind.Tasks:
                    PageTitleText.Text = "任务中心";
                    PageSubtitleText.Text = "全局任务、真实阶段、失败详情、取消与安全重试";
                    break;
                case WorkspaceKind.Notifications:
                    PageTitleText.Text = "通知收件箱";
                    PageSubtitleText.Text = "全局提醒、未读状态、级别与时间筛选";
                    break;
                case WorkspaceKind.Maintenance:
                    PageTitleText.Text = "维护中心";
                    PageSubtitleText.Text = "关注项、诊断日志、进程映射、设备恢复与保留预览";
                    break;
                default:
                    PageTitleText.Text = "首页";
                    PageSubtitleText.Text = "今日整体状态、需处理关注项与全局批量操作";
                    break;
            }
        }

        private void UpdateWorkspacePresentation()
        {
            var workspace = viewModel.CurrentWorkspace;
            UpdateWorkspaceHeader(workspace);
            // Keep the visible production PageHost authoritative. The following legacy
            // visibility updates are retained only for old code-behind/audit names.
            ProductionShellView.NavigateTo(workspace);
            // Each workspace is now rendered by its extracted physical view. The shell only
            // coordinates which workspace tab is visible and delegates local layout to it.
            SetVisibility(OverviewWorkspaceTab, workspace == WorkspaceKind.Overview);
            SetVisibility(MediaWorkspaceTab, workspace == WorkspaceKind.Media);
            SetVisibility(TaskWorkspaceTab, workspace == WorkspaceKind.Tasks);
            SetVisibility(MaintenanceWorkspaceTab, workspace == WorkspaceKind.Maintenance);
            SetVisibility(SaveWorkspaceTab, workspace == WorkspaceKind.Saves);
            SetVisibility(TrainerWorkspaceTab, workspace == WorkspaceKind.Trainers);

            var saves = workspace == WorkspaceKind.Saves;
            // Game-scoped pages need breathing room between the selected-game identity and
            // the first module pill. Save pages already have their safety banner in between.
            DetailsTabControl.Margin = workspace == WorkspaceKind.Trainers || workspace == WorkspaceKind.Media
                ? new Thickness(0, 12, 0, 0)
                : new Thickness(0);
            // Game identity is presented once in the shared header. Keeping the legacy
            // selected-game card here creates a second title/metric band above every page.
            SetVisibility(SelectedGameHeader, false);
            SetVisibility(BackupSelectedButton, saves);
            SetVisibility(ValidateButton, saves);
            SetVisibility(DetectPathsButton, saves);
            SetVisibility(PolicyToggleButton, saves);
            // Extracted Media/Trainer workspaces expose their own refresh/import actions.
            // Keeping a second action row under the global picker created the oversized
            // “Bongo Cat · ready” band and pushed the real workspace below the fold.
            SetVisibility(GameHeaderActions, saves);
            // The top GamePicker is the single source of game status and counts. The hero
            // remains for game-scoped workspaces, but do not repeat its health pill and metric
            // tiles directly underneath the picker; those duplicates are what made the second
            // row feel oversized and visually overlap the global context.
            SelectedGameHealthPill.Visibility = Visibility.Collapsed;
            SelectedGameMetricPanel.Visibility = Visibility.Collapsed;
            SetVisibility(RestoreSafetyBanner, false);
            BackupPolicyPanel.Visibility = Visibility.Collapsed;

            SetVisibility(TopRefreshButton, workspace != WorkspaceKind.Trainers && workspace != WorkspaceKind.Maintenance && workspace != WorkspaceKind.Notifications);
            SetVisibility(TopBackupAllButton, saves);
            SetVisibility(TopMediaSyncButton, workspace == WorkspaceKind.Media);
            SetVisibility(TopTrainerImportButton, workspace == WorkspaceKind.Trainers);
            SetVisibility(TopTrainerCatalogButton, workspace == WorkspaceKind.Trainers);
            SetVisibility(TopDiagnosticsButton, workspace == WorkspaceKind.Maintenance);

            TabItem? firstVisible = null;
            foreach (var item in DetailsTabControl.Items)
            {
                var tab = item as TabItem;
                if (tab != null && tab.Visibility == Visibility.Visible)
                {
                    firstVisible = tab;
                    break;
                }
            }
            if (firstVisible != null) DetailsTabControl.SelectedItem = firstVisible;
        }

        private void OnTogglePolicy(object sender, RoutedEventArgs e)
        {
            if (viewModel.CurrentWorkspace != WorkspaceKind.Saves) return;
            BackupPolicyPanel.Visibility = BackupPolicyPanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void SetSidebarLabelsVisible(bool visible)
        {
            var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            SidebarBrandText.Visibility = visibility;
            NavOverviewLabel.Visibility = visibility;
            NavSavesLabel.Visibility = visibility;
            NavTrainersLabel.Visibility = visibility;
            NavMediaLabel.Visibility = visibility;
            NavTasksLabel.Visibility = visibility;
            NavMaintenanceLabel.Visibility = visibility;
            SidebarWorkerStatusText.Visibility = visibility;
            SidebarLudusaviStatusText.Visibility = visibility;
            SidebarWorkerCompactLabel.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
            SidebarLudusaviCompactLabel.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;

            SidebarStatusPanel.HorizontalAlignment = visible ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
            SidebarChrome.Padding = visible ? new Thickness(16) : new Thickness(11);
            SidebarBrandContainer.HorizontalAlignment = visible ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
            SidebarBrandIcon.Width = visible ? 44 : 46;
            SidebarBrandIcon.Height = visible ? 44 : 46;

            var navigationPadding = visible ? new Thickness(13, 10, 13, 10) : new Thickness(0);
            foreach (var item in new[] { NavOverview, NavSaves, NavTrainers, NavMedia, NavTasks, NavMaintenance })
            {
                item.Padding = navigationPadding;
                item.HorizontalAlignment = visible ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
                item.HorizontalContentAlignment = visible ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
                item.Width = visible ? double.NaN : 48;
                item.Height = visible ? double.NaN : 48;
                item.Margin = visible ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 0, 8);
            }

            ConfigureCompactStatusCard(SidebarWorkerStatusCard, SidebarWorkerStatusDot, visible);
            ConfigureCompactStatusCard(SidebarLudusaviStatusCard, SidebarLudusaviStatusDot, visible);
        }

        private static void ConfigureCompactStatusCard(Border card, Border dot, bool expanded)
        {
            card.Width = expanded ? double.NaN : 48;
            card.Height = expanded ? double.NaN : 50;
            card.MinHeight = expanded ? 58 : 50;
            card.Padding = expanded ? new Thickness(12, 10, 12, 10) : new Thickness(0);
            card.HorizontalAlignment = expanded ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;

            if (expanded)
            {
                Grid.SetColumn(dot, 0);
                dot.HorizontalAlignment = HorizontalAlignment.Left;
                dot.VerticalAlignment = VerticalAlignment.Center;
                dot.Margin = new Thickness(0, 0, 9, 0);
            }
            else
            {
                Grid.SetColumn(dot, 1);
                dot.HorizontalAlignment = HorizontalAlignment.Right;
                dot.VerticalAlignment = VerticalAlignment.Top;
                dot.Margin = new Thickness(0, 7, 7, 0);
            }
        }

        private void OnToggleGameBrowserClick(object sender, RoutedEventArgs e)
        {
            if (viewModel == null || viewModel.CurrentWorkspace == WorkspaceKind.Tasks
                || viewModel.CurrentWorkspace == WorkspaceKind.Maintenance
                || viewModel.CurrentWorkspace == WorkspaceKind.Notifications) return;
            if (compactGameBrowserOpen) CloseGameBrowser(); else OpenGameBrowser();
        }

        private void OpenGameBrowser()
        {
            compactGameBrowserOpen = true;
            UpdateGameBrowserTooltip();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            if (MotionEnabled)
                AnimateElement(GameBrowserPanel, 10, 0);
            if (GameSearchTextBox != null)
                BeginUiSafely(() => GameSearchTextBox.Focus(), DispatcherPriority.Background);
        }

        private void CloseGameBrowser()
        {
            if (!compactGameBrowserOpen) return;
            compactGameBrowserOpen = false;
            UpdateGameBrowserTooltip();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
        }

        private void UpdateGameBrowserTooltip()
        {
            var tooltip = compactGameBrowserOpen
                ? "关闭游戏搜索、状态筛选和排序"
                : "打开游戏搜索、状态筛选和排序";
            ToggleGameBrowserButton.ToolTip = tooltip;
            CompactGameSelector.ToolTip = tooltip;
        }

        private void OnCloseGameBrowserClick(object sender, RoutedEventArgs e)
        {
            CloseGameBrowser();
            e.Handled = true;
        }

        private void OnGameBrowserScrimMouseDown(object sender, MouseButtonEventArgs e)
        {
            CloseGameBrowser();
            e.Handled = true;
        }

        private void OnGameSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count > 0 && viewModel != null && e.AddedItems[0] is GamePickerItem pickerItem)
                viewModel.SelectedGame = pickerItem.Game;
        }

        private void OnGamePickerMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!compactGameBrowserOpen || viewModel == null || viewModel.SelectedGame == null) return;
            CloseGameBrowser();
        }

        private void OnGamePickerPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!compactGameBrowserOpen || viewModel == null) return;
            if (e.Key == Key.Escape || (e.Key == Key.Enter && viewModel.SelectedGame != null))
            {
                CloseGameBrowser();
                e.Handled = true;
            }
        }

        private static void SetVisibility(UIElement element, bool visible)
            => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

        private void OnDetailsTabSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(e.Source, DetailsTabControl)) return;
            AnimateElement(DetailsTabControl, 10, 0, GscMotion.MotionDurationKind.Selection);
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // PropertyChanged may originate from the Worker event pipe or another background
            // continuation. Do not read any View state until this View is back on its owner thread.
            if (!Dispatcher.CheckAccess())
            {
                BeginUiSafely(() => OnViewModelPropertyChanged(sender, e), DispatcherPriority.Background);
                return;
            }
            if (!IsLoaded) return;
            if (e.PropertyName == nameof(DashboardViewModel.SelectedGameBackgroundAmbientBrush)
                || e.PropertyName == nameof(DashboardViewModel.HasSelectedGameBackgroundAmbientMaterial))
            {
                ApplySelectedGameGlassResources();
            }
            else if (e.PropertyName == nameof(DashboardViewModel.SelectedGame) && !viewModel.IsBackgroundRefreshing)
            {
                BeginUiSafely(() => AnimateElement(ProductionShellView.PageHostForAudit, 13, 0), DispatcherPriority.Background);
            }
            else if (e.PropertyName == nameof(DashboardViewModel.SelectedTask) && !viewModel.IsBackgroundRefreshing)
            {
                QueueTaskDetailTransition();
            }
            else if (e.PropertyName == nameof(DashboardViewModel.StatusMessage))
            {
                BeginUiSafely(AnimateStatusPill, DispatcherPriority.Background);
            }
        }

        private void QueueTaskDetailTransition()
        {
            if (taskDetailTransitionQueued)
                return;

            taskDetailTransitionQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
            {
                taskDetailTransitionQueued = false;
                if (!IsLoaded || viewModel?.SelectedTask == null)
                    return;

                var task = ProductionShellView.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks);
                if (task == null || task.TaskDetailCardElement.Visibility != Visibility.Visible)
                    return;

                // Resolve the selection at render priority so a burst of row changes paints
                // only the latest bound object; the command bindings update with it in place.
                AnimateElement(task.TaskDetailCardElement, 5, 0, GscMotion.MotionDurationKind.Selection);
            }));
        }

        private void OnNavigationMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
            => AnimateTranslate(sender as FrameworkElement, 3, 0, GscMotion.MotionDurationKind.Fast);

        private void OnNavigationMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
            => AnimateTranslate(sender as FrameworkElement, 0, 0, GscMotion.MotionDurationKind.Fast);

        private void AnimateTranslate(FrameworkElement? element, double x, double y, GscMotion.MotionDurationKind kind)
        {
            try
            {
                if (element == null || !MotionEnabled) return;
                GscMotion.AnimateTranslate(element, x, y, kind);
            }
            catch (Exception ex)
            {
                // Hover feedback is optional. Never let a frozen/shared Freezable or a
                // theme unload turn a harmless mouse event into a Playnite crash.
                Logger.Debug(ex, "GameSaveCenter skipped a translate animation because the visual was unavailable.");
            }
        }

        private void AnimateScale(FrameworkElement? element, double scaleValue, int milliseconds)
        {
            try
            {
                if (element == null || !MotionEnabled) return;
                var scale = GscMotion.GetMutableScaleTransform(element);
                element.RenderTransformOrigin = new Point(0.5, 0.5);
                var easing = GscMotion.CreateEaseOut();
                var scaleXAnimation = new DoubleAnimation(scaleValue, TimeSpan.FromMilliseconds(milliseconds))
                {
                    EasingFunction = easing,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var scaleYAnimation = new DoubleAnimation(scaleValue, TimeSpan.FromMilliseconds(milliseconds))
                {
                    EasingFunction = easing,
                    FillBehavior = FillBehavior.HoldEnd
                };
                scaleYAnimation.Completed += (_, __) =>
                {
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    scale.ScaleX = scaleValue;
                    scale.ScaleY = scaleValue;
                };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnimation);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnimation);
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "GameSaveCenter skipped a scale animation because the visual was unavailable.");
            }
        }

        private void PlayEntranceAnimation()
        {
            if (!MotionEnabled)
            {
                MainShell.Opacity = 1;
                MainShell.RenderTransform = Transform.Identity;
                return;
            }

            GscMotion.AnimateEntrance(MainShell, 12);
        }

        private void AnimateElement(
            FrameworkElement element,
            double offsetX,
            double offsetY,
            GscMotion.MotionDurationKind kind = GscMotion.MotionDurationKind.Transition)
        {
            if (element == null) return;
            if (!MotionEnabled)
            {
                GscMotion.Normalize(element);
                return;
            }

            var duration = GscMotion.GetDuration(element, kind);
            GscMotion.AnimateEntrance(element, offsetX, offsetY, duration, duration);
        }

        private void AnimateStatusPill()
        {
            if (StatusPill == null || !MotionEnabled) return;
            var scale = GscMotion.GetMutableScaleTransform(StatusPill);
            StatusPill.RenderTransformOrigin = new Point(0, 0.5);

            var duration = GscMotion.GetDuration(StatusPill, GscMotion.MotionDurationKind.Normal);
            var easing = GscMotion.CreateEaseOut();
            var fade = new DoubleAnimation(0.58, 1, duration)
            {
                EasingFunction = easing,
                FillBehavior = FillBehavior.HoldEnd
            };
            var scaleXAnimation = new DoubleAnimation(0.985, 1, duration)
            {
                EasingFunction = easing,
                FillBehavior = FillBehavior.HoldEnd
            };
            var scaleYAnimation = new DoubleAnimation(0.985, 1, duration)
            {
                EasingFunction = easing,
                FillBehavior = FillBehavior.HoldEnd
            };
            scaleYAnimation.Completed += (_, __) =>
            {
                StatusPill.BeginAnimation(UIElement.OpacityProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                StatusPill.Opacity = 1;
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            };
            StatusPill.BeginAnimation(UIElement.OpacityProperty, fade);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnimation);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnimation);
        }

        private void OnUiNotificationRequested(object? sender, UiNotificationEventArgs e)
        {
            if (!IsLoaded || !IsVisible) return;
            e.Handled = true;

            if (e.IsCopyFeedback)
            {
                if (Keyboard.FocusedElement is FrameworkElement focused
                    && focused.IsVisible
                    && focused.IsEnabled)
                {
                    ClipboardFeedback.Show(focused, e.Message, e.Kind == UiNotificationKind.Error);
                    return;
                }

                // Programmatic copy commands can have no focused source control. Keep a
                // single fallback toast in that case; ShowToast coalesces copy feedback.
                ShowToast(e.Title, e.Message, e.Kind, e.DetailMessage, true);
                return;
            }

            // Keep notifications in the native page-local toast. WPF-UI's SnackbarPresenter
            // contains deferred Border.CornerRadius resources that are unsafe in Playnite's host
            // layout and must never be allowed to destabilize the extension window.
            ShowToast(e.Title, e.Message, e.Kind, e.DetailMessage, false);
        }

        private void OnUiConfirmationRequested(object? sender, UiConfirmationEventArgs e)
        {
            if (!IsLoaded || !IsVisible) return;
            e.Handled = true;

            if (dialogLifecycle.IsActive)
            {
                // Never stack modal prompts inside Playnite. The caller receives a safe cancellation
                // and can expose the action again after the current decision is complete.
                e.Completion.TrySetResult(false);
                return;
            }

            _ = ShowFrameworkConfirmationAsync(e);
        }

        private void OnUiChoiceRequested(object? sender, UiChoiceEventArgs e)
        {
            if (!IsLoaded || !IsVisible) return;
            e.Handled = true;
            if (dialogLifecycle.IsActive)
            {
                e.Completion.TrySetResult(ProtectionPromptChoice.Later);
                return;
            }
            _ = ShowFrameworkChoiceAsync(e);
        }

        private Task ShowFrameworkConfirmationAsync(UiConfirmationEventArgs request)
        {
            activeConfirmation?.Completion.TrySetResult(false);
            activeConfirmation = request;
            try
            {
                // ContentDialogHost is a Window-wide singleton in WPF-UI. Dashboard and Settings
                // are both embedded in Playnite's shared Window, so use the existing in-plugin
                // modal surface rather than registering a competing WPF-UI host.
                ShowFallbackConfirmation(request);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter embedded confirmation failed.");
                activeConfirmation = null;
                dialogLifecycle.ForceClosed();
                dialogMotion.ForceClosed();
                request.Completion.TrySetResult(false);
            }

            return Task.CompletedTask;
        }

        private Task ShowFrameworkChoiceAsync(UiChoiceEventArgs request)
        {
            activeChoice?.Completion.TrySetResult(ProtectionPromptChoice.Later);
            activeChoice = request;
            try
            {
                ShowFallbackChoice(request);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter embedded choice dialog failed.");
                activeChoice = null;
                dialogLifecycle.ForceClosed();
                dialogMotion.ForceClosed();
                request.Completion.TrySetResult(ProtectionPromptChoice.Later);
            }
            return Task.CompletedTask;
        }

        private void ShowFallbackConfirmation(UiConfirmationEventArgs request)
        {
            activeConfirmation = request;
            choiceDialog = false;
            DialogNeverButton.Visibility = Visibility.Collapsed;
            DialogLaterButton.Visibility = Visibility.Collapsed;
            DialogCopyButton.Visibility = Visibility.Collapsed;
            dialogShowsResult = false;
            activeDialogDetailMessage = string.Empty;
            DialogTitleText.Text = request.Title;
            SetRestoreConfirmationDetails(request.RestoreDetails);
            DialogMessageText.Text = request.Message;
            DialogCancelButton.Content = request.CancelText;
            DialogCancelButton.Visibility = Visibility.Visible;
            DialogConfirmButton.Content = request.ConfirmText;
            DialogConfirmButton.SetResourceReference(Control.BackgroundProperty, request.IsDangerous ? "GscErrorBrush" : "GscAccentBrush");
            DialogConfirmButton.SetResourceReference(Control.BorderBrushProperty, request.IsDangerous ? "GscErrorBrush" : "GscAccentBrush");
            DialogConfirmationPolicy.ApplyConfirmationButtons(DialogConfirmButton, DialogCancelButton, request.IsDangerous);
            AutomationProperties.SetHelpText(
                DialogCancelButton,
                request.IsDangerous ? "安全选项：按 Enter 可取消本次操作。" : "取消本次操作。");
            AutomationProperties.SetHelpText(
                DialogConfirmButton,
                request.IsDangerous ? $"危险操作：{request.ConfirmText}；需主动移到此按钮后按 Enter。" : request.ConfirmText);
            OpenDialog(request.IsDangerous ? DialogCancelButton : DialogConfirmButton);
        }

        private void SetRestoreConfirmationDetails(RestoreConfirmationDetails? details)
        {
            DialogRestoreFileList.IsExpanded = false;
            DialogRestoreDetailsPanel.DataContext = details;
            DialogRestoreDetailsPanel.Visibility = details == null ? Visibility.Collapsed : Visibility.Visible;
            DialogMessageScroll.Visibility = details == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnRestoreComparisonSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is System.Windows.Controls.Primitives.UniformGrid grid && e.WidthChanged)
                grid.Columns = e.NewSize.Width >= 490 ? 3 : 1;
        }

        private void ShowFallbackChoice(UiChoiceEventArgs request)
        {
            activeChoice = request;
            dialogShowsResult = false;
            choiceDialog = true;
            SetRestoreConfirmationDetails(null);
            DialogTitleText.Text = request.Title;
            DialogMessageText.Text = request.Message;
            DialogCancelButton.Visibility = Visibility.Collapsed;
            DialogCopyButton.Visibility = Visibility.Collapsed;
            DialogLaterButton.Content = request.LaterText;
            DialogLaterButton.Visibility = Visibility.Visible;
            DialogNeverButton.Content = request.NeverText;
            DialogNeverButton.Visibility = Visibility.Visible;
            DialogConfirmButton.Content = request.PrimaryText;
            DialogConfirmButton.SetResourceReference(Control.BackgroundProperty, "GscAccentBrush");
            DialogConfirmButton.SetResourceReference(Control.BorderBrushProperty, "GscAccentBrush");
            DialogConfirmationPolicy.ApplyChoiceButtons(DialogConfirmButton, DialogCancelButton);
            OpenDialog(DialogConfirmButton);
        }

        private void ShowResultDialog(string title, string message)
        {
            activeConfirmation?.Completion.TrySetResult(false);
            activeConfirmation = null;
            SetRestoreConfirmationDetails(null);
            dialogShowsResult = true;
            activeDialogDetailMessage = string.IsNullOrWhiteSpace(message) ? "未知错误" : message;
            DialogTitleText.Text = title;
            DialogMessageText.Text = activeDialogDetailMessage;
            DialogCopyButton.Content = "复制详情";
            DialogCancelButton.Visibility = Visibility.Collapsed;
            DialogLaterButton.Visibility = Visibility.Collapsed;
            DialogNeverButton.Visibility = Visibility.Collapsed;
            DialogCopyButton.Visibility = string.IsNullOrWhiteSpace(activeDialogDetailMessage)
                ? Visibility.Collapsed
                : Visibility.Visible;
            DialogConfirmButton.Content = "关闭";
            DialogConfirmButton.SetResourceReference(Control.BackgroundProperty, "GscAccentBrush");
            DialogConfirmButton.SetResourceReference(Control.BorderBrushProperty, "GscAccentBrush");
            DialogConfirmationPolicy.ApplyResultButton(DialogConfirmButton, DialogCancelButton);
            OpenDialog(DialogConfirmButton);
        }

        private void OpenDialog(Control initialFocus)
        {
            if (!dialogLifecycle.TryBeginOpening())
                return;

            var currentFocus = Keyboard.FocusedElement as UIElement;
            dialogReturnFocus = currentFocus != null && !IsDescendantOf(currentFocus, DialogOverlay)
                ? currentFocus
                : null;
            dialogMotion.BeginOpen(MotionEnabled, () => dialogLifecycle.TryMarkOpen());
            BeginUiSafely(() =>
            {
                if (IsLoaded && DialogOverlay.Visibility == Visibility.Visible && !dialogLifecycle.IsClosing)
                    initialFocus.Focus();
            }, DispatcherPriority.Input);
        }

        private void OnDialogCancelClick(object sender, RoutedEventArgs e)
        {
            if (dialogLifecycle.IsClosing) return;
            CompleteDialog(false);
        }

        private async void OnDialogCopyClick(object sender, RoutedEventArgs e)
        {
            var detail = activeDialogDetailMessage;
            if (string.IsNullOrWhiteSpace(detail)) return;

            var copied = await ClipboardRetry.TrySetTextAsync(detail, Clipboard.SetText).ConfigureAwait(true);
            if (string.Equals(activeDialogDetailMessage, detail, StringComparison.Ordinal))
            {
                DialogCopyButton.Content = copied ? "已复制" : "重试复制";
                ClipboardFeedback.Show(
                    DialogCopyButton,
                    copied ? "详情已复制到剪贴板。" : "复制失败：剪贴板暂时被其他程序占用，请稍后重试。",
                    !copied);
            }
        }

        private void OnDialogLaterClick(object sender, RoutedEventArgs e) => CompleteChoice(ProtectionPromptChoice.Later);

        private void OnDialogNeverClick(object sender, RoutedEventArgs e) => CompleteChoice(ProtectionPromptChoice.NeverRemind);

        private void OnDialogConfirmClick(object sender, RoutedEventArgs e)
        {
            if (dialogLifecycle.IsClosing) return;
            if (dialogShowsResult)
            {
                CloseDialog();
                return;
            }
            if (choiceDialog)
            {
                CompleteChoice(ProtectionPromptChoice.EnableRecommended);
                return;
            }
            CompleteDialog(true);
        }

        private void CompleteDialog(bool result)
        {
            if (!dialogLifecycle.TryClaimCompletion())
                return;

            var completion = activeConfirmation?.Completion;
            activeConfirmation = null;
            CloseDialog();
            completion?.TrySetResult(result);
        }

        private void CompleteChoice(ProtectionPromptChoice choice)
        {
            if (!dialogLifecycle.TryClaimCompletion())
                return;

            var completion = activeChoice?.Completion;
            activeChoice = null;
            CloseDialog();
            completion?.TrySetResult(choice);
        }

        private void CloseDialog()
        {
            if (!dialogLifecycle.TryBeginClosing())
                return;

            var returnFocus = dialogReturnFocus;
            dialogReturnFocus = null;
            dialogShowsResult = false;
            choiceDialog = false;
            activeDialogDetailMessage = string.Empty;
            DialogCopyButton.Visibility = Visibility.Collapsed;
            DialogCopyButton.Content = "复制详情";
            dialogMotion.BeginClose(MotionEnabled, () =>
            {
                if (!dialogLifecycle.TryFinishClosing())
                    return;

                if (returnFocus != null)
                {
                    BeginUiSafely(() =>
                    {
                        if (!returnFocus.IsVisible || !returnFocus.IsEnabled || !returnFocus.Focusable)
                            return;
                        returnFocus.Focus();
                        Keyboard.Focus(returnFocus);
                    }, DispatcherPriority.Input);
                }
            });
        }

        private static bool IsDescendantOf(DependencyObject element, DependencyObject ancestor)
        {
            var current = element;
            while (current != null)
            {
                if (ReferenceEquals(current, ancestor)) return true;
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (TryHandleWorkspaceSearchShortcut(
                    e,
                    Keyboard.Modifiers,
                    DialogOverlay.Visibility == Visibility.Visible,
                    ProductionShellView.IsGamePickerOpen,
                    compactGameBrowserOpen,
                    ProductionShellView.FocusWorkspaceSearchCommand))
                return;
            if (e.Key == Key.Escape && compactGameBrowserOpen && DialogOverlay.Visibility != Visibility.Visible)
            {
                CloseGameBrowser();
                e.Handled = true;
                return;
            }
            if (DialogOverlay.Visibility != Visibility.Visible) return;
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (dialogLifecycle.IsClosing) return;
                if (dialogShowsResult) CloseDialog(); else CompleteDialog(false);
            }
        }

        internal static bool TryHandleWorkspaceSearchShortcut(
            KeyEventArgs e,
            ModifierKeys modifiers,
            bool dialogVisible,
            bool gamePickerOpen,
            bool compactGameBrowserOpen,
            ICommand focusWorkspaceSearchCommand)
        {
            if (!SearchShortcutPolicy.ShouldFocusWorkspaceSearch(
                    e.Key,
                    modifiers,
                    dialogVisible,
                    gamePickerOpen,
                    compactGameBrowserOpen))
                return false;

            focusWorkspaceSearchCommand.Execute(null);
            e.Handled = true;
            return true;
        }

        private void FocusWorkspaceSearch()
        {
            if (DataContext is not DashboardViewModel viewModel) return;
            FocusWorkspaceSearchTarget(
                viewModel.CurrentWorkspace,
                workspace => ProductionShellView.GetWorkspaceView(workspace),
                GameSearchTextBox);
        }

        internal static void FocusWorkspaceSearchTarget(
            WorkspaceKind workspace,
            Func<WorkspaceKind, UserControl?> getWorkspaceView,
            TextBox defaultTarget)
        {
            FrameworkElement? target = workspace switch
            {
                WorkspaceKind.Saves => (getWorkspaceView(WorkspaceKind.Saves) as SaveCenterView)?.PrepareHistorySearch(),
                WorkspaceKind.Trainers => getWorkspaceView(WorkspaceKind.Trainers)?.FindName("TrainerSearchTextBox") as FrameworkElement,
                WorkspaceKind.Tasks => getWorkspaceView(WorkspaceKind.Tasks)?.FindName("TaskSearchTextBox") as FrameworkElement,
                WorkspaceKind.Notifications => getWorkspaceView(WorkspaceKind.Notifications)?.FindName("NotificationInboxSearchTextBox") as FrameworkElement,
                WorkspaceKind.Media => getWorkspaceView(WorkspaceKind.Media)?.FindName("MediaSearchTextBox") as FrameworkElement,
                WorkspaceKind.Maintenance => getWorkspaceView(WorkspaceKind.Maintenance)?.FindName("ProcessMappingExecutableTextBox") as FrameworkElement,
                _ => defaultTarget
            };
            if (target == null) target = defaultTarget;
            target.Focus();
            if (target is TextBox textBox) textBox.SelectAll();
        }

        private Thickness defaultToastMargin = new Thickness(0, 78, 22, 0);

        private void PositionVisibleToasts(object? sender, EventArgs e)
        {
            var history = ProductionShellView.GetWorkspaceView<SaveCenterView>(WorkspaceKind.Saves);
            var header = history?.SaveHistorySummaryCard;
            var margin = defaultToastMargin;
            if (history != null && header != null && header.IsVisible && IsAncestorOf(header))
            {
                var bounds = header.TransformToAncestor(this).TransformBounds(new Rect(header.RenderSize));
                var table = history.SaveHistoryGrid;
                if (table.IsVisible && table.TryFindResource("GscTableHeaderHeight") is double rowHeight)
                    bounds.Union(table.TransformToAncestor(this).TransformBounds(new Rect(0, 0, table.ActualWidth, rowHeight)));
                var empty = history.SaveHistoryEmptyStateSurface.IsVisible
                    ? history.SaveHistoryEmptyStateSurface : history.SaveHistoryNoResultsEmptyState;
                if (empty.IsVisible)
                    bounds.Union(empty.TransformToAncestor(this).TransformBounds(new Rect(empty.RenderSize)));
                var height = ToastHost.Children.OfType<Border>().Sum(card => card.DesiredSize.Height);
                var details = history.SaveHistoryCompactDetailsButton.IsVisible
                    ? history.SaveHistoryCompactDetailsButton : history.SaveHistoryWideDetailsButton;
                var actionLeft = details.IsVisible && IsAncestorOf(details)
                    ? details.TranslatePoint(new Point(), this).X : bounds.Left;
                margin = AvoidToastOverlap(margin, RenderSize, new Size(ToastHost.ActualWidth, height), bounds, actionLeft);
            }
            if (ToastHost.Margin != margin) ToastHost.Margin = margin;
        }

        internal static Thickness AvoidToastOverlap(Thickness margin, Size viewport, Size stack, Rect header, double actionLeft)
        {
            var left = viewport.Width - margin.Right - stack.Width;
            // The space above the history toolbar contains the shell actions, tabs and game summary.
            if (!header.IsEmpty && header.Top > 0)
                header.Union(new Point(header.Left, 0));
            if (!header.IntersectsWith(new Rect(new Point(left, margin.Top), stack))) return margin;

            var below = Math.Ceiling(header.Bottom) + 8;
            if (below + stack.Height <= viewport.Height)
                margin.Top = below;
            else if (actionLeft >= stack.Width + 16)
                margin.Right = Math.Max(margin.Right, Math.Ceiling(viewport.Width - actionLeft) + 8);
            else
                margin.Top = Math.Max(margin.Top, Math.Floor(viewport.Height - stack.Height));
            return margin;
        }

        private void ShowToast(string title, string message, UiNotificationKind kind, string detailMessage, bool isCopyFeedback)
        {
            if (isCopyFeedback)
            {
                var copyCards = ToastHost.Children.OfType<Border>()
                    .Where(card => card.Tag is bool isCopy && isCopy)
                    .ToArray();
                foreach (var copyCard in copyCards) RemoveToast(copyCard, animateStackReflow: true);
            }

            var accentKey = kind == UiNotificationKind.Error ? "GscErrorBrush"
                : kind == UiNotificationKind.Warning ? "GscWarningBrush"
                : kind == UiNotificationKind.Success ? "GscSuccessBrush"
                : "GscInfoBrush";

            var card = new GameSaveCenter.Playnite.Controls.FeedbackToast
            {
                Style = (Style)Resources["GscRedesignFeedbackToastCard"],
                Opacity = MotionEnabled ? 0 : 1,
                RenderTransform = new TranslateTransform(MotionEnabled ? 18 : 0, 0)
            };
            card.Tag = isCopyFeedback;

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var indicator = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
            indicator.SetResourceReference(Border.BackgroundProperty, accentKey);
            layout.Children.Add(indicator);

            var textPanel = new StackPanel { Margin = new Thickness(10, 0, 8, 0) };
            Grid.SetColumn(textPanel, 1);
            var titleText = new TextBlock { Text = title, ToolTip = title, Style = (Style)Resources["GscRedesignFeedbackToastTitle"] };
            var messageText = new TextBlock { Text = message, Style = (Style)Resources["GscRedesignFeedbackToastMessage"] };
            messageText.ToolTip = message;
            textPanel.Children.Add(titleText);
            textPanel.Children.Add(messageText);
            var fullDetail = string.IsNullOrWhiteSpace(detailMessage) ? message : detailMessage;
            if (!string.IsNullOrWhiteSpace(fullDetail))
            {
                var details = new Button { Content = "查看详情", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(8, 4, 8, 4), MinHeight = 28 };
                details.Style = (Style)Resources["GscButtonBase"];
                AutomationProperties.SetName(details, "查看通知完整详情");
                details.Click += (_, __) => ShowResultDialog(title, fullDetail);
                textPanel.Children.Add(details);
            }
            layout.Children.Add(textPanel);

            var closeIcon = new Controls.ThemeAwareIcon { Width = 20, Height = 20, IsHitTestVisible = false, Focusable = false };
            closeIcon.SetResourceReference(StyleProperty, "GscLineIcon");
            closeIcon.SetResourceReference(Controls.ThemeAwareIcon.IconDataProperty, "GscIconActionRemove");
            var close = new Button { Content = closeIcon, Width = 28, Height = 28, MinHeight = 28, Padding = new Thickness(0), Margin = new Thickness(2, -3, -2, 0), VerticalAlignment = VerticalAlignment.Top };
            closeIcon.SetBinding(ForegroundProperty, new System.Windows.Data.Binding(nameof(Foreground)) { Source = close });
            close.Style = (Style)Resources["GscButtonBase"];
            AutomationProperties.SetName(close, "关闭通知提示");
            Grid.SetColumn(close, 2);
            layout.Children.Add(close);
            card.Child = layout;
            ApplyToastAutomation(card, title, message);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(kind == UiNotificationKind.Error ? 7 : 3.8) };
            toastTimers[card] = timer;
            Action dismiss = () => DismissToast(card, timer);
            timer.Tick += (_, __) => dismiss();
            WeakReference<UIElement>? returnFocus = null;
            card.PreviewGotKeyboardFocus += (_, e) =>
            {
                if (e.OldFocus is UIElement prior && IsAncestorOf(prior) && !card.IsAncestorOf(prior))
                    returnFocus = new WeakReference<UIElement>(prior);
            };
            void DismissFromInput()
            {
                if (!toastTimers.ContainsKey(card)) return;
                if (card.IsKeyboardFocusWithin && DialogOverlay.Visibility != Visibility.Visible &&
                    returnFocus != null && returnFocus.TryGetTarget(out var prior) &&
                    prior.IsVisible && prior.IsEnabled && prior.Focusable && IsAncestorOf(prior))
                    prior.Focus();
                dismiss();
            }
            close.Click += (_, __) => DismissFromInput();
            card.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None || !card.IsKeyboardFocusWithin) return;
                e.Handled = true;
                DismissFromInput();
            };
            card.MouseEnter += (_, __) => timer.Stop();
            card.MouseLeave += (_, __) => { if (toastTimers.ContainsKey(card) && !card.IsKeyboardFocusWithin) timer.Start(); };
            card.IsKeyboardFocusWithinChanged += (_, __) =>
            {
                if (card.IsKeyboardFocusWithin) timer.Stop();
                else if (toastTimers.ContainsKey(card) && !card.IsMouseOver) timer.Start();
            };
            var existingCards = ToastHost.Children.OfType<Border>().ToArray();
            var availableWidth = ToastHost.ActualWidth > 0 ? ToastHost.ActualWidth : ToastHost.Width;
            card.Measure(new Size(availableWidth, double.PositiveInfinity));
            var insertedHeight = card.DesiredSize.Height + card.Margin.Top + card.Margin.Bottom;
            ToastHost.Children.Insert(0, card);
            if (ToastHost.Children.Count == 1 && ProductionShellView != null)
                ToastHost.LayoutUpdated += PositionVisibleToasts;
            if (MotionEnabled && insertedHeight > 0)
            {
                foreach (var existingCard in existingCards)
                    AnimateToastReflow(existingCard, -insertedHeight);
            }
            while (ToastHost.Children.Count > 4)
            {
                var expired = ToastHost.Children.OfType<Border>().LastOrDefault(item => !item.IsKeyboardFocusWithin);
                if (expired == null) break;
                RemoveToast(expired);
            }
            timer.Start();

            if (MotionEnabled)
            {
                var duration = GscMotion.GetDuration(ToastHost, GscMotion.MotionDurationKind.Normal);
                var easing = GscMotion.CreateEaseOut();
                var fade = new DoubleAnimation(0, 1, duration)
                {
                    EasingFunction = easing,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var translate = (TranslateTransform)card.RenderTransform;
                var slide = new DoubleAnimation(18, 0, duration)
                {
                    EasingFunction = easing,
                    FillBehavior = FillBehavior.HoldEnd
                };
                fade.Completed += (_, __) =>
                {
                    card.BeginAnimation(OpacityProperty, null);
                    translate.BeginAnimation(TranslateTransform.XProperty, null);
                    card.Opacity = 1;
                    translate.X = 0;
                };
                card.BeginAnimation(OpacityProperty, fade);
                translate.BeginAnimation(TranslateTransform.XProperty, slide);
            }
        }

        internal static void ApplyToastAutomation(FrameworkElement toast, string title, string message)
        {
            var summary = string.IsNullOrWhiteSpace(message) ? title : $"{title}：{message}";
            AutomationProperties.SetName(toast, summary);
            AutomationProperties.SetHelpText(toast, "任务状态通知；最终状态以任务中心记录为准。" + summary);
            if (toast is GameSaveCenter.Playnite.Controls.FeedbackToast feedbackToast)
                feedbackToast.RaiseFeedbackChanged();
        }

        private void DismissToast(Border card, DispatcherTimer timer)
        {
            StopToastTimer(card, timer);
            if (!ToastHost.Children.Contains(card)) return;
            card.IsHitTestVisible = false;
            card.IsEnabled = false;
            if (!MotionEnabled)
            {
                RemoveToast(card);
                return;
            }

            var duration = GscMotion.GetDuration(ToastHost, GscMotion.MotionDurationKind.Transition);
            var fade = new DoubleAnimation(card.Opacity, 0, duration)
            {
                FillBehavior = FillBehavior.HoldEnd
            };
            fade.Completed += (_, __) => RemoveToast(card, animateStackReflow: true);
            card.BeginAnimation(OpacityProperty, fade);
            var translate = card.RenderTransform as TranslateTransform ?? new TranslateTransform();
            card.RenderTransform = translate;
            translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, 16, duration)
            {
                FillBehavior = FillBehavior.HoldEnd
            });
        }

        private void ClearToasts()
        {
            var cards = new List<Border>();
            foreach (var child in ToastHost.Children)
            {
                if (child is Border card)
                    cards.Add(card);
            }
            foreach (var card in cards)
                RemoveToast(card);
            foreach (var timer in toastTimers.Values) timer.Stop();
            toastTimers.Clear();
            ToastHost.Children.Clear();
        }

        private void StopToastTimer(Border card, DispatcherTimer? expectedTimer = null)
        {
            if (!toastTimers.TryGetValue(card, out var timer))
            {
                expectedTimer?.Stop();
                return;
            }

            if (expectedTimer != null && !ReferenceEquals(timer, expectedTimer)) return;
            timer.Stop();
            toastTimers.Remove(card);
        }

        private void RemoveToast(Border card, bool animateStackReflow = false)
        {
            var cardIndex = ToastHost.Children.IndexOf(card);
            var cardsBelowRemovedCard = cardIndex >= 0
                ? ToastHost.Children.OfType<Border>().Skip(cardIndex + 1).ToArray()
                : Array.Empty<Border>();
            var reflowDistance = animateStackReflow
                ? card.ActualHeight + card.Margin.Top + card.Margin.Bottom
                : 0;
            StopToastTimer(card);
            card.BeginAnimation(OpacityProperty, null);
            if (card.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.X = 0;
                translate.Y = 0;
            }
            ToastHost.Children.Remove(card);
            if (ToastHost.Children.Count == 0 && ProductionShellView != null)
            {
                ToastHost.LayoutUpdated -= PositionVisibleToasts;
                ToastHost.Margin = defaultToastMargin;
            }
            toastReflowGenerations.Remove(card);

            if (!animateStackReflow || !MotionEnabled || reflowDistance <= 0)
                return;

            foreach (var remainingCard in cardsBelowRemovedCard)
                AnimateToastReflow(remainingCard, reflowDistance);
        }

        private void AnimateToastReflow(Border card, double offsetY)
        {
            if (offsetY == 0 || !MotionEnabled)
                return;

            var translate = GscMotion.GetMutableTranslateTransform(card);
            var currentY = translate.Y;
            var startY = currentY + offsetY;
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = startY;

            var generation = toastReflowGenerations.TryGetValue(card, out var previousGeneration)
                ? previousGeneration + 1
                : 1;
            toastReflowGenerations[card] = generation;
            var animation = new DoubleAnimation(startY, 0,
                GscMotion.GetDuration(ToastHost, GscMotion.MotionDurationKind.Transition))
            {
                EasingFunction = GscMotion.CreateEaseOut(),
                FillBehavior = FillBehavior.HoldEnd
            };
            animation.Completed += (_, __) =>
            {
                if (!toastReflowGenerations.TryGetValue(card, out var currentGeneration)
                    || currentGeneration != generation)
                    return;

                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = 0;
                toastReflowGenerations.Remove(card);
            };
            translate.BeginAnimation(TranslateTransform.YProperty, animation);
        }

        private void InitializeWorkspaceAppearance(UserControl page)
        {
            if (activePalette == null) return;
            ApplyWorkspaceTheme(page, activePalette, activeGlassEnabled);
            AdaptiveThemePaletteFactory.ApplyGameBackgroundGlassResources(
                page.Resources, activePalette, viewModel.SelectedGameBackgroundAmbientBrush,
                plugin.Settings.FollowSelectedGameBackground && viewModel.HasSelectedGameBackgroundAmbientMaterial, activeGlassEnabled);
        }

        private void ApplyWorkspaceTheme(UserControl workspaceView, AdaptiveThemePalette palette, bool glassEnabled)
        {
            AdaptiveThemePaletteFactory.SetHighContrastActive(workspaceView, palette.IsHighContrast);
            AdaptiveThemePaletteFactory.SetMotionEnabledActive(workspaceView, MotionEnabled && !palette.IsHighContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(workspaceView.Resources, palette, glassEnabled, MotionEnabled);
            TableDensityPolicy.ApplyResources(workspaceView, plugin.Settings.DefaultTableDensityMode);
            if (workspaceView is OverviewView overview) overview.UiAnimationsEnabled = MotionEnabled;
            if (workspaceView is TaskCenterView tasks) tasks.UiAnimationsEnabled = MotionEnabled;
            if (workspaceView is MediaCenterView media) media.UiAnimationsEnabled = MotionEnabled;
        }

        private void ApplyAdaptiveTheme()
        {
            var glassEnabled = plugin.Settings.EnableGlassEffects && !SystemParameters.HighContrast;
            var palette = AdaptiveThemePaletteFactory.Create(this, glassEnabled, plugin.Settings.GlassEffectStrength, plugin.Settings.ThemeMode);
            activePalette = palette;
            activeGlassEnabled = glassEnabled;

            AdaptiveThemePaletteFactory.SetHighContrastActive(this, palette.IsHighContrast);
            AdaptiveThemePaletteFactory.SetMotionEnabledActive(this, MotionEnabled && !palette.IsHighContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(Resources, palette, glassEnabled, MotionEnabled);
            TableDensityPolicy.ApplyResources(this, plugin.Settings.DefaultTableDensityMode);
            foreach (var workspaceView in GetLegacyCompatibilityWorkspaceViews())
            {
                AdaptiveThemePaletteFactory.SetHighContrastActive(workspaceView, palette.IsHighContrast);
                AdaptiveThemePaletteFactory.SetMotionEnabledActive(workspaceView, MotionEnabled && !palette.IsHighContrast);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(workspaceView.Resources, palette, glassEnabled, MotionEnabled);
                TableDensityPolicy.ApplyResources(workspaceView, plugin.Settings.DefaultTableDensityMode);
            }

            // The production shell owns a second set of extracted page instances in its
            // PageHost.  The legacy coordinator above is intentionally kept for compatibility,
            // but it is not the visual tree rendered by Playnite.  Applying the palette only to
            // the hidden coordinator left AcrylicReferenceControls' short Demo tokens unresolved
            // in the real pages, so icon tiles, accent chips and primary buttons fell back to
            // the host's black/transparent defaults.  Keep both trees coherent; this is also
            // required when the user changes the theme while a production page is open.
            AdaptiveThemePaletteFactory.SetHighContrastActive(ProductionShellView, palette.IsHighContrast);
            AdaptiveThemePaletteFactory.SetMotionEnabledActive(ProductionShellView, MotionEnabled && !palette.IsHighContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(ProductionShellView.Resources, palette, glassEnabled, MotionEnabled);
            TableDensityPolicy.ApplyResources(ProductionShellView, plugin.Settings.DefaultTableDensityMode);
            foreach (var workspaceView in ProductionShellView.WorkspaceViews)
            {
                ApplyWorkspaceTheme(workspaceView, palette, glassEnabled);
            }
            ApplySelectedGameGlassResources();
            OverviewWorkspaceView.UiAnimationsEnabled = MotionEnabled;
            ProductionShellView.NormalizeMotionIfDisabled();
            NormalizeDashboardMotionIfDisabled();

            // Collapse the legacy coordinator layer instead of merely making it transparent so
            // reduced-transparency and high-contrast modes do not retain an effect visual tree.
            AmbientGlowLayer.Visibility = glassEnabled ? Visibility.Visible : Visibility.Collapsed;
            AmbientGlowLayer.Opacity = glassEnabled
                ? (palette.IsDark ? 0.46 : 0.56) * Math.Max(0.2, Math.Min(1, plugin.Settings.GlassEffectStrength / 100d))
                : 0;

            // Detached WPF ToolTips do not inherit the workspace ResourceDictionary reliably.
            // Refresh open transient surfaces after all shell/workspace palettes are current.
            GscToolTipBehavior.RefreshOpenTransientSurfaces(this);
            GscToolTipBehavior.RefreshOpenTransientSurfaces(ProductionShellView);
        }

        private void NormalizeDashboardMotionIfDisabled()
        {
            if (MotionEnabled)
                return;

            NormalizeDashboardMotion();
        }

        private void NormalizeDashboardMotion()
        {
            dialogMotion.Normalize();
            GscMotion.NormalizeAll();
            NormalizeAnimatedElement(MainShell);
            NormalizeAnimatedElement(ProductionShellView.PageHostForAudit);
            NormalizeAnimatedElement(GameBrowserPanel);
            NormalizeAnimatedElement(DetailsTabControl);
            NormalizeAnimatedElement(StatusPill);
            NormalizeAnimatedElement(DialogCard);

            if (ToastHost != null)
            {
                foreach (var toast in ToastHost.Children.OfType<Border>().ToArray())
                {
                    var wasExiting = !toastTimers.ContainsKey(toast);
                    NormalizeAnimatedElement(toast);
                    if (wasExiting)
                        RemoveToast(toast);
                }
                toastReflowGenerations.Clear();
            }

            var taskCenter = ProductionShellView.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks);
            if (taskCenter != null)
            {
                taskCenter.NormalizeInspectorMotionIfDisabled();
                NormalizeAnimatedElement(taskCenter.TaskDetailCardElement);
            }

            ProductionShellView.GetWorkspaceView<SaveCenterView>(WorkspaceKind.Saves)
                ?.NormalizeInspectorMotionIfDisabled();
        }

        private static void NormalizeAnimatedElement(FrameworkElement element)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            if (element.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.X = 0;
                translate.Y = 0;
            }
            else if (element.RenderTransform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }
            element.Opacity = 1;
        }

        private void ApplySelectedGameGlassResources()
        {
            if (activePalette == null) return;

            var ambientBrush = viewModel.SelectedGameBackgroundAmbientBrush;
            var hasGameMaterial = plugin.Settings.FollowSelectedGameBackground
                && viewModel.HasSelectedGameBackgroundAmbientMaterial;
            AdaptiveThemePaletteFactory.ApplyGameBackgroundGlassResources(
                Resources, activePalette, ambientBrush, hasGameMaterial, activeGlassEnabled);
            foreach (var workspaceView in GetLegacyCompatibilityWorkspaceViews())
            {
                AdaptiveThemePaletteFactory.ApplyGameBackgroundGlassResources(
                    workspaceView.Resources, activePalette, ambientBrush, hasGameMaterial, activeGlassEnabled);
            }
            AdaptiveThemePaletteFactory.ApplyGameBackgroundGlassResources(
                ProductionShellView.Resources, activePalette, ambientBrush, hasGameMaterial, activeGlassEnabled);
            foreach (var workspaceView in ProductionShellView.WorkspaceViews)
            {
                AdaptiveThemePaletteFactory.ApplyGameBackgroundGlassResources(
                    workspaceView.Resources, activePalette, ambientBrush, hasGameMaterial, activeGlassEnabled);
            }
        }

        internal void ApplyThemeForAudit(GameSaveCenterThemeMode mode)
        {
            plugin.Settings.ThemeMode = mode;
            ApplyAdaptiveTheme();
            UpdateWorkspacePresentation();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            UpdateLayout();
        }

        private IEnumerable<UserControl> GetLegacyCompatibilityWorkspaceViews()
        {
            yield return OverviewWorkspaceView;
            yield return MediaWorkspaceView;
            yield return MaintenanceWorkspaceView;
            yield return SaveWorkspaceView;
            yield return TrainerWorkspaceView;
            yield return TaskWorkspaceView;
        }
    }
}
