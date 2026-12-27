using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    /// <summary>
    /// Production host using the AcrylicFork Demo shell geometry. The page content remains
    /// the real production views and therefore keeps the existing bindings and commands.
    /// </summary>
    public partial class AcrylicProductionShellView : UserControl
    {
        private static readonly global::Playnite.SDK.ILogger Logger = global::Playnite.SDK.LogManager.GetLogger();
        private static readonly RoutedUICommand OpenCommandDirectoryShortcutCommand = new RoutedUICommand(
            "打开命令搜索",
            "OpenCommandDirectory",
            typeof(AcrylicProductionShellView));
        private readonly Dictionary<WorkspaceKind, UserControl> pages = new Dictionary<WorkspaceKind, UserControl>();
        private readonly HashSet<WorkspaceKind> activatedWorkspaces = new HashSet<WorkspaceKind>();
        private IReadOnlyList<CommandDirectoryItem> commandDirectoryItems = Array.Empty<CommandDirectoryItem>();
        private CommandDirectoryContextSnapshot? commandDirectoryContextSnapshot;
        private DashboardViewModel? viewModel;
        private bool viewModelSubscribed;
        private bool suppressNavigation;
        private bool sidebarCollapsed;
        private bool sidebarPreferredCollapsed;
        private bool sidebarInNarrowViewport;
        private bool sidebarTransitionRunning;
        private int sidebarTransitionGeneration;
        private bool responsiveLayoutPending;
        private double pendingResponsiveWidth;
        private bool pickerFilterRestorePending;
        private bool gameSearchCompositionActive;
        private bool commandSearchCompositionActive;
        private bool pickerKeyboardNavigationActive;
        private string? pickerOpeningGameId;
        private int pickerKeyboardNavigationGeneration;
        private readonly TrainerDraftSwitchGuard trainerDraftSwitchGuard = new();
        private TrainerToolSwitchDraft? trainerPickerDraft;
        private BindingBase? originalTrainerPickerSelectionBinding;
        private bool? originalTrainerPickerSynchronization;
        private FrameworkElement? pickerReturnFocus;
        private bool updatingTrainerPickerSelection;
        private Action? settingsRequested;
        private Action? focusWorkspaceSearchRequested;
        private List<string> pinnedCommandIds = new List<string>();
        private List<string> recentCommandIds = new List<string>();
        private readonly WrapPanelRowGapController headerActionRowGap;
        private int measurePasses;
        private int arrangePasses;

        public AcrylicProductionShellView()
        {
            InitializeComponent();
            NavigationTrack.SizeChanged += (_, __) => PositionNavigationMarker(false);
            InputBindings.Add(new KeyBinding(
                OpenCommandDirectoryShortcutCommand,
                new KeyGesture(Key.P, ModifierKeys.Control | ModifierKeys.Shift, "Ctrl+Shift+P")));
            CommandBindings.Add(new CommandBinding(
                OpenCommandDirectoryShortcutCommand,
                OnOpenCommandDirectoryShortcut,
                OnCanOpenCommandDirectoryShortcut));
            headerActionRowGap = new WrapPanelRowGapController(HeaderActionsPanel);
            FocusWorkspaceSearchCommand = new RelayCommand(
                _ => focusWorkspaceSearchRequested?.Invoke(),
                _ => focusWorkspaceSearchRequested != null);
            NavigateWorkspaceCommand = new RelayCommand(
                NavigateWorkspaceFromCommand,
                value => viewModel != null && value is WorkspaceKind workspace
                    && Enum.IsDefined(typeof(WorkspaceKind), workspace));
            OpenSettingsCommand = new RelayCommand(
                _ => SettingsRequested?.Invoke(),
                _ => viewModel != null && SettingsRequested != null);
            OpenGamePickerCommand = new RelayCommand(
                origin => OpenGamePickerFrom(origin as FrameworkElement),
                _ => viewModel != null && GameContextButton.IsVisible);
            TextCompositionManager.AddPreviewTextInputStartHandler(GameSearchTextBox, OnGameSearchCompositionStarted);
            TextCompositionManager.AddPreviewTextInputUpdateHandler(GameSearchTextBox, OnGameSearchCompositionUpdated);
            TextCompositionManager.AddPreviewTextInputHandler(GameSearchTextBox, OnGameSearchTextInput);
            TextCompositionManager.AddTextInputHandler(GameSearchTextBox, OnGameSearchTextInput);
            GameSearchTextBox.LostKeyboardFocus += (_, __) => gameSearchCompositionActive = false;
            TextCompositionManager.AddPreviewTextInputStartHandler(CommandDirectorySearchTextBox, OnCommandSearchCompositionStarted);
            TextCompositionManager.AddPreviewTextInputUpdateHandler(CommandDirectorySearchTextBox, OnCommandSearchCompositionUpdated);
            TextCompositionManager.AddPreviewTextInputHandler(CommandDirectorySearchTextBox, OnCommandSearchTextInput);
            TextCompositionManager.AddTextInputHandler(CommandDirectorySearchTextBox, OnCommandSearchTextInput);
            CommandDirectorySearchTextBox.LostKeyboardFocus += (_, __) => commandSearchCompositionActive = false;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        public IEnumerable<UserControl> WorkspaceViews => pages.Values;

        /// <summary>
        /// Returns the single page instance owned by the visible production PageHost.
        /// Dashboard compatibility code must use this registry instead of reaching into
        /// the collapsed legacy DashboardView tree.
        /// </summary>
        public UserControl? GetWorkspaceView(WorkspaceKind workspace)
            => pages.TryGetValue(workspace, out var page) ? page : null;

        public T? GetWorkspaceView<T>(WorkspaceKind workspace) where T : UserControl
            => GetWorkspaceView(workspace) as T;

        public FrameworkElement PageHostForAudit => PageHost;
        internal FrameworkElement GameContextButtonForAudit => GameContextButton;
        internal bool IsGamePickerOpen => PickerOverlay.Visibility == Visibility.Visible;
        public ICommand FocusWorkspaceSearchCommand { get; }
        public ICommand NavigateWorkspaceCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand OpenGamePickerCommand { get; }
        internal IReadOnlyList<CommandDirectoryItem> CommandDirectoryItems => commandDirectoryItems;
        internal Func<CommandDirectoryPreferenceSnapshot>? CommandDirectoryPreferencesProvider { get; set; }
        internal Func<CommandDirectoryPreferenceSnapshot, bool>? CommandDirectoryPreferencesSaver { get; set; }
        public Action? FocusWorkspaceSearchRequested
        {
            get => focusWorkspaceSearchRequested;
            set
            {
                focusWorkspaceSearchRequested = value;
                NotifyCommandDirectoryCanExecuteChanged();
            }
        }
        internal IReadOnlyList<KeyboardShortcutHelpItem> KeyboardShortcutHelpItems
            => viewModel == null
                ? Array.Empty<KeyboardShortcutHelpItem>()
                : KeyboardShortcutHelpCatalog.Create(viewModel.CurrentWorkspace, FocusWorkspaceSearchCommand);

        public TextBox GameSearchBoxForFocus => GameSearchTextBox;

        public void OpenGamePicker() => OpenGamePickerFrom(null);

        private void OpenGamePickerFrom(FrameworkElement? origin)
        {
            if (viewModel == null || !GameContextButton.IsVisible || trainerDraftSwitchGuard.IsPending)
                return;

            if (!IsGamePickerOpen && viewModel.CurrentWorkspace == WorkspaceKind.Trainers
                && GetWorkspaceView<TrainerCenterView>(WorkspaceKind.Trainers) is { } trainer
                && trainer.CapturePendingGameSwitch() is { } draft)
            {
                var existing = BindingOperations.GetBindingBase(PickerList, Selector.SelectedItemProperty);
                if (existing == null || !draft.Matches(viewModel.SelectedGame?.PlayniteId, viewModel.SelectedGameTool))
                    return; // Cannot isolate the original selection; do not allow unsafe switching.

                trainerPickerDraft = draft;
                originalTrainerPickerSelectionBinding = existing;
                originalTrainerPickerSynchronization = PickerList.IsSynchronizedWithCurrentItem;
                origin = Keyboard.FocusedElement as FrameworkElement;
                updatingTrainerPickerSelection = true;
                try
                {
                    // This dirty Trainer picker alone stages its candidate locally.
                    // The ordinary TwoWay binding would commit before SelectionChanged.
                    BindingOperations.SetBinding(PickerList, Selector.SelectedItemProperty,
                        new Binding("GamePicker.SelectedItem") { Source = viewModel, Mode = BindingMode.OneWay });
                    PickerList.SetCurrentValue(Selector.IsSynchronizedWithCurrentItemProperty, false);
                }
                finally { updatingTrainerPickerSelection = false; }
            }

            if (!IsGamePickerOpen)
            {
                pickerReturnFocus = origin;
                pickerOpeningGameId = viewModel.SelectedGame?.PlayniteId;
            }
            CloseCommandDirectory(restoreFocus: false);
            PickerOverlay.Visibility = Visibility.Visible;
            QueueGamePickerFilterDefaults();
            GameSearchTextBox.Focus();
            Keyboard.Focus(GameSearchTextBox);
        }

        private void OnCommandDirectoryClick(object sender, RoutedEventArgs e)
        {
            if (trainerDraftSwitchGuard.IsPending)
            {
                e.Handled = true;
                return;
            }
            if (CommandDirectoryOverlay.Visibility == Visibility.Visible)
            {
                CloseCommandDirectory(restoreFocus: true);
                e.Handled = true;
                return;
            }

            if (viewModel == null)
                return;

            if (PickerOverlay.Visibility == Visibility.Visible)
                ClosePickerAndRestoreFocus();
            KeyboardShortcutHelpPopup.IsOpen = false;
            commandDirectoryContextSnapshot = CommandDirectoryContextSnapshot.Capture(viewModel);
            NotifyCommandDirectoryCanExecuteChanged();
            RefreshGameShortcuts();
            CommandDirectorySearchTextBox.Clear();
            UpdateCommandDirectorySearchResults();
            CommandDirectoryOverlay.Visibility = Visibility.Visible;
            if (IsSidebarMotionEnabled)
                GscMotion.AnimateEntrance(CommandDirectoryPanel, 16, 0, GscMotion.Normal, GscMotion.Normal);
            else
                GscMotion.Normalize(CommandDirectoryPanel);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (CommandDirectoryOverlay.Visibility != Visibility.Visible) return;
                CommandDirectorySearchTextBox.Focus();
                Keyboard.Focus(CommandDirectorySearchTextBox);
            }), DispatcherPriority.Input);
            e.Handled = true;
        }

        private void OnCanOpenCommandDirectoryShortcut(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = viewModel != null
                && CommandDirectoryOverlay.Visibility != Visibility.Visible
                && PickerOverlay.Visibility != Visibility.Visible
                && !commandSearchCompositionActive
                && !IsTextInputFocused();
            e.Handled = e.CanExecute;
        }

        private void OnOpenCommandDirectoryShortcut(object sender, ExecutedRoutedEventArgs e)
            => OnCommandDirectoryClick(this, e);

        private bool IsTextInputFocused()
        {
            var focused = Keyboard.FocusedElement as DependencyObject;
            while (focused != null)
            {
                if (focused is TextBoxBase || focused is PasswordBox || focused is ComboBox)
                    return true;
                if (ReferenceEquals(focused, this))
                    break;
                focused = focused is Visual || focused is Visual3D
                    ? VisualTreeHelper.GetParent(focused)
                    : LogicalTreeHelper.GetParent(focused);
            }

            return false;
        }

        private void OnCommandDirectorySearchTextChanged(object sender, TextChangedEventArgs e)
            => UpdateCommandDirectorySearchResults();

        private void UpdateCommandDirectorySearchResults()
            => UpdateCommandDirectorySearchResultsForSelection(null);

        private void UpdateCommandDirectorySearchResultsForSelection(string? preferredSelectionId)
        {
            if (CommandDirectoryResultsListBox == null || CommandDirectorySearchTextBox == null)
                return;

            var query = CommandDirectorySearchTextBox.Text;
            var results = CommandDirectorySearch.Filter(GetOrderedCommandDirectoryItems(), query);
            CommandDirectoryResultsListBox.ItemsSource = results;
            var selectedIndex = -1;
            if (!string.IsNullOrWhiteSpace(preferredSelectionId))
            {
                for (var index = 0; index < results.Count; index++)
                {
                    if (!string.Equals(results[index].Id, preferredSelectionId, StringComparison.OrdinalIgnoreCase)) continue;
                    selectedIndex = index;
                    break;
                }
            }
            if (selectedIndex < 0 && results.Count > 0)
            {
                // Keep the first explanation visible if nothing can run.
                selectedIndex = 0;
                for (var index = 0; index < results.Count; index++)
                {
                    if (!results[index].IsAvailable) continue;
                    selectedIndex = index;
                    break;
                }
            }
            CommandDirectoryResultsListBox.SelectedIndex = selectedIndex;
            if (CommandDirectoryResultsListBox.SelectedItem != null)
                CommandDirectoryResultsListBox.ScrollIntoView(CommandDirectoryResultsListBox.SelectedItem);
            CommandDirectoryResultsSummaryText.Text = string.IsNullOrWhiteSpace(query)
                ? $"固定 {pinnedCommandIds.Count}/{CommandDirectoryPreferencePolicy.MaximumPinnedCommandCount} · 最近 {recentCommandIds.Count} · 显示 {results.Count}"
                : results.Count == 0 ? "没有匹配的命令" : $"搜索结果 · {results.Count}";
        }

        private void QueueCommandDirectorySearchResultsUpdate(string preferredSelectionId)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    UpdateCommandDirectorySearchResultsForSelection(preferredSelectionId);
                }), DispatcherPriority.Background);
            }
            catch (InvalidOperationException ex)
            {
                Logger.Error(ex, "The command directory closed before its preference refresh could be queued.");
            }
        }

        private IReadOnlyList<CommandDirectoryItem> GetOrderedCommandDirectoryItems()
        {
            var pinnedOrder = pinnedCommandIds
                .Select((id, index) => new { id, index })
                .ToDictionary(item => item.id, item => item.index, StringComparer.OrdinalIgnoreCase);
            var recentOrder = recentCommandIds
                .Select((id, index) => new { id, index })
                .ToDictionary(item => item.id, item => item.index, StringComparer.OrdinalIgnoreCase);

            return commandDirectoryItems
                .Select((item, catalogIndex) => new
                {
                    Item = item,
                    CatalogIndex = catalogIndex,
                    PinnedIndex = pinnedOrder.TryGetValue(item.Id, out var pinIndex) ? pinIndex : int.MaxValue,
                    RecentIndex = recentOrder.TryGetValue(item.Id, out var recentIndex) ? recentIndex : int.MaxValue
                })
                .OrderBy(entry => entry.PinnedIndex < int.MaxValue ? 0 : entry.RecentIndex < int.MaxValue ? 1 : 2)
                .ThenBy(entry => entry.PinnedIndex < int.MaxValue
                    ? entry.PinnedIndex
                    : entry.RecentIndex < int.MaxValue ? entry.RecentIndex : entry.CatalogIndex)
                .Select(entry => entry.Item)
                .ToArray();
        }

        private void RefreshCommandDirectoryPreferences()
        {
            var knownIds = commandDirectoryItems.Select(item => item.Id).ToArray();
            CommandDirectoryPreferenceSnapshot loaded;
            try
            {
                loaded = CommandDirectoryPreferencesProvider?.Invoke()
                    ?? new CommandDirectoryPreferenceSnapshot(Array.Empty<string>(), Array.Empty<string>());
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not read command directory preferences.");
                pinnedCommandIds = new List<string>();
                recentCommandIds = new List<string>();
                ApplyCommandDirectoryPreferenceState();
                SetCommandDirectoryNotice("固定与最近命令偏好读取失败，当前会话使用默认顺序。");
                return;
            }

            var normalized = CommandDirectoryPreferencePolicy.NormalizeForCatalog(
                loaded.PinnedCommandIds,
                loaded.RecentCommandIds,
                knownIds);
            pinnedCommandIds = normalized.PinnedCommandIds.ToList();
            recentCommandIds = normalized.RecentCommandIds.ToList();
            ApplyCommandDirectoryPreferenceState();

            if (!CommandDirectoryPreferencePolicy.HaveSameIds(loaded.PinnedCommandIds, pinnedCommandIds)
                || !CommandDirectoryPreferencePolicy.HaveSameIds(loaded.RecentCommandIds, recentCommandIds))
            {
                if (!TrySaveCommandDirectoryPreferences(normalized))
                    SetCommandDirectoryNotice("已忽略已移除的命令记录，但清理设置未能保存。");
            }
        }

        private void ApplyCommandDirectoryPreferenceState()
        {
            var pinned = new HashSet<string>(pinnedCommandIds, StringComparer.OrdinalIgnoreCase);
            var recent = new HashSet<string>(recentCommandIds, StringComparer.OrdinalIgnoreCase);
            var mayAddPin = pinnedCommandIds.Count < CommandDirectoryPreferencePolicy.MaximumPinnedCommandCount;
            foreach (var item in commandDirectoryItems)
                item.SetPreferenceState(pinned.Contains(item.Id), recent.Contains(item.Id), mayAddPin);
        }

        private bool TrySaveCommandDirectoryPreferences(CommandDirectoryPreferenceSnapshot preferences)
        {
            if (CommandDirectoryPreferencesSaver == null) return true;
            try
            {
                return CommandDirectoryPreferencesSaver(preferences);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not save command directory preferences.");
                return false;
            }
        }

        private void OnCommandDirectoryItemExecuted(object? sender, EventArgs e)
        {
            if (!(sender is CommandDirectoryItem item)) return;
            // WPF raises Button.Click before ICommand.Execute. Closing on Click would
            // discard the captured game or task before the final CanExecute check.
            CloseCommandDirectoryForItem(item);
            var knownIds = commandDirectoryItems.Select(command => command.Id).ToArray();
            var updatedRecent = CommandDirectoryPreferencePolicy.RecordRecent(recentCommandIds, item.Id, knownIds);
            if (CommandDirectoryPreferencePolicy.HaveSameIds(recentCommandIds, updatedRecent)) return;

            recentCommandIds = updatedRecent;
            ApplyCommandDirectoryPreferenceState();
            var saved = TrySaveCommandDirectoryPreferences(
                new CommandDirectoryPreferenceSnapshot(pinnedCommandIds, recentCommandIds));
            SetCommandDirectoryNotice(saved
                ? string.Empty
                : "命令已执行，但最近使用记录未能保存；本次顺序仅保留在当前会话。");
            QueueCommandDirectorySearchResultsUpdate(item.Id);
        }

        private void OnCommandDirectoryPinClick(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is CommandDirectoryItem item)) return;
            var knownIds = commandDirectoryItems.Select(command => command.Id).ToArray();
            if (!CommandDirectoryPreferencePolicy.TryTogglePinned(
                    pinnedCommandIds,
                    item.Id,
                    knownIds,
                    out var updatedPinned,
                    out var isPinned))
            {
                SetCommandDirectoryNotice($"最多固定 {CommandDirectoryPreferencePolicy.MaximumPinnedCommandCount} 个命令。");
                e.Handled = true;
                return;
            }

            var candidate = new CommandDirectoryPreferenceSnapshot(updatedPinned, recentCommandIds);
            if (!TrySaveCommandDirectoryPreferences(candidate))
            {
                SetCommandDirectoryNotice("固定命令设置未能保存，状态未更改。");
                e.Handled = true;
                return;
            }

            pinnedCommandIds = updatedPinned;
            ApplyCommandDirectoryPreferenceState();
            SetCommandDirectoryNotice(isPinned ? $"已固定“{item.Name}”。" : $"已取消固定“{item.Name}”。");
            QueueCommandDirectorySearchResultsUpdate(item.Id);
            e.Handled = true;
        }

        private void SetCommandDirectoryNotice(string message)
        {
            if (CommandDirectoryNoticeText == null) return;
            CommandDirectoryNoticeText.Text = message ?? string.Empty;
            CommandDirectoryNoticeText.Visibility = string.IsNullOrWhiteSpace(message)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void OnCommandDirectoryPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (CommandDirectoryOverlay.Visibility != Visibility.Visible
                || commandSearchCompositionActive
                || e.Key == Key.ImeProcessed
                || e.ImeProcessedKey != Key.None)
                return;

            if (e.Key == Key.Escape)
            {
                CloseCommandDirectory(restoreFocus: true);
                e.Handled = true;
                return;
            }

            if (!CommandDirectorySearchTextBox.IsKeyboardFocused)
                return;

            if (e.Key == Key.Up || e.Key == Key.Down)
            {
                MoveCommandDirectorySelection(e.Key == Key.Up ? -1 : 1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ExecuteSelectedCommandDirectoryItem();
            }
        }

        private void MoveCommandDirectorySelection(int offset)
        {
            var results = CommandDirectoryResultsListBox;
            if (results.Items.Count == 0)
            {
                results.SelectedIndex = -1;
                return;
            }

            var selectedIndex = results.SelectedIndex;
            var nextIndex = selectedIndex < 0
                ? offset < 0 ? results.Items.Count - 1 : 0
                : Math.Max(0, Math.Min(results.Items.Count - 1, selectedIndex + offset));
            results.SelectedIndex = nextIndex;
            results.ScrollIntoView(results.SelectedItem);
        }

        private void ExecuteSelectedCommandDirectoryItem()
        {
            if (!(CommandDirectoryResultsListBox.SelectedItem is CommandDirectoryItem item)
                || !item.TryExecute())
                return;

            if (CommandDirectoryOverlay.Visibility == Visibility.Visible)
                CloseCommandDirectoryForItem(item);
        }

        private void CloseCommandDirectoryForItem(CommandDirectoryItem item)
        {
            var commandOwnsFocus = item.Id == "game-picker.open"
                || item.Id == "workspace.focus-search"
                || item.Id == "settings.open";
            // NavigateTo may already have dismissed the overlay while replacing the page.
            if (CommandDirectoryOverlay.Visibility == Visibility.Visible)
                CloseCommandDirectory(restoreFocus: !commandOwnsFocus);
            else if (!commandOwnsFocus)
                RestoreCommandDirectoryFocus();
        }

        private void OnGameShortcutSelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshGameShortcutActions();

        private void OnGameShortcutAddClick(object sender, RoutedEventArgs e)
        {
            var gameId = CurrentShortcutGameId;
            if (gameId == null || viewModel == null || !(CommandDirectoryResultsListBox.SelectedItem is CommandDirectoryItem item)
                || !CommandDirectoryPreferencePolicy.IsGameShortcut(item.Id)) return;
            var shortcuts = viewModel.GetGameCommandShortcuts(gameId).ToList();
            if (shortcuts.Contains(item.Id, StringComparer.Ordinal)) return;
            shortcuts.Add(item.Id);
            SaveGameShortcuts(gameId, shortcuts.ToArray(), item.Id);
            GameShortcutChoices.Focus();
        }

        private void OnGameShortcutEditClick(object sender, RoutedEventArgs e)
        {
            var gameId = CurrentShortcutGameId;
            if (gameId == null || viewModel == null || !(GameShortcutChoices.SelectedItem is CommandDirectoryItem item)) return;
            var shortcuts = viewModel.GetGameCommandShortcuts(gameId).ToList();
            if (ReferenceEquals(sender, GameShortcutRemoveButton))
                shortcuts.Remove(item.Id);
            else if (!CommandDirectoryPreferencePolicy.TryMoveShortcut(shortcuts, item.Id,
                ReferenceEquals(sender, GameShortcutUpButton) ? -1 : 1)) return;
            SaveGameShortcuts(gameId, shortcuts.ToArray(), item.Id);
            GameShortcutChoices.Focus();
        }

        private void OnGameShortcutOpenClick(object sender, RoutedEventArgs e)
        {
            if (CurrentShortcutGameId == null || viewModel?.IsBusy != false
                || !(GameShortcutChoices.SelectedItem is CommandDirectoryItem item) || !item.TryExecute()) return;
            if (CommandDirectoryOverlay.Visibility == Visibility.Visible)
                CloseCommandDirectoryForItem(item);
            e.Handled = true;
        }

        private void OnCommandDirectoryScrimMouseDown(object sender, MouseButtonEventArgs e)
        {
            CloseCommandDirectory(restoreFocus: false);
            e.Handled = true;
        }

        private void OnCommandDirectoryCloseClick(object sender, RoutedEventArgs e)
        {
            CloseCommandDirectory(restoreFocus: true);
            e.Handled = true;
        }

        private void OnCommandSearchCompositionStarted(object sender, TextCompositionEventArgs e)
            => commandSearchCompositionActive = true;

        private void OnCommandSearchCompositionUpdated(object sender, TextCompositionEventArgs e)
            => commandSearchCompositionActive = TextCompositionState.IsUpdating(e.TextComposition);

        private void OnCommandSearchTextInput(object sender, TextCompositionEventArgs e)
            => commandSearchCompositionActive = TextCompositionState.IsActive(e.TextComposition);

        private void CloseCommandDirectory(bool restoreFocus)
        {
            commandSearchCompositionActive = false;
            CommandDirectoryOverlay.Visibility = Visibility.Collapsed;
            GscMotion.Normalize(CommandDirectoryPanel);
            commandDirectoryContextSnapshot = null;
            NotifyCommandDirectoryCanExecuteChanged();
            if (restoreFocus) RestoreCommandDirectoryFocus();
        }

        private void RestoreCommandDirectoryFocus()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsLoaded || CommandDirectoryOverlay.Visibility == Visibility.Visible
                    || PickerOverlay.Visibility == Visibility.Visible) return;
                HeaderCommandDirectoryButton.Focus();
                Keyboard.Focus(HeaderCommandDirectoryButton);
            }), DispatcherPriority.Input);
        }

        public Action? SettingsRequested
        {
            get => settingsRequested;
            set
            {
                settingsRequested = value;
                NotifyCommandDirectoryCanExecuteChanged();
            }
        }

        /// <summary>
        /// The parent dashboard owns the persisted animation preference.  Keep the shell
        /// independent from the plugin instance while still respecting that preference.
        /// </summary>
        public Func<bool>? MotionEnabledProvider { get; set; }

        /// <summary>Reads the shell chrome preference without coupling this view to the plugin.</summary>
        public Func<bool>? SidebarCollapsedProvider { get; set; }

        /// <summary>Persists a changed shell chrome preference in the parent dashboard.</summary>
        public Action<bool>? SidebarCollapsedChanged { get; set; }

        private void OnClearGameSearchClick(object sender, RoutedEventArgs e)
        {
            GameSearchTextBox.Clear();
            GameSearchTextBox.Focus();
            Keyboard.Focus(GameSearchTextBox);
            e.Handled = true;
        }

        public void Attach(DashboardViewModel dashboardViewModel)
        {
            if (ReferenceEquals(viewModel, dashboardViewModel))
            {
                if (!viewModelSubscribed)
                {
                    viewModel.PropertyChanged += OnViewModelPropertyChanged;
                    viewModel.GamePicker.PlatformFilterOptions.CollectionChanged += OnGamePickerPlatformOptionsChanged;
                    viewModel.Games.CollectionChanged += OnGamesCollectionChanged;
                    viewModel.Tasks.CollectionChanged += OnTasksCollectionChanged;
                    viewModelSubscribed = true;
                }
                NavigateTo(dashboardViewModel.CurrentWorkspace);
                RestoreSidebarState();
                QueueGamePickerFilterDefaults();
                return;
            }

            if (viewModel != null && viewModelSubscribed)
            {
                viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                viewModel.GamePicker.PlatformFilterOptions.CollectionChanged -= OnGamePickerPlatformOptionsChanged;
                viewModel.Games.CollectionChanged -= OnGamesCollectionChanged;
                viewModel.Tasks.CollectionChanged -= OnTasksCollectionChanged;
                viewModelSubscribed = false;
            }

            commandDirectoryContextSnapshot = null;
            foreach (var item in commandDirectoryItems)
                item.Executed -= OnCommandDirectoryItemExecuted;

            viewModel = dashboardViewModel ?? throw new ArgumentNullException(nameof(dashboardViewModel));
            DataContext = viewModel;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.GamePicker.PlatformFilterOptions.CollectionChanged += OnGamePickerPlatformOptionsChanged;
            viewModel.Games.CollectionChanged += OnGamesCollectionChanged;
            viewModel.Tasks.CollectionChanged += OnTasksCollectionChanged;
            viewModelSubscribed = true;
            pages.Clear();
            activatedWorkspaces.Clear();
            commandDirectoryItems = CommandDirectoryCatalog.Create(
                viewModel,
                NavigateWorkspaceCommand,
                OpenSettingsCommand,
                OpenGamePickerCommand,
                FocusWorkspaceSearchCommand,
                () => commandDirectoryContextSnapshot);
            foreach (var item in commandDirectoryItems)
                item.Executed += OnCommandDirectoryItemExecuted;
            RefreshCommandDirectoryPreferences();
            NavigateTo(viewModel.CurrentWorkspace);
            RestoreSidebarState();
            QueueGamePickerFilterDefaults();
        }

        private RadioButton? activeNavigation;

        private int PositionNavigationMarker(bool animate)
        {
            if (activeNavigation == null || activeNavigation.ActualHeight <= 0) return 1;
            var top = activeNavigation.TranslatePoint(new Point(), NavigationTrack).Y
                + (activeNavigation.ActualHeight - NavigationMarker.Height) / 2;
            var delta = NavigationMarker.Margin.Top - top;
            var visible = NavigationMarker.IsVisible;
            var current = GscMotion.GetMutableTranslateTransform(NavigationMarker).Y;
            GscMotion.Normalize(NavigationMarker);
            NavigationMarker.Margin = new Thickness(2, top, 0, 0);
            NavigationMarker.Visibility = Visibility.Visible;
            if (animate && visible && IsSidebarMotionEnabled)
            {
                GscMotion.GetMutableTranslateTransform(NavigationMarker).Y = delta + current;
                GscMotion.AnimateTranslate(NavigationMarker, 0, 0, GscMotion.Selection);
            }
            return delta > 0 ? -1 : 1;
        }

        public void NavigateTo(WorkspaceKind workspace)
        {
            if (viewModel == null) return;
            var timer = Stopwatch.StartNew();
            var page = GetPage(workspace);
            var firstActivation = activatedWorkspaces.Add(workspace);
            var contentChanged = !ReferenceEquals(PageHost.Content, page);
            // Keep a same-page navigation request on the existing visual tree. The
            // workspace command may be raised again while a refresh is completing;
            // reassigning the same cached page would otherwise make the host perform
            // an avoidable content transition and could disturb a nested scroll owner.
            if (contentChanged)
            {
                KeyboardShortcutHelpPopup.IsOpen = false;
                CloseCommandDirectory(restoreFocus: false);
                PageHost.Content = page;
            }
            UpdatePageHeader(workspace);
            // The context belongs to the entire plugin, not the current workspace.
            // Global list filters are independent and are not changed by navigation.
            HeaderMediaButton.Visibility = workspace == WorkspaceKind.Media ? Visibility.Visible : Visibility.Collapsed;
            HeaderBackupSelectedButton.Visibility = workspace == WorkspaceKind.Saves ? Visibility.Visible : Visibility.Collapsed;
            HeaderBackupButton.Visibility = workspace == WorkspaceKind.Notifications ? Visibility.Collapsed : Visibility.Visible;
            HeaderRefreshButton.Visibility = workspace != WorkspaceKind.Trainers
                && workspace != WorkspaceKind.Maintenance
                && workspace != WorkspaceKind.Notifications
                ? Visibility.Visible : Visibility.Collapsed;
            UpdateNavigationReturnButton();

            suppressNavigation = true;
            try
            {
                activeNavigation = GetNavigation(workspace);
                activeNavigation.IsChecked = true;
            }
            finally
            {
                suppressNavigation = false;
            }
            // The visible page receives live size changes from the shell. Detached cached
            // pages are recalculated as soon as they are activated, so repeating an
            // identical navigation request only adds work while a refresh or selection is
            // settling; first activation and actual page changes still get a layout pass.
            if (contentChanged || firstActivation)
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
            if (contentChanged)
            {
                // Both pages can have the same DesiredSize inside the fixed viewport.
                // Re-layout the shell after a real swap so the new page gets the
                // current measure and arrange constraints even when its size agrees.
                InvalidateMeasure();
                InvalidateArrange();
                var direction = PositionNavigationMarker(true);
                if (IsSidebarMotionEnabled)
                    GscMotion.AnimateEntrance(PageHost, 0, direction * 12, GscMotion.Transition, GscMotion.Normal);
                else
                    GscMotion.Normalize(PageHost);
            }
            timer.Stop();
            Logger.Debug($"[PERF] WorkspaceActivation workspace={workspace} phase={(firstActivation ? "first" : "revisit")} page={(contentChanged ? "attach" : "reuse")} layout={timer.Elapsed.TotalMilliseconds:F3}ms");
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateSidebarVersion();
            if (DataContext is DashboardViewModel dashboardViewModel)
                Attach(dashboardViewModel);
            RestoreSidebarState();
            QueueGamePickerFilterDefaults();
        }

        private void UpdateSidebarVersion()
        {
            var version = typeof(AcrylicProductionShellView).Assembly.GetName().Version;
            SidebarProductionVersionText.Text = version == null
                ? "开发预览"
                : "v" + version.ToString(3);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (trainerPickerDraft != null)
            {
                PickerOverlay.Visibility = Visibility.Collapsed;
                RestoreTrainerPickerSelectionBinding();
            }
            KeyboardShortcutHelpPopup.IsOpen = false;
            CloseCommandDirectory(restoreFocus: false);
            GscMotion.Normalize(PageHost);
            GscMotion.Normalize(NavigationMarker);
            sidebarTransitionGeneration++;
            SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
            SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty, null);
            if (SidebarContentLayer.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                translate.X = 0;
            }
            SidebarContentLayer.Opacity = 1;
            sidebarTransitionRunning = false;
            responsiveLayoutPending = false;
            pickerFilterRestorePending = false;
            gameSearchCompositionActive = false;
            pickerKeyboardNavigationActive = false;
            pickerKeyboardNavigationGeneration++;
            commandDirectoryContextSnapshot = null;
            NotifyCommandDirectoryCanExecuteChanged();
            if (viewModel != null && viewModelSubscribed)
            {
                viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                viewModel.GamePicker.PlatformFilterOptions.CollectionChanged -= OnGamePickerPlatformOptionsChanged;
                viewModel.Games.CollectionChanged -= OnGamesCollectionChanged;
                viewModel.Tasks.CollectionChanged -= OnTasksCollectionChanged;
                viewModelSubscribed = false;
            }
        }

        private void OnGamePickerPlatformOptionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            QueueGamePickerFilterDefaults();
        }

        private void OnGamesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(NotifyCommandDirectoryCanExecuteChanged));
                return;
            }
            NotifyCommandDirectoryCanExecuteChanged();
        }

        private void OnTasksCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(NotifyCommandDirectoryCanExecuteChanged));
                return;
            }
            NotifyCommandDirectoryCanExecuteChanged();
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

            // These ComboBoxes are deliberately OneWay-bound because two copies of the
            // picker exist in the responsive shell. SelectionChanged also fires for binding
            // and ItemsSource changes, so only DropDownClosed is allowed to write a user choice
            // back into the shared VM.
            if (ReferenceEquals(combo, GamePickerStatusComboBox))
                viewModel.GamePicker.StatusFilter = value;
            else if (ReferenceEquals(combo, GamePickerPlatformComboBox))
                viewModel.GamePicker.PlatformFilter = value;
            else if (ReferenceEquals(combo, GamePickerSortComboBox))
                viewModel.GamePicker.SortMode = value;
        }

        private void QueueGamePickerFilterDefaults()
        {
            RestoreGamePickerFilterDefaults();
            if (pickerFilterRestorePending || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;

            pickerFilterRestorePending = true;
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    pickerFilterRestorePending = false;
                    if (IsLoaded) RestoreGamePickerFilterDefaults();
                }), DispatcherPriority.Loaded);
            }
            catch (InvalidOperationException)
            {
                pickerFilterRestorePending = false;
            }
        }

        private void OnGamePickerFilterLoaded(object sender, RoutedEventArgs e)
        {
            QueueGamePickerFilterDefaults();
        }

        internal Action<UserControl>? InitializeWorkspaceAppearance { get; set; }

        internal UserControl GetPage(WorkspaceKind workspace)
        {
            if (pages.TryGetValue(workspace, out var cached)) return cached;
            var timer = Stopwatch.StartNew();
            switch (workspace)
            {
                case WorkspaceKind.Overview: pages[WorkspaceKind.Overview] = CreatePage(new OverviewView()); break;
                case WorkspaceKind.Saves: pages[WorkspaceKind.Saves] = CreatePage(new SaveCenterView()); break;
                case WorkspaceKind.Trainers: pages[WorkspaceKind.Trainers] = CreatePage(new TrainerCenterView()); break;
                case WorkspaceKind.Media: pages[WorkspaceKind.Media] = CreatePage(new MediaCenterView()); break;
                case WorkspaceKind.Tasks: pages[WorkspaceKind.Tasks] = CreatePage(new TaskCenterView()); break;
                case WorkspaceKind.Notifications: pages[WorkspaceKind.Notifications] = CreatePage(new NotificationInboxView()); break;
                case WorkspaceKind.Maintenance: pages[WorkspaceKind.Maintenance] = CreatePage(new MaintenanceView()); break;
                default: return GetPage(WorkspaceKind.Overview);
            }
            timer.Stop();
            Logger.Debug($"[PERF] WorkspacePages created={pages.Count} binding={timer.Elapsed.TotalMilliseconds:F3}ms workspace={workspace}");
            return pages[workspace];
        }

        private UserControl CreatePage(UserControl page)
        {
            InitializeWorkspaceAppearance?.Invoke(page);
            page.DataContext = viewModel;
            return page;
        }

        private RadioButton GetNavigation(WorkspaceKind workspace)
            => workspace switch
            {
                WorkspaceKind.Saves => NavSaves,
                WorkspaceKind.Trainers => NavTrainers,
                WorkspaceKind.Media => NavMedia,
                WorkspaceKind.Tasks => NavTasks,
                WorkspaceKind.Notifications => NavNotifications,
                WorkspaceKind.Maintenance => NavMaintenance,
                _ => NavOverview,
            };

        private void OnNavChecked(object sender, RoutedEventArgs e)
        {
            if (suppressNavigation || viewModel == null || sender is not RadioButton button || button.Tag == null)
                return;
            if (ReferenceEquals(button, NavSettings))
            {
                suppressNavigation = true;
                try
                {
                    GetNavigation(viewModel.CurrentWorkspace).IsChecked = true;
                }
                finally
                {
                    suppressNavigation = false;
                }
                if (OpenSettingsCommand.CanExecute(null))
                    OpenSettingsCommand.Execute(null);
                return;
            }
            if (!Enum.TryParse(button.Tag.ToString(), out WorkspaceKind workspace)) return;
            if (NavigateWorkspaceCommand.CanExecute(workspace))
                NavigateWorkspaceCommand.Execute(workspace);
        }

        private void OnHeaderNotificationsClick(object sender, RoutedEventArgs e)
        {
            if (NavigateWorkspaceCommand.CanExecute(WorkspaceKind.Notifications))
                NavigateWorkspaceCommand.Execute(WorkspaceKind.Notifications);
        }

        private void NavigateWorkspaceFromCommand(object? value)
        {
            if (viewModel == null || !(value is WorkspaceKind workspace)
                || !Enum.IsDefined(typeof(WorkspaceKind), workspace))
                return;

            viewModel.CurrentWorkspace = workspace;
            viewModel.RequestWorkspaceLoad();
            NavigateTo(workspace);
            NotifyCommandDirectoryCanExecuteChanged();
        }

        private void OnSidebarCollapseClick(object sender, RoutedEventArgs e)
        {
            sidebarCollapsed = !sidebarCollapsed;
            // A manually opened rail is temporary at this width. Returning to a regular
            // viewport restores the user's persistent preference, not the narrow override.
            if (!sidebarInNarrowViewport)
            {
                sidebarPreferredCollapsed = sidebarCollapsed;
                SidebarCollapsedChanged?.Invoke(sidebarCollapsed);
            }
            if (!IsSidebarMotionEnabled)
            {
                NormalizeMotionIfDisabled();
                SidebarCollapseButton.Focus();
                e.Handled = true;
                return;
            }

            var currentWidth = SidebarColumn.ActualWidth > 0
                ? SidebarColumn.ActualWidth
                : SidebarColumn.Width.Value;
            var targetWidth = sidebarCollapsed ? 72d : 270d;
            // A second click while the previous transition is running becomes the new
            // target. Capture the currently rendered width before cancelling the old
            // clock so rapid input never gets stuck on an obsolete visual state.
            var transitionGeneration = ++sidebarTransitionGeneration;
            SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
            var translate = SidebarContentLayer.RenderTransform as TranslateTransform ?? new TranslateTransform();
            SidebarContentLayer.RenderTransform = translate;
            SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            sidebarTransitionRunning = true;
            SidebarContentLayer.Opacity = 0;
            translate.X = sidebarCollapsed ? -4 : 4;
            ApplySidebarLayout(updateColumnWidth: false);
            SidebarColumn.Width = new GridLength(currentWidth, GridUnitType.Pixel);
            var motionDuration = GscMotion.GetDuration(SidebarContentLayer, GscMotion.MotionDurationKind.Normal);

            var widthAnimation = new GridLengthAnimation
            {
                From = new GridLength(currentWidth, GridUnitType.Pixel),
                To = new GridLength(targetWidth, GridUnitType.Pixel),
                Duration = new Duration(motionDuration),
                EasingFunction = GscMotion.CreateEaseOut(),
                FillBehavior = FillBehavior.HoldEnd
            };
            widthAnimation.Completed += (_, _) =>
            {
                if (transitionGeneration != sidebarTransitionGeneration)
                    return;
                SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
                ApplySidebarLayout();
                SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty, null);
                SidebarContentLayer.Opacity = 1;
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                translate.X = 0;
                SidebarColumn.Width = new GridLength(targetWidth, GridUnitType.Pixel);
                sidebarTransitionRunning = false;
            };
            SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, widthAnimation);
            SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, motionDuration)
                {
                    EasingFunction = GscMotion.CreateEaseOut(),
                    FillBehavior = FillBehavior.HoldEnd
                });
            translate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(sidebarCollapsed ? -4 : 4, 0, motionDuration)
                {
                    EasingFunction = GscMotion.CreateEaseOut(),
                    FillBehavior = FillBehavior.HoldEnd
                });
            SidebarCollapseButton.Focus();
            e.Handled = true;
        }

        /// <summary>
        /// Cancels in-flight shell and page transitions when reduced motion becomes active.
        /// Settings and Windows animation preferences can change while the view remains
        /// loaded, so waiting for the next click would leave stale visual motion running.
        /// </summary>
        internal void NormalizeMotionIfDisabled()
        {
            if (IsSidebarMotionEnabled)
                return;

            sidebarTransitionGeneration++;
            SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
            SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty, null);
            if (SidebarContentLayer.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                translate.X = 0;
            }
            SidebarContentLayer.Opacity = 1;
            sidebarTransitionRunning = false;
            ApplySidebarLayout();
            GscMotion.Normalize(PageHost);
            GscMotion.Normalize(CommandDirectoryPanel);
        }

        // Instance-scoped preference input lets STA tests exercise both policy branches
        // on headless runners without changing Windows settings or a global test flag.
        // Production leaves it unset and always uses the real system preferences.
        internal Func<bool>? SystemMotionEnabledProviderForAudit { get; set; }

        private bool IsSidebarMotionEnabled
            => (MotionEnabledProvider?.Invoke() ?? true)
               && (SystemMotionEnabledProviderForAudit?.Invoke() ?? GscMotion.IsEnabled(true));

        internal bool SidebarMotionEnabledForAudit => IsSidebarMotionEnabled;
        internal GameSaveCenter.Playnite.Controls.Button SidebarCollapseButtonForAudit => SidebarCollapseButton;
        internal bool SidebarCollapsedForAudit => sidebarCollapsed;
        internal bool SidebarTransitionRunningForAudit => sidebarTransitionRunning;
        internal double SidebarWidthForAudit => SidebarColumn.Width.Value;
        internal int MeasurePassesForAudit => measurePasses;
        internal int ArrangePassesForAudit => arrangePasses;

        protected override Size MeasureOverride(Size availableSize)
        {
            measurePasses++;
            return base.MeasureOverride(availableSize);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            arrangePasses++;
            return base.ArrangeOverride(finalSize);
        }

        private void RestoreSidebarState()
        {
            sidebarPreferredCollapsed = SidebarCollapsedProvider?.Invoke() ?? false;
            sidebarCollapsed = sidebarInNarrowViewport || sidebarPreferredCollapsed;
            ApplySidebarLayout();
        }

        private void ApplySidebarLayout(bool updateColumnWidth = true, bool recomputeResponsiveLayout = true)
        {
            var expanded = !sidebarCollapsed;
            if (!sidebarTransitionRunning)
            {
                SidebarContentLayer.BeginAnimation(UIElement.OpacityProperty, null);
                SidebarContentLayer.Opacity = 1;
                if (SidebarContentLayer.RenderTransform is TranslateTransform translate)
                {
                    translate.BeginAnimation(TranslateTransform.XProperty, null);
                    translate.X = 0;
                }
            }
            if (updateColumnWidth)
                SidebarColumn.Width = new GridLength(sidebarCollapsed ? 72 : 270, GridUnitType.Pixel);

            SidebarBrandText.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            SidebarProductionBadge.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            SidebarHeaderLayout.Margin = expanded
                ? new Thickness(14, 0, 8, 0)
                : new Thickness(0);
            SidebarBrandContent.HorizontalAlignment = expanded
                ? HorizontalAlignment.Left
                : HorizontalAlignment.Center;
            SidebarBrandContent.Width = expanded ? double.NaN : 26;

            var labelVisibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            NavOverviewLabel.Visibility = labelVisibility;
            NavSavesLabel.Visibility = labelVisibility;
            NavTrainersLabel.Visibility = labelVisibility;
            NavMediaLabel.Visibility = labelVisibility;
            NavTasksLabel.Visibility = labelVisibility;
            NavNotificationsLabel.Visibility = labelVisibility;
            NavMaintenanceLabel.Visibility = labelVisibility;
            NavSettingsLabel.Visibility = labelVisibility;

            foreach (var content in new[]
                     {
                         NavOverviewContent, NavSavesContent, NavTrainersContent, NavMediaContent,
                         NavTasksContent, NavNotificationsContent, NavMaintenanceContent, NavSettingsContent
                     })
            {
                content.HorizontalAlignment = expanded
                    ? HorizontalAlignment.Left
                    : HorizontalAlignment.Center;
                content.Width = expanded ? double.NaN : 26;
                content.VerticalAlignment = VerticalAlignment.Center;
                // The horizontal StackPanel does not center an 18-DIP child inside
                // its fixed 26-DIP collapsed slot, so reserve the two equal insets.
                if (content.Children.Count > 0 && content.Children[0] is FrameworkElement icon)
                    icon.Margin = expanded ? new Thickness(0) : new Thickness(4, 0, 4, 0);
            }

            var navigationPadding = expanded ? new Thickness(12, 6, 12, 6) : new Thickness(0, 6, 0, 6);
            foreach (var item in new[] { NavOverview, NavSaves, NavTrainers, NavMedia, NavTasks, NavNotifications, NavMaintenance, NavSettings })
            {
                item.Padding = navigationPadding;
                item.Width = expanded ? double.NaN : 48;
                item.HorizontalAlignment = expanded ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
                item.HorizontalContentAlignment = expanded ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
            }

            SidebarCollapseButton.Width = 32;
            SidebarCollapseButton.Height = 32;
            SidebarCollapseButton.HorizontalAlignment = HorizontalAlignment.Center;
            SidebarCollapseButton.VerticalAlignment = VerticalAlignment.Center;
            SidebarCollapseGlyph.Text = expanded ? "‹" : "›";
            SidebarCollapseButton.ToolTip = expanded ? "收起导航栏" : "展开导航栏";
            AutomationProperties.SetName(SidebarCollapseButton, expanded ? "收起导航栏" : "展开导航栏");

            // The column is part of the shell chrome, so let the existing page-aware
            // layout pass recompute the available workspace width after the toggle.
            if (recomputeResponsiveLayout)
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnViewModelPropertyChanged(sender, e)));
                return;
            }
            if (e.PropertyName == nameof(DashboardViewModel.CurrentWorkspace) && viewModel != null)
                NavigateTo(viewModel.CurrentWorkspace);
            else if (e.PropertyName == nameof(DashboardViewModel.SaveTabIndex) && viewModel?.CurrentWorkspace == WorkspaceKind.Saves)
            {
                ApplyHeaderLayout(ActualWidth);
                UpdatePageHeader(WorkspaceKind.Saves);
            }
            else if (e.PropertyName == nameof(DashboardViewModel.SelectedGame) && viewModel != null)
                UpdatePageHeader(viewModel.CurrentWorkspace);
            else if (e.PropertyName == nameof(DashboardViewModel.OverviewPriorityTitle)
                     && viewModel?.CurrentWorkspace == WorkspaceKind.Overview)
                UpdatePageHeader(WorkspaceKind.Overview);
            else if ((e.PropertyName == nameof(DashboardViewModel.HasNavigationReturnTarget)
                      || e.PropertyName == nameof(DashboardViewModel.NavigationReturnLabel)
                      || e.PropertyName == nameof(DashboardViewModel.NavigationReturnToolTip))
                     && viewModel != null)
                UpdateNavigationReturnButton();

            if (e.PropertyName == nameof(DashboardViewModel.CurrentWorkspace)
                || e.PropertyName == nameof(DashboardViewModel.SelectedGame)
                || e.PropertyName == nameof(DashboardViewModel.SelectedTask)
                || e.PropertyName == nameof(DashboardViewModel.IsBusy))
                NotifyCommandDirectoryCanExecuteChanged();
        }

        private void NotifyCommandDirectoryCanExecuteChanged()
        {
            foreach (var item in commandDirectoryItems)
                item.RaiseCanExecuteChanged();
            RefreshGameShortcutActions();
        }

        private void OnKeyboardHelpClick(object sender, RoutedEventArgs e)
        {
            CommandDirectoryOverlay.Visibility = Visibility.Collapsed;
            KeyboardShortcutHelpItemsControl.ItemsSource = KeyboardShortcutHelpItems;
            KeyboardShortcutHelpPopup.IsOpen = !KeyboardShortcutHelpPopup.IsOpen;
            e.Handled = true;
        }

        private void OnKeyboardHelpOpened(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (IsLoaded && KeyboardShortcutHelpPopup.IsOpen)
                    KeyboardShortcutHelpCard.Focus();
            }));
        }

        private void OnKeyboardHelpPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !KeyboardShortcutHelpPopup.IsOpen)
                return;

            e.Handled = true;
            KeyboardShortcutHelpPopup.IsOpen = false;
            if (HeaderKeyboardHelpButton.IsVisible && HeaderKeyboardHelpButton.IsEnabled)
                HeaderKeyboardHelpButton.Focus();
        }

        private void UpdateNavigationReturnButton()
        {
            if (HeaderBackButton == null)
                return;

            var visible = viewModel?.HasNavigationReturnTarget == true;
            HeaderBackButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            HeaderBackButton.ToolTip = viewModel?.NavigationReturnToolTip ?? string.Empty;
            AutomationProperties.SetName(HeaderBackButton, viewModel?.NavigationReturnLabel ?? "返回来源");
        }

        private void UpdatePageHeader(WorkspaceKind workspace)
        {
            PageTitleText.Text = workspace switch
            {
                WorkspaceKind.Saves => "存档中心",
                WorkspaceKind.Trainers => "修改器中心",
                WorkspaceKind.Media => "媒体中心",
                WorkspaceKind.Tasks => "任务中心",
                WorkspaceKind.Notifications => "通知收件箱",
                WorkspaceKind.Maintenance => "维护中心",
                _ => "首页",
            };
            PageSubtitleText.Text = workspace == WorkspaceKind.Saves && viewModel?.SaveTabIndex == 0
                ? "历史版本 · 路径与恢复"
                : GetPageSubtitle(workspace, viewModel?.SelectedGame?.Name, viewModel?.OverviewPriorityTitle);
            AutomationProperties.SetHelpText(PageTitleText, PageSubtitleText.Text);
        }

        internal static string GetPageSubtitle(
            WorkspaceKind workspace,
            string? selectedGameName,
            string? overviewPriorityTitle)
        {
            return workspace switch
            {
                WorkspaceKind.Saves => $"{selectedGameName ?? "未选择游戏"} · 路径与恢复点状态",
                WorkspaceKind.Trainers => "修改器 · CT 表 · 自定义启动项",
                WorkspaceKind.Media => "截图与录像的自动归档",
                WorkspaceKind.Tasks => "备份 · 云端 · 媒体任务队列",
                WorkspaceKind.Notifications => "全局提醒 · 未读状态 · 时间与级别筛选",
                WorkspaceKind.Maintenance => "诊断 · 设备 · 保留策略 · 审计",
                _ => "状态与最近任务",
            };
        }

        private void OnGameContextClick(object sender, RoutedEventArgs e)
        {
            if (trainerDraftSwitchGuard.IsPending)
            {
                e.Handled = true;
                return;
            }
            var opening = PickerOverlay.Visibility != Visibility.Visible;
            if (!opening)
            {
                ClosePickerAndRestoreFocus();
                e.Handled = true;
                return;
            }

            if (OpenGamePickerCommand.CanExecute(null))
                OpenGamePickerCommand.Execute(null);
        }

        private void OnPickerEmptyActionClick(object sender, RoutedEventArgs e)
        {
            GameSearchTextBox.Focus();
        }

        private void OnPickerScrimMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!trainerDraftSwitchGuard.IsPending)
                ClosePickerAndRestoreFocus();
            e.Handled = true;
        }

        private void OnPickerOverlaySizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!e.HeightChanged)
                return;

            // Preserve room for at least one complete virtualized game row when a short
            // shell leaves less than 200 DIP for the picker. Search remains available;
            // the optional three-filter row and authored card padding return as soon as
            // the overlay has room.
            var compact = e.NewSize.Height < 200d;
            PickerFilterRow.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            PickerPanel.Padding = compact ? new Thickness(8) : new Thickness(14);
        }

        private void OnPickerListPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (trainerDraftSwitchGuard.IsPending)
            {
                e.Handled = true;
                return;
            }
            // A pointer selection is the explicit commit gesture. Reset the short-lived
            // keyboard guard first so a click arriving before the dispatcher cleanup can
            // still use the existing selection-and-close behavior.
            pickerKeyboardNavigationActive = false;
            pickerKeyboardNavigationGeneration++;
            if (e.OriginalSource is not DependencyObject source
                || ItemsControl.ContainerFromElement(PickerList, source) is not ListBoxItem
                    { Content: GamePickerItem candidate } row) return;
            if (gameSearchCompositionActive || viewModel?.GamePicker.MatchesCurrentFilter(candidate) != true)
            {
                e.Handled = true;
                return;
            }
            if (row.IsSelected || string.Equals(candidate.PlayniteId, pickerOpeningGameId, StringComparison.OrdinalIgnoreCase))
            {
                // Clicking a candidate already previewed with the arrow keys would not
                // raise SelectionChanged, but is still an explicit activation.
                e.Handled = true;
                CommitPickerCandidate(candidate);
            }
        }

        private void OnPickerSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsGamePickerOpen || viewModel == null || viewModel.GamePicker.IsApplyingSnapshot
                || gameSearchCompositionActive || pickerKeyboardNavigationActive
                || updatingTrainerPickerSelection || trainerDraftSwitchGuard.IsPending || e.AddedItems.Count == 0) return;
            if (e.AddedItems[0] is GamePickerItem item)
            {
                if (string.Equals(item.PlayniteId, pickerOpeningGameId, StringComparison.OrdinalIgnoreCase)
                    || (trainerPickerDraft != null && ReferenceEquals(item, viewModel.GamePicker.SelectedItem)))
                    return; // A source refresh isn't an explicit choice of a candidate.
                CommitPickerCandidate(item);
            }
        }

        private void CommitPickerCandidate(GamePickerItem candidate)
        {
            var model = viewModel;
            if (model == null || trainerDraftSwitchGuard.IsPending) return;
            if (trainerPickerDraft is { } draft)
            {
                if (!IsGamePickerOpen || !model.GamePicker.ItemsView.Contains(candidate)) return;
                if (string.Equals(candidate.Game.PlayniteId, draft.GameId, StringComparison.OrdinalIgnoreCase))
                {
                    ClosePickerAndRestoreFocus();
                    return;
                }
                _ = CommitTrainerPickerCandidateAsync(model, draft, candidate);
                return;
            }

            model.SelectedGame = candidate.Game;
            ClosePickerAndRestoreFocus();
        }

        private async Task CommitTrainerPickerCandidateAsync(DashboardViewModel model, TrainerToolSwitchDraft draft,
            GamePickerItem candidate)
        {
            var targetId = candidate.Game.PlayniteId;
            bool IsCurrent() => IsLoaded && IsGamePickerOpen && ReferenceEquals(viewModel, model)
                && ReferenceEquals(trainerPickerDraft, draft) && model.CurrentWorkspace == WorkspaceKind.Trainers
                && draft.Matches(model.SelectedGame?.PlayniteId, model.SelectedGameTool)
                && !string.IsNullOrWhiteSpace(targetId)
                && string.Equals(candidate.Game.PlayniteId, targetId, StringComparison.Ordinal)
                && ReferenceEquals(PickerList.SelectedItem, candidate)
                && model.GamePicker.ItemsView.Contains(candidate)
                && GetWorkspaceView<TrainerCenterView>(WorkspaceKind.Trainers)?.HasSameDraft(draft) == true;

            try
            {
                if (await trainerDraftSwitchGuard.TryAllowAsync(IsCurrent,
                    () => model.AskTrainerDraftSwitch(draft, candidate.Game),
                    () => model.SaveTrainerDraftForGameSwitchAsync(draft, IsCurrent)))
                {
                    updatingTrainerPickerSelection = true;
                    try { model.SelectedGame = candidate.Game; }
                    finally { updatingTrainerPickerSelection = false; }
                }
            }
            catch (Exception ex)
            {
                model.ReportTrainerDraftSwitchFailure(ex);
            }
            finally
            {
                if (ReferenceEquals(trainerPickerDraft, draft))
                    ClosePickerAndRestoreFocus();
            }
        }

        private void OnGameSearchCompositionStarted(object sender, TextCompositionEventArgs e)
        {
            gameSearchCompositionActive = true;
        }

        private void OnGameSearchCompositionUpdated(object sender, TextCompositionEventArgs e)
        {
            gameSearchCompositionActive = TextCompositionState.IsUpdating(e.TextComposition);
        }

        private void OnGameSearchTextInput(object sender, TextCompositionEventArgs e)
        {
            gameSearchCompositionActive = TextCompositionState.IsActive(e.TextComposition);
        }

        private void OnPickerPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (PickerOverlay.Visibility != Visibility.Visible)
                return;

            if (trainerDraftSwitchGuard.IsPending)
            {
                e.Handled = true;
                return;
            }

            // An IME candidate confirmation is delivered as ImeProcessed. Let the
            // TextBox/IME consume it; closing here would commit the previously selected
            // game while the user is still composing a new search term.
            if (gameSearchCompositionActive || e.Key == Key.ImeProcessed || e.ImeProcessedKey != Key.None)
                return;

            if (PickerFilterRow.IsKeyboardFocusWithin && (GamePickerStatusComboBox.IsDropDownOpen
                || GamePickerPlatformComboBox.IsDropDownOpen || GamePickerSortComboBox.IsDropDownOpen))
                return;

            if (IsPickerKeyboardNavigationKey(e.Key))
            {
                BeginPickerKeyboardNavigationGuard();
                return;
            }

            if (e.Key == Key.Escape)
            {
                ClosePickerAndRestoreFocus();
                e.Handled = true;
                return;
            }

            if (e.Key != Key.Enter || (!GameSearchTextBox.IsKeyboardFocusWithin && !PickerList.IsKeyboardFocusWithin))
                return;

            var candidate = PickerList.SelectedItem as GamePickerItem;
            if (candidate == null || viewModel?.GamePicker == null || !viewModel.GamePicker.ItemsView.Contains(candidate))
                return;

            // ItemsView can still contain the old selection until the search debounce expires.
            e.Handled = true;
            if (!viewModel.GamePicker.MatchesCurrentFilter(candidate)) return;
            CommitPickerCandidate(candidate);
        }

        private void BeginPickerKeyboardNavigationGuard()
        {
            pickerKeyboardNavigationActive = true;
            var generation = ++pickerKeyboardNavigationGeneration;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (generation == pickerKeyboardNavigationGeneration)
                    pickerKeyboardNavigationActive = false;
            }));
        }

        private static bool IsPickerKeyboardNavigationKey(Key key)
            => key == Key.Up || key == Key.Down
                || key == Key.Left || key == Key.Right
                || key == Key.PageUp || key == Key.PageDown
                || key == Key.Home || key == Key.End;

        private void ClosePickerAndRestoreFocus()
        {
            gameSearchCompositionActive = false;
            PickerOverlay.Visibility = Visibility.Collapsed;
            var origin = pickerReturnFocus;
            RestoreTrainerPickerSelectionBinding();
            if (origin != null && origin.IsLoaded && origin.IsVisible && origin.IsEnabled && origin.Focusable
                && ReferenceEquals(Window.GetWindow(origin), Window.GetWindow(this))
                && ReferenceEquals(Keyboard.Focus(origin), origin))
                return;
            FocusGameContextButton();
        }

        private void RestoreTrainerPickerSelectionBinding()
        {
            var original = originalTrainerPickerSelectionBinding;
            var originalSynchronization = originalTrainerPickerSynchronization;
            trainerPickerDraft = null;
            originalTrainerPickerSelectionBinding = null;
            originalTrainerPickerSynchronization = null;
            pickerReturnFocus = null;
            pickerOpeningGameId = null;
            if (original == null) return;
            updatingTrainerPickerSelection = true;
            try
            {
                PickerList.SetCurrentValue(Selector.IsSynchronizedWithCurrentItemProperty, originalSynchronization);
                BindingOperations.SetBinding(PickerList, Selector.SelectedItemProperty, original);
            }
            finally { updatingTrainerPickerSelection = false; }
        }

        private void FocusGameContextButton()
        {
            if (!GameContextButton.IsVisible || !GameContextButton.Focusable)
                return;

            GameContextButton.Focus();
            Keyboard.Focus(GameContextButton);
        }

        private void OnShellSizeChanged(object sender, SizeChangedEventArgs e)
        {
            pendingResponsiveWidth = e.NewSize.Width;
            if (responsiveLayoutPending || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;

            responsiveLayoutPending = true;
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    responsiveLayoutPending = false;
                    if (!IsLoaded) return;
                    ApplyResponsiveLayout(pendingResponsiveWidth, ActualHeight);
                }), DispatcherPriority.Render);
            }
            catch (InvalidOperationException)
            {
                responsiveLayoutPending = false;
            }
        }

        private bool? historyLibraryBackupSubtle;

        private void ApplyHeaderLayout(double width)
        {
            if (width <= 0 || HeaderLayoutGrid == null)
                return;

            // The production shell can be hosted by Playnite in a smaller logical
            // viewport than the standalone RenderHarness. Move the action row below
            // the title before the header starts asking its parent for a width larger
            // than the host. This is an explicit second row, not a hidden overflow fix.
            var layout = ResponsiveLayoutCoordinator.Calculate(width, ActualHeight);
            var compact = layout.IsCompactShellHeader;
            HeaderRow.Height = compact ? GridLength.Auto : new GridLength(60);
            HeaderCommandDirectoryLabel.Visibility = width >= 1480 ? Visibility.Visible : Visibility.Collapsed;
            HeaderNotificationsButton.Visibility = width >= 1280 ? Visibility.Visible : Visibility.Collapsed;
            // Keep the whole-library action clearly labelled alongside the
            // current-game backup on History/Paths or media sync in Media Center.
            var showingHistory = PageHost.Content is SaveCenterView saves
                && (viewModel == null ? saves.IsShowingHistory : viewModel.SaveTabIndex == 0);
            var showingPaths = PageHost.Content is SaveCenterView && viewModel?.SaveTabIndex == 1;
            var compactLibraryBackup = width < 700 && (showingHistory || showingPaths || PageHost.Content is MediaCenterView);
            HeaderBackupAllLabel.Text = compactLibraryBackup ? "全库" : "全部备份";
            HeaderBackupAllIcon.Visibility = compactLibraryBackup ? Visibility.Collapsed : Visibility.Visible;
            if (historyLibraryBackupSubtle != showingHistory)
            {
                historyLibraryBackupSubtle = showingHistory;
                if (showingHistory)
                {
                    HeaderBackupButton.SetResourceReference(BackgroundProperty, "GscControlFillBrush");
                    HeaderBackupButton.SetResourceReference(ForegroundProperty, "GscPrimaryTextBrush");
                }
                else
                {
                    HeaderBackupButton.ClearValue(BackgroundProperty);
                    HeaderBackupButton.ClearValue(ForegroundProperty);
                }
            }
            // Compact hosts use a single-column header: title first, then the global
            // game picker and commands across the available width. A two-column header
            // leaves too little room for those controls while the action strip wraps.
            HeaderActionsRow.Height = compact ? GridLength.Auto : new GridLength(0);
            Grid.SetRow(HeaderTitlePanel, 0);
            Grid.SetRow(HeaderActionsPanel, compact ? 1 : 0);
            Grid.SetColumn(HeaderTitlePanel, 0);
            Grid.SetColumn(HeaderActionsPanel, compact ? 0 : 1);
            Grid.SetColumnSpan(HeaderTitlePanel, compact ? 2 : 1);
            Grid.SetColumnSpan(HeaderActionsPanel, compact ? 2 : 1);
            HeaderTitleColumn.Width = new GridLength(1, GridUnitType.Star);
            HeaderActionsColumn.Width = compact ? new GridLength(0) : GridLength.Auto;
            HeaderTitlePanel.HorizontalAlignment = HorizontalAlignment.Left;
            PageSubtitleText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            HeaderActionsPanel.HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            HeaderActionsPanel.Margin = compact
                ? new Thickness(0, 8, 0, 0)
                : new Thickness(14, 0, 0, 0);
            HeaderActionsPanel.Width = double.NaN;
            headerActionRowGap.SetRowGap(compact ? ResponsiveLayoutCoordinator.CompactActionRowGap : 0);

            // Keep the real game picker usable in the compact row while ensuring its
            // desired width plus the action buttons always fits the content column.
            var pickerWidth = layout.ShellPickerWidth;
            GameContextButton.Width = pickerWidth;
            GameContextButton.MinWidth = 0;
            GameContextButton.MaxWidth = pickerWidth;
        }

        /// <summary>
        /// Applies the responsive layout to the workspace currently hosted by PageHost.
        /// Detached cached workspaces receive the latest dimensions when activated.
        /// The fallback dimensions are used only during the first measure pass.
        /// </summary>
        public void ApplyResponsiveLayout(double width, double height)
        {
            var effectiveWidth = width > 0 ? width : ActualWidth;
            var effectiveHeight = height > 0 ? height : ActualHeight;
            // Enter and leave the compact rail at different sizes to avoid reopening the
            // sidebar while the host rounds its layout across a DPI or pixel boundary.
            // The expanded rail takes 270 DIP and MainPageHost margins take another 44.
            // Leave the history toolbar its 565 DIP single-row budget before expanding.
            const double compactThreshold = 880;
            var narrowViewport = effectiveWidth < compactThreshold + (sidebarInNarrowViewport ? 40 : 0);
            if (effectiveWidth > 0 && sidebarInNarrowViewport != narrowViewport)
            {
                sidebarInNarrowViewport = narrowViewport;
                var collapsed = narrowViewport || sidebarPreferredCollapsed;
                if (sidebarCollapsed != collapsed || sidebarTransitionRunning)
                {
                    sidebarCollapsed = collapsed;
                    // Width follows the viewport once. Do not start a resize animation;
                    // the pointer may still be moving and Pages must keep their selection.
                    sidebarTransitionGeneration++;
                    sidebarTransitionRunning = false;
                    SidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
                    ApplySidebarLayout(recomputeResponsiveLayout: false);
                }
            }
            ApplyHeaderLayout(effectiveWidth);
            ApplyPageLayout(effectiveWidth, effectiveHeight);
        }

        private void ApplyPageLayout(double fallbackWidth, double fallbackHeight)
        {
            var width = PageHost.ActualWidth > 0
                ? PageHost.ActualWidth
                : fallbackWidth > 0 ? fallbackWidth : ActualWidth;
            var height = PageHost.ActualHeight > 0
                ? PageHost.ActualHeight
                : fallbackHeight > 0 ? fallbackHeight : ActualHeight;
            if (width <= 0 || height <= 0) return;
            var hostedPage = PageHost.Content;
            if (!pages.Values.Any(page => ReferenceEquals(page, hostedPage)))
                return;

            var layout = ResponsiveLayoutCoordinator.Calculate(width, height);
            switch (hostedPage)
            {
                case OverviewView overview:
                    overview.ApplyResponsiveColumns(layout.OverviewUsesStackedColumns);
                    overview.ApplyResponsiveWidth(width);
                    overview.ApplyResponsiveHeight(height, layout.OverviewUsesStackedColumns);
                    break;
                case SaveCenterView saves:
                    saves.ApplyResponsiveLayout(width, height);
                    break;
                case TrainerCenterView trainers:
                    trainers.ApplyResponsiveLayout(width, height);
                    break;
                case MediaCenterView media:
                    media.ApplyResponsiveLayout(width, height);
                    break;
                case TaskCenterView tasks:
                    tasks.ApplyResponsiveLayout(width, height);
                    break;
                case NotificationInboxView notifications:
                    notifications.ApplyResponsiveLayout(width, height);
                    break;
                case MaintenanceView maintenance:
                    maintenance.ApplyResponsiveLayout(width, height);
                    break;
            }
        }
    }
}
