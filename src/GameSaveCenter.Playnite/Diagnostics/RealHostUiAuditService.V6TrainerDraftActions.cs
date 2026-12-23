using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // An independent last probe. The ordinary empty and populated Trainer captures,
    // native picker samples, and all old gates have already produced their receipts.
    private static async Task CaptureV6TrainerDraftTransitionsAsync(DashboardView dashboard, string outputRoot, string theme)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") != "after-wide"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_WIDE_THEME") != "Dark" || theme != "Dark"
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART")))
            return;

        const string initialName = "GSC Audit 空白工具";
        const string fileHash = "8C3426EFBE49A7F925E7C5752F93096574CEDE5C5F4462A9C8661C640A901E19";
        const string save = "保存并切换", discard = "放弃并切换", cancel = "取消";
        var options = new[] { save, discard, cancel };
        var clock = Stopwatch.StartNew();
        var actionBudget = TimeSpan.FromSeconds(13);
        var cleanupBudget = TimeSpan.FromSeconds(3);
        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT") ?? "";
        var rows = new List<object>();
        var status = "not-verified";
        var stage = "verify-scope";
        string? failure = null, evidence = null, toolId = null, versionId = null, path = null;
        Guid a = Guid.Empty, b = Guid.Empty, run = Guid.Empty, originalGame = Guid.Empty;
        var selectedBThroughPicker = false;
        Window? host = null;
        var model = dashboard.ViewModelForAudit;
        var originalWorkspace = model.CurrentWorkspace;
        var started = false;
        var restored = false;
        FrameworkElement? overlay = null;
        ListBox? picker = null;
        Button? open = null;
        ComboBox? statusFilter = null;
        string? originalPickerStatus = null, pickerCleanupFailure = null;
        bool pickerOpenedByProbe = false, pickerStatusRestored = false;
        int? lastPickerItems = null, lastTargetItems = null;
        Stopwatch? cleanupClock = null;
        TrainerCenterView? view = null;
        using var process = Process.GetCurrentProcess();

        try
        {
            var checkout = Path.GetFullPath(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "");
            var profile = Path.Combine(checkout, ".tmp", "blueprint-host-profile");
            var seed = Path.Combine(profile, "audit-fixtures");
            var expectedOutput = Path.Combine(checkout, "artifacts", "ui-qa", "blueprint-host");
            var args = Environment.GetCommandLineArgs();
            var flag = Array.IndexOf(args, "--userdatadir");
            host = Window.GetWindow(dashboard);
            Require(host != null && ReferenceEquals(host, Application.Current.MainWindow) && IsGenuinelyEmbeddedDashboard(dashboard)
                && process.ProcessName == "Playnite.DesktopApp"
                && PickerEqualPath(process.MainModule?.FileName, Environment.GetEnvironmentVariable("GSC_BLUEPRINT_HOST_EXE") ?? "")
                && flag > 0 && flag + 1 < args.Length && args.Count(x => x == "--userdatadir") == 1
                && PickerEqualPath(args[flag + 1], profile) && PickerEqualPath(dashboard.PluginForAudit.PlayniteApi.Paths.ConfigurationPath, profile)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY"), seed)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(outputRoot, expectedOutput) && IsV6PlainDescendant(expectedOutput, checkout), "unverified-isolated-host");

            var nextEvidence = Path.Combine(expectedOutput, "v6-trainer-draft-actions");
            Require(!Directory.Exists(nextEvidence) && !File.Exists(nextEvidence) && IsV6PlainDescendant(nextEvidence, checkout),
                "unsafe-or-already-used-evidence-directory");
            Directory.CreateDirectory(nextEvidence);
            evidence = nextEvidence;
            Require(DateTime.UtcNow - process.StartTime.ToUniversalTime() + actionBudget + cleanupBudget < TimeSpan.FromSeconds(132),
                "not-enough-original-host-report-time");
            var pipe = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME") ?? "";
            const string pipePrefix = "GameSaveCenter.Worker.Audit.";
            Require(commit.Length == 40 && commit.All(Uri.IsHexDigit)
                && commit == Environment.GetEnvironmentVariable("GSC_BLUEPRINT_EXPECTED_SHA")
                && BuildIdentity.ForAssembly(typeof(RealHostUiAuditService).Assembly).EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                && pipe.StartsWith(pipePrefix, StringComparison.Ordinal)
                && Guid.TryParseExact(pipe.Substring(pipePrefix.Length), "N", out var pipeNonce) && pipeNonce != Guid.Empty
                && pipe == Environment.GetEnvironmentVariable("GameSaveCenter__PipeName")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GSC_UI_AUDIT_EVENT_PIPE_NAME")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), "unverified-assembly-or-private-pipe");

            var markerFile = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
            var previousDirectory = Path.Combine(expectedOutput, "v6-trainer-bound-host");
            var previousPath = Path.Combine(previousDirectory, "trainer-bound-host.json");
            path = Path.Combine(seed, "gsc-v6-inert.ct");
            Require(new[] { markerFile, previousPath, path }.All(f => IsV6PlainDescendant(f, checkout) && File.Exists(f)),
                "unverified-fixture-files");
            var marker = JObject.Parse(File.ReadAllText(markerFile));
            Require((int?)marker["SchemaVersion"] == 2 && (string?)marker["CreatedBy"] == "blueprint-host-ci"
                && PickerEqualPath((string?)marker["ProfilePath"], profile) && PickerEqualPath((string?)marker["RepositoryRoot"], checkout)
                && Guid.TryParse((string?)marker["ProfileId"], out var profileId) && profileId != Guid.Empty, "unverified-profile-marker");

            var seedReceiptPath = Path.Combine(expectedOutput, "hosted-media-fixture.json");
            Require(IsV6PlainDescendant(seedReceiptPath, checkout) && File.Exists(seedReceiptPath), "private-worker-fixture-receipt-missing");
            var seedReceipt = JObject.Parse(File.ReadAllText(seedReceiptPath));
            var previous = JObject.Parse(File.ReadAllText(previousPath));
            toolId = (string?)previous["ToolId"];
            versionId = (string?)previous["VersionId"];
            var frames = previous["Frames"] as JArray;
            stage = "verify-original-capture-receipt";
            Require((string?)previous["Status"] == "verified" && (string?)previous["Commit"] == commit && (string?)previous["Theme"] == theme
                && (string?)previous["Source"] == "EmbeddedPlaynite-ProductionControls-RealPrivateWorkerInspectImportList"
                && (bool?)previous["WorkerScopeVerified"] == true && (bool?)previous["BeforeBothEmpty"] == true
                && (bool?)previous["AfterAEmpty"] == true && (bool?)previous["OriginalHostRestored"] == true
                && (bool?)previous["LaunchInvoked"] == false && frames?.Count == 2,
                "original-capture-source-status-or-frame-count-mismatch");
            Require(Guid.TryParse((string?)previous["A"], out a) && a != Guid.Empty
                && Guid.TryParse((string?)previous["B"], out b) && b != Guid.Empty && b != a
                && Guid.TryParse((string?)previous["Run"], out run) && run != Guid.Empty
                && Guid.TryParseExact(toolId, "N", out _) && Guid.TryParseExact(versionId, "N", out _),
                "original-capture-stable-id-mismatch");

            stage = "verify-current-seeder-receipt";
            Require(Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var seedRun) && run == seedRun
                && Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_MEDIA_FIXTURE"), out var mediaRun) && run == mediaRun,
                "original-capture-live-run-mismatch");
            Require(Guid.TryParse((string?)seedReceipt["ProfileId"], out var seedProfileId) && seedProfileId == Guid.Parse((string)marker["ProfileId"]!)
                && Guid.TryParse((string?)seedReceipt["RunId"], out var receiptRun) && receiptRun == run
                && Guid.TryParse((string?)seedReceipt["A"], out var receiptA) && receiptA == a
                && Guid.TryParse((string?)seedReceipt["B"], out var receiptB) && receiptB == b
                && (string?)seedReceipt["Commit"] == commit && (string?)seedReceipt["Source"] == "IsolatedRealWorkerPrivateIpc"
                && (bool?)seedReceipt["LocalOnly"] == true && (bool?)seedReceipt["ExternalTransferEnabled"] == false,
                "private-seeder-profile-run-or-game-mismatch");

            stage = "verify-original-inert-file-and-frames";
            Require(string.Equals((string?)previous["FileSha256"], fileHash, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Hash(path), fileHash, StringComparison.OrdinalIgnoreCase), "inert-tool-file-or-receipt-hash-mismatch");
            foreach (var name in new[] { "trainer-bound-1600x900.png", "trainer-bound-1280x800.png" })
            {
                var frame = frames!.Single(f => (string?)f["Image"] == name);
                var shot = Path.Combine(previousDirectory, name);
                Require(IsV6PlainDescendant(shot, checkout) && File.Exists(shot)
                    && string.Equals(Hash(shot), (string?)frame["PngSha256"], StringComparison.OrdinalIgnoreCase)
                    && (string?)frame["ToolId"] == toolId && (string?)frame["VersionId"] == versionId
                    && (bool?)frame["Selected"] == true && (bool?)frame["Enabled"] == false && (bool?)frame["AutoStart"] == false,
                    "original-trainer-frame-identity-mismatch");
            }

            stage = "verify-live-private-worker";
            var handshake = await Read<WorkerHandshakeDto>(MessageTypes.Handshake, new { });
            var settings = await Read<WorkerSettingsSnapshotDto>(MessageTypes.GetSettings, new { });
            Require(handshake.BuildIdentity.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                && PickerEqualPath(settings.DataDirectory, Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(settings.MediaArchiveDirectory, Path.Combine(profile, "fixture-media"))
                && settings.CloudUploadQueuePaused && !settings.EnableCloudUpload && !settings.EnableLocalMirror
                && !settings.EnableProcessDetection && !settings.EnableSessionSavePathDetection
                && string.IsNullOrEmpty(settings.RcloneExecutable), "worker-outside-private-local-only-fixture");
            await VerifyWorkerAsync(initialName);
            Require(host!.IsVisible && host.IsActive && dashboard.ActualWidth >= 1200 && OnlyHostVisible(), "host-not-sole-active-window");

            stage = "remember-original-isolated-game";
            // The history fixture deliberately restores its original A after giving P2 B.
            // Re-enter B via the real clean Picker only after proving both Worker records.
            Require(On(a) || On(b), "current-game-is-outside-proven-A-B-pair");
            originalGame = On(a) ? a : b;

            stage = "activate-real-trainer";
            started = true;
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Trainers);
            await UntilAsync(() =>
            {
                view = FindVisualChildren<TrainerCenterView>(dashboard).SingleOrDefault(x => x.IsLoaded && x.IsVisible);
                return view != null && model.CurrentWorkspace == WorkspaceKind.Trainers && On(originalGame);
            }, "real-trainer-workspace-unavailable");
            var shell = FindVisualChildren<AcrylicProductionShellView>(dashboard).Single(x => x.IsVisible);
            open = (Button)shell.FindName("GameContextButton");
            var pickerOverlay = (FrameworkElement?)shell.FindName("PickerOverlay")
                ?? throw new InvalidOperationException("production-picker-overlay-not-mounted");
            overlay = pickerOverlay;
            picker = (ListBox)shell.FindName("PickerList");
            statusFilter = (ComboBox)shell.FindName("GamePickerStatusComboBox");

            stage = "verify-synthetic-picker-filter-context";
            Require(model.GamePicker.SearchText == string.Empty && model.GamePicker.PlatformFilter == "全部"
                && (model.GamePicker.StatusFilter is "已安装" or "全部") && pickerOverlay.IsVisible == false
                && model.GamePicker.Items.Count(x => PickerGameId(x) == a && !x.IsInstalled) == 1
                && model.GamePicker.Items.Count(x => PickerGameId(x) == b && !x.IsInstalled) == 1,
                "picker-search-platform-or-private-uninstalled-fixture-mismatch");
            originalPickerStatus = model.GamePicker.StatusFilter;
            stage = "select-B-in-real-game-picker";
            if (On(a))
            {
                Require(model.GameTools.Count == 0 && model.SelectedGameTool == null, "original-A-has-unexpected-tool-selection");
                await SelectAsync(b);
                selectedBThroughPicker = true;
            }
            Require(On(b) && !pickerOverlay.IsVisible, "real-B-picker-selection-not-committed");
            await UntilAsync(() => SameTool(model.SelectedGameTool, initialName) && On(b),
                "real-trainer-original-tool-unavailable");
            await VerifyWorkerAsync(initialName);

            stage = "select-real-bound-tools-tab";
            var tabs = (TabControl)view!.FindName("TrainerWorkspaceTabs");
            var bound = tabs.Items.OfType<TabItem>().Single(t => t.Header as string == "已绑定工具");
            Require(bound.IsVisible && bound.IsEnabled && bound.IsLoaded, "real-bound-tools-tab-not-available");
            if (!bound.IsSelected)
            {
                var tabSelection =
                    UIElementAutomationPeer.CreatePeerForElement(bound)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                Require(tabSelection != null, "real-bound-tools-tab-selection-unavailable");
                tabSelection!.Select();
            }
            await UntilAsync(() => bound.IsSelected && ReferenceEquals(tabs.SelectedItem, bound)
                && view.FindName("TrainerToolsList") is ListBox list && list.IsVisible && SameTool(list.SelectedItem as GameToolDto, initialName)
                && On(b), "real-bound-tools-tab-or-B-row-not-mounted");
            var suffix = run.ToString("N").Substring(0, 8);
            var expectedSaved = "GSC Audit draft save " + suffix;

            stage = "cancel";
            var canceledName = "GSC Audit draft cancel " + suffix;
            var cancelBox = await DraftAsync(canceledName, initialName);
            var cancelModal = await SelectAsync(a, cancel, canceledName);
            await UntilAsync(() => On(b) && pickerOverlay.IsVisible == false && SameTool(model.SelectedGameTool, canceledName)
                && ReferenceEquals(Keyboard.FocusedElement, cancelBox), "cancel-did-not-retain-original-draft-focus-and-game");
            await VerifyWorkerAsync(initialName);
            rows.Add(new { stage, Modal = cancelModal, DraftRetained = true, OriginalEditorFocus = true,
                SelectedGame = b, StoredName = initialName, AEmpty = true, After = Capture(dashboard, "01-cancel-retained") });

            stage = "discard";
            var discardedName = "GSC Audit draft discard " + suffix;
            await DraftAsync(discardedName, canceledName);
            var discardModal = await SelectAsync(a, discard, discardedName);
            await UntilAsync(() => On(a) && pickerOverlay.IsVisible == false && model.GameTools.Count == 0, "discard-did-not-select-empty-A");
            await VerifyWorkerAsync(initialName);
            rows.Add(new { stage, Modal = discardModal, SelectedGame = a, StoredName = initialName, AEmpty = true,
                After = Capture(dashboard, "02-discard-selected-A") });
            await SelectAsync(b);
            await UntilAsync(() => On(b) && pickerOverlay.IsVisible == false && SameTool(model.SelectedGameTool, initialName),
                "discard-draft-reappeared-or-B-not-read");

            stage = "save";
            await DraftAsync(expectedSaved, initialName);
            var saveModal = await SelectAsync(a, save, expectedSaved);
            await UntilAsync(() => On(a) && pickerOverlay.IsVisible == false && model.GameTools.Count == 0,
                "save-did-not-commit-switch-after-production-ack");
            await VerifyWorkerAsync(expectedSaved);
            rows.Add(new { stage, Modal = saveModal, SelectedGame = a, StoredName = expectedSaved, AEmpty = true,
                After = Capture(dashboard, "03-save-selected-A") });
            status = "verified";
        }
        catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
        {
            failure = ex is InvalidOperationException or TimeoutException ? ex.Message : ex.GetType().Name;
            Logger.Warn("Optional V6 draft action audit unavailable: " + stage + " / " + ex.GetType().Name);
        }
        finally
        {
            if (started)
            {
                cleanupClock = Stopwatch.StartNew();
                try
                {
                    Require(OnlyHostVisible(), "not-safe-to-restore-with-another-window-active");
                    await CloseOwnedPickerAsync();
                    if (!On(originalGame) && (On(a) || On(b)))
                    {
                        Require(view?.CapturePendingGameSwitch() == null, "cleanup-game-change-would-enter-unsupervised-modal");
                        await SelectAsync(originalGame, cleanup: true);
                    }
                    Require(On(originalGame), "original-isolated-game-not-restored");
                    if (originalPickerStatus != null && model.GamePicker.StatusFilter != originalPickerStatus)
                    {
                        var restore = Stopwatch.StartNew();
                        var remaining = CleanupRemaining();
                        await OpenOwnedPickerAsync(restore, remaining);
                        await SetPickerStatusAsync(originalPickerStatus, restore, remaining);
                        await CloseOwnedPickerAsync();
                    }
                    pickerStatusRestored = originalPickerStatus != null && model.GamePicker.StatusFilter == originalPickerStatus
                        && model.GamePicker.SearchText == string.Empty && model.GamePicker.PlatformFilter == "全部";
                    Require(overlay?.IsVisible != true && (originalPickerStatus == null || pickerStatusRestored),
                        "original-picker-not-restored");
                    dashboard.ApplyWorkspaceForAudit(originalWorkspace);
                    restored = model.CurrentWorkspace == originalWorkspace && On(originalGame);
                    Require(restored, "original-isolated-workspace-not-restored");
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    pickerCleanupFailure = ex is InvalidOperationException or TimeoutException ? ex.Message : ex.GetType().Name;
                    if (status == "verified") failure = "original-host-not-restored:" + pickerCleanupFailure;
                    status = "not-verified";
                    if (OwnPickerOpen())
                    {
                        try { await CloseOwnedPickerAsync(); }
                        catch (Exception close) when (!(close is OutOfMemoryException) && !(close is StackOverflowException))
                        { pickerCleanupFailure += ";owned-picker-close:" + close.GetType().Name; }
                    }
                }
            }
            if (evidence != null)
            {
                try
                {
                    UiDiagnosticsExporters.WriteJson(new { Status = status, Stage = stage, Failure = failure, Commit = commit, Run = run,
                        A = a, B = b, ToolId = toolId, VersionId = versionId, FileSha256 = fileHash, Theme = theme,
                        Input = "Embedded Playnite WPF UI Automation, not physical input", LaunchInvoked = false,
                        OriginalGame = originalGame, SelectedBThroughPicker = selectedBThroughPicker,
                        OriginalPickerStatus = originalPickerStatus, FinalPickerStatus = originalPickerStatus != null ? model.GamePicker.StatusFilter : null,
                        PickerStatusRestored = pickerStatusRestored, PickerCleanupFailure = pickerCleanupFailure,
                        LastPickerItems = lastPickerItems, LastTargetItems = lastTargetItems,
                        OriginalHostRestored = restored, ElapsedMs = clock.ElapsedMilliseconds, Rows = rows },
                        Path.Combine(evidence, "draft-transitions.json"));
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    Logger.Warn("Optional V6 draft action evidence could not be written: " + ex.GetType().Name);
                }
            }
        }

        static void Require(bool observed, string reason)
        {
            if (!observed) throw new InvalidOperationException(reason);
        }

        static string Hash(string file)
        {
            using var sha = SHA256.Create();
            using var data = File.OpenRead(file);
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        bool On(Guid game) => Guid.TryParse(model.SelectedGame?.PlayniteId, out var selected) && selected == game;
        bool OnlyHostVisible() => host != null && Application.Current.Windows.Cast<Window>()
            .Count(w => w.IsVisible && !ReferenceEquals(w, host)) == 0;
        bool SameTool(GameToolDto? item, string name) => item != null && item.ToolId == toolId && item.PlayniteId == b.ToString("D")
            && item.ToolType == GameToolType.CheatTable && item.SourceType == GameToolSourceType.Manual
            && item.DisplayName == name && !item.Enabled && !item.AutoStart && !item.RequiresAdmin && !item.CloseOnGameExit
            && item.Versions.Count == 1 && item.ActiveVersionId == versionId
            && item.ActiveVersion.ToolId == toolId && item.ActiveVersion.VersionName == "V6 Local Fixture"
            && item.ActiveVersion.IsAvailable && PickerEqualPath(item.ActiveVersion.EntryPath, path)
            && string.Equals(item.ActiveVersion.FileSha256, fileHash, StringComparison.OrdinalIgnoreCase);

        TimeSpan Remaining(TimeSpan ceiling)
        {
            var left = actionBudget - clock.Elapsed;
            if (left <= TimeSpan.Zero) throw new TimeoutException("v6-draft-independent-budget");
            return left < ceiling ? left : ceiling;
        }

        Task<T> Read<T>(string message, object argument) => dashboard.PluginForAudit.RequestAsync<T>(
            message, argument, Remaining(TimeSpan.FromSeconds(2)));

        async Task VerifyWorkerAsync(string name)
        {
            var storedB = await Read<GameToolDto[]>(MessageTypes.ListGameTools, new GameQueryDto { PlayniteId = b.ToString("D") });
            var storedA = await Read<GameToolDto[]>(MessageTypes.ListGameTools, new GameQueryDto { PlayniteId = a.ToString("D") });
            Require(storedA.Length == 0 && storedB.Length == 1 && SameTool(storedB[0], name)
                && string.Equals(Hash(path!), fileHash, StringComparison.OrdinalIgnoreCase), "worker-identity-or-draft-write-scope-mismatch");
        }

        async Task UntilAsync(Func<bool> predicate, string reason, Stopwatch? local = null, TimeSpan? ceiling = null)
        {
            var wait = local ?? Stopwatch.StartNew();
            var limit = ceiling ?? Remaining(TimeSpan.FromSeconds(2.5));
            while (await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, wait, limit, _ => { }, "v6-draft"))
                if (predicate()) return;
            throw new TimeoutException(reason);
        }

        async Task<TextBox> DraftAsync(string name, string before)
        {
            Require(On(b) && OnlyHostVisible() && SameTool(model.SelectedGameTool, before) && overlay?.IsVisible == false,
                "tool-context-changed-before-draft");
            var editor = (Border)view!.FindName("TrainerEditor");
            var field = FindVisualChildren<TextBox>(editor).Single(x => x.IsVisible && x.IsLoaded && x.IsEnabled
                && !x.IsReadOnly && AutomationProperties.GetName(x) == "工具名称");
            Require(HasHostedViewportArea(field, dashboard) && ReferenceEquals(Keyboard.Focus(field), field),
                "draft-editor-not-reachable");
            var value = UIElementAutomationPeer.CreatePeerForElement(field)?.GetPattern(PatternInterface.Value) as IValueProvider;
            Require(value != null && !value.IsReadOnly, "actual-draft-editor-does-not-expose-value");
            value!.SetValue(name);
            await UntilAsync(() => field.Text == name
                && view.FindName("TrainerSaveSettings") is ContentControl indicator && (string?)indicator.Content == "保存设置 *"
                && SameTool(model.SelectedGameTool, name), "actual-draft-change-not-observed");
            return field;
        }

        object Capture(FrameworkElement element, string name)
        {
            var file = name + ".png";
            var target = Path.Combine(evidence!, file);
            UiDiagnosticsExporters.SavePng(element, target, GetRenderScale(element));
            return new { Image = file, PngSha256 = Hash(target) };
        }

        static Guid PickerGameId(GamePickerItem item) =>
            Guid.TryParse(item.Game.PlayniteId, out var game) ? game : Guid.Empty;

        bool OwnPickerOpen() => pickerOpenedByProbe && OnlyHostVisible() && host?.IsActive == true
            && open is { IsVisible: true, IsEnabled: true } && picker?.IsVisible == true && overlay?.IsVisible == true
            && ReferenceEquals(Window.GetWindow(overlay), host) && model.CurrentWorkspace == WorkspaceKind.Trainers;

        TimeSpan CleanupRemaining()
        {
            var left = cleanupBudget - cleanupClock!.Elapsed;
            if (left <= TimeSpan.Zero) throw new TimeoutException("v6-draft-picker-cleanup-budget");
            return left;
        }

        IInvokeProvider PickerHeaderInvoke()
        {
            var invoke = open == null ? null :
                UIElementAutomationPeer.CreatePeerForElement(open)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            Require(invoke != null, "production-picker-header-invoke-unavailable");
            return invoke!;
        }

        async Task OpenOwnedPickerAsync(Stopwatch phase, TimeSpan limit)
        {
            Require(phase.Elapsed < limit && OnlyHostVisible() && host?.IsActive == true
                && open is { IsVisible: true, IsEnabled: true } && picker != null && overlay?.IsVisible == false
                && ReferenceEquals(Window.GetWindow(open), host) && ReferenceEquals(Window.GetWindow(overlay), host)
                && (On(a) || On(b)) && model.CurrentWorkspace == WorkspaceKind.Trainers,
                "production-picker-not-safe-to-open");
            pickerOpenedByProbe = true;
            PickerHeaderInvoke().Invoke();
            await UntilAsync(OwnPickerOpen, "production-picker-not-open", phase, limit);
        }

        async Task CloseOwnedPickerAsync()
        {
            if (overlay?.IsVisible != true) return;
            Require(OwnPickerOpen(), "production-picker-cleanup-not-own-mounted-overlay");
            var phase = Stopwatch.StartNew();
            var limit = CleanupRemaining();
            if (statusFilter?.IsDropDownOpen == true)
            {
                var drop = UIElementAutomationPeer.CreatePeerForElement(statusFilter)
                    ?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
                Require(drop != null, "production-picker-status-popup-cleanup-unavailable");
                drop!.Collapse();
            }
            if (overlay.IsVisible)
                PickerHeaderInvoke().Invoke();
            await UntilAsync(() => !overlay.IsVisible, "production-picker-did-not-close-in-cleanup", phase, limit);
        }

        async Task SetPickerStatusAsync(string desired, Stopwatch phase, TimeSpan limit)
        {
            var combo = statusFilter ?? throw new InvalidOperationException("production-picker-status-not-mounted");
            Require((desired is "已安装" or "全部") && OwnPickerOpen()
                && model.GamePicker.SearchText == string.Empty && model.GamePicker.PlatformFilter == "全部"
                && combo is { IsVisible: true, IsEnabled: true, IsLoaded: true } && combo.Items.Contains(desired),
                "production-picker-status-context-not-verified");
            await UntilAsync(() => OwnPickerOpen() && Equals(combo.SelectedItem, model.GamePicker.StatusFilter),
                "production-picker-status-control-not-bound", phase, limit);
            if (model.GamePicker.StatusFilter == desired) return;
            Require(view?.CapturePendingGameSwitch() == null, "production-picker-status-change-would-touch-live-draft");

            var drop = UIElementAutomationPeer.CreatePeerForElement(combo)
                ?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
            Require(drop != null && !combo.IsDropDownOpen, "production-picker-status-expand-unavailable");
            drop!.Expand();
            try
            {
                ComboBoxItem? option = null;
                await UntilAsync(() =>
                {
                    option = combo.ItemContainerGenerator.ContainerFromItem(desired) as ComboBoxItem;
                    return OwnPickerOpen() && combo.IsDropDownOpen && option is { IsLoaded: true, IsVisible: true, IsEnabled: true }
                        && Equals(option.Content, desired) && ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(option), combo);
                }, "production-picker-status-item-not-realized", phase, limit);
                var select = UIElementAutomationPeer.CreatePeerForElement(option!)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                Require(select != null, "production-picker-status-selection-unavailable");
                select!.Select();
            }
            finally
            {
                // OneWay ComboBox commits the real user choice in DropDownClosed.
                if (OnlyHostVisible() && combo.IsDropDownOpen) drop.Collapse();
            }
            await UntilAsync(() => (On(a) || On(b)) && OnlyHostVisible() && !combo.IsDropDownOpen
                && Equals(combo.SelectedItem, desired) && model.GamePicker.StatusFilter == desired,
                "production-picker-status-did-not-commit", phase, limit);
        }

        async Task<object?> SelectAsync(Guid target, string? action = null, string? draft = null, bool cleanup = false)
        {
            Require((target == a || target == b) && (On(a) || On(b)) && !On(target),
                "production-picker-target-outside-original-a-b-pair");
            var from = On(a) ? a : b;
            var phase = Stopwatch.StartNew();
            var limit = cleanup ? CleanupRemaining() : Remaining(TimeSpan.FromSeconds(2.8));
            await OpenOwnedPickerAsync(phase, limit);
            await SetPickerStatusAsync("全部", phase, limit);
            // Revealing the previously filtered current game may close the picker.
            if (overlay!.IsVisible == false) await OpenOwnedPickerAsync(phase, limit);
            Require(On(from), "picker-filter-changed-original-game-before-explicit-selection");
            GamePickerItem? targetItem = null;
            await UntilAsync(() =>
            {
                if (!OwnPickerOpen() || model.GamePicker.StatusFilter != "全部") return false;
                lastPickerItems = picker!.Items.Count;
                var candidates = picker.Items.OfType<GamePickerItem>().Where(x => PickerGameId(x) == target).ToArray();
                lastTargetItems = candidates.Length;
                Require(candidates.Length <= 1, "production-picker-target-stable-id-duplicated");
                targetItem = candidates.SingleOrDefault();
                return targetItem != null;
            }, "exact-private-game-not-in-real-picker-results", phase, limit);
            var item = targetItem!;
            picker!.ScrollIntoView(item);
            ListBoxItem? row = null;
            await UntilAsync(() =>
            {
                row = picker.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
                return OwnPickerOpen() && picker.Items.Contains(item) && row is { IsVisible: true, IsLoaded: true, IsEnabled: true }
                    && ReferenceEquals(row.Content, item) && PickerGameId(item) == target
                    && !row.IsSelected && HasHostedViewportArea(row, dashboard);
            }, "exact-production-picker-row-not-realized", phase, limit);
            var selection = UIElementAutomationPeer.CreatePeerForElement(row!)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
            Require(selection != null, "production-picker-row-selection-unavailable");

            var message = action == null ? null
                : $"当前游戏“{model.SelectedGame.Name}”的工具“{draft}”有未保存的设置。切换到“{item.Game.Name}”前要怎么处理？";
            object? capture = null;
            string? modalError = null;
            var modalSubmitted = false;
            var timer = new DispatcherTimer(DispatcherPriority.Input, dashboard.Dispatcher) { Interval = TimeSpan.FromMilliseconds(35) };
            void ObserveOwnedModal(object? sender, EventArgs e)
            {
                if (message == null || modalSubmitted) return;
                try
                {
                    var owned = Application.Current.Windows.Cast<Window>().Where(x => x.IsVisible && !ReferenceEquals(x, host)).ToArray();
                    if (owned.Length != 1) return;
                    var dialog = owned[0];
                    var hwnd = new WindowInteropHelper(dialog).Handle;
                    if (dialog.GetType().FullName != "Playnite.DesktopApp.Windows.MessageBoxWindow"
                        || dialog.GetType().Assembly != host!.GetType().Assembly || !ReferenceEquals(dialog.Owner, host)
                        || hwnd == IntPtr.Zero || PickerNative.GetWindowThreadProcessId(hwnd, out var owner) != PickerNative.GetCurrentThreadId()
                        || owner != (uint)process.Id || dialog.Dispatcher != dashboard.Dispatcher
                        || dialog.Title != "切换游戏" || !dialog.IsActive || !On(b)
                        || !FindVisualChildren<TextBlock>(dialog).Any(x => x.IsVisible && x.Text == message)
                        || dialog.FindName("StackButtons") is not Panel panel) return;
                    var choices = panel.Children.OfType<Button>().Where(x => x.IsVisible && x.IsEnabled && x.IsLoaded).ToArray();
                    if (choices.Length != options.Length || !options.All(option => choices.Count(x =>
                        x.Content as string == option && (x.Tag as MessageBoxOption)?.Title == option) == 1)) return;
                    var cancelButton = choices.Single(x => x.Content as string == cancel);
                    if (!cancelButton.IsDefault || !cancelButton.IsCancel) return;
                    // If the exact owned modal appeared late, cancel only that modal.
                    var late = phase.Elapsed >= limit - TimeSpan.FromMilliseconds(250);
                    var chosen = late ? cancelButton : choices.Single(x => x.Content as string == action);
                    var invoke = UIElementAutomationPeer.CreatePeerForElement(chosen)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                    if (invoke == null) return;
                    modalSubmitted = true;
                    if (late) modalError = "owned-dialog-late-cancelled";
                    try { capture = Capture(dialog, stage + "-owned-modal"); }
                    catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                    {
                        modalError = "owned-modal-capture-unavailable";
                        if (!late)
                            invoke = UIElementAutomationPeer.CreatePeerForElement(cancelButton)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                    }
                    invoke?.Invoke();
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    modalError = "owned-modal-automation:" + ex.GetType().Name;
                }
            }
            if (action != null) { timer.Tick += ObserveOwnedModal; timer.Start(); }
            try
            {
                // In dirty mode, Select enters the actual synchronous Playnite ShowDialog.
                // The DispatcherTimer executes inside that real owned dialog's message loop.
                var op = dashboard.Dispatcher.InvokeAsync(() => selection!.Select(), DispatcherPriority.Input);
                var remaining = limit - phase.Elapsed;
                Require(remaining > TimeSpan.Zero, "picker-selection-budget-exhausted");
                if (await Task.WhenAny(op.Task, Task.Delay(remaining)) != op.Task)
                {
                    if (op.Status == DispatcherOperationStatus.Pending) op.Abort();
                    // No generic escape/close; a late exact-owned dialog alone may be cancelled.
                    if (action != null && !modalSubmitted) ObserveOwnedModal(null, EventArgs.Empty);
                    throw new TimeoutException("real-picker-selection-or-owned-modal-not-observed");
                }
                await op.Task;
                if (action != null)
                    Require(modalSubmitted && capture != null && modalError == null, modalError ?? "owned-real-playnite-modal-not-observed");
                else
                    await UntilAsync(() => On(target) && overlay!.IsVisible == false, "clean-real-picker-selection-not-committed", phase, limit);
                return capture;
            }
            finally
            {
                timer.Stop();
                timer.Tick -= ObserveOwnedModal;
            }
        }
    }
}
