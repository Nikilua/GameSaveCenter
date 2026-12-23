using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Infrastructure;
using Microsoft.Win32;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.Settings
{
    public partial class GameSaveCenterSettingsView : UserControl
    {
        public static readonly DependencyProperty SearchTermsProperty = DependencyProperty.RegisterAttached(
            "SearchTerms",
            typeof(string),
            typeof(GameSaveCenterSettingsView),
            new PropertyMetadata(string.Empty));

        public static void SetSearchTerms(DependencyObject element, string value)
            => element.SetValue(SearchTermsProperty, value ?? string.Empty);

        public static string GetSearchTerms(DependencyObject element)
            => (string)element.GetValue(SearchTermsProperty);

        private static readonly ILogger Logger = LogManager.GetLogger();
        private bool entrancePlayed;
        private bool settingsTransferInProgress;
        private bool responsiveLayoutPending;
        private bool adaptiveThemePending;
        private bool validationPending;
        private bool pathValidationPending;
        private bool systemParametersSubscribed;
        private PlayniteThemeResourceWatcher? hostThemeWatcher;
        private bool scrollSelectionPending;
        private bool settingsBaselineInitialized;
        private bool settingsClosePromptOpen;
        private bool restoreDraftFocusOnLoad;
        private bool isShortHeightSettingsLayout;
        private int firstValidationCategoryIndex;
        private Size pendingResponsiveSize;
        private GameSaveCenterSettings? observedSettings;
        private Window? observedHostWindow;
        private Window? observedOwnerWindow;
        private readonly Window? capturedPlayniteWindow;
        private double originalSettingsHostMaxWidth;
        private double originalSettingsHostMaxHeight;
        private bool settingsHostSizeLimitsCaptured;
        private FrameworkElement? draftFocusTarget;
        private int draftFocusCategoryIndex;
        private string savedSettingsFingerprint = string.Empty;
        private long pathValidationGeneration;
        private IReadOnlyList<string> pathValidationErrors = Array.Empty<string>();
        private readonly SettingsSaveFeedbackState saveFeedback = new();
        private readonly DispatcherTimer notificationScheduleStatusTimer;
        private readonly LatestAsyncValidationCoordinator<SettingsPathValidationSnapshot, IReadOnlyList<string>> pathValidationCoordinator = new();
        private readonly List<ValidationFieldTarget> validationFieldTargets = new();
        private readonly List<SettingsSearchTarget> settingsSearchTargets = new();
        private ValidationFieldTarget? firstValidationTarget;
        private bool settingsSearchApplying;
        private int settingsSearchOriginCategory = -1;
        private double settingsSearchOriginOffset;
        private string appliedSettingsSearchQuery = string.Empty;

        private sealed class ValidationFieldTarget
        {
            private readonly Func<FrameworkElement?> resolveElement;

            public ValidationFieldTarget(int categoryIndex, string displayName, Func<FrameworkElement?> resolveElement)
            {
                CategoryIndex = categoryIndex;
                DisplayName = displayName;
                this.resolveElement = resolveElement;
            }

            public int CategoryIndex { get; }
            public string DisplayName { get; }
            public FrameworkElement? Element => resolveElement();
        }

        private sealed class ValidationSummaryEntry
        {
            public ValidationSummaryEntry(string message, ValidationFieldTarget? target)
            {
                Message = message;
                Target = target;
            }

            public string Message { get; }
            public ValidationFieldTarget? Target { get; }
        }

        private sealed class SettingsSearchTarget
        {
            public SettingsSearchTarget(int categoryIndex, FrameworkElement element, string terms)
            {
                CategoryIndex = categoryIndex;
                Element = element;
                Terms = terms;
            }

            public int CategoryIndex { get; }
            public FrameworkElement Element { get; }
            public string Terms { get; }
        }

        public GameSaveCenterSettingsView() : this(null) { }

        internal GameSaveCenterSettingsView(Window? playniteWindow)
        {
            capturedPlayniteWindow = playniteWindow;
            InitializeComponent();
            UpdateSettingsResetDefaultsHeader();
            notificationScheduleStatusTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMinutes(1)
            };
            notificationScheduleStatusTimer.Tick += (_, __) => observedSettings?.RefreshNotificationScheduleStatus();
            SettingsResetFieldComboBox.ItemsSource = SettingsResetCatalog.Fields;
            SettingsResetFieldComboBox.SelectedIndex = 0;
            SettingsPathEditorComboBox.ItemsSource = SettingsPathEditorCatalog.Options;
            SettingsPathEditorComboBox.SelectedIndex = 0;
            RegisterSettingsSearchTargets();
            RegisterValidationFieldTargets();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsVisibleChanged += OnIsVisibleChanged;
            SizeChanged += OnSizeChanged;
            DataContextChanged += OnDataContextChanged;
            AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(OnSettingsFieldChanged));
            AddHandler(ComboBox.SelectionChangedEvent, new SelectionChangedEventHandler(OnSettingsFieldChanged));
            AddHandler(CheckBox.ClickEvent, new RoutedEventHandler(OnSettingsFieldChanged));
            AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(OnSettingsFieldChanged));
            AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(OnSettingsFieldChanged));
            AddHandler(Validation.ErrorEvent, new RoutedEventHandler(OnSettingsValidationErrorChanged));
        }

        private void RegisterSettingsSearchTargets()
        {
            settingsSearchTargets.Clear();
            var panels = new FrameworkElement[]
            {
                SettingsGeneralPanel,
                SettingsBackupPanel,
                SettingsAppearancePanel,
                SettingsAutomationPanel,
                SettingsMigrationPanel
            };
            for (var categoryIndex = 0; categoryIndex < panels.Length; categoryIndex++)
            {
                foreach (var node in EnumerateLogicalTree(panels[categoryIndex]))
                {
                    if (node is not FrameworkElement element) continue;
                    var terms = GetSearchTerms(element);
                    if (!string.IsNullOrWhiteSpace(terms))
                        settingsSearchTargets.Add(new SettingsSearchTarget(categoryIndex, element, terms));
                }
            }
        }

        private static IEnumerable<DependencyObject> EnumerateLogicalTree(DependencyObject root)
        {
            yield return root;
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                foreach (var descendant in EnumerateLogicalTree(child))
                    yield return descendant;
            }
        }

        private void OnSettingsSearchTextChanged(object sender, TextChangedEventArgs e)
            => ApplySettingsSearch();

        private void OnClearSettingsSearchClick(object sender, RoutedEventArgs e)
        {
            SettingsSearchTextBox.Clear();
            SettingsSearchTextBox.Focus();
            Keyboard.Focus(SettingsSearchTextBox);
            e.Handled = true;
        }

        private bool HasSettingsSearch
            => !string.IsNullOrWhiteSpace(SettingsSearchTextBox?.Text);

        private void ApplySettingsSearch()
        {
            if (settingsSearchApplying) return;
            settingsSearchApplying = true;
            try
            {
                var tabs = SettingsSectionTabs;
                var summary = SettingsSearchSummary;
                if (tabs == null || summary == null) return;
                var query = SettingsSearchTextBox?.Text?.Trim() ?? string.Empty;
                var wasSearching = appliedSettingsSearchQuery.Length > 0;
                var panels = new FrameworkElement[]
                {
                    SettingsGeneralPanel,
                    SettingsBackupPanel,
                    SettingsAppearancePanel,
                    SettingsAutomationPanel,
                    SettingsMigrationPanel
                };
                if (query.Length > 0 && !wasSearching)
                {
                    settingsSearchOriginCategory = Math.Max(0, Math.Min(panels.Length - 1, SettingsSectionTabs?.SelectedIndex ?? 0));
                    settingsSearchOriginOffset = SettingsScroller?.VerticalOffset ?? 0;
                }
                if (query.Length == 0)
                {
                    foreach (var target in settingsSearchTargets)
                        target.Element.Visibility = Visibility.Visible;
                    var selectedIndex = wasSearching && settingsSearchOriginCategory >= 0
                        ? settingsSearchOriginCategory
                        : tabs.SelectedIndex;
                    for (var index = 0; index < panels.Length; index++)
                        SetCategoryVisibility(panels[index], index == selectedIndex);
                    summary.Visibility = Visibility.Collapsed;
                    appliedSettingsSearchQuery = string.Empty;
                    settingsSearchOriginCategory = -1;
                    if (wasSearching)
                    {
                        if (tabs.SelectedIndex != selectedIndex)
                            tabs.SelectedIndex = selectedIndex;
                        SettingsScroller?.ScrollToVerticalOffset(settingsSearchOriginOffset);
                        settingsSearchOriginOffset = 0;
                    }
                    return;
                }

                var matchingCategories = new HashSet<int>();
                var matchCount = 0;
                foreach (var target in settingsSearchTargets)
                {
                    var matches = ContainsSearchTerm(target.Terms, query);
                    target.Element.Visibility = matches ? Visibility.Visible : Visibility.Collapsed;
                    if (matches)
                    {
                        matchCount++;
                        matchingCategories.Add(target.CategoryIndex);
                    }
                }

                for (var index = 0; index < panels.Length; index++)
                    SetCategoryVisibility(panels[index], matchingCategories.Contains(index));

                summary.Text = matchCount == 0
                    ? $"没有找到“{query}”匹配的设置；清空搜索恢复原分类。"
                    : $"找到 {matchCount} 个匹配设置，涉及 {matchingCategories.Count} 个分类；搜索只改变可见字段，不会修改配置。";
                summary.Visibility = Visibility.Visible;
                var firstCategory = matchingCategories.OrderBy(index => index).DefaultIfEmpty(-1).First();
                if (firstCategory >= 0 && tabs.SelectedIndex != firstCategory)
                    tabs.SelectedIndex = firstCategory;
                if (!string.Equals(appliedSettingsSearchQuery, query, StringComparison.Ordinal))
                    SettingsScroller?.ScrollToTop();
                appliedSettingsSearchQuery = query;
            }
            finally
            {
                settingsSearchApplying = false;
            }
        }

        private static bool ContainsSearchTerm(string value, string query)
        {
            var compactValue = value.Replace(" ", string.Empty);
            var compactQuery = query.Replace(" ", string.Empty);
            if (compactValue.IndexOf(compactQuery, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            return query.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .All(token => value.IndexOf(token, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void RegisterValidationFieldTargets()
        {
            validationFieldTargets.Add(new ValidationFieldTarget(0, "Worker 可执行文件", () => WorkerExecutableTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(0, "Ludusavi 可执行文件", () => LudusaviExecutableTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(0, "存档目录", () => LudusaviBackupDirectoryTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(0, "Rclone 可执行文件", () => RcloneExecutableTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(0, "媒体目录", () => MediaArchiveDirectoryTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(0, "本地镜像目录", () => LocalMirrorPathTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(1, "完整备份保留数量", () => FullBackupLimitTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(1, "差异备份保留数量", () => DifferentialBackupLimitTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(1, "压缩等级", () => CompressionLevelTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(2, "毛玻璃强度", () => GlassStrengthSlider));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "默认游玩中备份间隔", () => DefaultBackupIntervalMinutesTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "进程检测间隔", () => ProcessPollingSecondsTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "管理面板刷新间隔", () => DashboardRefreshSecondsTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "最近保护统计窗口", () => RecentProtectionWindowComboBox));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "恢复巡检间隔", () => HealthInspectionIntervalMinutesTextBox));
            validationFieldTargets.Add(new ValidationFieldTarget(3, "重新验证有效期", () => HealthInspectionStaleAfterDaysTextBox));
        }

        private GameSaveCenterSettings? CurrentSettings => DataContext as GameSaveCenterSettings;

        // Instance-scoped policy input lets STA behavior tests simulate Windows motion
        // preference notifications without changing the user's actual system settings.
        // Production leaves it unset and reads the live system policy.
        internal Func<bool>? MotionEnabledOverrideForBehaviorTest { get; set; }

        private bool MotionEnabled => MotionEnabledOverrideForBehaviorTest?.Invoke()
            ?? GscMotion.IsEnabled(CurrentSettings?.EnableUiAnimations ?? true);

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            hostThemeWatcher ??= new PlayniteThemeResourceWatcher(this, () =>
            {
                if (CurrentSettings?.ThemeMode == GameSaveCenterThemeMode.FollowPlaynite)
                    QueueAdaptiveThemeUpdate();
            });
            observedSettings?.RefreshNotificationScheduleStatus();
            notificationScheduleStatusTimer.Start();
            if (!systemParametersSubscribed)
            {
                SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
                systemParametersSubscribed = true;
            }
            ApplyAdaptiveTheme();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            AttachHostWindowClosingHandler();
            RealHostUiAuditService.TryCaptureSettings(this);
            StartPathValidation(++pathValidationGeneration);
            RefreshValidationSummary();
            RefreshSaveState();
            if (restoreDraftFocusOnLoad && HasUnsavedSettings)
            {
                restoreDraftFocusOnLoad = false;
                BeginUiSafely(RestoreDraftFocus, DispatcherPriority.Loaded);
            }
            if (entrancePlayed)
            {
                SettingsShell.Opacity = 1;
                return;
            }

            entrancePlayed = true;
            BeginUiSafely(PlayEntranceAnimation, DispatcherPriority.Loaded);
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible) return;
            ApplyAdaptiveTheme();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
            => QueueResponsiveLayout(e.NewSize);

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            InvalidatePathValidation();
            saveFeedback.Reset();
            if (observedSettings != null)
            {
                observedSettings.SettingsCommitted -= OnSettingsCommitted;
                observedSettings.SettingsReverted -= OnSettingsReverted;
                observedSettings.SettingsSaveStarted -= OnSettingsSaveStarted;
                observedSettings.SettingsApplyStarted -= OnSettingsApplyStarted;
                observedSettings.SettingsApplyCompleted -= OnSettingsApplyCompleted;
                observedSettings.SettingsSaveFailed -= OnSettingsSaveFailed;
                observedSettings.SettingsConflictDetected -= OnSettingsConflictDetected;
            }

            observedSettings = e.NewValue as GameSaveCenterSettings;
            if (observedSettings == null)
            {
                RefreshSaveState();
                return;
            }
            observedSettings.RefreshNotificationScheduleStatus();

            observedSettings.SettingsCommitted += OnSettingsCommitted;
            observedSettings.SettingsReverted += OnSettingsReverted;
            observedSettings.SettingsSaveStarted += OnSettingsSaveStarted;
            observedSettings.SettingsApplyStarted += OnSettingsApplyStarted;
            observedSettings.SettingsApplyCompleted += OnSettingsApplyCompleted;
            observedSettings.SettingsSaveFailed += OnSettingsSaveFailed;
            observedSettings.SettingsConflictDetected += OnSettingsConflictDetected;
            if (!settingsTransferInProgress || !settingsBaselineInitialized)
            {
                savedSettingsFingerprint = observedSettings.GetEditBaselineFingerprint();
                settingsBaselineInitialized = true;
            }

            if (IsLoaded)
                StartPathValidation(pathValidationGeneration);
            RefreshValidationSummary();
            RefreshSaveState();
        }

        private void OnSettingsCommitted(object? sender, EventArgs e)
        {
            if (sender is not GameSaveCenterSettings settings) return;
            savedSettingsFingerprint = settings.CreateSettingsFingerprint();
            settingsBaselineInitialized = true;
            InvalidatePathValidation();
            if (IsLoaded)
                StartPathValidation(pathValidationGeneration);
            RefreshValidationSummary();
            RefreshSaveState();
        }

        private void OnSettingsSaveStarted(object? sender, EventArgs e)
        {
            saveFeedback.BeginSave();
            if (IsLoaded) RefreshSaveState();
        }

        private void OnSettingsApplyStarted(object? sender, EventArgs e)
        {
            saveFeedback.BeginApply();
            if (IsLoaded) RefreshSaveState();
        }

        private void OnSettingsApplyCompleted(object? sender, EventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                saveFeedback.CompleteApply();
                RefreshSaveState();
            }, DispatcherPriority.Background);
        }

        private void OnSettingsSaveFailed(object? sender, SettingsSaveFailedEventArgs e)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded) return;
                saveFeedback.Fail(e);
                RefreshSaveState();
            }, DispatcherPriority.Background);
        }

        private void OnSettingsConflictDetected(object? sender, SettingsConflictDetectedEventArgs e)
        {
            if (sender is GameSaveCenterSettings settings)
            {
                savedSettingsFingerprint = settings.GetEditBaselineFingerprint();
                settingsBaselineInitialized = true;
            }

            saveFeedback.Reset();
            RefreshSaveState();
            ShowSettingsMessage(e.Summary, "设置保存冲突", MessageBoxImage.Warning);
        }

        private void OnSettingsReverted(object? sender, EventArgs e)
        {
            if (sender is not GameSaveCenterSettings settings) return;
            savedSettingsFingerprint = settings.CreateSettingsFingerprint();
            settingsBaselineInitialized = true;
            saveFeedback.Reset();
            InvalidatePathValidation();
            if (IsLoaded)
                StartPathValidation(pathValidationGeneration);
            RefreshValidationSummary();
            RefreshSaveState();
        }

        private void OnSettingsFieldChanged(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, SettingsPathEditorComboBox)) return;
            QueueValidationSummaryUpdate();
        }

        private void OnSettingsValidationErrorChanged(object sender, RoutedEventArgs e)
            => QueueValidationSummaryUpdate();

        // Coalesce per-keystroke notifications so typing a long path does not synchronously
        // hit the filesystem on every character or compete with the input caret/layout pass.
        private void QueueValidationSummaryUpdate()
        {
            if (!IsLoaded) return;
            saveFeedback.ResetFailureAfterEdit();
            pathValidationGeneration++;
            if (validationPending) return;
            validationPending = true;
            if (BeginUiSafely(() =>
            {
                validationPending = false;
                if (!IsLoaded) return;
                StartPathValidation(pathValidationGeneration);
                RefreshValidationSummary();
            }, DispatcherPriority.Background)) return;

            validationPending = false;
        }

        private void RefreshValidationSummary()
            => RefreshValidationSummaryCore(!IsLoaded);

        private void RefreshValidationSummaryCore(bool includeSynchronousPathValidation)
        {
            var settings = CurrentSettings;
            if (settings == null || SettingsValidationSummary == null || SettingsValidationDetails == null
                || SettingsValidationDetailsText == null || SettingsGeneralValidationHint == null) return;
            var errors = new List<string>();
            if (includeSynchronousPathValidation)
                settings.VerifySettings(out errors);
            else
            {
                settings.VerifySettingsWithoutPathAvailability(out errors);
                errors.AddRange(pathValidationErrors);
            }
            var entries = errors
                .Select(error => new ValidationSummaryEntry(error, ResolveValidationTarget(error)))
                .ToList();
            foreach (var target in validationFieldTargets)
            {
                var element = target.Element;
                if (element == null || !element.IsEnabled) continue;
                foreach (var validationError in Validation.GetErrors(element))
                {
                    var message = validationError.ErrorContent?.ToString();
                    if (string.IsNullOrWhiteSpace(message)
                        || entries.Any(entry => ReferenceEquals(entry.Target, target)
                            && string.Equals(entry.Message, message, StringComparison.Ordinal)))
                        continue;
                    entries.Add(new ValidationSummaryEntry(message!, target));
                }
            }

            UpdateValidationFieldHelp(entries);
            firstValidationTarget = entries.Select(entry => entry.Target).FirstOrDefault(target => target != null);
            if (entries.Count == 0)
            {
                firstValidationTarget = null;
                SettingsValidationSummary.Visibility = Visibility.Collapsed;
                SettingsValidationLocateButton.Visibility = Visibility.Collapsed;
                SettingsValidationDetails.Visibility = Visibility.Collapsed;
                SettingsGeneralValidationHint.Visibility = Visibility.Collapsed;
                RefreshSaveState(true);
                return;
            }
            firstValidationCategoryIndex = firstValidationTarget?.CategoryIndex
                ?? FindValidationCategoryIndex(entries.Select(entry => entry.Message));
            // Keep the header as a compact status and leave the full messages either beside
            // their fields or behind an explicit disclosure.  Joining path-heavy errors here
            // used most of a small settings host before the user reached a single field.
            SettingsValidationSummary.Text = $"有 {entries.Count} 项设置需要修正";
            SettingsValidationSummary.ToolTip = string.Join(Environment.NewLine, entries.Select(entry => entry.Message));
            SettingsValidationSummary.Visibility = Visibility.Visible;
            SettingsValidationLocateButton.Visibility = Visibility.Visible;
            RebuildValidationDetails(entries);
            SettingsValidationDetails.Visibility = Visibility.Visible;
            // Targeted path errors already appear beside their own editor and in
            // the header disclosure; do not repeat long paths above every field.
            var generalErrors = entries
                .Where(entry => entry.Target == null && FindValidationCategoryIndex(new[] { entry.Message }) == 0)
                .Select(entry => entry.Message)
                .ToArray();
            SettingsGeneralValidationHint.Text = generalErrors.Length == 0
                ? string.Empty
                : string.Join(Environment.NewLine, generalErrors.Select(error => "需要修正：" + error));
            SettingsGeneralValidationHint.Visibility = generalErrors.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            SettingsValidationLocateButton.ToolTip = firstValidationTarget == null
                ? $"切换到“{GetSettingsCategoryName(firstValidationCategoryIndex)}”并查看首个校验错误。"
                : $"切换到“{GetSettingsCategoryName(firstValidationCategoryIndex)}”并聚焦{firstValidationTarget.DisplayName}。";
            RefreshSaveState(false);
        }

        private void StartPathValidation(long generation)
        {
            if (!IsLoaded || generation != pathValidationGeneration) return;
            var settings = CurrentSettings;
            if (settings == null) return;

            pathValidationPending = true;
            pathValidationErrors = Array.Empty<string>();
            var snapshot = settings.CreatePathValidationSnapshot();
            pathValidationCoordinator.Start(
                snapshot,
                SettingsPathValidationService.ValidateAsync,
                (_, errors) => PresentPathValidationResult(generation, errors),
                (_, exception) => PresentPathValidationFailure(generation, exception));
        }

        private void PresentPathValidationResult(long generation, IReadOnlyList<string> errors)
        {
            BeginUiSafely(() =>
            {
                if (!IsLoaded || generation != pathValidationGeneration) return;
                pathValidationPending = false;
                pathValidationErrors = errors ?? Array.Empty<string>();
                RefreshValidationSummary();
            }, DispatcherPriority.Background);
        }

        private void PresentPathValidationFailure(long generation, Exception exception)
        {
            Logger.Error(exception, "GameSaveCenter settings path validation failed.");
            BeginUiSafely(() =>
            {
                if (!IsLoaded || generation != pathValidationGeneration) return;
                pathValidationPending = false;
                pathValidationErrors = new[] { "设置路径校验失败，请稍后重试。" };
                RefreshValidationSummary();
            }, DispatcherPriority.Background);
        }

        private void InvalidatePathValidation()
        {
            pathValidationGeneration++;
            pathValidationCoordinator.Cancel();
            pathValidationPending = false;
            pathValidationErrors = Array.Empty<string>();
        }

        private void OnSettingsValidationLocateClick(object sender, RoutedEventArgs e)
        {
            FocusValidationTarget(firstValidationTarget);
            e.Handled = true;
        }

        private void OnSettingsPathEditorSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshSettingsPathEditorStatus(false);
            e.Handled = true;
        }

        private void OnSettingsPathBrowseClick(object sender, RoutedEventArgs e)
        {
            if (!TryGetCurrentPathEditor(out var option, out var textBox)) return;
            var currentValue = textBox.Text ?? string.Empty;
            string? selectedPath = null;
            if (option.Kind == SettingsPathEditorKind.Directory)
            {
                using (var dialog = new Forms.FolderBrowserDialog
                {
                    Description = $"选择{option.DisplayName}",
                    ShowNewFolderButton = true,
                    SelectedPath = GetPathDialogInitialDirectory(currentValue, true)
                })
                {
                    if (dialog.ShowDialog() == Forms.DialogResult.OK)
                        selectedPath = dialog.SelectedPath;
                }
            }
            else
            {
                var dialog = new OpenFileDialog
                {
                    Title = $"选择{option.DisplayName}",
                    Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
                    CheckFileExists = true,
                    Multiselect = false,
                    InitialDirectory = GetPathDialogInitialDirectory(currentValue, false)
                };
                if (dialog.ShowDialog() == true)
                    selectedPath = dialog.FileName;
            }

            if (string.IsNullOrWhiteSpace(selectedPath)) return;
            textBox.Text = selectedPath;
            RefreshSettingsPathEditorStatus(true);
            e.Handled = true;
        }

        private void OnSettingsPathValidateClick(object sender, RoutedEventArgs e)
        {
            RefreshSettingsPathEditorStatus(true);
            e.Handled = true;
        }

        private void OnSettingsPathOpenClick(object sender, RoutedEventArgs e)
        {
            if (!TryGetCurrentPathEditor(out var option, out var textBox)) return;
            var probe = SettingsPathEditorService.Probe(option, textBox.Text);
            if (!probe.IsValid)
            {
                SetSettingsPathEditorStatus(option, probe.Message);
                e.Handled = true;
                return;
            }

            try
            {
                var arguments = option.Kind == SettingsPathEditorKind.Executable
                    ? "/select,\"" + probe.ExpandedPath + "\""
                    : "\"" + probe.ExpandedPath + "\"";
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = arguments,
                    UseShellExecute = false
                });
                SetSettingsPathEditorStatus(option, "当前路径已打开。", false);
            }
            catch (Exception exception)
            {
                Logger.Error(exception, "GameSaveCenter settings path editor failed to open the current path.");
                SetSettingsPathEditorStatus(option, "当前路径有效，但打开失败：" + exception.Message);
            }

            e.Handled = true;
        }

        private void OnNotificationMutePresetClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GameSaveCenterSettings settings
                || sender is not Button button
                || !int.TryParse(button.Tag?.ToString(), out var minutes)
                || minutes < 1
                || minutes > 24 * 60)
            {
                e.Handled = true;
                return;
            }

            settings.NotificationMutedUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
            settings.RefreshNotificationScheduleStatus();
            e.Handled = true;
        }

        private void OnNotificationMuteReleaseClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is GameSaveCenterSettings settings)
            {
                settings.NotificationMutedUntilUtc = null;
                settings.RefreshNotificationScheduleStatus();
            }
            e.Handled = true;
        }

        private void OnSettingsPathCopyClick(object sender, RoutedEventArgs e)
        {
            _ = CopySettingsPathAsync(sender as FrameworkElement);
            e.Handled = true;
        }

        private async Task CopySettingsPathAsync(FrameworkElement? feedbackTarget = null)
        {
            if (!TryGetCurrentPathEditor(out var option, out var textBox)) return;
            var value = ClipboardValueSanitizer.Sanitize(textBox.Text ?? string.Empty);
            if (value.Length == 0)
            {
                SetSettingsPathEditorStatus(option, "当前字段为空，无法复制。");
                ClipboardFeedback.Show(feedbackTarget ?? SettingsPathEditorStatus, "当前字段为空，无法复制。", true);
                return;
            }

            var copied = await ClipboardRetry.TrySetTextAsync(value, Clipboard.SetText).ConfigureAwait(true);
            var message = copied
                ? "完整路径已复制到剪贴板。"
                : "复制失败：剪贴板暂时被其他程序占用，请稍后重试。";
            SetSettingsPathEditorStatus(option, message, !copied);
            ClipboardFeedback.Show(feedbackTarget ?? SettingsPathEditorStatus, message, !copied);
        }

        private bool TryGetCurrentPathEditor(out SettingsPathEditorOption option, out TextBox textBox)
        {
            option = SettingsPathEditorComboBox?.SelectedItem as SettingsPathEditorOption
                ?? SettingsPathEditorCatalog.Options.First();
            textBox = ResolvePathEditorTextBox(option)!;
            return textBox != null;
        }

        private TextBox? ResolvePathEditorTextBox(SettingsPathEditorOption option)
        {
            switch (option.Key)
            {
                case "WorkerExecutable": return WorkerExecutableTextBox;
                case "LudusaviExecutable": return LudusaviExecutableTextBox;
                case "LudusaviBackupDirectory": return LudusaviBackupDirectoryTextBox;
                case "RcloneExecutable": return RcloneExecutableTextBox;
                case "MediaArchiveDirectory": return MediaArchiveDirectoryTextBox;
                case "LocalMirrorPath": return LocalMirrorPathTextBox;
                default: return null;
            }
        }

        private void RefreshSettingsPathEditorStatus(bool probeCurrent)
        {
            if (!TryGetCurrentPathEditor(out var option, out var textBox)) return;
            if (!probeCurrent)
            {
                SetSettingsPathEditorStatus(option, string.IsNullOrWhiteSpace(textBox.Text)
                    ? "当前字段尚未填写。"
                    : "可浏览、校验、打开或复制当前字段。", false);
                return;
            }

            var probe = SettingsPathEditorService.Probe(option, textBox.Text);
            SetSettingsPathEditorStatus(option, probe.Message, !probe.IsValid);
        }

        private void SetSettingsPathEditorStatus(SettingsPathEditorOption option, string message, bool isError = false)
        {
            if (SettingsPathEditorStatus == null) return;
            var fullMessage = $"{option.DisplayName}：{message}";
            SettingsPathEditorStatus.Text = fullMessage;
            AutomationProperties.SetHelpText(SettingsPathEditorStatus, fullMessage);
            AutomationProperties.SetName(SettingsPathEditorStatus, "当前路径编辑反馈：" + option.DisplayName);
            SettingsPathEditorStatus.Foreground = isError
                ? (Brush)FindResource("GscErrorBrush")
                : (Brush)FindResource("GscSecondaryTextBrush");
        }

        private static string GetPathDialogInitialDirectory(string value, bool allowDirectory)
        {
            var expanded = Environment.ExpandEnvironmentVariables(value?.Trim() ?? string.Empty);
            if (allowDirectory && Directory.Exists(expanded)) return expanded;
            var parent = string.Empty;
            try { parent = Path.GetDirectoryName(Path.GetFullPath(expanded)) ?? string.Empty; }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is IOException)
            {
                parent = string.Empty;
            }
            return Directory.Exists(parent)
                ? parent
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private void OnResetSingleFieldClick(object sender, RoutedEventArgs e)
        {
            var settings = CurrentSettings;
            var option = SettingsResetFieldComboBox.SelectedItem as SettingsResetFieldOption;
            if (settings == null || option == null) return;
            if (!ConfirmSettingsReset("确认恢复单字段默认", SettingsResetCatalog.BuildFieldImpact(option))) return;

            SettingsResetCatalog.ResetField(settings, option.Key);
            RefreshSettingsAfterDraftReset();
        }

        private void OnToggleSettingsResetDefaultsClick(object sender, RoutedEventArgs e)
            => SettingsResetDefaultsExpander.IsExpanded = !SettingsResetDefaultsExpander.IsExpanded;

        private void OnSettingsResetDefaultsExpanded(object sender, RoutedEventArgs e)
            => UpdateSettingsResetDefaultsHeader();

        private void OnSettingsResetDefaultsCollapsed(object sender, RoutedEventArgs e)
            => UpdateSettingsResetDefaultsHeader();

        private void UpdateSettingsResetDefaultsHeader()
        {
            var expanded = SettingsResetDefaultsExpander.IsExpanded;
            SettingsResetDefaultsCard.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            SettingsResetDefaultsToggleButton.Content = expanded ? "收起" : "恢复默认";
            AutomationProperties.SetName(SettingsResetDefaultsToggleButton,
                expanded ? "收起恢复默认设置" : "展开恢复默认设置");
            AutomationProperties.SetHelpText(SettingsResetDefaultsToggleButton,
                expanded
                    ? "收起恢复默认选项。已展开的操作仍只修改当前草稿。"
                    : "展开后可恢复单个字段或全部安全设置默认值。路径、云端目标和设备身份始终保留；操作只修改当前草稿，可用 Playnite 的取消按钮放弃。");
        }

        private void OnResetGeneralDefaultsClick(object sender, RoutedEventArgs e)
            => ResetSettingsCategory(SettingsResetCategory.General);

        private void OnResetBackupDefaultsClick(object sender, RoutedEventArgs e)
            => ResetSettingsCategory(SettingsResetCategory.BackupRestore);

        private void OnResetAppearanceDefaultsClick(object sender, RoutedEventArgs e)
            => ResetSettingsCategory(SettingsResetCategory.Appearance);

        private void OnResetAutomationDefaultsClick(object sender, RoutedEventArgs e)
            => ResetSettingsCategory(SettingsResetCategory.AutomationMedia);

        private void OnResetAllDefaultsClick(object sender, RoutedEventArgs e)
        {
            var settings = CurrentSettings;
            if (settings == null || !ConfirmSettingsReset("确认恢复全部默认", SettingsResetCatalog.BuildAllImpact())) return;

            SettingsResetCatalog.ResetAll(settings);
            RefreshSettingsAfterDraftReset();
        }

        private void ResetSettingsCategory(SettingsResetCategory category)
        {
            var settings = CurrentSettings;
            if (settings == null || !ConfirmSettingsReset($"确认恢复{SettingsResetCatalog.GetCategoryDisplay(category)}默认", SettingsResetCatalog.BuildCategoryImpact(category))) return;

            SettingsResetCatalog.ResetCategory(settings, category);
            RefreshSettingsAfterDraftReset();
        }

        private bool ConfirmSettingsReset(string title, string impact)
        {
            var host = Window.GetWindow(this);
            return ShowSettingsActionConfirmation(host, impact, title) == MessageBoxResult.Yes;
        }

        private MessageBoxResult ShowSettingsActionConfirmation(Window? host, string message, string title)
            => SettingsActionConfirmationPromptForTesting?.Invoke(
                   host,
                   message,
                   title,
                   MessageBoxButton.YesNo,
                   MessageBoxImage.Warning)
               ?? MessageBox.Show(host, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning);

        // Tests drive the real confirmation branch without opening a native modal dialog.
        internal Func<Window?, string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult>? SettingsActionConfirmationPromptForTesting { get; set; }

        private void RefreshSettingsAfterDraftReset()
        {
            var settings = CurrentSettings;
            if (settings == null) return;

            // Auto-properties in the Playnite settings DTO intentionally stay lightweight.
            // Rebinding the same pending-edit instance refreshes every field without ending
            // the edit session, so Playnite's Cancel button can still restore the prior draft.
            DataContext = null;
            DataContext = settings;
            ApplyAdaptiveTheme();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            InvalidatePathValidation();
            if (IsLoaded) StartPathValidation(pathValidationGeneration);
            RefreshValidationSummary();
            RefreshSaveState();
        }

        private ValidationFieldTarget? ResolveValidationTarget(string error)
        {
            if (ContainsOrdinal(error, "Worker")) return FindValidationTarget("Worker 可执行文件");
            if (ContainsOrdinal(error, "存档目录")) return FindValidationTarget("存档目录");
            if (ContainsOrdinal(error, "媒体目录")) return FindValidationTarget("媒体目录");
            if (ContainsOrdinal(error, "镜像")) return FindValidationTarget("本地镜像目录");
            if (ContainsOrdinal(error, "Ludusavi")) return FindValidationTarget("Ludusavi 可执行文件");
            if (ContainsOrdinal(error, "Rclone")) return FindValidationTarget("Rclone 可执行文件");
            if (ContainsOrdinal(error, "定时备份")) return FindValidationTarget("默认游玩中备份间隔");
            if (ContainsOrdinal(error, "进程检测")) return FindValidationTarget("进程检测间隔");
            if (ContainsOrdinal(error, "管理面板") || ContainsOrdinal(error, "面板刷新")) return FindValidationTarget("管理面板刷新间隔");
            if (ContainsOrdinal(error, "统计窗口") || ContainsOrdinal(error, "保护窗口")) return FindValidationTarget("最近保护统计窗口");
            if (ContainsOrdinal(error, "毛玻璃")) return FindValidationTarget("毛玻璃强度");
            if (ContainsOrdinal(error, "完整备份") || ContainsOrdinal(error, "完整版本")) return FindValidationTarget("完整备份保留数量");
            if (ContainsOrdinal(error, "差异备份") || ContainsOrdinal(error, "差异版本")) return FindValidationTarget("差异备份保留数量");
            if (ContainsOrdinal(error, "巡检间隔")) return FindValidationTarget("恢复巡检间隔");
            if (ContainsOrdinal(error, "验证有效期")) return FindValidationTarget("重新验证有效期");
            if (ContainsOrdinal(error, "压缩")) return FindValidationTarget("压缩等级");
            return null;
        }

        private ValidationFieldTarget? FindValidationTarget(string displayName)
            => validationFieldTargets.FirstOrDefault(target => string.Equals(target.DisplayName, displayName, StringComparison.Ordinal));

        private void UpdateValidationFieldHelp(IEnumerable<ValidationSummaryEntry> entries)
        {
            foreach (var target in validationFieldTargets)
            {
                var element = target.Element;
                if (element == null) continue;
                var messages = entries
                    .Where(entry => ReferenceEquals(entry.Target, target))
                    .Select(entry => entry.Message)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (messages.Length == 0)
                    AutomationProperties.SetHelpText(element, string.Empty);
                else
                    AutomationProperties.SetHelpText(element, string.Join("；", messages));
            }
        }

        private void RebuildValidationDetails(IReadOnlyList<ValidationSummaryEntry> entries)
        {
            SettingsValidationDetailsText.Inlines.Clear();
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                SettingsValidationDetailsText.Inlines.Add(new Run("• "));
                if (entry.Target == null)
                {
                    SettingsValidationDetailsText.Inlines.Add(new Run(entry.Message));
                }
                else
                {
                    var link = new Hyperlink(new Run(entry.Message))
                    {
                        Tag = entry.Target,
                        ToolTip = $"切换到“{GetSettingsCategoryName(entry.Target.CategoryIndex)}”并聚焦{entry.Target.DisplayName}"
                    };
                    AutomationProperties.SetName(link, $"定位错误：{entry.Message}");
                    AutomationProperties.SetHelpText(link, link.ToolTip?.ToString() ?? string.Empty);
                    link.Click += OnSettingsValidationErrorLinkClick;
                    SettingsValidationDetailsText.Inlines.Add(link);
                }

                if (index < entries.Count - 1)
                    SettingsValidationDetailsText.Inlines.Add(new LineBreak());
            }
        }

        private void OnSettingsValidationErrorLinkClick(object sender, RoutedEventArgs e)
        {
            if (sender is Hyperlink link && link.Tag is ValidationFieldTarget target)
            {
                FocusValidationTarget(target);
                e.Handled = true;
            }
        }

        private void FocusValidationTarget(ValidationFieldTarget? target)
        {
            if (HasSettingsSearch && SettingsSearchTextBox != null)
                SettingsSearchTextBox.Clear();
            if (SettingsSectionTabs == null) return;
            if (target == null)
            {
                SettingsSectionTabs.SelectedIndex = Math.Max(0, Math.Min(4, firstValidationCategoryIndex));
                SettingsSectionTabs.Focus();
                ScrollSelectedCategoryIntoView();
                return;
            }

            SettingsSectionTabs.SelectedIndex = Math.Max(0, Math.Min(4, target.CategoryIndex));
            ScrollSelectedCategoryIntoView();
            void FocusField()
            {
                var field = target.Element;
                if (field == null || !field.IsEnabled || !field.Focusable) return;
                try
                {
                    field.BringIntoView();
                }
                catch (InvalidOperationException)
                {
                    // A category can still be completing its visibility/layout pass.
                }
                field.Focus();
                Keyboard.Focus(field);
            }

            FocusField();
            BeginUiSafely(FocusField, DispatcherPriority.Loaded);
        }

        private static int FindValidationCategoryIndex(IEnumerable<string> errors)
        {
            foreach (var error in errors)
            {
                if (ContainsOrdinal(error, "压缩")
                    || ContainsOrdinal(error, "完整备份")
                    || ContainsOrdinal(error, "差异备份"))
                    return 1;
                if (ContainsOrdinal(error, "毛玻璃"))
                    return 2;
                if (ContainsOrdinal(error, "进程")
                    || ContainsOrdinal(error, "刷新")
                    || ContainsOrdinal(error, "巡检")
                    || ContainsOrdinal(error, "定时备份")
                    || ContainsOrdinal(error, "恢复可用性")
                    || ContainsOrdinal(error, "统计窗口")
                    || ContainsOrdinal(error, "通知"))
                    return 3;
                if (ContainsOrdinal(error, "Worker")
                    || ContainsOrdinal(error, "Ludusavi")
                    || ContainsOrdinal(error, "Rclone")
                    || ContainsOrdinal(error, "镜像"))
                    return 0;
            }
            return 0;
        }

        private static string GetSettingsCategoryName(int index)
            => index switch
            {
                1 => "备份与恢复",
                2 => "外观与可访问性",
                3 => "自动化与媒体",
                4 => "设置迁移",
                _ => "常规与目录"
            };

        private static bool ContainsOrdinal(string value, string token)
            => value.IndexOf(token, StringComparison.Ordinal) >= 0;

        private void RefreshSaveState()
        {
            var settings = CurrentSettings;
            if (settings == null || SettingsSaveHintText == null) return;
            RefreshSaveState(settings.VerifySettings(out var errors));
        }

        private void RefreshSaveState(bool settingsValid)
        {
            var settings = CurrentSettings;
            if (settings == null || SettingsSaveHintText == null) return;
            if (!settingsBaselineInitialized)
            {
                savedSettingsFingerprint = settings.GetEditBaselineFingerprint();
                settingsBaselineInitialized = true;
            }

            var isDirty = !string.Equals(savedSettingsFingerprint, settings.CreateSettingsFingerprint(), StringComparison.Ordinal);
            SettingsSaveHintText.Text = saveFeedback.IsSaving
                ? "正在保存设置 · 请稍候"
                : saveFeedback.IsApplying
                    ? "已写入 Playnite · 正在应用到 Worker"
                    : saveFeedback.HasFailure
                        ? "已保存 · Worker 应用失败"
                        : pathValidationPending
                            ? "正在校验路径 · 保存前请稍候"
                            : !settingsValid
                                ? "存在校验错误 · 保存前请修正"
                                : isDirty
                                    ? "有未保存更改 · 使用 Playnite 保存"
                                    : "已保存 · 由 Playnite 保存按钮提交";
            SettingsSaveHintText.Foreground = FindResource(saveFeedback.IsSaving || saveFeedback.IsApplying
                ? "GscWarningBrush"
                : saveFeedback.HasFailure || !settingsValid
                    ? "GscErrorBrush"
                    : isDirty
                        ? "GscWarningBrush"
                        : "GscSecondaryTextBrush") as Brush;
            SettingsSaveHintText.ToolTip = saveFeedback.IsSaving
                ? "Playnite 正在写入设置；请等待本次保存完成。重复保存请求会被忽略。"
                : saveFeedback.IsApplying
                    ? "设置已写入 Playnite，正在异步应用到 Worker；当前页面不会重复发起应用请求。"
                    : saveFeedback.HasFailure
                        ? saveFeedback.FailureMessage + " 请确认 Worker 和路径后重新打开设置并保存。"
                        : pathValidationPending
                            ? "路径正在后台校验；校验完成前不要提交设置。"
                            : !settingsValid
                                ? "存在设置校验错误，Playnite 保存前请先修正。"
                                : isDirty
                                    ? "设置已修改但尚未提交；请使用 Playnite 设置窗口的保存按钮，或使用取消按钮放弃修改。"
                                    : "当前设置已保存；继续修改后请使用 Playnite 的保存或取消按钮。";
        }

        private bool HasUnsavedSettings
        {
            get
            {
                var settings = CurrentSettings;
                return settings?.HasPendingEdit == true
                    && settingsBaselineInitialized
                    && !string.Equals(savedSettingsFingerprint, settings.CreateSettingsFingerprint(), StringComparison.Ordinal);
            }
        }

        private void AttachHostWindowClosingHandler()
        {
            var hostWindow = Window.GetWindow(this);
            if (!ReferenceEquals(hostWindow, observedHostWindow))
            {
                DetachHostWindowClosingHandler();
                observedHostWindow = hostWindow;
                if (observedHostWindow != null)
                    observedHostWindow.Closing += OnHostWindowClosing;
            }

            AttachSettingsHostOwnerSizeHandler();
        }

        private void DetachHostWindowClosingHandler()
        {
            if (observedHostWindow != null)
                observedHostWindow.Closing -= OnHostWindowClosing;
            DetachSettingsHostOwnerSizeHandler();
            observedHostWindow = null;
        }

        private void AttachSettingsHostOwnerSizeHandler()
        {
            var ownerWindow = observedHostWindow?.Owner ?? capturedPlayniteWindow;
            if (ownerWindow == null || ReferenceEquals(ownerWindow, observedHostWindow))
            {
                DetachSettingsHostOwnerSizeHandler();
                return;
            }

            if (!ReferenceEquals(ownerWindow, observedOwnerWindow))
            {
                DetachSettingsHostOwnerSizeHandler();
                observedOwnerWindow = ownerWindow;
                originalSettingsHostMaxWidth = observedHostWindow!.MaxWidth;
                originalSettingsHostMaxHeight = observedHostWindow.MaxHeight;
                settingsHostSizeLimitsCaptured = true;
                observedOwnerWindow.SizeChanged += OnSettingsHostOwnerSizeChanged;
            }

            ApplyOwnerRelativeSettingsHostSize();
        }

        private void DetachSettingsHostOwnerSizeHandler()
        {
            if (observedOwnerWindow != null)
                observedOwnerWindow.SizeChanged -= OnSettingsHostOwnerSizeChanged;
            observedOwnerWindow = null;

            if (settingsHostSizeLimitsCaptured && observedHostWindow != null)
            {
                observedHostWindow.MaxWidth = originalSettingsHostMaxWidth;
                observedHostWindow.MaxHeight = originalSettingsHostMaxHeight;
            }
            settingsHostSizeLimitsCaptured = false;
        }

        private void OnSettingsHostOwnerSizeChanged(object sender, SizeChangedEventArgs e)
            => ApplyOwnerRelativeSettingsHostSize();

        private void ApplyOwnerRelativeSettingsHostSize()
        {
            var hostWindow = observedHostWindow;
            var ownerWindow = observedOwnerWindow;
            if (!settingsHostSizeLimitsCaptured || hostWindow == null || ownerWindow == null
                || hostWindow.WindowState != WindowState.Normal || ownerWindow.WindowState == WindowState.Minimized
                || ownerWindow.ActualWidth <= 0 || ownerWindow.ActualHeight <= 0)
                return;

            var widthLimit = Math.Max(hostWindow.MinWidth, ownerWindow.ActualWidth);
            var heightLimit = Math.Max(hostWindow.MinHeight, ownerWindow.ActualHeight);
            hostWindow.MaxWidth = Math.Min(originalSettingsHostMaxWidth, widthLimit);
            hostWindow.MaxHeight = Math.Min(originalSettingsHostMaxHeight, heightLimit);

            // The settings surface is a separate Playnite-owned window. Keep only that
            // window within its explicit owner bounds; the Playnite main window, chrome,
            // startup location, and user-selected smaller size remain untouched.
            if (hostWindow.ActualWidth > hostWindow.MaxWidth)
                hostWindow.Width = hostWindow.MaxWidth;
            if (hostWindow.ActualHeight > hostWindow.MaxHeight)
                hostWindow.Height = hostWindow.MaxHeight;
        }

        // Tests can exercise the real Closing handler without opening a modal dialog; production leaves this unset.
        internal Func<Window?, string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult>? CloseConfirmationPromptForTesting { get; set; }

        private void OnHostWindowClosing(object? sender, CancelEventArgs e)
        {
            if (settingsClosePromptOpen || !HasUnsavedSettings) return;

            RememberDraftFocus();
            settingsClosePromptOpen = true;
            try
            {
                // Reuse the existing native settings feedback path. Yes is the destructive
                // choice; No keeps the window open and returns the user to the edited field.
                const string message = "设置有未保存更改。选择“否”继续编辑并返回当前字段；选择“是”放弃更改并关闭设置窗口。";
                const string title = "GameSaveCenter 设置";
                const MessageBoxButton buttons = MessageBoxButton.YesNo;
                const MessageBoxImage image = MessageBoxImage.Warning;
                var result = CloseConfirmationPromptForTesting?.Invoke(observedHostWindow, message, title, buttons, image)
                    ?? MessageBox.Show(observedHostWindow, message, title, buttons, image);
                if (result == MessageBoxResult.Yes)
                {
                    CurrentSettings?.CancelEdit();
                    return;
                }

                e.Cancel = true;
                RestoreDraftFocus();
            }
            catch (Exception ex)
            {
                // A disappearing host must not turn an unavailable dialog into silent draft
                // loss. Keep the window open and preserve the edit buffer for a later retry.
                Logger.Error(ex, "GameSaveCenter could not confirm closing settings with unsaved changes.");
                e.Cancel = true;
                RestoreDraftFocus();
            }
            finally
            {
                settingsClosePromptOpen = false;
            }
        }

        private void RememberDraftFocus()
        {
            if (Keyboard.FocusedElement is not FrameworkElement focused
                || !focused.Focusable
                || !focused.IsEnabled
                || !IsDescendantOf(focused, this))
                return;

            draftFocusTarget = focused;
            draftFocusCategoryIndex = Math.Max(0, Math.Min(4, SettingsSectionTabs?.SelectedIndex ?? 0));
        }

        private void RestoreDraftFocus()
        {
            var target = draftFocusTarget;
            if (target == null || !target.Focusable || !target.IsEnabled) return;

            SettingsSectionTabs.SelectedIndex = draftFocusCategoryIndex;
            ScrollSelectedCategoryIntoView();
            try
            {
                target.BringIntoView();
            }
            catch (InvalidOperationException)
            {
                // The selected category may still be completing its layout pass.
            }

            if (target.Focus())
                Keyboard.Focus(target);
        }

        private static bool IsDescendantOf(DependencyObject child, DependencyObject ancestor)
        {
            var current = child;
            while (current != null)
            {
                if (ReferenceEquals(current, ancestor)) return true;
                current = current is Visual || current is Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }
            return false;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            hostThemeWatcher?.Dispose();
            hostThemeWatcher = null;
            // A detached Playnite settings page must not keep an entrance animation clock alive.
            // Import/export can still finish in the background; only its visual feedback is gated.
            RememberDraftFocus();
            restoreDraftFocusOnLoad = HasUnsavedSettings && draftFocusTarget != null;
            notificationScheduleStatusTimer.Stop();
            DetachHostWindowClosingHandler();
            InvalidatePathValidation();
            SettingsShell.BeginAnimation(UIElement.OpacityProperty, null);
            if (SettingsShell.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.YProperty, null);
            }
            responsiveLayoutPending = false;
            adaptiveThemePending = false;
            validationPending = false;
            if (systemParametersSubscribed)
            {
                SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
                systemParametersSubscribed = false;
            }
        }

        private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            QueueAdaptiveThemeUpdate();
        }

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

        // Binding initializes the selector as well as writing user changes. Read the
        // setting after binding has settled so an initial selection cannot overwrite it.
        private void OnThemeModeChanged(object sender, SelectionChangedEventArgs e)
            => QueueAdaptiveThemeUpdate();

        private void OnSettingsTabSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (HasSettingsSearch)
            {
                ApplySettingsSearch();
                return;
            }
            var selectedIndex = SettingsSectionTabs?.SelectedIndex ?? 0;
            SetCategoryVisibility(SettingsGeneralPanel, selectedIndex == 0);
            SetCategoryVisibility(SettingsBackupPanel, selectedIndex == 1);
            SetCategoryVisibility(SettingsAppearancePanel, selectedIndex == 2);
            SetCategoryVisibility(SettingsAutomationPanel, selectedIndex == 3);
            SetCategoryVisibility(SettingsMigrationPanel, selectedIndex == 4);
            ScrollSelectedCategoryIntoView();
            ScheduleScrollSelectedCategoryIntoView();
        }

        private static void SetCategoryVisibility(UIElement? panel, bool isVisible)
        {
            if (panel != null)
                panel.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ScheduleScrollSelectedCategoryIntoView()
        {
            if (scrollSelectionPending) return;
            scrollSelectionPending = true;
            BeginUiSafely(() =>
            {
                scrollSelectionPending = false;
                ScrollSelectedCategoryIntoView();
            }, DispatcherPriority.Loaded);
        }

        private void ScrollSelectedCategoryIntoView()
        {
            if (SettingsSectionTabs?.SelectedItem is not ListBoxItem selected)
                return;
            try
            {
                selected.BringIntoView();
            }
            catch (InvalidOperationException)
            {
                // Selected ListBoxItem can be disconnected from the template during startup.
            }
        }

        private void OnVisualSettingChanged(object sender, RoutedEventArgs e)
        {
            QueueValidationSummaryUpdate();
            QueueAdaptiveThemeUpdate();
        }

        private void OnGlassStrengthChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            QueueValidationSummaryUpdate();
            QueueAdaptiveThemeUpdate();
        }

        // Slider and toggle events can arrive faster than the Dispatcher can recreate the
        // local palette and WPF-UI resources. Keep only the latest settings state pending.
        private void QueueAdaptiveThemeUpdate()
        {
            if (!IsLoaded || adaptiveThemePending) return;
            adaptiveThemePending = true;
            if (BeginUiSafely(() =>
            {
                adaptiveThemePending = false;
                if (!IsLoaded) return;
                ApplyAdaptiveTheme();
            }, DispatcherPriority.Background)) return;

            adaptiveThemePending = false;
        }

        private bool BeginUiSafely(Action action, DispatcherPriority priority)
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return false;
            try
            {
                Dispatcher.BeginInvoke(action, priority);
                return true;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Error(ex, "GameSaveCenter skipped a deferred settings UI callback because the dispatcher is unavailable.");
                return false;
            }
        }

        private void OnExportSettingsClick(object sender, RoutedEventArgs e)
            => _ = ObserveUiOperationAsync(ExportSettingsAsync, "GameSaveCenter settings export failed.");

        private async Task ExportSettingsAsync()
        {
            var settings = CurrentSettings;
            if (settingsTransferInProgress || settings == null) return;
            var dialog = new SaveFileDialog
            {
                Title = "导出 GameSaveCenter 设置",
                Filter = "GameSaveCenter 设置 (*.json)|*.json",
                FileName = $"GameSaveCenter-settings-{DateTime.Now:yyyyMMdd}.json",
                AddExtension = true,
                DefaultExt = ".json"
            };
            if (dialog.ShowDialog() != true) return;

            settingsTransferInProgress = true;
            try
            {
                var json = settings.ExportPortableJson();
                var fileName = dialog.FileName;
                await Task.Run(() => File.WriteAllText(fileName, json, new System.Text.UTF8Encoding(false)));
                if (!CanPresentUiFeedback) return;
                ShowSettingsSnackbar("设置已导出", "文件不包含 Rclone 密码，但会包含本地路径和云端目标名称。");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter settings export failed.");
                ShowSettingsError("无法导出设置：" + ex.Message);
            }
            finally
            {
                settingsTransferInProgress = false;
            }
        }

        private void OnImportSettingsClick(object sender, RoutedEventArgs e)
            => _ = ObserveUiOperationAsync(ImportSettingsAsync, "GameSaveCenter settings import failed.");

        private async Task ImportSettingsAsync()
        {
            var settings = CurrentSettings;
            if (settingsTransferInProgress || settings == null) return;
            var dialog = new OpenFileDialog
            {
                Title = "导入 GameSaveCenter 设置",
                Filter = "GameSaveCenter 设置 (*.json)|*.json|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            if (dialog.ShowDialog() != true) return;

            settingsTransferInProgress = true;
            try
            {
                var fileName = dialog.FileName;
                var json = await Task.Run(() =>
                {
                    var info = new FileInfo(fileName);
                    if (info.Length > 1024 * 1024) throw new InvalidDataException("设置文件超过 1 MiB 安全上限。");
                    return File.ReadAllText(fileName);
                });
                if (!CanPresentUiFeedback) return;
                var preview = settings.PreviewPortableJson(json);
                if (!preview.IsCompatible)
                {
                    ShowSettingsMessage(preview.BuildConfirmationMessage(), "GameSaveCenter 设置导入预览", MessageBoxImage.Warning);
                    return;
                }

                if (!ConfirmSettingsImport(preview)) return;
                var report = settings.ApplyPortableJson(preview);
                DataContext = null;
                DataContext = settings;
                ApplyAdaptiveTheme();
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
                await ShowImportReportAsync(report.Summary, report.MissingPaths.Count != 0);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter settings import failed.");
                ShowSettingsError("无法导入设置：" + ex.Message);
            }
            finally
            {
                settingsTransferInProgress = false;
            }
        }

        private bool ConfirmSettingsImport(SettingsImportPreview preview)
        {
            var host = Window.GetWindow(this);
            return ShowSettingsActionConfirmation(
                       host,
                       preview.BuildConfirmationMessage(),
                       "确认导入 GameSaveCenter 设置") == MessageBoxResult.Yes;
        }

        internal bool ConfirmSettingsImportForTesting(SettingsImportPreview preview)
            => ConfirmSettingsImport(preview);

        private Task ShowImportReportAsync(string summary, bool hasMissingPaths)
        {
            // WPF-UI ContentDialogHost is Window-wide and cannot be placed in Playnite pages.
            // The import has already completed; MessageBox gives the report a reliable modal path.
            ShowSettingsMessage(summary, "GameSaveCenter 设置迁移报告",
                hasMissingPaths ? MessageBoxImage.Warning : MessageBoxImage.Information);
            return Task.CompletedTask;
        }

        private void ShowSettingsSnackbar(string title, string message)
        {
            // Keep settings feedback on the native modal path. WPF-UI SnackbarPresenter can
            // resolve deferred CornerRadius resources outside a stable Playnite window scope.
            ShowSettingsMessage(message, title, MessageBoxImage.Information);
        }

        private async Task ObserveUiOperationAsync(Func<Task> operation, string errorMessage)
        {
            try
            {
                await operation();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, errorMessage);
                ShowSettingsError("设置操作失败：" + ex.Message);
            }
        }

        private bool CanPresentUiFeedback => IsLoaded && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished;

        private void ShowSettingsError(string message)
            => ShowSettingsMessage(message, "GameSaveCenter", MessageBoxImage.Error);

        private void ShowSettingsMessage(string message, string title, MessageBoxImage image)
        {
            if (!CanPresentUiFeedback)
            {
                Logger.Debug("GameSaveCenter skipped settings feedback because the page is no longer loaded.");
                return;
            }

            try
            {
                MessageBox.Show(message, title, MessageBoxButton.OK, image);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GameSaveCenter could not present settings feedback.");
            }
        }

        private void PlayEntranceAnimation()
        {
            if (!MotionEnabled)
            {
                SettingsShell.Opacity = 1;
                SettingsShell.RenderTransform = Transform.Identity;
                return;
            }

            GscMotion.AnimateEntrance(SettingsShell, 12);
        }

        private void ApplyAdaptiveTheme()
        {
            // High contrast is an accessibility mode, not merely a visual preference: all
            // translucent material and its backing blur must take the opaque fallback path.
            var glassEnabled = (CurrentSettings?.EnableGlassEffects ?? true) && !SystemParameters.HighContrast;
            var strength = CurrentSettings?.GlassEffectStrength ?? 78;
            var palette = AdaptiveThemePaletteFactory.Create(this, glassEnabled, strength, CurrentSettings?.ThemeMode ?? GameSaveCenterThemeMode.FollowPlaynite);

            // Apply exactly the same complete semantic palette as the production shell.
            // The settings surface binds to the shared shell, sidebar and card brushes so
            // theme changes keep both pages on the same color and background system.
            AdaptiveThemePaletteFactory.SetHighContrastActive(this, palette.IsHighContrast);
            AdaptiveThemePaletteFactory.SetMotionEnabledActive(this, MotionEnabled && !palette.IsHighContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(Resources, palette, glassEnabled, MotionEnabled);
            TableDensityPolicy.ApplyResources(this, CurrentSettings?.DefaultTableDensityMode);
            // Keep the same host-neutral baseline used by DashboardView. Structural
            // surfaces below use these shared shell, sidebar and card brushes directly.
            AdaptiveThemePaletteFactory.ApplyDemoCoreResources(Resources, palette.IsDark, palette.IsHighContrast);

            // Keep the fixed background ambient layer out of the render tree when glass is
            // disabled. Visibility is preferable to retaining a decorative visual at opacity 0.
            SettingsAmbientLayer.Visibility = glassEnabled ? Visibility.Visible : Visibility.Collapsed;
            SettingsAmbientLayer.Opacity = glassEnabled ? 0.9 : 0;

            // ToolTip is hosted in a detached WPF window and cannot reliably resolve the page's
            // DynamicResource chain after a theme switch. Keep already-open Popup/ToolTip
            // instances on the same scoped palette without mutating Application resources.
            GscToolTipBehavior.RefreshOpenTransientSurfaces(this);
            NormalizeMotionIfDisabled();
        }

        private void NormalizeMotionIfDisabled()
        {
            if (MotionEnabled)
                return;

            GscMotion.NormalizeAll();
            SettingsShell.BeginAnimation(UIElement.OpacityProperty, null);
            if (SettingsShell.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = 0;
            }
            SettingsShell.Opacity = 1;
        }

        internal void ApplyThemeForAudit(GameSaveCenterThemeMode mode)
        {
            if (CurrentSettings != null)
                CurrentSettings.ThemeMode = mode;
            ApplyAdaptiveTheme();
            ApplyResponsiveLayout(ActualWidth, ActualHeight);
            UpdateLayout();
        }

        private void OnSettingsPathFieldSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!e.WidthChanged || sender is not StackPanel row || row.Children.Count != 2
                || row.Children[0] is not TextBlock caption || row.Children[1] is not FrameworkElement editor)
                return;

            // These eight established path fields remain one native panel with a
            // real caption and editor. Size the horizontal slots explicitly so
            // the StackPanel cannot give an editable path unbounded width.
            var width = e.NewSize.Width;
            var horizontal = SettingsEditorRow.CanArrangeHorizontally(width);
            row.Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
            if (horizontal)
            {
                var captionWidth = SettingsEditorRow.CaptionWidth(width);
                caption.Width = captionWidth;
                caption.VerticalAlignment = VerticalAlignment.Center;
                editor.Width = Math.Max(0, width - captionWidth - SettingsEditorRow.SideBySideGap);
                editor.Margin = new Thickness(SettingsEditorRow.SideBySideGap, 0, 0, 0);
            }
            else
            {
                caption.ClearValue(WidthProperty);
                caption.ClearValue(VerticalAlignmentProperty);
                editor.ClearValue(WidthProperty);
                editor.ClearValue(MarginProperty);
            }
            if (row.Parent is Grid grid && grid.Children.Count == 2 && grid.Children[1] is TextBlock error)
                error.Margin = new Thickness(horizontal ? SettingsEditorRow.CaptionWidth(width) + SettingsEditorRow.SideBySideGap : 0, 4, 0, 0);
        }

        private void ApplyResponsiveLayout(double width, double height)
        {
            if (SettingsShell == null || SettingsHeaderGrid == null || SettingsHeaderHintRow == null
                || SettingsSearchTextBox == null || SettingsSearchField == null || SettingsPathEditorComboBox == null
                || SettingsHeaderSubtitle == null || SettingsSaveHint == null || SettingsSectionTabs == null
                || SettingsWorkspace == null || SettingsCategoryRail == null || SettingsScroller == null
                || SettingsCompactContentRow == null || SettingsIntroDescription == null
                || SettingsHeaderIcon == null || SettingsHeader == null || SettingsHeaderEyebrow == null
                || SettingsResetDefaultsExpander == null || SettingsResetDefaultsCard == null
                || SettingsResetDefaultsToggleButton == null) return;

            // SettingsShell is the real layout surface.  The Playnite settings host can be
            // wider than this shell because the shell is capped at 1360 DIP and inset by the
            // product frame.  Using the outer UserControl width here made the form keep two
            // or three columns after its actual content had already crossed the readable
            // threshold, squeezing ComboBox/TextBox rows instead of following the Demo's
            // content-width breakpoints.
            var layoutWidth = SettingsShell.ActualWidth > 0
                ? SettingsShell.ActualWidth
                : Math.Max(320, width - 2 * 18 - 2 * 20);

            // Keep the Demo's left category rail at the common Playnite content widths.
            // Only genuinely narrow hosts move the rail above the form; this prevents a
            // 1040px window from spending the entire first viewport on navigation.
            var expanded = layoutWidth >= 560;
            var compact = layoutWidth < 560;
            var narrow = layoutWidth < 520;
            var shortHeight = height > 0 && height < 760;
            if (shortHeight != isShortHeightSettingsLayout)
            {
                if (shortHeight)
                    SettingsResetDefaultsExpander.IsExpanded = false;
                isShortHeightSettingsLayout = shortHeight;
            }
            var horizontalMargin = narrow ? 10 : 18;
            var contentWidth = Math.Max(320, layoutWidth - horizontalMargin * 2 - 40);
            var compactRail = !compact && layoutWidth < 820;
            var formWidth = compact ? contentWidth : Math.Max(320, contentWidth - (compactRail ? 210 : 248));
            SettingsWorkspace.ColumnDefinitions[0].Width = new GridLength(compactRail ? 156 : 190);
            SettingsWorkspace.ColumnDefinitions[1].Width = new GridLength(compactRail ? 12 : 16);
            SettingsPathEditorComboBox.Width = formWidth < 460 ? 200 : 260;

            // Compact/short headers stop competing with the settings body: the long
            // description and secondary hero text reduce to the essential title, and
            // the category rail keeps its own readable strip below the header.
            // The hero subtitle and the category card descriptions already explain the
            // settings scope. Keep the old full-width intro out of the first viewport so
            // the first editable fields and the one-line Playnite save state arrive sooner.
            SettingsIntroDescription.Visibility = Visibility.Collapsed;
            var compactHeaderHeight = compact && shortHeight;
            SettingsHeader.Padding = compactHeaderHeight
                ? new Thickness(12, 8, 12, 8)
                : compact ? new Thickness(14, 10, 14, 10) : shortHeight ? new Thickness(14, 9, 14, 9) : new Thickness(16);
            SettingsHeader.MinHeight = compactHeaderHeight ? 56 : compact ? 68 : 76;
            SettingsHeader.Margin = compact || shortHeight ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 0, 12);
            SettingsSearchField.Margin = shortHeight ? new Thickness(0, 6, 0, 0) : new Thickness(0, 10, 0, 0);
            SettingsResetDefaultsToggleButton.Margin = shortHeight ? new Thickness(8, 6, 0, 0) : new Thickness(8, 10, 0, 0);
            var headerIconSize = narrow || shortHeight ? 34d : compact ? 40d : 46d;
            SettingsHeaderIcon.Width = headerIconSize;
            SettingsHeaderIcon.Height = headerIconSize;
            SettingsHeaderIcon.VerticalAlignment = VerticalAlignment.Top;
            SettingsHeaderIcon.Margin = new Thickness(0, SettingsHeaderEyebrow.Visibility == Visibility.Visible ? 8 : 0, compact ? 10 : 12, 0);
            // The outer SettingsDemoShell owns the product-level 18-DIP breathing room.
            // Keep the inner content stretch-only so the demo shell does not regress into
            // a narrow, left-aligned island when the Playnite settings host is wide.
            SettingsDemoShell.Margin = new Thickness(horizontalMargin);
            SettingsShell.Margin = new Thickness(0);
            SettingsShell.HorizontalAlignment = HorizontalAlignment.Stretch;
            SettingsShell.Width = double.NaN;
            SettingsShell.MaxWidth = 1360;
            // SettingsScroller is the overflow channel. Keep context and save semantics
            // visible at every height; only constrain their width so compact headers wrap
            // instead of silently removing information.
            SettingsHeaderSubtitle.Visibility = narrow || shortHeight ? Visibility.Collapsed : Visibility.Visible;
            SettingsHeaderEyebrow.Visibility = shortHeight ? Visibility.Collapsed : Visibility.Visible;
            SettingsHeaderSubtitle.MaxWidth = narrow ? 300 : double.PositiveInfinity;
            SettingsSaveHint.Visibility = Visibility.Visible;
            SettingsSaveHint.MaxWidth = layoutWidth >= 1040 ? 320 : narrow ? 180 : 230;
            var stackHeaderHint = compact;
            SettingsHeaderHintRow.Height = stackHeaderHint ? GridLength.Auto : new GridLength(0);
            Grid.SetRow(SettingsSaveHint, stackHeaderHint ? 1 : 0);
            Grid.SetColumn(SettingsSaveHint, stackHeaderHint ? 1 : 2);
            Grid.SetColumnSpan(SettingsSaveHint, stackHeaderHint ? 2 : 1);
            SettingsSaveHint.HorizontalAlignment = stackHeaderHint
                ? HorizontalAlignment.Left
                : HorizontalAlignment.Stretch;
            SettingsSaveHint.VerticalAlignment = VerticalAlignment.Top;
            SettingsSaveHint.Margin = stackHeaderHint
                ? new Thickness(0, 12, 0, 0)
                : new Thickness(14, 0, 0, 0);
            // Keep the search and reset affordance in a single toolbar row. The
            // status pill (when it occupies the right column) and the reset button
            // both participate in that column's measured width, so reserve whichever
            // is wider before sizing the TextBox. This keeps it inside its star column
            // at compact widths instead of painting underneath the adjacent action.
            var resetButtonWidth = Math.Max(SettingsResetDefaultsToggleButton.MinWidth,
                SettingsResetDefaultsToggleButton.DesiredSize.Width);
            var saveHintWidth = compact
                ? 0
                : SettingsSaveHint.DesiredSize.Width > 0
                    ? SettingsSaveHint.DesiredSize.Width + SettingsSaveHint.Margin.Left
                    : SettingsSaveHint.MaxWidth + SettingsSaveHint.Margin.Left;
            var rightColumnWidth = Math.Max(resetButtonWidth + SettingsResetDefaultsToggleButton.Margin.Left, saveHintWidth);
            var availableSearchWidth = Math.Max(140, layoutWidth - SettingsHeader.Padding.Left - SettingsHeader.Padding.Right
                - headerIconSize - SettingsHeaderIcon.Margin.Right - rightColumnWidth - 4);
            SettingsSearchTextBox.Width = Math.Min(520, availableSearchWidth);
            SettingsSearchTextBox.MinWidth = Math.Min(260, SettingsSearchTextBox.Width);
            if (compact)
            {
                Grid.SetRow(SettingsCategoryRail, 0);
                Grid.SetColumn(SettingsCategoryRail, 0);
                Grid.SetColumnSpan(SettingsCategoryRail, 3);
                Grid.SetRow(SettingsScroller, 1);
                Grid.SetColumn(SettingsScroller, 0);
                Grid.SetColumnSpan(SettingsScroller, 3);
                SettingsWorkspace.RowDefinitions[0].Height = GridLength.Auto;
                SettingsCompactContentRow.Height = new GridLength(1, GridUnitType.Star);
                SettingsCategoryRail.Margin = new Thickness(0, 0, 0, 8);
                SettingsSectionTabs.MinHeight = 0;
                SettingsSectionTabs.MaxHeight = narrow ? 180 : 200;
            }
            else
            {
                Grid.SetRow(SettingsCategoryRail, 0);
                Grid.SetColumn(SettingsCategoryRail, 0);
                Grid.SetColumnSpan(SettingsCategoryRail, 1);
                Grid.SetRow(SettingsScroller, 0);
                Grid.SetColumn(SettingsScroller, 2);
                Grid.SetColumnSpan(SettingsScroller, 1);
                SettingsWorkspace.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
                SettingsCompactContentRow.Height = new GridLength(0);
                SettingsCategoryRail.Margin = new Thickness(0);
                SettingsSectionTabs.MinHeight = 0;
                SettingsSectionTabs.MaxHeight = double.PositiveInfinity;
            }

            var twoColumns = formWidth >= 720;
            if (StorageFormatFields != null)
            {
                StorageFormatFields.Columns = twoColumns ? 2 : 1;
            }
            if (StorageNumericFields != null)
            {
                StorageNumericFields.Columns = formWidth >= 720 ? 3 : formWidth >= 480 ? 2 : 1;
            }
            if (AppearanceFields != null)
            {
                AppearanceFields.Columns = twoColumns ? 2 : 1;
            }
            if (AutomationIntervalFields != null)
            {
                AutomationIntervalFields.Columns = expanded && formWidth >= 930 ? 3 : formWidth >= 650 ? 2 : 1;
            }

            ScrollSelectedCategoryIntoView();
        }
    }
}
