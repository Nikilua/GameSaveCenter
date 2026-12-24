using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // One real, inert local record per authenticated P2 lane, after the original
    // unpopulated screenshots. It never launches a tool, opens a path, or uses a catalogue.
    private static async Task CaptureHostedV6TrainerSampleAsync(DashboardView dashboard, Window window,
        string outputRoot, string theme, Guid fixtureGame, JObject fixture, (int Width, int Height)[] sizes)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") is not ("after" or "after-light-reduced" or "after-wide")
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART")))
            return;

        var model = dashboard.ViewModelForAudit;
        var originalWorkspace = model.CurrentWorkspace;
        var originalWidth = window.Width;
        var originalHeight = window.Height;
        var originalActualWidth = window.ActualWidth;
        var originalActualHeight = window.ActualHeight;
        var originalWindowState = window.WindowState;
        var originalSizeToContent = window.SizeToContent;
        var stage = "preflight";
        var status = "not-verified";
        string? failure = null, evidence = null, digest = null, toolId = null, versionId = null;
        Guid a = Guid.Empty, run = Guid.Empty;
        var frames = new List<object>();
        var resized = false;
        var restored = false;
        var workerScopeVerified = false;
        var productionReloadInvoked = false;
        bool? beforeBothEmpty = null, afterAEmpty = null;
        var clock = Stopwatch.StartNew();
        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT") ?? "";
        var auditBudget = TimeSpan.FromSeconds(15);
        var stepBudget = TimeSpan.FromSeconds(4);
        const string label = "GSC Audit 空白工具";
        const string version = "V6 Local Fixture";
        const string leaf = "gsc-v6-inert.ct";
        const string inert = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<CheatTable><CheatEntries /></CheatTable>\n";

        void Require(bool observed, string reason)
        {
            if (!observed) throw new InvalidOperationException(reason);
        }

        bool OnTarget() => Guid.TryParse(model.SelectedGame?.PlayniteId, out var selected) && selected == fixtureGame;
        TimeSpan Remaining(TimeSpan ceiling)
        {
            var remaining = auditBudget - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) throw new TimeoutException("v6-independent-evidence-budget");
            return remaining < ceiling ? remaining : ceiling;
        }

        Task<T> Request<T>(string message, object payload) =>
            dashboard.PluginForAudit.RequestAsync<T>(message, payload, Remaining(stepBudget));

        Task<GameToolDto[]> ListAsync(Guid game) => Request<GameToolDto[]>(
            MessageTypes.ListGameTools, new GameQueryDto { PlayniteId = game.ToString("D") });

        async Task LayoutUntilAsync(Func<bool> ready, string reason, bool restoring = false)
        {
            var step = Stopwatch.StartNew();
            var deadline = restoring ? stepBudget : Remaining(stepBudget);
            while (await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, step, deadline, _ => { }, "v6-trainer"))
                if (ready()) return;
            throw new TimeoutException(reason);
        }

        try
        {
            var checkout = Path.GetFullPath(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "");
            var profile = Path.Combine(checkout, ".tmp", "blueprint-host-profile");
            var seed = Path.Combine(profile, "audit-fixtures");
            var expectedOutput = Path.Combine(checkout, "artifacts", "ui-qa", "blueprint-host");
            var markerFile = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
            var pipe = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME") ?? "";
            const string pipePrefix = "GameSaveCenter.Worker.Audit.";
            var args = Environment.GetCommandLineArgs();
            var profileArg = Array.IndexOf(args, "--userdatadir");
            using var process = Process.GetCurrentProcess();
            Require(IsGenuinelyEmbeddedDashboard(dashboard) && ReferenceEquals(window, Application.Current.MainWindow)
                && process.ProcessName == "Playnite.DesktopApp"
                && PickerEqualPath(process.MainModule?.FileName, Environment.GetEnvironmentVariable("GSC_BLUEPRINT_HOST_EXE") ?? "")
                && profileArg > 0 && profileArg + 1 < args.Length && args.Count(value => value == "--userdatadir") == 1
                && PickerEqualPath(args[profileArg + 1], profile)
                && PickerEqualPath(dashboard.PluginForAudit.PlayniteApi.Paths.ConfigurationPath, profile)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY"), seed)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(outputRoot, expectedOutput)
                && IsV6PlainDescendant(markerFile, checkout) && IsV6PlainDescendant(seed, checkout)
                && IsV6PlainDescendant(expectedOutput, checkout), "unverified-isolated-host-or-path");
            var nextEvidence = Path.Combine(expectedOutput, "v6-trainer-bound-host");
            Require(!Directory.Exists(nextEvidence) && !File.Exists(nextEvidence)
                && IsV6PlainDescendant(nextEvidence, checkout), "evidence-reuse-or-unsafe-path");
            Directory.CreateDirectory(nextEvidence);
            evidence = nextEvidence;

            // Preserve the original host report deadline even when this optional sample runs last.
            Require(DateTime.UtcNow - process.StartTime.ToUniversalTime() + auditBudget + stepBudget < TimeSpan.FromSeconds(132),
                "not-enough-host-report-time-for-v6-evidence");

            Require(commit.Length == 40 && commit.All(Uri.IsHexDigit)
                && commit == Environment.GetEnvironmentVariable("GSC_BLUEPRINT_EXPECTED_SHA") && commit == (string?)fixture["Commit"]
                && BuildIdentity.ForAssembly(typeof(RealHostUiAuditService).Assembly).EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                && pipe.StartsWith(pipePrefix, StringComparison.Ordinal)
                && Guid.TryParseExact(pipe.Substring(pipePrefix.Length), "N", out var pipeNonce) && pipeNonce != Guid.Empty
                && pipe == Environment.GetEnvironmentVariable("GameSaveCenter__PipeName")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GSC_UI_AUDIT_EVENT_PIPE_NAME")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), "unverified-private-assembly-or-pipes");
            var marker = JObject.Parse(File.ReadAllText(markerFile));
            Require((int?)marker["SchemaVersion"] == 2 && (string?)marker["CreatedBy"] == "blueprint-host-ci"
                && PickerEqualPath((string?)marker["ProfilePath"], profile) && PickerEqualPath((string?)marker["RepositoryRoot"], checkout)
                && Guid.TryParse((string?)marker["ProfileId"], out var profileId) && profileId != Guid.Empty
                && Guid.TryParse((string?)fixture["ProfileId"], out var fixtureProfileId) && profileId == fixtureProfileId
                && Guid.TryParse((string?)fixture["RunId"], out run) && run != Guid.Empty
                && Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var seedRun) && run == seedRun
                && Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_MEDIA_FIXTURE"), out var mediaRun) && run == mediaRun
                && Guid.TryParse((string?)fixture["A"], out a) && a != Guid.Empty && a != fixtureGame
                && Guid.TryParse((string?)fixture["B"], out var b) && b != Guid.Empty && fixtureGame == b
                && (string?)fixture["Source"] == "IsolatedRealWorkerPrivateIpc"
                && (bool?)fixture["LocalOnly"] == true && (bool?)fixture["ExternalTransferEnabled"] == false && OnTarget(), "unverified-p2-run-or-game");

            var source = Path.Combine(seed, leaf);
            Require(!File.Exists(source) && !Directory.Exists(source)
                && IsV6PlainDescendant(source, profile), "fixture-reuse-or-unsafe-path");

            stage = "private-worker-and-empty-tools";
            var handshake = await Request<WorkerHandshakeDto>(MessageTypes.Handshake, new { });
            var settings = await Request<WorkerSettingsSnapshotDto>(MessageTypes.GetSettings, new { });
            Require(handshake.BuildIdentity.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                && PickerEqualPath(settings.DataDirectory, Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(settings.MediaArchiveDirectory, Path.Combine(profile, "fixture-media"))
                && settings.CloudUploadQueuePaused && !settings.EnableCloudUpload && !settings.EnableLocalMirror
                && !settings.EnableProcessDetection && !settings.EnableSessionSavePathDetection
                && string.IsNullOrEmpty(settings.RcloneExecutable), "worker-not-local-only-or-wrong-build");
            workerScopeVerified = true;
            beforeBothEmpty = (await ListAsync(a)).Length == 0 && (await ListAsync(fixtureGame)).Length == 0;
            Require(beforeBothEmpty == true && OnTarget(), "unexpected-existing-tool-or-selection");

            stage = "real-import-inert-local-table";
            var bytes = Encoding.UTF8.GetBytes(inert);
            using (var file = new FileStream(source, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                file.Write(bytes, 0, bytes.Length);
            using (var sha = SHA256.Create())
                digest = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(source))).Replace("-", "");
            var inspected = await Request<GameToolImportInspectionDto>(MessageTypes.InspectGameToolImport,
                new InspectGameToolImportRequestDto { SourcePath = source, ToolType = GameToolType.CheatTable });
            Require(inspected.ToolType == GameToolType.CheatTable && PickerEqualPath(inspected.SourcePath, source)
                && inspected.Candidates.Count == 1 && inspected.Candidates[0].RelativePath == leaf
                && inspected.Candidates[0].SizeBytes == bytes.Length && OnTarget(), "actual-import-inspection-mismatch");
            var imported = await Request<GameToolDto>(MessageTypes.ImportGameTool, new ImportGameToolRequestDto
            {
                PlayniteId = fixtureGame.ToString("D"), ToolType = GameToolType.CheatTable, SourcePath = source,
                DisplayName = label, VersionName = version, EntryFileName = leaf, CopyIntoLibrary = false
            });
            toolId = imported.ToolId;
            versionId = imported.ActiveVersionId;
            Require(Guid.TryParseExact(toolId, "N", out _) && Guid.TryParseExact(versionId, "N", out _)
                && MatchesTool(imported) && !imported.AutoStart && !imported.RequiresAdmin && !imported.CloseOnGameExit,
                "worker-imported-tool-identity-mismatch");
            var update = await Request<JObject>(MessageTypes.UpdateGameTool, new UpdateGameToolRequestDto
            {
                ToolId = toolId, ActiveVersionId = versionId, DisplayName = label, WorkingDirectory = seed,
                Enabled = false, AutoStart = false, RequiresAdmin = false, CloseOnGameExit = false
            });
            var persisted = await ListAsync(fixtureGame);
            afterAEmpty = (await ListAsync(a)).Length == 0;
            Require((bool?)update["updated"] == true && persisted.Length == 1 && MatchesTool(persisted[0])
                && !persisted[0].Enabled && !persisted[0].AutoStart && !persisted[0].RequiresAdmin && !persisted[0].CloseOnGameExit
                && afterAEmpty == true && OnTarget(), "persisted-disabled-tool-or-A-isolation-mismatch");

            stage = "production-trainer-frames";
            resized = true;
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Trainers);
            TrainerCenterView? view = null;
            await LayoutUntilAsync(() =>
            {
                if (!OnTarget() || model.CurrentWorkspace != WorkspaceKind.Trainers) return false;
                view = FindVisualChildren<TrainerCenterView>(dashboard).SingleOrDefault(x => x.IsLoaded && x.IsVisible);
                if (view == null) return false;
                if (model.GameTools.Count == 1 && MatchesTool(model.GameTools[0])) return true;

                // The plain Worker import does not take the production VM's post-import
                // reload path. A recent empty visit can suppress the navigational read.
                // Run the existing current-game read once, without touching its cache.
                if (!productionReloadInvoked && model.LoadDetailsCommand.CanExecute(null))
                {
                    productionReloadInvoked = true;
                    model.LoadDetailsCommand.Execute(null);
                }
                return false;
            }, "production-trainer-data-not-loaded");
            var tabs = view?.FindName("TrainerWorkspaceTabs") as TabControl;
            var list = view?.FindName("TrainerToolsList") as ListBox;
            Require(view != null && tabs != null && list != null, "production-trainer-controls-not-found");
            var bound = tabs!.Items.OfType<TabItem>().Single(x => ResolveTabHeaderName(x, tabs.Items.IndexOf(x)) == "已绑定工具");
            tabs.SetCurrentValue(Selector.SelectedItemProperty, bound);

            foreach (var size in sizes.Distinct())
            {
                window.WindowState = WindowState.Normal;
                window.SizeToContent = SizeToContent.Manual;
                bool ExactSize() => Math.Abs(dashboard.ActualWidth - size.Width) <= 1 && Math.Abs(dashboard.ActualHeight - size.Height) <= 1;
                for (var pass = 0; pass < 3 && !ExactSize(); pass++)
                {
                    window.Width = Math.Max(window.MinWidth, window.ActualWidth + size.Width - dashboard.ActualWidth);
                    window.Height = Math.Max(window.MinHeight, window.ActualHeight + size.Height - dashboard.ActualHeight);
                    var step = Stopwatch.StartNew();
                    Require(await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, step, Remaining(TimeSpan.FromSeconds(2)), _ => { }, "v6-size"),
                        "production-trainer-resize-not-settled");
                }
                ListBoxItem? row = null;
                await LayoutUntilAsync(() =>
                {
                    if (OnTarget() && bound.IsSelected && list!.IsVisible && list.Items.Count == 1
                        && list.Items[0] is GameToolDto persistedItem && MatchesTool(persistedItem) && list.SelectedItem == null)
                        list.SetCurrentValue(Selector.SelectedItemProperty, persistedItem);
                    row = list!.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                    return ExactSize() && OnTarget() && view!.IsVisible && bound.IsSelected && list.IsVisible && list.Items.Count == 1
                        && list.SelectedItem is GameToolDto item && MatchesTool(item)
                        && !item.Enabled && !item.AutoStart && model.SelectedGameToolVersion?.VersionId == versionId
                        && row?.IsVisible == true && HasHostedViewportArea(row, dashboard);
                }, "production-trainer-row-or-size-not-observed");
                var bounds = row!.TransformToAncestor(dashboard).TransformBounds(new Rect(row.RenderSize));
                var enable = FindVisualChildren<ToggleButton>(view!).FirstOrDefault(button => button.IsVisible
                    && AutomationProperties.GetName(button) == "启用所选工具");
                if (enable != null) Require(enable.IsChecked == false, "production-visible-enabled-toggle-is-not-off");
                Remaining(stepBudget);
                var image = $"trainer-bound-{size.Width}x{size.Height}.png";
                var path = Path.Combine(evidence, image);
                UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
                using var sha = SHA256.Create();
                var dpi = VisualTreeHelper.GetDpi(dashboard);
                frames.Add(new { Image = image, PngSha256 = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""),
                    Requested = new { size.Width, size.Height }, Actual = new { dashboard.ActualWidth, dashboard.ActualHeight },
                    DPI = new { dpi.DpiScaleX, dpi.DpiScaleY },
                    Row = new { bounds.X, bounds.Y, bounds.Width, bounds.Height }, ToolId = toolId, VersionId = versionId,
                    RowCount = list!.Items.Count, Selected = true, Enabled = false, AutoStart = false,
                    EnabledSwitchVisible = enable != null, EnabledSwitchChecked = enable?.IsChecked });
            }
            status = frames.Count == sizes.Distinct().Count() ? "verified" : "not-verified";
            if (status == "verified" && theme == "Light"
                && Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") == "after-wide"
                && Environment.GetEnvironmentVariable("GSC_BLUEPRINT_WIDE_THEME") == "Light")
                await CaptureV6MissingInertFileAsync(dashboard, view!, tabs!, bound, list!, expectedOutput,
                    profile, source, commit, run, a, fixtureGame, toolId!, versionId!, digest!, process);

            bool MatchesTool(GameToolDto item) => item.ToolId == toolId && item.PlayniteId == fixtureGame.ToString("D")
                && item.ToolType == GameToolType.CheatTable && item.SourceType == GameToolSourceType.Manual
                && item.DisplayName == label && item.Versions.Count == 1 && item.ActiveVersionId == versionId
                && item.ActiveVersion.ToolId == toolId && item.ActiveVersion.VersionName == version && item.ActiveVersion.IsAvailable
                && PickerEqualPath(item.ActiveVersion.EntryPath, source)
                && string.Equals(item.ActiveVersion.FileSha256, digest, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception)
        {
            failure = exception is InvalidOperationException or TimeoutException ? exception.Message : exception.GetType().Name;
            Logger.Warn("Optional V6 bound Trainer evidence unavailable: " + stage + " / " + exception.GetType().Name);
        }
        finally
        {
            if (resized)
            {
                try
                {
                    dashboard.ApplyWorkspaceForAudit(originalWorkspace);
                    window.Width = originalWidth;
                    window.Height = originalHeight;
                    window.SizeToContent = originalSizeToContent;
                    window.WindowState = originalWindowState;
                    await LayoutUntilAsync(() => model.CurrentWorkspace == originalWorkspace && OnTarget()
                        && Math.Abs(window.ActualWidth - originalActualWidth) <= 2
                        && Math.Abs(window.ActualHeight - originalActualHeight) <= 2, "original-host-not-restored", restoring: true);
                    restored = true;
                }
                catch (Exception exception)
                {
                    status = "not-verified";
                    failure = "original-host-not-restored:" + exception.GetType().Name;
                }
            }
            if (evidence != null)
            {
                try
                {
                    UiDiagnosticsExporters.WriteJson(new { Status = status, Stage = stage, Failure = failure, Commit = commit, Run = run,
                        Theme = theme, A = a, B = fixtureGame, ToolId = toolId, VersionId = versionId, FileSha256 = digest,
                        Source = "EmbeddedPlaynite-ProductionControls-RealPrivateWorkerInspectImportList", WorkerScopeVerified = workerScopeVerified,
                        BeforeBothEmpty = beforeBothEmpty, AfterAEmpty = afterAEmpty, ProductionReloadInvoked = productionReloadInvoked,
                        LaunchInvoked = false, OriginalHostRestored = restored, ElapsedMs = clock.ElapsedMilliseconds, Frames = frames },
                        Path.Combine(evidence, "trainer-bound-host.json"));
                }
                catch (Exception exception)
                {
                    Logger.Warn("Optional V6 Trainer receipt could not be written: " + exception.GetType().Name);
                }
            }
        }
    }

    private static bool IsV6PlainDescendant(string path, string root)
    {
        var scope = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(scope + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
        for (string? entry = full; entry != null; entry = Path.GetDirectoryName(entry))
        {
            try
            {
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) return false;
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            if (string.Equals(entry, scope, StringComparison.OrdinalIgnoreCase)) return Directory.Exists(entry);
        }
        return false;
    }
}
