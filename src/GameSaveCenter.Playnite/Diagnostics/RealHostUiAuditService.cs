using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json;
using Playnite.SDK;
using Playnite.SDK.Plugins;

namespace GameSaveCenter.Playnite.Diagnostics
{
    /// <summary>
    /// Developer-only Tier B audit. It only runs when GSC_REAL_HOST_AUDIT is set or a
    /// real-host-audit.request sentinel exists. It captures three clearly separated kinds
    /// of evidence: embedded-current viewport, controlled-host viewport, and individual
    /// ScrollSurfaceFull captures. It never triggers business actions.
    /// </summary>
    internal static partial class RealHostUiAuditService
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private static readonly HashSet<string> CompletedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object StateLock = new object();
        private static readonly Dictionary<string, AuditCaptureSession> Sessions =
            new Dictionary<string, AuditCaptureSession>(StringComparer.OrdinalIgnoreCase);
        private static bool dashboardCaptureStarted;
        private static bool settingsCaptureStarted;
        private static string? requestedOutputRoot;
        private static Window? auditDashboardWindow;
        private static Window? auditSettingsWindow;

        /// <summary>
        /// Attempts the same sidebar selection that Playnite performs for a real View item.
        /// The public SDK does not expose a navigation method, so this reflection bridge is
        /// deliberately restricted to the developer-only audit switch. It never creates a
        /// Dashboard or marks a capture as embedded; the Dashboard's loaded visual is still
        /// the sole source of truth for that classification.
        /// </summary>
        internal static bool TryOpenEmbeddedDashboardForAudit()
        {
            if (string.IsNullOrWhiteSpace(ResolveRequestedOutput()))
                return false;

            try
            {
                var desktopApplicationType = Type.GetType(
                    "Playnite.DesktopApp.DesktopApplication, Playnite.DesktopApp",
                    throwOnError: false);
                var currentProperty = desktopApplicationType?.GetProperty(
                    "Current",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                var desktopApplication = currentProperty?.GetValue(null, null);
                var mainModel = desktopApplication?.GetType().GetProperty(
                    "MainModel",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(desktopApplication, null);
                var sidebarItems = mainModel?.GetType().GetProperty(
                    "SidebarItems",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(mainModel, null) as System.Collections.IEnumerable;
                if (mainModel == null || sidebarItems == null)
                {
                    Logger.Info("Real host audit could not resolve Playnite's desktop sidebar model; keeping the manual prompt.");
                    return false;
                }

                object? target = null;
                foreach (var wrapper in sidebarItems)
                {
                    if (wrapper == null)
                        continue;
                    var sideItem = wrapper.GetType().GetProperty(
                        "SideItem",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(wrapper, null);
                    var title = sideItem?.GetType().GetProperty(
                        "Title",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(sideItem, null) as string;
                    var type = sideItem?.GetType().GetProperty(
                        "Type",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(sideItem, null);
                    if (string.Equals(title, "GameSaveCenter", StringComparison.Ordinal) &&
                        string.Equals(type?.ToString(), SiderbarItemType.View.ToString(), StringComparison.Ordinal))
                    {
                        target = wrapper;
                        break;
                    }
                }

                if (target == null)
                {
                    Logger.Info("Real host audit found Playnite's sidebar model but no GameSaveCenter View item; keeping the manual prompt.");
                    return false;
                }

                var command = mainModel.GetType().GetProperty(
                    "SelectSidebarViewCommand",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(mainModel, null) as ICommand;
                if (command == null || !command.CanExecute(target))
                {
                    Logger.Info("Real host audit resolved GameSaveCenter but Playnite's sidebar command was unavailable or not executable; keeping the manual prompt.");
                    return false;
                }

                Logger.Info("Real host audit invoking Playnite's own SelectSidebarViewCommand for GameSaveCenter.");
                command.Execute(target);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Real host audit could not invoke Playnite's internal sidebar selection; keeping the manual prompt.");
                return false;
            }
        }

        internal static void NotifyUserToOpenDashboard(GameSaveCenterPlugin plugin)
        {
            const string message = "UI 审计已准备好，请在 Playnite 左侧点击 GameSaveCenter 打开插件界面。";
            Logger.Info("Real host audit is waiting for the user to open GameSaveCenter in Playnite.");
            try
            {
                plugin.PlayniteApi.Notifications.Add("GameSaveCenter.UI Audit", message, NotificationType.Info);
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Could not show the Playnite notification for the real host audit prompt.");
            }
        }

        /// <summary>
        /// Opens the real DashboardView inside a dedicated borderless window when Playnite's
        /// own window is not available. The window client area equals the requested profile;
        /// the Dashboard stretches and its Width/Height stay unset.
        /// </summary>
        internal static void EnsureDashboardCaptured(GameSaveCenterPlugin plugin)
        {
            lock (StateLock)
            {
                if (dashboardCaptureStarted)
                    return;
            }
            Logger.Info("Real host audit fallback: hosting GameSaveCenter dashboard in a dedicated window.");
            var dispatcher = plugin.PlayniteApi.MainView.UIDispatcher;
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    var dashboard = plugin.CreateDashboardViewForAudit();
                    if (dashboard == null)
                        return;
                    var auditBounds = ComputeAuditWindowBounds(dashboard);
                    dashboard.ClearValue(FrameworkElement.WidthProperty);
                    dashboard.ClearValue(FrameworkElement.HeightProperty);
                    dashboard.HorizontalAlignment = HorizontalAlignment.Stretch;
                    dashboard.VerticalAlignment = VerticalAlignment.Stretch;
                    var window = new Window
                    {
                        Title = "GameSaveCenter Real Host Audit",
                        Width = auditBounds.Width,
                        Height = auditBounds.Height,
                        Left = auditBounds.Left,
                        Top = auditBounds.Top,
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        SizeToContent = SizeToContent.Manual,
                        WindowStyle = WindowStyle.None,
                        ResizeMode = ResizeMode.NoResize,
                        ShowInTaskbar = false,
                        Content = dashboard
                    };
                    auditDashboardWindow = window;
                    window.Show();
                }
                catch (Exception ex)
                {
                    TryWriteError(ResolveRequestedOutput() ?? "ui-host-audit", ex);
                }
            }));
        }

        /// <summary>
        /// Opens the settings view in a dedicated borderless window when Playnite cannot show
        /// the plugin settings dialog in the current desktop session.
        /// </summary>
        internal static void EnsureSettingsCaptured(string outputRoot, Dispatcher uiDispatcher, GameSaveCenterSettings pluginSettings)
        {
            lock (StateLock)
            {
                if (settingsCaptureStarted)
                    return;
            }
            Logger.Info("Real host audit fallback: hosting GameSaveCenter settings in a dedicated window.");
            uiDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    Logger.Info("Real host audit settings fallback: creating settings view on the UI thread.");
                    var settings = new GameSaveCenterSettingsView();
                    settings.DataContext = pluginSettings;
                    var auditBounds = ComputeAuditWindowBounds(settings);
                    settings.ClearValue(FrameworkElement.WidthProperty);
                    settings.ClearValue(FrameworkElement.HeightProperty);
                    settings.HorizontalAlignment = HorizontalAlignment.Stretch;
                    settings.VerticalAlignment = VerticalAlignment.Stretch;
                    var window = new Window
                    {
                        Title = "GameSaveCenter Settings Real Host Audit",
                        Width = auditBounds.Width,
                        Height = auditBounds.Height,
                        Left = auditBounds.Left,
                        Top = auditBounds.Top,
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        SizeToContent = SizeToContent.Manual,
                        WindowStyle = WindowStyle.None,
                        ResizeMode = ResizeMode.NoResize,
                        ShowInTaskbar = false,
                        Content = settings
                    };
                    auditSettingsWindow = window;
                    Logger.Info("Real host audit settings fallback: showing settings window.");
                    window.Show();
                    Logger.Info("Real host audit settings fallback: settings window shown.");
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Real host audit settings fallback failed.");
                    TryWriteError(outputRoot, ex);
                }
            }));
        }

        public static void TryCaptureDashboard(DashboardView dashboard)
        {
            var outputRoot = ResolveRequestedOutput();
            if (string.IsNullOrWhiteSpace(outputRoot))
                return;
            lock (StateLock)
            {
                requestedOutputRoot = outputRoot!.Trim();
            }
            lock (StateLock)
            {
                dashboardCaptureStarted = true;
            }
            var root = outputRoot!.Trim();
            var kind = dashboard.AuditHostKind;
            var captureKey = root + "|" + kind.ToString().ToLowerInvariant() + "-dashboard";
            if (!CompletedRoots.Add(captureKey))
                return;
            var session = ResetSession(root);
            session.CommitSha = ResolveCommitSha();
            Logger.Info("Real host audit requested; scheduling " + kind + " Dashboard capture to " + root);

            var dispatcher = dashboard.Dispatcher;
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(async () =>
            {
                try
                {
                    await CaptureDashboardAsync(dashboard, root, kind, session);
                }
                catch (Exception ex)
                {
                    TryWriteError(root, ex);
                }
            }));
        }

        public static void TryCaptureSettings(GameSaveCenterSettingsView settingsView)
        {
            var outputRoot = ResolveRequestedOutput();
            if (string.IsNullOrWhiteSpace(outputRoot))
            {
                lock (StateLock)
                {
                    outputRoot = requestedOutputRoot;
                }
            }
            if (string.IsNullOrWhiteSpace(outputRoot))
                return;
            lock (StateLock)
            {
                settingsCaptureStarted = true;
            }
            var root = outputRoot!.Trim();
            var settingsRoot = Path.Combine(root, "settings");
            var captureKey = settingsRoot + "|settings";
            if (!CompletedRoots.Add(captureKey))
                return;
            var session = GetOrCreateSession(root);

            var dispatcher = settingsView.Dispatcher;
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(async () =>
            {
                try
                {
                    // Settings starts with an opacity/translate entrance transition. A
                    // single Render pass can still land inside that transition and turn a
                    // valid host screenshot into a false low-contrast finding. Let the
                    // real view finish its longest entrance motion before capturing it.
                    await WaitForSettingsEntranceAsync(settingsView);
                    CaptureSettings(settingsView, settingsRoot, session);
                }
                catch (Exception ex)
                {
                    TryWriteError(settingsRoot, ex);
                }
            }));
        }

        public static string? ResolveRequestedOutput()
        {
            var env = Environment.GetEnvironmentVariable("GSC_REAL_HOST_AUDIT");
            if (!string.IsNullOrWhiteSpace(env))
                return env.Trim();

            var sentinel = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GameSaveCenter",
                "real-host-audit.request");
            if (File.Exists(sentinel))
            {
                var text = File.ReadAllText(sentinel).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }

            return null;
        }

        private static async System.Threading.Tasks.Task CaptureDashboardAsync(
            DashboardView dashboard,
            string outputRoot,
            AuditHostKind kind,
            AuditCaptureSession session)
        {
            Directory.CreateDirectory(outputRoot);
            Logger.Info("Real host audit capture started: " + outputRoot);
            var dpi = VisualTreeHelper.GetDpi(dashboard);
            var isEmbedded = IsGenuinelyEmbeddedDashboard(dashboard);
            if (kind == AuditHostKind.EmbeddedPlaynite && !isEmbedded)
                Logger.Warn("Audit origin hint is EmbeddedPlaynite but the dashboard is not hosted by Playnite; classified as controlled.");
            var selection = new SyntheticSelectionTrace();
            var fixtureGameSelected = isEmbedded && await SelectSyntheticGameForCaptureAsync(dashboard, selection);
            if (selection.Attempts > 0)
                UiDiagnosticsExporters.WriteJson(selection, Path.Combine(outputRoot, "synthetic-selection.json"));
            var mode = isEmbedded ? CaptureModeKind.EmbeddedCurrent : CaptureModeKind.ControlledHostWindow;
            var metadata = new UiHostMetadata
            {
                Mode = mode.ToString().ToLowerInvariant(),
                CaptureOrigin = isEmbedded ? "EmbeddedPlaynite" : "DedicatedAuditWindow",
                DashboardWasAlreadyHostedByPlaynite = isEmbedded,
                DedicatedAuditWindowUsed = !isEmbedded,
                ProfileSizeApplied = !isEmbedded,
                ThemeOverrideApplied = !isEmbedded,
                CommitSha = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT") ?? "unknown",
                PluginVersion = typeof(DashboardView).Assembly.GetName().Version?.ToString() ?? "unknown",
                PlayniteSdkVersion = typeof(global::Playnite.SDK.IPlayniteAPI).Assembly.GetName().Version?.ToString() ?? "unknown",
                PlayniteDesktopVersion = GetPlayniteDesktopVersion(),
                WindowsVersion = Environment.OSVersion.VersionString,
                DpiScaleX = Math.Round(dpi.DpiScaleX, 2),
                DpiScaleY = Math.Round(dpi.DpiScaleY, 2),
                PixelsPerDip = Math.Round(dpi.PixelsPerDip, 2),
                DashboardWidth = Math.Round(dashboard.ActualWidth, 2),
                DashboardHeight = Math.Round(dashboard.ActualHeight, 2),
                DetailsTabControlWidth = Math.Round(dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0, 2),
                DetailsTabControlHeight = Math.Round(dashboard.DetailsTabControlForAudit?.ActualHeight ?? 0, 2),
                ThemeMode = dashboard.PluginForAudit.Settings.ThemeMode.ToString(),
                GlassEnabled = dashboard.PluginForAudit.Settings.EnableGlassEffects,
                GlassStrength = dashboard.PluginForAudit.Settings.GlassEffectStrength,
                AnimationsEnabled = dashboard.PluginForAudit.Settings.EnableUiAnimations,
                HighContrast = SystemParameters.HighContrast,
                SyntheticGameSelected = fixtureGameSelected
            };

            UiDiagnosticsExporters.WriteJson(metadata, Path.Combine(outputRoot, "metadata.json"));
            UiDiagnosticsExporters.WriteJson(BuildResourceSnapshot(dashboard), Path.Combine(outputRoot, "resource-snapshot.json"));
            UiDiagnosticsExporters.WriteJson(
                UiDiagnosticsExporters.BuildStyleFingerprints(dashboard),
                Path.Combine(outputRoot, "style-fingerprints.json"));
            UiDiagnosticsExporters.WriteJson(
                UiDiagnosticsExporters.BuildVisualTree(dashboard),
                Path.Combine(outputRoot, "visual-tree-dashboard.json"));

            if (isEmbedded)
            {
                session.EmbeddedDashboardCaptured = true;
                await CaptureEmbeddedCurrentAsync(dashboard, outputRoot, metadata, session.EmbeddedDashboard, session, selection);
            }
            else
            {
                session.ControlledDashboardCaptured = true;
                var maximized = ComputeAuditWindowBounds(dashboard);
                var sizes = new[]
                {
                    new AuditWindowSize("maximized", maximized.Width, maximized.Height),
                    new AuditWindowSize("1600x1000", Math.Min(1600d, maximized.Width), Math.Min(1000d, maximized.Height)),
                    new AuditWindowSize("1366x768", Math.Min(1366d, maximized.Width), Math.Min(768d, maximized.Height)),
                    new AuditWindowSize("1280x720", Math.Min(1280d, maximized.Width), Math.Min(720d, maximized.Height)),
                    new AuditWindowSize("1024x768", Math.Min(1024d, maximized.Width), Math.Min(768d, maximized.Height))
                };
                foreach (var size in sizes)
                {
                    foreach (var theme in new[] { GameSaveCenterThemeMode.Light, GameSaveCenterThemeMode.Dark })
                    {
                        await CaptureControlledAtSizeAsync(dashboard, outputRoot, size, theme, metadata, session.ControlledDashboard);
                    }
                }
            }

            ScheduleFinalize(outputRoot, session);
            RequestSettingsCapture(dashboard);
            CloseAuditWindow(auditDashboardWindow);
            TryDeleteSentinel();
        }

        internal sealed class SyntheticSelectionTrace
        {
            public int Attempts { get; set; }
            public bool LibraryMatch { get; set; }
            public bool SnapshotLoaded { get; set; }
            public int SnapshotGames { get; set; }
            public bool SnapshotMatch { get; set; }
            public int PickerItems { get; set; }
            public bool PickerMatch { get; set; }
            public bool DashboardMatch { get; set; }
            public bool? SelectedImmediately { get; set; }
            public bool? SelectedAfterRender { get; set; }
            [JsonIgnore]
            internal Guid? Target { get; set; }
            internal bool NeedsPassiveObservation => LibraryMatch && Target.HasValue && Target.Value != Guid.Empty
                && SelectedImmediately == null && !PickerMatch && !DashboardMatch;
            internal bool Matches(string? id) => Target.HasValue && Target.Value != Guid.Empty
                && Guid.TryParse(id, out var actual) && actual == Target.Value;
        }

        private static async System.Threading.Tasks.Task<bool> SelectSyntheticGameForCaptureAsync(DashboardView dashboard, SyntheticSelectionTrace trace)
        {
            // Only the repository's isolated host runner sets an active seeder run ID.
            // Never change a real profile's selection merely because it requested audit output.
            if (!Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out _))
                return false;

            const string syntheticSourceId = "gsc-ui-audit-r23-04-0001";
            const string syntheticUniqueTitle = "GSC Audit Synthetic 001";
            // Bring the real shared game index into scope before taking the home shot.
            // A fresh worker can finish its initial fetch after the first Loaded event.
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Saves);
            var deadline = DateTime.UtcNow.AddSeconds(12);
            var viewModel = dashboard.ViewModelForAudit;
            do
            {
                if (dashboard.Dispatcher.HasShutdownStarted)
                    return false;
                var candidates = dashboard.PluginForAudit.PlayniteApi.Database.Games
                    .Where(candidate => string.Equals(candidate.GameId, syntheticSourceId, StringComparison.Ordinal)
                        || string.Equals(candidate.Name, syntheticUniqueTitle, StringComparison.Ordinal))
                    .Take(3).ToArray();
                var seeded = candidates.FirstOrDefault(candidate =>
                    string.Equals(candidate.GameId, syntheticSourceId, StringComparison.Ordinal));
                if (seeded == null && candidates.Length == 1)
                    seeded = candidates[0];
                trace.Attempts++;
                trace.Target = seeded?.Id;
                trace.LibraryMatch = seeded != null;
                trace.SnapshotLoaded = viewModel.IsDashboardSnapshotLoaded;
                trace.SnapshotGames = viewModel.Snapshot.Games.Count;
                trace.SnapshotMatch = viewModel.Snapshot.Games.Any(game => trace.Matches(game.PlayniteId));
                trace.PickerItems = viewModel.GamePicker.Items.Count;
                var pickerGame = viewModel.GamePicker.Items.FirstOrDefault(item => trace.Matches(item.PlayniteId))?.Game;
                var dashboardGame = viewModel.Games.FirstOrDefault(item => trace.Matches(item.PlayniteId));
                trace.PickerMatch = pickerGame != null;
                trace.DashboardMatch = dashboardGame != null;
                var game = pickerGame ?? dashboardGame;
                if (game != null)
                {
                    viewModel.SelectedGame = game;
                    trace.SelectedImmediately = trace.Matches(viewModel.SelectedGame?.PlayniteId);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    trace.SelectedAfterRender = trace.Matches(viewModel.SelectedGame?.PlayniteId);
                    return trace.SelectedAfterRender == true;
                }
                await System.Threading.Tasks.Task.Delay(160);
            } while (DateTime.UtcNow < deadline);
            return false;
        }

        private static async System.Threading.Tasks.Task CaptureEmbeddedCurrentAsync(
            DashboardView dashboard,
            string outputRoot,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest,
            AuditCaptureSession session,
            SyntheticSelectionTrace selection)
        {
            // Embedded contract: capture exactly what Playnite hosts right now. Do not resize
            // the Dashboard, do not override the theme, and do not resize any host window.
            var baseDir = Path.Combine(outputRoot, "embedded-current", "dashboard");
            var viewportDir = Path.Combine(baseDir, "viewport");
            var scrollDir = Path.Combine(baseDir, "scroll-surfaces");
            var layoutDir = Path.Combine(outputRoot, "layout", "embedded-current");
            Directory.CreateDirectory(viewportDir);
            Directory.CreateDirectory(scrollDir);
            Directory.CreateDirectory(layoutDir);

            var picker = dashboard.SharedGamePickerForAudit;
            var verifySyntheticPicker = Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out _);
            var expectedGameId = dashboard.ViewModelForAudit.SelectedGame?.PlayniteId;
            var pickerChecks = new List<object>();
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Overview);
            await WaitForRenderAsync(dashboard.Dispatcher);
            foreach (var workspace in WorkspaceKinds)
            {
                dashboard.ApplyWorkspaceForAudit(workspace);
                await WaitForRenderAsync(dashboard.Dispatcher);
                var safe = workspace.ToString().ToLowerInvariant();
                if (verifySyntheticPicker)
                {
                    var gameId = dashboard.ViewModelForAudit.SelectedGame?.PlayniteId;
                    pickerChecks.Add(new
                    {
                        Workspace = workspace.ToString(),
                        PickerVisible = picker.IsVisible,
                        PickerFocusable = picker.Focusable && picker.IsEnabled,
                        SameInstance = ReferenceEquals(picker, dashboard.SharedGamePickerForAudit),
                        HadInitialSelection = !string.IsNullOrEmpty(expectedGameId),
                        HasCurrentSelection = !string.IsNullOrEmpty(gameId),
                        SelectedGamePreserved = metadata.SyntheticGameSelected && !string.IsNullOrEmpty(expectedGameId)
                            && string.Equals(expectedGameId, gameId, StringComparison.OrdinalIgnoreCase)
                    });
                }
                SaveViewport(
                    dashboard,
                    Path.Combine(viewportDir, $"{safe}.png"),
                    outputRoot,
                    "workspace-" + safe,
                    workspace.ToString(),
                    string.Empty,
                    metadata,
                    manifest);
                CaptureScrollSurfaces(dashboard, scrollDir, outputRoot, "workspace-" + safe, workspace.ToString(), string.Empty, metadata.CaptureOrigin, manifest, "Dashboard");
                if (verifySyntheticPicker && workspace == WorkspaceKind.Saves &&
                    string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE")))
                    await ProbeHistoryToastAsync(dashboard, outputRoot);
                UiDiagnosticsExporters.WriteJson(
                    new Dictionary<string, double>
                    {
                        ["dashboardWidth"] = dashboard.ActualWidth,
                        ["dashboardHeight"] = dashboard.ActualHeight,
                        ["detailsTabWidth"] = dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0,
                        ["detailsTabHeight"] = dashboard.DetailsTabControlForAudit?.ActualHeight ?? 0
                    },
                    Path.Combine(layoutDir, $"workspace-{safe}.json"));
                // Keep the first frame and its selection checks intact. While still on
                // Overview, observe normal synchronization without invoking refresh.
                if (workspace == WorkspaceKind.Overview && selection.NeedsPassiveObservation)
                {
                    var vm = dashboard.ViewModelForAudit;
                    var watch = Stopwatch.StartNew();
                    var samples = new List<object>();
                    do
                    {
                        if (dashboard.Dispatcher.HasShutdownStarted) break;
                        var snapshot = vm.Snapshot.Games.Any(g => selection.Matches(g.PlayniteId));
                        var pickerMatch = vm.GamePicker.Items.Any(g => selection.Matches(g.PlayniteId));
                        var dashboardMatch = vm.Games.Any(g => selection.Matches(g.PlayniteId));
                        samples.Add(new
                        {
                            ElapsedMs = watch.ElapsedMilliseconds,
                            SnapshotGames = vm.Snapshot.Games.Count,
                            PickerItems = vm.GamePicker.Items.Count,
                            SnapshotMatch = snapshot,
                            PickerMatch = pickerMatch,
                            DashboardMatch = dashboardMatch,
                            SelectedTarget = selection.Matches(vm.SelectedGame?.PlayniteId),
                            HasSelection = vm.SelectedGame != null
                        });
                        if ((snapshot && pickerMatch && dashboardMatch) || watch.Elapsed >= TimeSpan.FromSeconds(15)) break;
                        await System.Threading.Tasks.Task.Delay(250);
                    } while (true);
                    UiDiagnosticsExporters.WriteJson(samples, Path.Combine(outputRoot, "synthetic-passive-refresh.json"));
                }
            }

            if (verifySyntheticPicker)
                UiDiagnosticsExporters.WriteJson(pickerChecks, Path.Combine(outputRoot, "shared-picker-embedded-checks.json"));

            await CaptureHostedHistoryFixturesAsync(dashboard, outputRoot, metadata.ThemeMode);
            await CaptureAllInnerTabs(dashboard, viewportDir, scrollDir, outputRoot, "embedded-current", metadata, manifest, session);
            try
            {
                await CaptureV5NotificationActionsAsync(dashboard, outputRoot, metadata.ThemeMode);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                Logger.Warn("Optional notification audit evidence was not available: " + ex.GetType().Name);
            }
            try
            {
                await CaptureV6TrainerDraftTransitionsAsync(dashboard, outputRoot, metadata.ThemeMode);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                Logger.Warn("Optional V6 draft action evidence was not available: " + ex.GetType().Name);
            }
            if (verifySyntheticPicker && dashboard.ViewModelForAudit.IsOnboardingPending &&
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE")))
                await ProbeOnboardingRouteAsync(dashboard, outputRoot);
        }

        private static async System.Threading.Tasks.Task ProbeOnboardingRouteAsync(DashboardView dashboard, string outputRoot)
        {
            var model = dashboard.ViewModelForAudit;
            var previousTab = model.MaintenanceTabIndex;
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Overview);
            await WaitForRenderAsync(dashboard.Dispatcher);
            var button = FindVisualChildren<ButtonBase>(dashboard).FirstOrDefault(item =>
                item.Name == "OverviewPriorityActionButton" && item.IsVisible);
            var report = Path.Combine(outputRoot, "onboarding-route.json");
            if (model.OverviewPriorityKind != "Onboarding" || button == null || !button.IsEnabled ||
                !ReferenceEquals(button.Command, model.OverviewPriorityActionCommand) ||
                UIElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            {
                UiDiagnosticsExporters.WriteJson(new { Status = "not-invoked", model.OverviewPriorityKind }, report);
                return;
            }

            var action = model.OverviewPriorityActionText;
            invoke.Invoke();
            await WaitForRenderAsync(dashboard.Dispatcher);
            await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            var disclosure = FindVisualChildren<Expander>(dashboard).FirstOrDefault(item =>
                item.Name == "EnvironmentCheckDisclosure" && item.IsVisible);
            var expanded = disclosure?.IsExpanded == true;
            var focused = disclosure?.IsKeyboardFocusWithin == true;
            var toggle = disclosure == null ? null : FindVisualChildren<ToggleButton>(disclosure).FirstOrDefault();
            var inView = toggle != null && HasHostedViewportArea(toggle, dashboard);
            UiDiagnosticsExporters.SavePng(dashboard, Path.Combine(outputRoot, "onboarding-route.png"), GetRenderScale(dashboard));
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = model.CurrentWorkspace == WorkspaceKind.Maintenance && model.MaintenanceTabIndex == 0 &&
                    expanded && focused && inView && model.IsOnboardingPending ? "ready" : "review",
                Action = action, PreviousTab = previousTab, model.MaintenanceTabIndex, Expanded = expanded,
                Focused = focused, InView = inView, model.IsOnboardingPending
            }, report);
        }

        private static async System.Threading.Tasks.Task CaptureControlledAtSizeAsync(
            DashboardView dashboard,
            string outputRoot,
            AuditWindowSize size,
            GameSaveCenterThemeMode theme,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest)
        {
            var window = auditDashboardWindow;
            if (window != null)
            {
                // Borderless host: Window outer size equals client content size. The profile
                // is applied to the window and the Dashboard stretches to fill the client.
                window.Width = size.Width;
                window.Height = size.Height;
                window.Left = 0;
                window.Top = 0;
            }
            dashboard.ClearValue(FrameworkElement.WidthProperty);
            dashboard.ClearValue(FrameworkElement.HeightProperty);
            dashboard.HorizontalAlignment = HorizontalAlignment.Stretch;
            dashboard.VerticalAlignment = VerticalAlignment.Stretch;
            dashboard.ApplyThemeForAudit(theme);
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Overview);
            var stable = await StabilizeControlledLayoutAsync(dashboard, size, outputRoot, theme);

            var sizeOk =
                Math.Abs(dashboard.ActualWidth - size.Width) <= 2d
                && Math.Abs(dashboard.ActualHeight - size.Height) <= 2d;
            if (!sizeOk)
            {
                WriteGate(
                    "CAPTURE_PROFILE_SIZE_MISMATCH",
                    $"Profile {size.Key} requested {size.Width:0}x{size.Height:0}, Dashboard actual {dashboard.ActualWidth:0}x{dashboard.ActualHeight:0}.",
                    outputRoot);
            }

            var themeKey = theme.ToString().ToLowerInvariant();
            var viewportDir = Path.Combine(outputRoot, "controlled", size.Key, themeKey, "viewport");
            var scrollDir = Path.Combine(outputRoot, "controlled", size.Key, themeKey, "scroll-surfaces");
            var windowDir = Path.Combine(outputRoot, "controlled", size.Key, themeKey, "window");
            var layoutDir = Path.Combine(outputRoot, "layout", "controlled", size.Key, themeKey);
            Directory.CreateDirectory(viewportDir);
            Directory.CreateDirectory(scrollDir);
            Directory.CreateDirectory(windowDir);
            Directory.CreateDirectory(layoutDir);

            metadata.Mode = "controlled-host-window";
            metadata.CaptureOrigin = "DedicatedAuditWindow";
            metadata.DashboardWasAlreadyHostedByPlaynite = false;
            metadata.DedicatedAuditWindowUsed = true;
            metadata.ProfileSizeApplied = true;
            metadata.ThemeOverrideApplied = true;
            metadata.DashboardWidth = Math.Round(dashboard.ActualWidth, 2);
            metadata.DashboardHeight = Math.Round(dashboard.ActualHeight, 2);
            metadata.DetailsTabControlWidth = Math.Round(dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0, 2);
            metadata.DetailsTabControlHeight = Math.Round(dashboard.DetailsTabControlForAudit?.ActualHeight ?? 0, 2);
            metadata.ThemeMode = theme.ToString();
            UiDiagnosticsExporters.WriteJson(metadata, Path.Combine(outputRoot, "metadata-" + size.Key + "-" + themeKey + ".json"));
            UiDiagnosticsExporters.WriteJson(
                stable,
                Path.Combine(layoutDir, "responsive-stable.json"));

            foreach (var workspace in WorkspaceKinds)
            {
                dashboard.ApplyWorkspaceForAudit(workspace);
                await WaitForRenderAsync(dashboard.Dispatcher);
                var safe = workspace.ToString().ToLowerInvariant();
                SaveViewport(
                    dashboard,
                    Path.Combine(viewportDir, $"{safe}.png"),
                    outputRoot,
                    "workspace-" + safe,
                    workspace.ToString(),
                    string.Empty,
                    metadata,
                    manifest);
                CaptureScrollSurfaces(dashboard, scrollDir, outputRoot, "workspace-" + safe, workspace.ToString(), string.Empty, metadata.CaptureOrigin, manifest, "Dashboard");
                if (window != null)
                {
                    UiDiagnosticsExporters.SavePng(
                        window,
                        Path.Combine(windowDir, $"controlled-window-{safe}.png"),
                        GetRenderScale(window));
                }
                UiDiagnosticsExporters.WriteJson(
                    new Dictionary<string, double>
                    {
                        ["dashboardWidth"] = dashboard.ActualWidth,
                        ["dashboardHeight"] = dashboard.ActualHeight,
                        ["detailsTabWidth"] = dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0,
                        ["detailsTabHeight"] = dashboard.DetailsTabControlForAudit?.ActualHeight ?? 0
                    },
                    Path.Combine(layoutDir, $"workspace-{safe}.json"));

            }

            await CaptureAllInnerTabs(dashboard, viewportDir, scrollDir, outputRoot, "controlled-" + size.Key + "-" + themeKey, metadata, manifest, null);
        }

        private static async System.Threading.Tasks.Task<Dictionary<string, object>> StabilizeControlledLayoutAsync(
            DashboardView dashboard,
            AuditWindowSize size,
            string outputRoot,
            GameSaveCenterThemeMode theme)
        {
            var lastWidth = double.NaN;
            var lastDetails = double.NaN;
            var passCount = 0;
            var stable = false;
            for (var pass = 0; pass < 3; pass++)
            {
                dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Overview);
                dashboard.UpdateLayout();
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.DataBind);
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                dashboard.UpdateLayout();
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                passCount++;
                var width = dashboard.ActualWidth;
                var details = dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0;
                if (Math.Abs(width - lastWidth) <= 0.5d && Math.Abs(details - lastDetails) <= 0.5d)
                {
                    stable = true;
                    break;
                }
                lastWidth = width;
                lastDetails = details;
            }
            return new Dictionary<string, object>
            {
                ["ProfileKey"] = size.Key,
                ["Theme"] = theme.ToString(),
                ["ResponsivePassCount"] = passCount,
                ["ResponsiveStable"] = stable,
                ["DashboardActualWidth"] = Math.Round(dashboard.ActualWidth, 2),
                ["DetailsTabActualWidth"] = Math.Round(dashboard.DetailsTabControlForAudit?.ActualWidth ?? 0, 2)
            };
        }

        private static async System.Threading.Tasks.Task CaptureAllInnerTabs(
            DashboardView dashboard,
            string viewportDir,
            string scrollDir,
            string outputRoot,
            string routePrefix,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest,
            AuditCaptureSession? session)
        {
            var outer = dashboard.DetailsTabControlForAudit;
            var captured = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var workspace in WorkspaceKinds)
            {
                dashboard.ApplyWorkspaceForAudit(workspace);
                await WaitForRenderAsync(dashboard.Dispatcher);
                var tabControls = FindVisualChildren<TabControl>(dashboard)
                    .Where(tabControl => !ReferenceEquals(tabControl, outer))
                    .Where(tabControl => tabControl.IsVisible)
                    .ToList();
                var workspacePrefix = workspace.ToString().ToLowerInvariant();
                foreach (var tabControl in tabControls)
                {
                    await CaptureTabControlRecursive(
                        dashboard,
                        tabControl,
                        viewportDir,
                        scrollDir,
                        outputRoot,
                        routePrefix + "-" + workspacePrefix,
                        workspace.ToString(),
                        captured,
                        metadata,
                        manifest,
                        session);
                }

                // TaskCenterView owns its DataGrid directly and has no inner TabControl.
                // Run the same developer-only grid replay once at workspace scope so the
                // task table is not silently omitted from the real-host evidence set.
                if (session != null && workspace == WorkspaceKind.Tasks)
                {
                    await CaptureEmbeddedGridReplayAsync(
                        dashboard,
                        outputRoot,
                        routePrefix + "-" + workspacePrefix + "-workspace",
                        workspace.ToString(),
                        session);
                }
            }
        }

        private static async System.Threading.Tasks.Task CaptureTabControlRecursive(
            DashboardView dashboard,
            TabControl tabControl,
            string viewportDir,
            string scrollDir,
            string outputRoot,
            string routePrefix,
            string workspace,
            HashSet<string> captured,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest,
            AuditCaptureSession? session)
        {
            for (var index = 0; index < tabControl.Items.Count; index++)
            {
                if (!(tabControl.Items[index] is TabItem tab) || tab.Visibility != Visibility.Visible)
                    continue;
                tabControl.SelectedItem = tab;
                tab.UpdateLayout();
                tabControl.UpdateLayout();
                await WaitForRenderAsync(dashboard.Dispatcher);
                await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                var raw = ResolveTabHeaderName(tab, index);
                var safe = SafeFileName(raw);
                var dedupeKey = routePrefix + "|" + workspace + "|" + index + "|" + safe;
                if (!captured.Add(dedupeKey))
                    continue;
                var tabRoute = routePrefix + "-" + safe;
                var proofDir = Path.Combine(outputRoot, "tab-selection-identity");
                Directory.CreateDirectory(proofDir);
                var proofFile = Path.Combine(proofDir, SafeFileName(tabRoute) + ".json");
                var selectedTab = tabControl.SelectedItem as TabItem;
                var selectedHeader = selectedTab == null ? null : ResolveTabHeaderName(selectedTab, tabControl.SelectedIndex);
                var png = Path.Combine(viewportDir, $"tab-{safe}.png");
                if (!ReferenceEquals(selectedTab, tab) || !tab.IsSelected || !tabControl.IsVisible)
                {
                    UiDiagnosticsExporters.WriteJson(new
                    {
                        Status = "not-captured-selection-unverified", tabRoute, workspace,
                        RequestedHeader = raw, ObservedHeader = selectedHeader, ObservedIndex = tabControl.SelectedIndex,
                        TabControl = tabControl.Name, Image = (string?)null
                    }, proofFile);
                    continue;
                }
                SaveViewport(
                    dashboard,
                    png,
                    outputRoot,
                    tabRoute,
                    workspace,
                    safe,
                    metadata,
                    manifest);
                string? pngSha = null;
                if (File.Exists(png))
                {
                    using var hash = System.Security.Cryptography.SHA256.Create();
                    using var file = File.OpenRead(png);
                    pngSha = BitConverter.ToString(hash.ComputeHash(file)).Replace("-", string.Empty);
                }
                UiDiagnosticsExporters.WriteJson(new
                {
                    Status = pngSha == null ? "missing-image" : "selection-confirmed-image-requires-review",
                    tabRoute, workspace, RequestedHeader = raw, ObservedHeader = selectedHeader,
                    ObservedIndex = tabControl.SelectedIndex, TabControl = tabControl.Name,
                    Image = Path.GetFileName(png), PngSha256 = pngSha
                }, proofFile);
                CaptureScrollSurfaces(dashboard, scrollDir, outputRoot, tabRoute, workspace, safe, metadata.CaptureOrigin, manifest, "Dashboard");
                if (session != null)
                    await CaptureEmbeddedGridReplayAsync(dashboard, outputRoot, tabRoute, workspace, session);

                var nested = new List<TabControl>();
                foreach (var candidate in FindVisualChildren<TabControl>(tab))
                {
                    if (candidate.IsVisible && !nested.Contains(candidate))
                        nested.Add(candidate);
                }
                if (tab.Content is DependencyObject contentRoot)
                {
                    foreach (var candidate in FindVisualChildren<TabControl>(contentRoot))
                    {
                        if (candidate.IsVisible && !nested.Contains(candidate))
                            nested.Add(candidate);
                    }
                }
                foreach (var nestedControl in nested)
                {
                    await CaptureTabControlRecursive(
                        dashboard,
                        nestedControl,
                        viewportDir,
                        scrollDir,
                        outputRoot,
                        tabRoute,
                        workspace,
                        captured,
                        metadata,
                        manifest,
                        session);
                }
            }
        }

        /// <summary>
        /// Drives the real embedded DataGrid scroller only during the developer-only host
        /// audit. The normal dashboard never calls this method. This is deliberately based
        /// on the responsible logical scroller rather than an outer page ScrollViewer so a
        /// passing page screenshot cannot hide a broken row/presenter relationship.
        /// </summary>
        private static async System.Threading.Tasks.Task CaptureEmbeddedGridReplayAsync(
            DashboardView dashboard,
            string outputRoot,
            string route,
            string workspace,
            AuditCaptureSession session)
        {
            var grid = FindVisualChildren<DataGrid>(dashboard)
                .Where(candidate => candidate.Visibility == Visibility.Visible
                    && candidate.IsVisible
                    && candidate.ActualWidth >= 120
                    && candidate.ActualHeight >= 80)
                .FirstOrDefault(candidate => string.Equals(candidate.Name, "MediaInboxGrid", StringComparison.Ordinal)
                    || string.Equals(candidate.Name, "TaskGrid", StringComparison.Ordinal));
            if (grid == null)
                return;

            var replayKey = grid.Name + "|" + workspace;
            lock (session.Sync)
            {
                if (!session.GridReplayKeys.Add(replayKey))
                    return;
            }

            var replayDir = Path.Combine(outputRoot, "scroll-replay", SafeFileName(grid.Name + "-" + workspace));
            Directory.CreateDirectory(replayDir);
            var records = new List<Dictionary<string, object>>();
            try
            {
                await LoadAuditPagesAsync(dashboard, grid);
                await WaitForRenderAsync(dashboard.Dispatcher);

                var viewer = FindGridScroller(grid);
                if (viewer == null)
                {
                    records.Add(new Dictionary<string, object>
                    {
                        ["grid"] = grid.Name,
                        ["workspace"] = workspace,
                        ["route"] = route,
                        ["trigger"] = "宿主审计回放:未找到负责滚动器",
                        ["itemsCount"] = grid.Items.Count,
                        ["status"] = "missing-responsible-scroller"
                    });
                    return;
                }

                var originalVerticalOffset = viewer.VerticalOffset;
                var originalHorizontalOffset = viewer.HorizontalOffset;
                var originalSelectedItem = grid.SelectedItem;
                var originalSelectedItems = grid.SelectedItems.Cast<object>().ToList();

                AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:初始", records);

                viewer.ScrollToTop();
                await WaitForRenderAsync(dashboard.Dispatcher);
                AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:顶部", records);
                UiDiagnosticsExporters.SavePng(
                    grid,
                    Path.Combine(replayDir, "top.png"),
                    GetRenderScale(grid));

                viewer.ScrollToBottom();
                await WaitForRenderAsync(dashboard.Dispatcher);
                AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:底部", records);
                UiDiagnosticsExporters.SavePng(
                    grid,
                    Path.Combine(replayDir, "bottom.png"),
                    GetRenderScale(grid));

                for (var round = 1; round <= 20; round++)
                {
                    viewer.ScrollToTop();
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, $"宿主审计回放:往返{round}:顶部", records);

                    viewer.ScrollToBottom();
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, $"宿主审计回放:往返{round}:底部", records);
                }

                // Exercise the actual ScrollBar.Value automation path as closely as
                // possible without native pointer injection. This remains developer-only
                // and is recorded separately from ScrollViewer.ScrollTo* endpoint calls.
                if (TrySetVerticalScrollBarValue(viewer, 0d))
                {
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:滑块等效:顶部", records);

                    if (TrySetVerticalScrollBarValue(viewer, viewer.ScrollableHeight))
                    {
                        await WaitForRenderAsync(dashboard.Dispatcher);
                        AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:滑块等效:底部", records);
                    }
                }

                if (viewer.ScrollableWidth > 0.5d)
                {
                    viewer.ScrollToHorizontalOffset(0d);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:水平左端", records);

                    viewer.ScrollToHorizontalOffset(viewer.ScrollableWidth);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:水平右端", records);
                }

                if (grid.Items.Count > 0)
                {
                    grid.SelectedItem = grid.Items[grid.Items.Count - 1];
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:末项选择", records);
                    UiDiagnosticsExporters.SavePng(
                        grid,
                        Path.Combine(replayDir, "tail-selection.png"),
                        GetRenderScale(grid));
                }

                RestoreGridSelection(grid, originalSelectedItem, originalSelectedItems);
                viewer.ScrollToHorizontalOffset(Math.Min(originalHorizontalOffset, viewer.ScrollableWidth));
                viewer.ScrollToVerticalOffset(Math.Min(originalVerticalOffset, viewer.ScrollableHeight));
                await WaitForRenderAsync(dashboard.Dispatcher);
                AddGridReplayRecord(grid, viewer, route, workspace, "宿主审计回放:恢复原状态", records);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Embedded DataGrid scroll replay failed for " + grid.Name);
                records.Add(new Dictionary<string, object>
                {
                    ["grid"] = grid.Name,
                    ["workspace"] = workspace,
                    ["route"] = route,
                    ["status"] = "failed",
                    ["errorType"] = ex.GetType().FullName ?? "unknown"
                });
            }
            finally
            {
                UiDiagnosticsExporters.WriteJson(records, Path.Combine(replayDir, "replay.json"));
            }
        }

        private static async System.Threading.Tasks.Task LoadAuditPagesAsync(DashboardView dashboard, DataGrid grid)
        {
            var viewModel = dashboard.ViewModelForAudit;
            ICommand? command = null;
            Func<int>? count = null;
            Func<bool>? hasMore = null;
            if (string.Equals(grid.Name, "MediaInboxGrid", StringComparison.Ordinal))
            {
                command = viewModel.LoadMoreMediaInboxCommand;
                count = () => viewModel.MediaInboxItems.Count;
                hasMore = () => viewModel.MediaInboxPageHasMore;
            }
            else if (string.Equals(grid.Name, "TaskGrid", StringComparison.Ordinal))
            {
                command = viewModel.LoadMoreTasksCommand;
                count = () => viewModel.Tasks.Count;
                hasMore = () => viewModel.TaskHistoryHasMore;
            }

            if (command == null || count == null || hasMore == null)
                return;

            // TaskCenterView already presents a bounded 50-row page. Its load-more
            // command replaces that page while retaining HasMore=true, so repeatedly
            // invoking it would exercise pagination rather than the table scroller.
            if (string.Equals(grid.Name, "TaskGrid", StringComparison.Ordinal))
                return;

            // 400 rows exercises the virtualized tail without turning the host audit into a
            // long-running data-volume benchmark. The offline scale probe covers 2000 rows.
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (count() < 400 && hasMore() && DateTime.UtcNow < deadline)
            {
                if (!command.CanExecute(null))
                    break;
                var before = count();
                DataGridScrollDiagnostics.MarkTrigger(grid, "加载更多");
                command.Execute(null);
                while (DateTime.UtcNow < deadline
                    && (viewModel.IsBusy || count() <= before))
                {
                    await System.Threading.Tasks.Task.Delay(100);
                }
                if (count() <= before && !viewModel.IsBusy)
                    break;
            }
        }

        private static void AddGridReplayRecord(
            DataGrid grid,
            ScrollViewer viewer,
            string route,
            string workspace,
            string trigger,
            List<Dictionary<string, object>> records)
        {
            var diagnostic = DataGridScrollDiagnostics.CaptureNow(grid, trigger);
            var record = BuildGridReplayRecord(grid, viewer, route, workspace, trigger, diagnostic);
            records.Add(record);
            Logger.Info(diagnostic);
        }

        private static Dictionary<string, object> BuildGridReplayRecord(
            DataGrid grid,
            ScrollViewer viewer,
            string route,
            string workspace,
            string trigger,
            string diagnostic)
        {
            var presenter = FindDescendant<ScrollContentPresenter>(viewer);
            var presenterRect = presenter == null ? Rect.Empty : GetRect(presenter, viewer);
            var horizontalBar = FindVisualChildren<ScrollBar>(viewer)
                .FirstOrDefault(bar => bar.Orientation == Orientation.Horizontal);
            var horizontalBarRect = horizontalBar == null ? Rect.Empty : GetRect(horizontalBar, viewer);
            var rows = FindVisualChildren<DataGridRow>(grid)
                .Where(row => row.Visibility == Visibility.Visible && row.ActualHeight > 0)
                .Select(row => BuildRowReplayRecord(row, viewer, presenterRect))
                .OrderBy(row => (double)row["y"])
                .ToList();
            var visibleRows = rows
                .Where(row => (bool)row["intersectsPresenter"])
                .ToList();
            var first = visibleRows.FirstOrDefault();
            var last = visibleRows.LastOrDefault();
            var lastLoadedIndex = grid.Items.Count - 1;
            var lastLoadedRow = rows.FirstOrDefault(row => (int)row["index"] == lastLoadedIndex);
            var lastRowComplete = lastLoadedRow != null
                && !presenterRect.IsEmpty
                && (double)lastLoadedRow["top"] >= presenterRect.Top - 1d
                && (double)lastLoadedRow["bottom"] <= presenterRect.Bottom + 1d
                && (int)lastLoadedRow["cells"] > 0
                && (int)lastLoadedRow["visualCells"] == (int)lastLoadedRow["cells"]
                && (int)lastLoadedRow["textCells"] > 0;

            return new Dictionary<string, object>
            {
                ["grid"] = grid.Name,
                ["route"] = route,
                ["workspace"] = workspace,
                ["trigger"] = trigger,
                ["itemsCount"] = grid.Items.Count,
                ["scrollerType"] = viewer.GetType().FullName ?? viewer.GetType().Name,
                ["scrollInfoTypes"] = FindVisualChildren<DependencyObject>(viewer)
                    .OfType<IScrollInfo>()
                    .Select(info => info.GetType().FullName ?? info.GetType().Name)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                ["verticalOffset"] = Math.Round(viewer.VerticalOffset, 2),
                ["horizontalOffset"] = Math.Round(viewer.HorizontalOffset, 2),
                ["viewportHeight"] = Math.Round(viewer.ViewportHeight, 2),
                ["viewportWidth"] = Math.Round(viewer.ViewportWidth, 2),
                ["extentHeight"] = Math.Round(viewer.ExtentHeight, 2),
                ["extentWidth"] = Math.Round(viewer.ExtentWidth, 2),
                ["scrollableHeight"] = Math.Round(viewer.ScrollableHeight, 2),
                ["scrollableWidth"] = Math.Round(viewer.ScrollableWidth, 2),
                ["canContentScroll"] = ScrollViewer.GetCanContentScroll(grid),
                ["scrollUnit"] = VirtualizingPanel.GetScrollUnit(grid).ToString(),
                ["presenter"] = BuildRectRecord(presenterRect),
                ["horizontalBar"] = new Dictionary<string, object>
                {
                    ["visible"] = horizontalBar?.Visibility == Visibility.Visible,
                    ["height"] = horizontalBar?.ActualHeight ?? 0d,
                    ["rect"] = BuildRectRecord(horizontalBarRect)
                },
                ["rowCount"] = rows.Count,
                ["visibleRowCount"] = visibleRows.Count,
                ["firstVisibleRow"] = first ?? new Dictionary<string, object>(),
                ["lastVisibleRow"] = last ?? new Dictionary<string, object>(),
                ["lastLoadedRow"] = lastLoadedRow ?? new Dictionary<string, object>(),
                ["lastRowComplete"] = lastRowComplete,
                ["diagnostic"] = diagnostic
            };
        }

        private static Dictionary<string, object> BuildRowReplayRecord(
            DataGridRow row,
            ScrollViewer viewer,
            Rect presenterRect)
        {
            var rect = GetRect(row, viewer);
            var cells = FindVisualChildren<DataGridCell>(row).ToList();
            var visualCells = cells.Count(HasVisibleCellContent);
            var textCells = cells.Count(HasVisibleCellText);
            var clippedCells = cells.Count(cell => cell.Clip != null || cell.ClipToBounds);
            return new Dictionary<string, object>
            {
                ["index"] = row.GetIndex(),
                ["id"] = GetReplayStableId(row.Item),
                ["y"] = Math.Round(rect.Top, 2),
                ["top"] = Math.Round(rect.Top, 2),
                ["height"] = Math.Round(row.ActualHeight, 2),
                ["bottom"] = Math.Round(rect.Bottom, 2),
                ["selected"] = row.IsSelected,
                ["intersectsPresenter"] = !presenterRect.IsEmpty
                    && rect.Bottom > presenterRect.Top
                    && rect.Top < presenterRect.Bottom,
                ["cells"] = cells.Count,
                ["visualCells"] = visualCells,
                ["textCells"] = textCells,
                ["clippedCells"] = clippedCells
            };
        }

        private static Dictionary<string, double> BuildRectRecord(Rect rect)
            => new Dictionary<string, double>
            {
                ["left"] = Math.Round(rect.IsEmpty ? 0d : rect.Left, 2),
                ["top"] = Math.Round(rect.IsEmpty ? 0d : rect.Top, 2),
                ["width"] = Math.Round(rect.IsEmpty ? 0d : rect.Width, 2),
                ["height"] = Math.Round(rect.IsEmpty ? 0d : rect.Height, 2)
            };

        private static bool HasVisibleCellContent(DataGridCell cell)
            => cell.Visibility == Visibility.Visible
                && cell.ActualWidth > 0
                && cell.ActualHeight > 0
                && FindVisualChildren<FrameworkElement>(cell).Any(element =>
                    element.Visibility == Visibility.Visible
                    && element.ActualWidth > 0
                    && element.ActualHeight > 0);

        private static bool HasVisibleCellText(DataGridCell cell)
            => FindVisualChildren<TextBlock>(cell)
                .Any(text => text.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(text.Text));

        private static string GetReplayStableId(object? item)
        {
            if (item == null)
                return "none";
            foreach (var propertyName in new[] { "MediaId", "TaskId", "EntryId", "Id" })
            {
                var property = item.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (property == null)
                    continue;
                var value = property.GetValue(item);
                if (value != null)
                    return value.ToString() ?? "none";
            }
            return "unknown";
        }

        private static ScrollViewer? FindGridScroller(DataGrid grid)
            => FindVisualChildren<ScrollViewer>(grid)
                .OrderByDescending(viewer => FindDescendant<DataGridRowsPresenter>(viewer) != null)
                .ThenByDescending(viewer => viewer.ViewportHeight)
                .ThenByDescending(viewer => viewer.ViewportWidth)
                .FirstOrDefault();

        private static bool TrySetVerticalScrollBarValue(ScrollViewer viewer, double value)
        {
            var scrollBar = FindVisualChildren<ScrollBar>(viewer)
                .FirstOrDefault(bar => bar.Orientation == Orientation.Vertical
                    && bar.Visibility == Visibility.Visible
                    && bar.ActualHeight > 0);
            if (scrollBar == null)
                return false;

            var peer = UIElementAutomationPeer.CreatePeerForElement(scrollBar);
            var provider = peer?.GetPattern(PatternInterface.RangeValue) as IRangeValueProvider;
            if (provider == null || provider.IsReadOnly)
                return false;

            try
            {
                provider.SetValue(Math.Max(provider.Minimum, Math.Min(provider.Maximum, value)));
                return true;
            }
            catch (Exception ex)
            {
                // FusionX/WPF can expose a RangeValue provider before its Track is
                // fully connected. Do not abort the whole replay; retain the direct
                // ScrollViewer samples and report this automation path as unavailable.
                Logger.Debug(ex, "Real host audit ScrollBar RangeValue replay unavailable.");
                return false;
            }
        }

        private static void RestoreGridSelection(DataGrid grid, object? selectedItem, IReadOnlyList<object> selectedItems)
        {
            if (grid.SelectionMode == DataGridSelectionMode.Extended)
            {
                grid.SelectedItems.Clear();
                foreach (var item in selectedItems)
                {
                    if (grid.Items.Contains(item))
                        grid.SelectedItems.Add(item);
                }
            }
            grid.SelectedItem = selectedItem;
        }

        private static Rect GetRect(FrameworkElement element, Visual ancestor)
        {
            try
            {
                return element.TransformToAncestor(ancestor).TransformBounds(
                    new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
            catch
            {
                return Rect.Empty;
            }
        }

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T match)
                    return match;
                var nested = FindDescendant<T>(child);
                if (nested != null)
                    return nested;
            }
            return null;
        }

        private static void SaveViewport(
            FrameworkElement root,
            string path,
            string outputRoot,
            string route,
            string workspace,
            string tab,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest)
        {
            var scale = GetRenderScale(root);
            UiDiagnosticsExporters.SavePng(root, path, scale);
            if (Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out _)
                && string.Equals(workspace, WorkspaceKind.Saves.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                HistoryFirstScreenProbe.Write(root, Path.ChangeExtension(path, ".history.json"), metadata.CaptureOrigin, scale, route, metadata.CommitSha);
            }

            CheckChildLayoutOverflow(root, outputRoot, route, workspace);
            var expected = UiDiagnosticsExporters.ExpectedBitmapSize(root, scale);
            var actual = UiDiagnosticsExporters.ReadPngSize(path);
            var validated = actual.HasValue
                && Math.Abs(actual.Value.Width - expected.Width) <= 2
                && Math.Abs(actual.Value.Height - expected.Height) <= 2
                && IsBoundsWithinViewport(
                    new Rect(0, 0, root.ActualWidth, root.ActualHeight),
                    expected.Width / scale,
                    expected.Height / scale,
                    2d);
            if (!validated)
            {
                WriteGate(
                    "CAPTURE_VIEWPORT_CLIPPED",
                    $"Expected {expected.Width}x{expected.Height}, actual {actual?.Width}x{actual?.Height} for {path}.",
                    outputRoot);
            }
            manifest.Add(new CaptureManifestEntry
            {
                File = RelativeTo(path, outputRoot),
                Scope = metadata.Mode.IndexOf("settings", StringComparison.OrdinalIgnoreCase) >= 0 ? "Settings" : "Dashboard",
                CaptureType = "Viewport",
                Origin = metadata.CaptureOrigin,
                Route = route,
                Workspace = workspace,
                Tab = tab,
                DashboardWidthDip = Math.Round(root.ActualWidth, 2),
                DashboardHeightDip = Math.Round(root.ActualHeight, 2),
                DpiScaleX = Math.Round(metadata.DpiScaleX, 2),
                DpiScaleY = Math.Round(metadata.DpiScaleY, 2),
                RenderScale = scale,
                OutputWidthPx = actual?.Width ?? 0,
                OutputHeightPx = actual?.Height ?? 0,
                CompletenessValidated = validated
            });
        }

        private static void CaptureScrollSurfaces(
            FrameworkElement root,
            string outDir,
            string outputRoot,
            string route,
            string workspace,
            string tab,
            string origin,
            List<CaptureManifestEntry> manifest,
            string scope)
        {
            var scrollers = FindMeaningfulScrollSurfaces(root);
            var index = 0;
            foreach (var scroller in scrollers)
            {
                var name = string.IsNullOrWhiteSpace(scroller.Name) ? "scroller-" + index : scroller.Name;
                index++;
                var file = $"{SafeFileName(route)}__{SafeFileName(name)}.png";
                var path = Path.Combine(outDir, file);
                var status = DecideScrollSurfaceStatus(scroller, out var reason);
                var segments = scroller.ViewportHeight > 0
                    ? (int)Math.Ceiling(scroller.ExtentHeight / scroller.ViewportHeight)
                    : 1;
                var entry = new CaptureManifestEntry
                {
                    File = RelativeTo(path, outputRoot),
                    Scope = scope,
                    CaptureType = "ScrollSurfaceFull",
                    Origin = origin,
                    Route = route,
                    Workspace = workspace,
                    Tab = tab,
                    ScrollerName = name,
                    ViewportHeight = Math.Round(scroller.ViewportHeight, 2),
                    ExtentHeight = Math.Round(scroller.ExtentHeight, 2),
                    SegmentCount = segments,
                    CompletenessValidated = false
                };
                if (status == ScrollSurfaceStatus.CapturedAndValidated)
                {
                    try
                    {
                        UiDiagnosticsExporters.SaveScrollViewerFull(scroller, path);
                        var size = UiDiagnosticsExporters.ReadPngSize(path);
                        // The stitch renderer outputs 1.0x for the slice path and up to 1.5x
                        // for the direct content fast path. Accept both while still proving
                        // the page was captured to its full extent.
                        var expectedMin = (int)Math.Ceiling(scroller.ExtentHeight * 0.95);
                        var expectedMax = (int)Math.Ceiling(scroller.ExtentHeight * 1.55);
                        var heightOk = size.HasValue
                            && size.Value.Height >= (int)Math.Ceiling(scroller.ViewportHeight)
                            && size.Value.Height >= expectedMin
                            && size.Value.Height <= expectedMax;
                        entry.OutputWidthPx = size?.Width ?? 0;
                        entry.OutputHeightPx = size?.Height ?? 0;
                        entry.CompletenessValidated = heightOk;
                        entry.CaptureStatus = heightOk ? "CapturedAndValidated" : "CapturedUnvalidated";
                        entry.Reason = heightOk ? null : "Output height does not match scroll extent.";
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug(ex, "Real host audit scroll surface capture failed: " + file);
                        entry.CaptureStatus = "Failed";
                        entry.Reason = ex.Message;
                    }
                }
                else
                {
                    entry.CaptureStatus = status.ToString();
                    entry.Reason = reason;
                }
                manifest.Add(entry);
            }
        }

        internal static ScrollSurfaceStatus DecideScrollSurfaceStatus(ScrollViewer scroller, out string reason)
        {
            reason = string.Empty;
            if (IsVirtualizedDataGridScroller(scroller))
            {
                reason = "Virtualized DataGrid with logical item scrolling; use viewport and scroll-regression evidence instead of a pixel stitch.";
                return ScrollSurfaceStatus.SkippedVirtualized;
            }
            var segments = scroller.ViewportHeight > 0
                ? (int)Math.Ceiling(scroller.ExtentHeight / scroller.ViewportHeight)
                : 1;
            if (segments > 60)
            {
                reason = "Scroll surface requires more than 60 stitch segments.";
                return ScrollSurfaceStatus.SkippedTooLarge;
            }
            return ScrollSurfaceStatus.CapturedAndValidated;
        }

        internal static bool IsVirtualizedDataGridScroller(ScrollViewer scroller)
        {
            if (string.Equals(scroller.Name, "DG_ScrollViewer", StringComparison.OrdinalIgnoreCase))
                return true;
            var parent = VisualTreeHelper.GetParent(scroller);
            while (parent != null)
            {
                if (parent is DataGrid)
                    return true;
                parent = VisualTreeHelper.GetParent(parent);
            }
            return false;
        }

        internal static bool IsGenuinelyEmbeddedDashboard(DashboardView dashboard)
        {
            if (!dashboard.IsLoaded || PresentationSource.FromVisual(dashboard) == null)
                return false;
            var window = Window.GetWindow(dashboard);
            return window != null && !ReferenceEquals(window, auditDashboardWindow);
        }

        internal static bool IsAuditFallbackWindow(Window? window, Window? auditWindow)
        {
            return window != null && auditWindow != null && ReferenceEquals(window, auditWindow);
        }

        private static string ResolveCommitSha()
        {
            var env = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT");
            if (!string.IsNullOrWhiteSpace(env))
                return env.Trim();
            try
            {
                var informational = typeof(DashboardView).Assembly
                    .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
                    .FirstOrDefault();
                if (informational != null && !string.IsNullOrWhiteSpace(informational.InformationalVersion))
                    return informational.InformationalVersion;
            }
            catch
            {
                // Fall through to unknown.
            }
            return "unknown";
        }

        internal static List<ScrollViewer> FindMeaningfulScrollSurfaces(FrameworkElement root)
        {
            return FindVisualChildren<ScrollViewer>(root)
                .Where(scroller =>
                    scroller.Visibility == Visibility.Visible
                    && scroller.ActualWidth >= 60
                    && scroller.ActualHeight >= 60
                    && (scroller.ScrollableHeight > 8 || scroller.ScrollableWidth > 8))
                .Where(scroller => !string.Equals(scroller.Name, "DG_ScrollViewer", StringComparison.OrdinalIgnoreCase))
                .Where(scroller => !string.Equals(scroller.Name, "PART_ContentHost", StringComparison.OrdinalIgnoreCase))
                .Where(scroller => !IsInternalTemplateScroller(scroller))
                .Distinct()
                .ToList();
        }

        internal static bool IsInternalTemplateScroller(ScrollViewer scroller)
        {
            if (string.Equals(scroller.Name, "DG_ScrollViewer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(scroller.Name, "PART_ContentHost", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            var parent = VisualTreeHelper.GetParent(scroller);
            while (parent != null)
            {
                if (parent is TextBox || parent is ComboBox)
                    return true;
                parent = VisualTreeHelper.GetParent(parent);
            }
            return false;
        }

        internal static bool IsBoundsWithinViewport(Rect bounds, double viewportWidth, double viewportHeight, double tolerance)
        {
            return bounds.Left >= -tolerance
                && bounds.Top >= -tolerance
                && bounds.Right <= viewportWidth + tolerance
                && bounds.Bottom <= viewportHeight + tolerance;
        }

        private static string RelativeTo(string path, string root)
        {
            var full = Path.GetFullPath(path);
            var baseDir = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase)
                ? full.Substring(baseDir.Length)
                : full;
        }

        internal static int CountBlockingGateFiles(string outputRoot)
        {
            var gatesDirectory = Path.Combine(outputRoot, "gates");
            if (!Directory.Exists(gatesDirectory))
                return 0;

            // overflow-classification.json is an always-written diagnostic report. It
            // describes the scan and is not itself a blocking gate produced by WriteGate.
            return Directory.GetFiles(gatesDirectory, "*.json")
                .Count(path => !string.Equals(
                    Path.GetFileName(path),
                    "overflow-classification.json",
                    StringComparison.OrdinalIgnoreCase));
        }

        private static void WriteGate(string code, string message, string outputRoot)
        {
            try
            {
                var dir = Path.Combine(outputRoot, "gates");
                Directory.CreateDirectory(dir);
                UiDiagnosticsExporters.WriteJson(
                    new Dictionary<string, string> { ["Code"] = code, ["Message"] = message },
                    Path.Combine(dir, code + ".json"));
                Logger.Error(code + ": " + message);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not write audit gate " + code);
            }
        }

        internal static void CheckChildLayoutOverflow(
            FrameworkElement root, string outputRoot, string? route = null, string? workspace = null)
        {
            try
            {
                var rootWidth = root.ActualWidth;
                var rootHeight = root.ActualHeight;
                if (rootWidth <= 0 || rootHeight <= 0)
                    return;
                var real = new List<string>();
                var realSources = new List<string>();
                var scrollable = new List<string>();
                var decorative = new List<string>();
                var falsePositive = new List<string>();
                foreach (var child in FindVisualChildren<FrameworkElement>(root))
                {
                    if (string.IsNullOrWhiteSpace(child.Name)
                        || child.Visibility != Visibility.Visible
                        || child.ActualWidth <= 0
                        || child.ActualHeight <= 0)
                    {
                        continue;
                    }
                    // Visual-to-ancestor transforms already return root-local DIPs, like ActualWidth/Height.
                    var bounds = child.TransformToAncestor(root).TransformBounds(
                        new Rect(0, 0, child.ActualWidth, child.ActualHeight));
                    if (!(bounds.Right > rootWidth + 2d || bounds.Bottom > rootHeight + 2d
                        || bounds.Left < -2d || bounds.Top < -2d))
                    {
                        continue;
                    }
                    var detail = $"{child.Name}: {bounds.Left:0},{bounds.Top:0}-{bounds.Right:0},{bounds.Bottom:0} (root {rootWidth:0}x{rootHeight:0})";
                    var hiddenAncestor = FindExplicitlyHiddenLayoutAncestor(child);
                    if (hiddenAncestor != null)
                    {
                        if (falsePositive.Count < 8)
                            falsePositive.Add($"{detail} [reason=hidden-ancestor; route={LayoutDiagnosticToken(route)}; "
                                + $"workspace={LayoutDiagnosticToken(workspace)}; hiddenBy={LayoutElementIdentity(hiddenAncestor)}; "
                                + $"ancestorVisibility={hiddenAncestor.Visibility}/{hiddenAncestor.IsVisible}; "
                                + $"{DescribeFixedOverflowSource(child, root)}]");
                        continue;
                    }
                    var classification = ClassifyOverflow(child);
                    switch (classification)
                    {
                        case OverflowClassification.RealFixedLayoutOverflow:
                            real.Add(detail);
                            if (realSources.Count < 4)
                                realSources.Add(DescribeFixedOverflowSource(child, root));
                            break;
                        case OverflowClassification.IntentionalScrollableOverflow:
                            scrollable.Add(detail);
                            break;
                        case OverflowClassification.DecorativeOverflow:
                            decorative.Add(detail);
                            break;
                        default:
                            falsePositive.Add(detail);
                            break;
                    }
                }
                if (real.Count > 0)
                {
                    WriteGate(
                        "CHILD_LAYOUT_OVERFLOW",
                        "Fixed layout children exceed Dashboard bounds: " + string.Join("; ", real.Take(8))
                            + $" [route={LayoutDiagnosticToken(route)}; workspace={LayoutDiagnosticToken(workspace)}; "
                            + string.Join(" | ", realSources) + "]",
                        outputRoot);
                }
                else
                {
                    // A single audit output folder is reused across the responsive
                    // matrix. Do not leave a gate from an earlier, narrower pass in the
                    // final evidence after a later pass has validated the layout.
                    var staleGate = Path.Combine(outputRoot, "gates", "CHILD_LAYOUT_OVERFLOW.json");
                    if (File.Exists(staleGate))
                    {
                        File.Delete(staleGate);
                    }
                }
                UiDiagnosticsExporters.WriteJson(
                    new Dictionary<string, object>
                    {
                        ["RealFixedLayoutOverflow"] = real,
                        ["IntentionalScrollableOverflow"] = scrollable,
                        ["DecorativeOverflow"] = decorative,
                        ["AuditFalsePositive"] = falsePositive
                    },
                    Path.Combine(outputRoot, "gates", "overflow-classification.json"));
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Real host audit child layout overflow check failed.");
            }
        }

        internal static UIElement? FindExplicitlyHiddenLayoutAncestor(FrameworkElement child)
        {
            // IsVisible also reflects attachment to a presentation source. An arranged,
            // detached rendering harness must still audit visible declarations just like
            // the hosted tree. Only an explicitly non-visible visual ancestor excludes it.
            for (var node = VisualTreeHelper.GetParent(child); node != null; node = VisualTreeHelper.GetParent(node))
                if (node is UIElement ancestor && ancestor.Visibility != Visibility.Visible)
                    return ancestor;
            return null;
        }

        private static string DescribeFixedOverflowSource(FrameworkElement child, FrameworkElement root)
        {
            // Use code identities only: no bindings, event arguments, content,
            // automation names, tooltips, paths or model values.
            var ancestors = new List<string>();
            Control? owner = child.TemplatedParent as Control;
            for (var node = VisualTreeHelper.GetParent(child); node != null && ancestors.Count < 6;
                 node = VisualTreeHelper.GetParent(node))
            {
                if (owner == null && node is Control control)
                    owner = control;
                ancestors.Add(LayoutElementIdentity(node));
                if (ReferenceEquals(node, root))
                    break;
            }

            return $"{LayoutElementIdentity(child)}: owner={LayoutElementIdentity(owner)}, "
                + $"templateOwner={LayoutElementIdentity(child.TemplatedParent)}, "
                + $"childVisibility={child.Visibility}/{child.IsVisible}, ownerVisibility={owner?.Visibility}/{owner?.IsVisible}, "
                + $"ancestors={string.Join(">", ancestors)}";
        }

        private static string LayoutElementIdentity(DependencyObject? element)
        {
            if (element == null)
                return "unspecified";
            var type = LayoutDiagnosticToken(element.GetType().Name);
            var name = (element as FrameworkElement)?.Name;
            return string.IsNullOrEmpty(name) ? type : type + "#" + LayoutDiagnosticToken(name);
        }

        private static string LayoutDiagnosticToken(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return "unspecified";
            return new string(value.Take(64).Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_').ToArray());
        }

        internal static OverflowClassification ClassifyOverflow(FrameworkElement element)
        {
            if (IsInsideScrollableContent(element))
                return OverflowClassification.IntentionalScrollableOverflow;
            if (IsDecorativeOverflow(element))
                return OverflowClassification.DecorativeOverflow;
            return OverflowClassification.RealFixedLayoutOverflow;
        }

        internal static bool IsInsideScrollableContent(DependencyObject element)
        {
            var current = VisualTreeHelper.GetParent(element);
            while (current != null)
            {
                if (current is ScrollViewer
                    || current is ScrollContentPresenter
                    || current is ItemsPresenter
                    || current is System.Windows.Controls.Primitives.DataGridCellsPresenter
                    || current is DataGrid)
                {
                    return true;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        internal static bool IsDecorativeOverflow(FrameworkElement element)
        {
            if (element.Effect is System.Windows.Media.Effects.DropShadowEffect
                || element.Effect is System.Windows.Media.Effects.BlurEffect)
            {
                return true;
            }
            if (element.IsHitTestVisible == false)
                return true;
            return string.Equals(element.Name, "AmbientGlowLayer", StringComparison.OrdinalIgnoreCase);
        }

        internal enum OverflowClassification
        {
            RealFixedLayoutOverflow,
            IntentionalScrollableOverflow,
            DecorativeOverflow,
            AuditFalsePositive
        }

        private static AuditCaptureSession GetOrCreateSession(string root)
        {
            lock (StateLock)
            {
                if (!Sessions.TryGetValue(root, out var session))
                {
                    session = new AuditCaptureSession();
                    Sessions[root] = session;
                }
                return session;
            }
        }

        private static AuditCaptureSession ResetSession(string root)
        {
            lock (StateLock)
            {
                var session = new AuditCaptureSession();
                Sessions[root] = session;
                return session;
            }
        }

        private static void ScheduleFinalize(string outputRoot, AuditCaptureSession session)
        {
            System.Threading.Tasks.Task.Run(async () =>
            {
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(150));
                FinalizeSession(outputRoot, session);
            });
        }

        private static void FinalizeSession(string outputRoot, AuditCaptureSession session)
        {
            lock (session.Sync)
            {
                if (session.Finalized)
                    return;
                session.Finalized = true;
            }
            try
            {
                var highGates = 0;
                if (!session.EmbeddedDashboardCaptured)
                {
                    WriteGate(
                        "REAL_EMBEDDED_DASHBOARD_NOT_CAPTURED",
                        "The real Playnite-hosted Dashboard was not captured; Controlled Host evidence is not production visual truth.",
                        outputRoot);
                    highGates++;
                }
                if (string.IsNullOrWhiteSpace(session.CommitSha) || session.CommitSha == "unknown")
                {
                    WriteGate(
                        "AUDIT_SOURCE_REVISION_MISSING",
                        "GSC_UI_AUDIT_COMMIT was not set and no assembly informational version was available.",
                        outputRoot);
                    highGates++;
                }
                var gateFiles = CountBlockingGateFiles(outputRoot);
                Directory.CreateDirectory(Path.Combine(outputRoot, "embedded-current", "dashboard"));
                Directory.CreateDirectory(Path.Combine(outputRoot, "controlled"));
                if (session.EmbeddedDashboard.Count > 0)
                {
                    UiDiagnosticsExporters.WriteJson(
                        session.EmbeddedDashboard,
                        Path.Combine(outputRoot, "embedded-current", "dashboard", "capture-manifest.json"));
                }
                if (session.ControlledDashboard.Count > 0)
                {
                    UiDiagnosticsExporters.WriteJson(
                        session.ControlledDashboard,
                        Path.Combine(outputRoot, "controlled", "capture-manifest.json"));
                }
                UiDiagnosticsExporters.WriteJson(
                    session.Settings,
                    Path.Combine(outputRoot, "settings", "capture-manifest.json"));
                var aggregate = new List<CaptureManifestEntry>();
                aggregate.AddRange(session.EmbeddedDashboard);
                aggregate.AddRange(session.ControlledDashboard);
                aggregate.AddRange(session.Settings);
                UiDiagnosticsExporters.WriteJson(aggregate, Path.Combine(outputRoot, "capture-manifest.json"));
                UiDiagnosticsExporters.WriteJson(
                    new Dictionary<string, object>
                    {
                        ["CommitSha"] = session.CommitSha,
                        ["EmbeddedDashboardCaptured"] = session.EmbeddedDashboardCaptured,
                        ["EmbeddedSettingsCaptured"] = session.EmbeddedSettingsCaptured,
                        ["ControlledDashboardCaptured"] = session.ControlledDashboardCaptured,
                        ["ProductionVisualSourceOfTruthAvailable"] = session.EmbeddedDashboardCaptured,
                        ["EmbeddedDashboardOrigin"] = session.EmbeddedDashboardCaptured ? "EmbeddedPlaynite" : "None",
                        ["EmbeddedSettingsOrigin"] = session.EmbeddedSettingsCaptured ? "EmbeddedPlaynite" : "None",
                        ["HighGateCount"] = highGates + gateFiles
                    },
                    Path.Combine(outputRoot, "summary.json"));
                CreateZip(outputRoot);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Real host audit finalize failed.");
            }
        }

        private static void RequestSettingsCapture(DashboardView dashboard)
        {
            var outputRoot = ResolveRequestedOutput();
            dashboard.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    dashboard.PluginForAudit.PlayniteApi.MainView.OpenPluginSettings(dashboard.PluginForAudit.Id);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Failed to open GameSaveCenter settings for the real host audit.");
                }
            }));
            _ = FireAndForgetSettingsFallback(outputRoot, dashboard.Dispatcher, dashboard.PluginForAudit.Settings);
        }

        private static async System.Threading.Tasks.Task FireAndForgetSettingsFallback(
            string? outputRoot,
            Dispatcher uiDispatcher,
            GameSaveCenterSettings pluginSettings)
        {
            await System.Threading.Tasks.Task.Delay(8000);
            if (string.IsNullOrWhiteSpace(outputRoot))
                return;
            lock (StateLock)
            {
                if (settingsCaptureStarted)
                    return;
            }
            EnsureSettingsCaptured(outputRoot!, uiDispatcher, pluginSettings);
        }

        private static void CaptureSettings(GameSaveCenterSettingsView settingsView, string outputRoot, AuditCaptureSession session)
        {
            Directory.CreateDirectory(outputRoot);
            Logger.Info("Real host settings capture started: " + outputRoot);
            var settingsEmbedded = auditSettingsWindow == null;
            if (settingsEmbedded)
                session.EmbeddedSettingsCaptured = true;
            else
                session.ControlledSettingsCaptured = true;
            var maximized = ComputeAuditWindowBounds(settingsView);
            var sizes = new[]
            {
                new AuditWindowSize("maximized", maximized.Width, maximized.Height),
                new AuditWindowSize("1600x1000", Math.Min(1600d, maximized.Width), Math.Min(1000d, maximized.Height)),
                new AuditWindowSize("1366x768", Math.Min(1366d, maximized.Width), Math.Min(768d, maximized.Height)),
                new AuditWindowSize("1280x720", Math.Min(1280d, maximized.Width), Math.Min(720d, maximized.Height)),
                new AuditWindowSize("1024x768", Math.Min(1024d, maximized.Width), Math.Min(768d, maximized.Height))
            };

            var themes = settingsEmbedded
                ? new[] { (settingsView.DataContext as GameSaveCenterSettings)?.ThemeMode ?? GameSaveCenterThemeMode.FollowPlaynite }
                : new[] { GameSaveCenterThemeMode.Light, GameSaveCenterThemeMode.Dark };
            foreach (var size in settingsEmbedded ? new[] { sizes[0] } : sizes)
            {
                foreach (var theme in themes)
                {
                    CaptureSettingsAtSize(settingsView, outputRoot, size, theme, session.Settings);
                }
            }

            FinalizeSession(Path.GetDirectoryName(outputRoot) ?? outputRoot, session);
            Logger.Info("Real host settings capture finished: " + outputRoot);
            CloseAuditWindow(auditSettingsWindow);
            TryDeleteSentinel();
        }

        private static void CaptureSettingsAtSize(
            GameSaveCenterSettingsView settingsView,
            string outputRoot,
            AuditWindowSize size,
            GameSaveCenterThemeMode theme,
            List<CaptureManifestEntry> manifest)
        {
            var window = auditSettingsWindow;
            var controlled = window != null;
            if (window != null)
            {
                // Borderless controlled host: profile is the client size.
                window.Width = size.Width;
                window.Height = size.Height;
                window.Left = 0;
                window.Top = 0;
            }
            if (controlled)
            {
                settingsView.ClearValue(FrameworkElement.WidthProperty);
                settingsView.ClearValue(FrameworkElement.HeightProperty);
                settingsView.HorizontalAlignment = HorizontalAlignment.Stretch;
                settingsView.VerticalAlignment = VerticalAlignment.Stretch;
                settingsView.ApplyThemeForAudit(theme);
            }
            settingsView.UpdateLayout();
            settingsView.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

            var themeKey = theme.ToString().ToLowerInvariant();
            var dpi = VisualTreeHelper.GetDpi(settingsView);
            var metadata = new UiHostMetadata
            {
                Mode = controlled ? "controlled-host-settings" : "embedded-current-settings",
                CaptureOrigin = controlled ? "DedicatedAuditWindow" : "EmbeddedPlaynite",
                DashboardWasAlreadyHostedByPlaynite = !controlled,
                DedicatedAuditWindowUsed = controlled,
                ProfileSizeApplied = controlled,
                ThemeOverrideApplied = controlled,
                CommitSha = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT") ?? "unknown",
                PluginVersion = typeof(GameSaveCenterSettingsView).Assembly.GetName().Version?.ToString() ?? "unknown",
                PlayniteSdkVersion = typeof(global::Playnite.SDK.IPlayniteAPI).Assembly.GetName().Version?.ToString() ?? "unknown",
                PlayniteDesktopVersion = GetPlayniteDesktopVersion(),
                WindowsVersion = Environment.OSVersion.VersionString,
                DpiScaleX = Math.Round(dpi.DpiScaleX, 2),
                DpiScaleY = Math.Round(dpi.DpiScaleY, 2),
                PixelsPerDip = Math.Round(dpi.PixelsPerDip, 2),
                DashboardWidth = Math.Round(settingsView.ActualWidth, 2),
                DashboardHeight = Math.Round(settingsView.ActualHeight, 2),
                ThemeMode = theme.ToString(),
                HighContrast = SystemParameters.HighContrast
            };

            var sizeOk = !controlled
                || (Math.Abs(settingsView.ActualWidth - size.Width) <= 2d
                    && Math.Abs(settingsView.ActualHeight - size.Height) <= 2d);
            if (!sizeOk)
            {
                WriteGate(
                    "CAPTURE_PROFILE_SIZE_MISMATCH",
                    $"Settings profile {size.Key} requested {size.Width:0}x{size.Height:0}, actual {settingsView.ActualWidth:0}x{settingsView.ActualHeight:0}.",
                    outputRoot);
            }

            UiDiagnosticsExporters.WriteJson(metadata, Path.Combine(outputRoot, "metadata-" + size.Key + "-" + themeKey + ".json"));
            UiDiagnosticsExporters.WriteJson(
                UiDiagnosticsExporters.BuildResourceSnapshot(settingsView.Resources, "SettingsView"),
                Path.Combine(outputRoot, "resource-snapshot-" + size.Key + "-" + themeKey + ".json"));
            UiDiagnosticsExporters.WriteJson(
                UiDiagnosticsExporters.BuildStyleFingerprints(settingsView),
                Path.Combine(outputRoot, "style-fingerprints-" + size.Key + "-" + themeKey + ".json"));
            UiDiagnosticsExporters.WriteJson(
                UiDiagnosticsExporters.BuildVisualTree(settingsView),
                Path.Combine(outputRoot, "visual-tree-" + size.Key + "-" + themeKey + ".json"));

            var baseDir = controlled
                ? Path.Combine(outputRoot, "controlled", size.Key, themeKey)
                : Path.Combine(outputRoot, "embedded-current");
            var viewportDir = Path.Combine(baseDir, "viewport");
            var scrollDir = Path.Combine(baseDir, "scroll-surfaces");
            var windowDir = Path.Combine(baseDir, "window");
            Directory.CreateDirectory(viewportDir);
            Directory.CreateDirectory(scrollDir);
            Directory.CreateDirectory(windowDir);
            SaveViewport(settingsView, Path.Combine(viewportDir, "settings.png"), outputRoot, "settings", "Settings", string.Empty, metadata, manifest);
            if (window != null)
            {
                UiDiagnosticsExporters.SavePng(
                    window,
                    Path.Combine(windowDir, "controlled-window-settings.png"),
                    GetRenderScale(window));
            }
            CaptureSettingsTabs(settingsView, baseDir, outputRoot, size.Key, themeKey, metadata, manifest);
        }

        private static void CaptureSettingsTabs(
            GameSaveCenterSettingsView settingsView,
            string baseDir,
            string outputRoot,
            string sizeKey,
            string themeKey,
            UiHostMetadata metadata,
            List<CaptureManifestEntry> manifest)
        {
            var tabControls = FindVisualChildren<TabControl>(settingsView).ToList();
            var viewportDir = Path.Combine(baseDir, "viewport");
            var scrollDir = Path.Combine(baseDir, "scroll-surfaces");
            var captured = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tabControl in tabControls)
            {
                for (var index = 0; index < tabControl.Items.Count; index++)
                {
                    if (!(tabControl.Items[index] is TabItem tab) || tab.Visibility != Visibility.Visible)
                        continue;
                    tabControl.SelectedItem = tab;
                    settingsView.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                    var raw = ResolveTabHeaderName(tab, index);
                    var safe = SafeFileName(raw);
                    var dedupeKey = sizeKey + "|" + themeKey + "|" + index + "|" + safe;
                    if (!captured.Add(dedupeKey))
                        continue;
                    SaveViewport(
                        settingsView,
                        Path.Combine(viewportDir, $"settings-{index}-{safe}.png"),
                        outputRoot,
                        "settings-" + safe,
                        "Settings",
                        safe,
                        metadata,
                        manifest);
                    CaptureScrollSurfaces(settingsView, scrollDir, outputRoot, "settings-" + safe, "Settings", safe, metadata.CaptureOrigin, manifest, "Settings");
                }
            }
        }

        private static string ResolveTabHeaderName(TabItem tab, int index)
        {
            var header = tab.Header as DependencyObject;
            if (header != null)
            {
                var labels = FindVisualChildren<TextBlock>(header)
                    .Select(block => block.Text?.Trim())
                    .Where(text => !string.IsNullOrWhiteSpace(text))
                    .ToList();
                if (labels.Count > 0)
                    return labels[labels.Count - 1]!;
            }
            var direct = tab.Header?.ToString();
            if (!string.IsNullOrWhiteSpace(direct)
                && !direct!.Equals("System.Windows.Controls.Grid", StringComparison.Ordinal))
            {
                return direct!;
            }
            return "tab-" + index;
        }

        internal static string SafeFileName(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(value.Length);
            var lastDash = false;
            foreach (var ch in value)
            {
                if (invalid.Contains(ch))
                {
                    if (!lastDash && builder.Length > 0)
                    {
                        builder.Append('-');
                        lastDash = true;
                    }
                }
                else
                {
                    builder.Append(ch);
                    lastDash = false;
                }
            }
            var result = builder.ToString().ToLowerInvariant().Trim().Trim('-', '.', ' ');
            return result.Length > 0 ? result : "item";
        }

        private static List<UiResourceRecord> BuildResourceSnapshot(DashboardView dashboard)
        {
            var records = UiDiagnosticsExporters.BuildResourceSnapshot(dashboard.Resources, "DashboardView");
            if (Application.Current?.Resources != null)
                records.AddRange(UiDiagnosticsExporters.BuildResourceSnapshot(Application.Current.Resources, "Application"));
            return records;
        }

        private static async System.Threading.Tasks.Task WaitForRenderAsync(Dispatcher dispatcher)
        {
            await dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            await dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            // DashboardView applies its final responsive constraints at ApplicationIdle,
            // after Grid row/column changes have been arranged. Capture only after that
            // pass so the audit does not report a transient pre-convergence DesiredSize.
            await dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await System.Threading.Tasks.Task.Delay(90);
        }

        private static async System.Threading.Tasks.Task WaitForSettingsEntranceAsync(
            GameSaveCenterSettingsView settingsView)
        {
            await WaitForRenderAsync(settingsView.Dispatcher);
            var duration = GscMotion.GetDuration(
                settingsView,
                GscMotion.MotionDurationKind.Slow);
            await System.Threading.Tasks.Task.Delay(duration + TimeSpan.FromMilliseconds(90));
            await WaitForRenderAsync(settingsView.Dispatcher);
        }

        private static Rect ComputeAuditWindowBounds(FrameworkElement reference)
        {
            // Playnite is DPI-unaware in this host, so SystemParameters.WorkArea is already
            // the correct logical work area (e.g. 1707x912 DIP for a 2560x1440 display).
            var workArea = SystemParameters.WorkArea;
            return new Rect(
                workArea.Left,
                workArea.Top,
                Math.Max(640, workArea.Width),
                Math.Max(480, workArea.Height));
        }

        private static double GetRenderScale(FrameworkElement reference)
        {
            var dpi = VisualTreeHelper.GetDpi(reference);
            var scale = Math.Max(dpi.DpiScaleX, dpi.DpiScaleY);
            return scale > 0 ? Math.Min(1.5d, scale) : 1d;
        }

        private static void CreateZip(string outputRoot)
        {
            var parent = Path.GetDirectoryName(outputRoot.TrimEnd(Path.DirectorySeparatorChar)) ?? outputRoot;
            try
            {
                var zipPath = Path.Combine(parent, "GameSaveCenter-ui-host-audit.zip");
                if (File.Exists(zipPath))
                    File.Delete(zipPath);
                ZipFile.CreateFromDirectory(outputRoot, zipPath, CompressionLevel.Optimal, false);
            }
            catch (Exception ex)
            {
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var unique = Path.Combine(parent, $"GameSaveCenter-ui-host-audit-{stamp}.zip");
                ZipFile.CreateFromDirectory(outputRoot, unique, CompressionLevel.Optimal, false);
                Logger.Warn(ex, "Real host audit wrote a unique archive because the default archive was locked: " + unique);
            }
        }

        private static void TryDeleteSentinel()
        {
            try
            {
                var sentinel = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GameSaveCenter",
                    "real-host-audit.request");
                if (File.Exists(sentinel))
                    File.Delete(sentinel);
            }
            catch
            {
                // Sentinel cleanup is best-effort; the env-var path does not rely on it.
            }
        }

        private static void CloseAuditWindow(Window? window)
        {
            if (window == null)
                return;
            try
            {
                window.Dispatcher.Invoke(() =>
                {
                    if (window.IsLoaded)
                        window.Close();
                });
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Real host audit could not close a dedicated audit window.");
            }
        }

        private static void TryWriteError(string outputRoot, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(outputRoot);
                File.WriteAllText(Path.Combine(outputRoot, "error.log"), ex.ToString());
            }
            catch
            {
                // No further fallback is useful for a diagnostics-only service.
            }
        }

        private static string GetPlayniteDesktopVersion()
        {
            try
            {
                using var currentProcess = Process.GetCurrentProcess();
                var processPath = currentProcess.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
                {
                    var info = FileVersionInfo.GetVersionInfo(processPath);
                    if (!string.IsNullOrWhiteSpace(info.FileVersion) && info.FileVersion != "1.0.0.0")
                        return info.FileVersion;
                    if (!string.IsNullOrWhiteSpace(info.ProductVersion) && info.ProductVersion != "1.0.0.0")
                        return info.ProductVersion;
                }
                var version = currentProcess.MainModule?.FileVersionInfo;
                if (version == null)
                    return "unknown";
                return !string.IsNullOrWhiteSpace(version.FileVersion) && version.FileVersion != "1.0.0.0"
                    ? version.FileVersion
                    : !string.IsNullOrWhiteSpace(version.ProductVersion) && version.ProductVersion != "1.0.0.0"
                        ? version.ProductVersion
                        : "unknown";
            }
            catch
            {
                return "unknown";
            }
        }

        private static List<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            var results = new List<T>();
            var count = VisualTreeHelper.GetChildrenCount(parent);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                    results.Add(match);
                results.AddRange(FindVisualChildren<T>(child));
            }
            return results;
        }

        private static readonly WorkspaceKind[] WorkspaceKinds =
        {
            WorkspaceKind.Overview,
            WorkspaceKind.Saves,
            WorkspaceKind.Trainers,
            WorkspaceKind.Media,
            WorkspaceKind.Tasks,
            WorkspaceKind.Notifications,
            WorkspaceKind.Maintenance
        };

        private sealed class AuditWindowSize
        {
            internal AuditWindowSize(string key, double width, double height)
            {
                Key = key;
                Width = width;
                Height = height;
            }

            internal string Key { get; }
            internal double Width { get; }
            internal double Height { get; }
        }

        internal sealed class UiHostMetadata
        {
            public string Mode { get; set; } = "controlled-host-window";
            public string CaptureOrigin { get; set; } = "DedicatedAuditWindow";
            public bool DashboardWasAlreadyHostedByPlaynite { get; set; }
            public bool DedicatedAuditWindowUsed { get; set; }
            public bool ProfileSizeApplied { get; set; }
            public bool ThemeOverrideApplied { get; set; }
            public string CommitSha { get; set; } = "unknown";
            public string PluginVersion { get; set; } = "unknown";
            public string PlayniteDesktopVersion { get; set; } = "unknown";
            public string PlayniteSdkVersion { get; set; } = "unknown";
            public string WindowsVersion { get; set; } = string.Empty;
            public double DpiScaleX { get; set; } = 1.0;
            public double DpiScaleY { get; set; } = 1.0;
            public double PixelsPerDip { get; set; } = 1.0;
            public double DashboardWidth { get; set; }
            public double DashboardHeight { get; set; }
            public double DetailsTabControlWidth { get; set; }
            public double DetailsTabControlHeight { get; set; }
            public string ThemeMode { get; set; } = string.Empty;
            public bool GlassEnabled { get; set; }
            public int GlassStrength { get; set; }
            public bool AnimationsEnabled { get; set; }
            public bool HighContrast { get; set; }
            public bool SyntheticGameSelected { get; set; }
        }

        internal enum CaptureModeKind
        {
            EmbeddedCurrent,
            ControlledHostWindow
        }

        internal enum AuditHostKind
        {
            EmbeddedPlaynite,
            ControlledAuditWindow
        }

        internal enum ScrollSurfaceStatus
        {
            CapturedAndValidated,
            CapturedUnvalidated,
            SkippedVirtualized,
            SkippedTooLarge,
            Failed
        }

        internal sealed class AuditCaptureSession
        {
            internal object Sync { get; } = new object();
            internal bool Finalized { get; set; }
            internal string CommitSha { get; set; } = "unknown";
            internal bool EmbeddedDashboardCaptured { get; set; }
            internal bool ControlledDashboardCaptured { get; set; }
            internal bool EmbeddedSettingsCaptured { get; set; }
            internal bool ControlledSettingsCaptured { get; set; }
            internal List<CaptureManifestEntry> EmbeddedDashboard { get; } = new List<CaptureManifestEntry>();
            internal List<CaptureManifestEntry> ControlledDashboard { get; } = new List<CaptureManifestEntry>();
            internal List<CaptureManifestEntry> Settings { get; } = new List<CaptureManifestEntry>();
            internal HashSet<string> GridReplayKeys { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        internal sealed class CaptureManifestEntry
        {
            public string File { get; set; } = string.Empty;
            public string Scope { get; set; } = string.Empty;
            public string CaptureType { get; set; } = "Viewport";
            public string Origin { get; set; } = "DedicatedAuditWindow";
            public string Route { get; set; } = string.Empty;
            public string Workspace { get; set; } = string.Empty;
            public string Tab { get; set; } = string.Empty;
            public double DashboardWidthDip { get; set; }
            public double DashboardHeightDip { get; set; }
            public double DpiScaleX { get; set; } = 1.0;
            public double DpiScaleY { get; set; } = 1.0;
            public double RenderScale { get; set; } = 1.0;
            public int OutputWidthPx { get; set; }
            public int OutputHeightPx { get; set; }
            public string? ScrollerName { get; set; }
            public double? ViewportHeight { get; set; }
            public double? ExtentHeight { get; set; }
            public int? SegmentCount { get; set; }
            public bool CompletenessValidated { get; set; }
            public string? CaptureStatus { get; set; }
            public string? Reason { get; set; }
        }
    }
}
