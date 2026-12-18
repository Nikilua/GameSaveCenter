using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    private async void RunRound3SavePaths(string directory, string runId, int count, bool smoke, string phase)
    {
        if (!smoke || count != 2 || (phase != "before" && phase != "after")
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request") return;

        string? resultPath = null;
        FrameworkElement? verifiedDashboard = null;
        var evidence = new Dictionary<string, object> { ["RunId"] = runId, ["Phase"] = phase, ["Status"] = "failed" };
        try
        {
            var profile = AssertBackupSmokeProfile(directory, runId, PlayniteApi.Paths.ConfigurationPath, out var profileId);
            resultPath = Path.Combine(directory, "round3-path-" + phase + ".json");
            var launchId = Environment.GetEnvironmentVariable("GSC_ROUND3_SAVE_LAUNCH_ID") ?? "";
            var commit = Environment.GetEnvironmentVariable("GSC_BUILD_COMMIT") ?? "";
            var pipe = "GscBackupSmoke." + Guid.Parse(runId).ToString("N");
            var root = Path.Combine(profile, "scan-owned");
            var x = Path.Combine(root, "X");
            var marker = Path.Combine(profile, "source-b", "excluded.sav");
            RejectReparse(root); RejectReparse(x); RejectReparse(marker);
            var untouched = Digest(marker);
            var ownedSaves = Directory.GetFiles(x);
            Require(Directory.GetFiles(root).Length == 0 && Directory.GetDirectories(root).SequenceEqual(new[] { x }, StringComparer.OrdinalIgnoreCase)
                && Directory.GetDirectories(x).Length == 0 && ownedSaves.Length == 10
                && ownedSaves.All(file => Path.GetExtension(file) == ".sav"), "Unexpected synthetic scan tree.");
            foreach (var file in ownedSaves) RejectReparse(file);
            string InputFingerprint() => string.Join("\n", ownedSaves.OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .Select(file => $"X/{Path.GetFileName(file)} | {new FileInfo(file).Length} B | {Digest(file)}"));
            var inputFingerprint = InputFingerprint();
            Require(Guid.TryParseExact(launchId, "D", out var launch) && launch != Guid.Empty
                && commit.Length == 40
                && !File.Exists(resultPath)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__IsolatedSavePathScanRoot"), root)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__PipeName"), pipe)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), pipe + ".Events"),
                "Invalid isolated launch.");
            var desktop = Process.GetCurrentProcess();
            evidence["HostPid"] = desktop.Id;
            evidence["ProfileId"] = profileId;
            evidence["Commit"] = commit;
            evidence["LaunchId"] = launchId;
            evidence["PipeName"] = pipe;
            evidence["StartUtc"] = DateTime.UtcNow.ToString("O");
            evidence["Stage"] = "verify-synthetic-library";
            evidence["Input"] = "Production WPF UI Automation button invokes; game/tab selection through host/model; no physical input";

            var catalog = SyntheticGameCatalog.Create(count);
            var games = PlayniteApi.Database.Games.ToList();
            Dictionary<string, object>? prior = null;
            if (phase == "before")
            {
                Require(games.Count == 0 && !File.Exists(Path.Combine(directory, "round3-path-after.json")),
                    "Fresh phase must start with an empty isolated library.");
                foreach (var metadata in catalog)
                {
                    PlayniteApi.Database.ImportGame(metadata);
                    var game = PlayniteApi.Database.Games.Single(item => item.GameId == metadata.GameId);
                    game.InstallDirectory = root;
                    game.IsInstalled = true;
                    PlayniteApi.Database.Games.Update(game);
                }
                games = PlayniteApi.Database.Games.ToList();
            }
            else
            {
                var priorPath = Path.Combine(directory, "round3-path-before.json");
                RejectReparse(priorPath);
                using var first = File.OpenRead(priorPath);
                prior = (Dictionary<string, object>)Json().ReadObject(first);
                Require(Equals(prior["Status"], "passed") && Equals(prior["Phase"], "before") && Equals(prior["RunId"], runId)
                    && Equals(prior["ProfileId"], profileId) && Equals(prior["Commit"], commit)
                    && !Equals(prior["LaunchId"], launchId) && Convert.ToInt32(prior["HostPid"]) != desktop.Id
                    && Equals(prior["SentinelSHA256"], untouched) && Equals(prior["InputRelativePathsBytesSHA256"], inputFingerprint),
                    "Restart does not match the first verified execution.");
            }
            Require(games.Count == 2, "Wrong persisted library size.");
            var c = games.Single(game => game.GameId == catalog[0].GameId && game.Name == catalog[0].Name);
            var a = games.Single(game => game.GameId == catalog[1].GameId && game.Name == catalog[1].Name);
            Require(c.Id != a.Id && c.Id != Guid.Empty && a.Id != Guid.Empty
                && c.IsInstalled && a.IsInstalled && Eq(c.InstallDirectory, root) && Eq(a.InstallDirectory, root),
                "Only the two expected games may refer to the owned scan tree.");
            evidence["C"] = c.Id.ToString("D");
            evidence["A"] = a.Id.ToString("D");
            if (prior != null)
                Require(Equals(prior["C"], evidence["C"]) && Equals(prior["A"], evidence["A"]), "The fixture GUIDs changed after restart.");

            evidence["Stage"] = "verify-actual-worker-scope";
            var window = Application.Current.MainWindow;
            Require(window != null && Eq(desktop.ProcessName, "Playnite.DesktopApp"), "Not actual Playnite Desktop.");
            await WaitFor(() => new WindowInteropHelper(window).Handle != IntPtr.Zero, "Host window unavailable.");
            OpenSaveCenter();
            FrameworkElement? view = null;
            await WaitFor(() => (view = Nodes(window!).OfType<FrameworkElement>()
                .FirstOrDefault(n => n.IsLoaded && n.IsVisible && n.GetType().FullName == "GameSaveCenter.Playnite.Views.DashboardView")) != null,
                "No visible production dashboard.");
            var dashboard = view!;
            Require(ReferenceEquals(Window.GetWindow(dashboard), window), "Dashboard belongs to a different window.");
            var assembly = dashboard.GetType().Assembly;
            Require(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true,
                "Loaded product identity differs.");
            evidence["PluginSHA256"] = Digest(assembly.Location);
            verifiedDashboard = dashboard;
            var vm = Value(dashboard, "ViewModelForAudit");
            var plugin = Value(dashboard, "PluginForAudit");
            var type = Assembly.Load(assembly.GetReferencedAssemblies().Single(item => item.Name == "GameSaveCenter.Contracts"))
                .GetType("GameSaveCenter.Contracts.WorkerSettingsSnapshotDto", throwOnError: true)!;
            await (Task)plugin.GetType().GetMethod("EnsureWorkerAsync", Type.EmptyTypes)!.Invoke(plugin, null)!;
            var query = plugin.GetType().GetMethods().Single(m => m.Name == "RequestAsync" && m.IsGenericMethodDefinition).MakeGenericMethod(type);
            var snapshotTask = (Task)query.Invoke(plugin, new object[] { "settings.get", new object(), TimeSpan.FromSeconds(15), CancellationToken.None })!;
            await snapshotTask;
            var settings = Value(snapshotTask, "Result");
            Require(Eq(Value(settings, "IsolatedSavePathScanRoot") as string, root)
                && Eq(Value(settings, "DataDirectory") as string, Path.Combine(profile, "GameSaveCenter"))
                && Eq(Value(settings, "LudusaviBackupDirectory") as string, Path.Combine(profile, "fixture-saves"))
                && Eq(Value(settings, "LudusaviExecutable") as string, Path.Combine(profile, "ludusavi", "ludusavi.exe"))
                && Eq(Value(settings, "MediaArchiveDirectory") as string, Path.Combine(profile, "fixture-media"))
                && string.IsNullOrEmpty(Value(settings, "RcloneExecutable") as string),
                "The running private Worker did not confirm the exact isolated scope.");
            foreach (var flag in new[] { "EnableCloudUpload", "RcloneDestinationConfigured", "EnableLocalMirror", "EnableMediaSync", "EnableProcessDetection", "EnableSessionSavePathDetection", "HealthInspectionEnabled" })
                Require(Equals(Value(settings, flag), false), flag + " must be off on the running Worker.");
            evidence["ScanRoot"] = "scan-owned";
            evidence["Candidates"] = "X";
            evidence["FixtureFileCount"] = ownedSaves.Length;
            evidence["InputRelativePathsBytesSHA256"] = inputFingerprint;

            bool Ready(Guid game) => Equals(Value(vm, "IsBusy"), false) && GameIs(Value(vm, "SelectedGame"), game);
            bool Matches(object item, Guid game, string state) =>
                GameIs(item, game) && Eq(Value(item, "Path") as string, x) && Equals(Value(item, "Status"), state);
            string Summary() => Value(vm, "CandidatePageSummary") as string ?? "";
            DataGrid? CandidateGrid() => Nodes(dashboard).OfType<DataGrid>().SingleOrDefault(g => g.Name == "SaveCandidateGrid" && g.IsVisible);
            ButtonBase? Action(string command) => Nodes(dashboard).OfType<ButtonBase>().SingleOrDefault(button =>
                button.IsVisible && button.IsEnabled && ReferenceEquals(button.Command, Value(vm, command)));
            async Task Click(Guid game, string command, bool scan = false)
            {
                ButtonBase? control = null;
                await WaitFor(() => Ready(game) && (control = scan
                    ? FindAction(dashboard, vm, command, "立即扫描存档路径") : Action(command)) != null,
                    "Production candidate control unavailable: " + command);
                control!.BringIntoView();
                Invoke(control);
            }
            TabControl? Tabs() => Nodes(dashboard).OfType<TabControl>()
                .SingleOrDefault(control => control.Name == "SaveWorkspaceTabs" && control.IsVisible && control.IsLoaded);
            async Task SelectTab(int index, string title)
            {
                TabControl? tabs = null;
                TabItem? item = null;
                await WaitFor(() => (tabs = Tabs()) != null && tabs.Items.Count > index
                    && (item = tabs.Items[index] as TabItem)?.IsVisible == true && item.IsEnabled
                    && Equals(item.Header, title), "The expected production tab is not visible: " + title);
                if (!item!.IsSelected)
                {
                    // The visual TabItem is a container; the TabControl owns its logical
                    // SelectionItem peer. Match that peer by the exact production item.
                    var parent = UIElementAutomationPeer.CreatePeerForElement(tabs!) as TabControlAutomationPeer;
                    var child = parent?.GetChildren()?.OfType<TabItemAutomationPeer>()
                        .SingleOrDefault(peer => ReferenceEquals(peer.Item, item));
                    var provider = child?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                    Require(provider != null, "The production tab has no logical selection automation peer: " + title);
                    provider!.Select();
                }
                await WaitFor(() => item.IsSelected && Tabs()?.SelectedIndex == index && Equals(Value(vm, "SaveTabIndex"), index),
                    "The production tab and model have different selected indices: " + title);
            }
            async Task Select(Guid game)
            {
                evidence["SelectingGame"] = game.ToString("D");
                var picker = Value(vm, "GamePicker");
                object? selected = null;
                await WaitFor(() => (selected = Items(picker, "Items").Select(item => Value(item, "Game"))
                    .SingleOrDefault(item => GameIs(item, game))) != null, "Synthetic game not in production picker.");
                // Route the actual model selection first; entering Saves starts its reads
                // for this game, not for the dashboard's previous/initial selection.
                Set(vm, "SelectedGame", selected);
                await WaitFor(() => GameIs(Value(vm, "SelectedGame"), game), "The requested synthetic game was not selected.");
                if (!Equals(Value(vm, "CurrentWorkspace")?.ToString(), "Saves"))
                    Workspace(dashboard, "Saves");
                await SelectTab(1, "路径与校验");
                await WaitFor(() =>
                {
                    var gameMatches = GameIs(Value(vm, "SelectedGame"), game);
                    var busy = Equals(Value(vm, "IsBusy"), true);
                    var gridVisible = CandidateGrid() != null;
                    var scanAvailable = FindAction(dashboard, vm, "DetectPathsCommand", "立即扫描存档路径") != null;
                    var filterAvailable = Action("ToggleIgnoredCandidatesCommand") != null;
                    // Assert the product's default; do not programmatically set a filter.
                    var defaultPending = Summary().StartsWith("待处理 · ", StringComparison.Ordinal);
                    evidence["PathsReadyGameMatches"] = gameMatches;
                    evidence["PathsReadyBusy"] = busy;
                    evidence["PathsReadyWorkerOffline"] = Equals(Value(vm, "IsWorkerOffline"), true);
                    evidence["PathsReadyDetailsState"] = Value(vm, "SaveDetailsState") as string ?? "unknown";
                    evidence["PathsReadyGridVisible"] = gridVisible;
                    evidence["PathsReadyScanAvailable"] = scanAvailable;
                    evidence["PathsReadyFilterAvailable"] = filterAvailable;
                    evidence["PathsReadyDefaultPending"] = defaultPending;
                    return gameMatches && !busy && gridVisible && scanAvailable && filterAvailable && defaultPending;
                }, "The visible paths tab did not load the expected game and default filter.");
            }
            async Task Expect(Guid game, string filter, int pending, int dropped, string? state)
            {
                await WaitFor(() => Ready(game) && CandidateGrid() is DataGrid grid
                    && Summary().StartsWith(filter + " · 待确认 " + pending + " · 待核对 0 · ", StringComparison.Ordinal)
                    && Equals(Value(vm, "CandidateFilterLabel"), filter == "已忽略" ? "查看全部" : "查看已忽略 (" + dropped + ")")
                    && Equals(Value(vm, "CandidatePendingFilterLabel"), filter == "待处理" ? "查看全部" : "查看待处理 (" + pending + ")")
                    && (state == null ? grid.Items.Count == 0 : grid.Items.Count == 1 && Matches(grid.Items[0], game, state)),
                    "Candidate grid/filter/count mismatch at " + evidence["Stage"] + " (" + filter + ").");
            }
            async Task Scan(Guid game, int newCount, int pending)
            {
                var observer = (INotifyPropertyChanged)vm;
                var started = false;
                PropertyChangedEventHandler change = (_, args) =>
                {
                    if (args.PropertyName == "IsBusy" && Equals(Value(vm, "IsBusy"), true)) started = true;
                };
                observer.PropertyChanged += change;
                try
                {
                    await Click(game, "DetectPathsCommand", true);
                    await WaitFor(() => started && Ready(game)
                        && (Value(vm, "StatusMessage") as string)?.StartsWith(
                            $"扫描命中 1 个路径，本次新增 {newCount} 个，当前待确认 {pending} 个", StringComparison.Ordinal) == true,
                        "Unexpected terminal result from the production manual scan.");
                }
                finally { observer.PropertyChanged -= change; }
            }
            async Task Decide(Guid game, string state, string command, string title, string? screenshot = null)
            {
                var grid = CandidateGrid()!;
                var row = grid.Items.Cast<object>().Single();
                Require(Matches(row, game, state), "Wrong game, path, or state on candidate row.");
                grid.ScrollIntoView(row);
                await WaitFor(() => grid.ItemContainerGenerator.ContainerFromItem(row) is DataGridRow visual
                    && visual.IsVisible && PresentationSource.FromVisual(visual) != null,
                    "The candidate was not realized in production WPF.");
                if (!ReferenceEquals(grid.SelectedItem, row))
                {
                    var item = UIElementAutomationPeer.CreatePeerForElement(grid)?.GetChildren()
                        ?.OfType<DataGridItemAutomationPeer>().SingleOrDefault(peer => ReferenceEquals(peer.Item, row));
                    var selection = item?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                    Require(selection != null, "No logical selection peer for the exact candidate.");
                    selection!.Select();
                }
                bool SameCandidate() => Ready(game) && ReferenceEquals(grid.SelectedItem, row)
                    && ReferenceEquals(Value(vm, "SelectedCandidate"), row) && Matches(row, game, state);
                await WaitFor(SameCandidate, "The selected game and candidate did not agree.");

                ButtonBase? disclosure = null;
                ButtonBase? decision = null;
                await WaitFor(() => SameCandidate() && ((decision = Action(command)) != null
                    || (disclosure = Nodes(dashboard).OfType<ButtonBase>().SingleOrDefault(button =>
                        button.Name == "SaveCandidateCompactDetailsButton" && button.IsVisible && button.IsEnabled
                        && Equals(button.Content, "查看候选详情 ›"))) != null),
                    "Neither the production decision nor its candidate-details launcher was available.");
                evidence["DecisionEntry"] = decision == null ? "compact-details-disclosure" : "visible-inspector";
                if (decision == null)
                {
                    disclosure!.BringIntoView();
                    Require(SameCandidate(), "Candidate changed before viewing its details.");
                    Invoke(disclosure);
                }
                await WaitFor(() => SameCandidate() && (decision = Action(command)) != null
                    && Equals(decision.Content, title) && PresentationSource.FromVisual(decision) != null,
                    "The production inspector did not expose " + title + " for the exact selected candidate.");
                decision!.BringIntoView();
                if (screenshot != null) Capture(dashboard, directory, screenshot);
                Require(SameCandidate() && ReferenceEquals(Action(command), decision),
                    "Candidate or control changed before deciding.");
                Invoke(decision);
            }
            async Task CheckIgnored(Guid game, string? screenshot = null)
            {
                // Pending is the production default. Do not select another filter before a rescan.
                await Expect(game, "待处理", 0, 1, null);
                await Click(game, "ToggleIgnoredCandidatesCommand");
                await Expect(game, "已忽略", 0, 1, "Rejected");
                if (screenshot != null) Capture(dashboard, directory, screenshot);
                await Click(game, "ToggleIgnoredCandidatesCommand");
                await Expect(game, "全部", 0, 1, "Rejected");
                await Click(game, "TogglePendingCandidatesCommand");
                await Expect(game, "待处理", 0, 1, null);
            }

            evidence["Stage"] = "select-production-paths";
            await Select(c.Id);
            if (phase == "before")
            {
                evidence["Stage"] = "initial-scan-and-ignore";
                await Expect(c.Id, "待处理", 0, 0, null);
                var originalFilter = Summary();
                await SelectTab(0, "历史版本");
                await WaitFor(() => Ready(c.Id) && Grid(dashboard) is DataGrid history && history.Items.Count == 0
                    && Convert.ToInt32(Value(vm, "BackupHistoryTotalCount")) == 0, "C initially has history.");
                evidence["InitialHistoryCount"] = 0;
                evidence["InitialFilter"] = originalFilter;
                await SelectTab(1, "路径与校验");
                await Scan(c.Id, 1, 1);
                await Expect(c.Id, "待处理", 1, 0, "Pending");
                await Decide(c.Id, "Pending", "RejectCandidateCommand", "忽略候选", "round3-path-01-new");
                await Expect(c.Id, "待处理", 0, 1, null);
                for (var i = 1; i <= 2; i++)
                {
                    evidence["Stage"] = "rescan-" + i;
                    await Scan(c.Id, 0, 0);
                    await CheckIgnored(c.Id, i == 2 ? "round3-path-02-ignored-after-rescans" : null);
                }
                evidence["RescansAfterIgnore"] = 2;
                evidence["Stage"] = "switch-tab-and-game";
                await SelectTab(0, "历史版本");
                await WaitFor(() => Grid(dashboard) != null, "Could not switch away from paths.");
                await Select(a.Id);
                await Expect(a.Id, "待处理", 0, 0, null);
                await Select(c.Id);
                await CheckIgnored(c.Id);
            }
            else
            {
                evidence["Stage"] = "persisted-ignore-after-process-restart";
                await CheckIgnored(c.Id);
                await Scan(c.Id, 0, 0);
                await CheckIgnored(c.Id, "round3-path-03-ignored-after-restart");
                evidence["Stage"] = "same-directory-different-game";
                await Select(a.Id);
                await Expect(a.Id, "待处理", 0, 0, null);
                await Scan(a.Id, 1, 1);
                await Expect(a.Id, "待处理", 1, 0, "Pending");
                Capture(dashboard, directory, "round3-path-04-other-game-pending");
                evidence["Stage"] = "undo-ignore-and-verify-unique";
                await Select(c.Id);
                await Click(c.Id, "ToggleIgnoredCandidatesCommand");
                await Expect(c.Id, "已忽略", 0, 1, "Rejected");
                await Decide(c.Id, "Rejected", "RestoreIgnoredCandidateCommand", "撤销忽略");
                await Expect(c.Id, "已忽略", 1, 0, null);
                await Click(c.Id, "ToggleIgnoredCandidatesCommand");
                await Expect(c.Id, "全部", 1, 0, "Pending");
                await Click(c.Id, "TogglePendingCandidatesCommand");
                await Expect(c.Id, "待处理", 1, 0, "Pending");
                await Scan(c.Id, 0, 1);
                await Expect(c.Id, "待处理", 1, 0, "Pending");
                Capture(dashboard, directory, "round3-path-05-unique-after-undo");
            }
            Require(Digest(marker) == untouched && InputFingerprint() == inputFingerprint,
                "The candidate controls wrote input file payloads or the outside sentinel.");
            evidence["SentinelSHA256"] = untouched;
            evidence["Stage"] = "complete";
            evidence["Status"] = "passed";
        }
        catch (Exception exception)
        {
            // Gate failure diagnostics describe stages, not arbitrary dialog or game contents.
            evidence["Diagnostic"] = exception.GetBaseException().Message;
            if (verifiedDashboard?.IsVisible == true && resultPath != null)
            {
                try { Capture(verifiedDashboard, directory, "round3-path-failed-" + phase); }
                catch { /* Preserve the original failure, never treat a diagnostic image as passing. */ }
            }
        }
        finally
        {
            if (resultPath != null)
            {
                try
                {
                    evidence["EndUtc"] = DateTime.UtcNow.ToString("O");
                    using (var output = new FileStream(resultPath + ".tmp", FileMode.CreateNew, FileAccess.Write))
                        Json().WriteObject(output, evidence);
                    File.Move(resultPath + ".tmp", resultPath);
                }
                catch (Exception exception)
                {
                    global::Playnite.SDK.LogManager.GetLogger().Warn("Round 3 path smoke did not publish its result: " + exception.Message);
                }
            }
        }
    }
}
