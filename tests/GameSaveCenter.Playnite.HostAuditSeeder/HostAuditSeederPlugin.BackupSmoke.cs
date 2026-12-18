using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    private static async void RunBackupSmoke(string directory, string runId, Guid a, Guid b, string configurationPath)
    {
        if (Environment.GetEnvironmentVariable("GSC_BACKUP_SMOKE_RUN") != runId)
            return;

        if (Environment.GetEnvironmentVariable("GSC_ROUND3_DUAL_RESTORE_RUN") == runId)
        {
            RunRound3DualRestore(directory, runId, a, b, configurationPath);
            return;
        }

        var evidence = new Dictionary<string, object> { ["RunId"] = runId, ["Status"] = "failed" };
        string? resultPath = null;
        Button? pendingCancel = null;
        try
        {
            Require(Guid.TryParseExact(runId, "D", out var run) && run != Guid.Empty && a != Guid.Empty && b != Guid.Empty && a != b,
                "Invalid synthetic IDs.");
            var prefix = "GscBackupSmoke." + run.ToString("N");
            var profile = AssertBackupSmokeProfile(directory, runId, configurationPath, out var profileId);
            Require(Eq(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__PipeName"), prefix)
                && Eq(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME"), prefix)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), prefix + ".Events")
                && Eq(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_EVENT_PIPE_NAME"), prefix + ".Events")
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__LudusaviBackupDirectory"), Path.Combine(profile, "fixture-saves")),
                "Wrong Worker paths or pipes.");
            RejectReparse(directory);
            var coldPhase = Environment.GetEnvironmentVariable("GSC_ROUND3_COLD_PHASE");
            var cold = !string.IsNullOrEmpty(coldPhase);
            var coldLaunch = Guid.Empty;
            var coldStart = 0L;
            if (cold)
            {
                Require(coldPhase!.Length == 1 && "012345".IndexOf(coldPhase, StringComparison.Ordinal) >= 0
                    && Guid.TryParseExact(Environment.GetEnvironmentVariable("GSC_ROUND3_COLD_LAUNCH_ID"), "D", out coldLaunch)
                    && coldLaunch != Guid.Empty && Stopwatch.IsHighResolution
                    && long.TryParse(Environment.GetEnvironmentVariable("GSC_ROUND3_COLD_START_TICKS"), out coldStart)
                    && coldStart > 0 && coldStart < Stopwatch.GetTimestamp(), "Invalid cold-process measurement identity or clock.");
                evidence["ColdLaunchId"] = coldLaunch.ToString("D");
                evidence["ColdPhase"] = coldPhase;
            }
            resultPath = Path.Combine(directory, cold ? $"round3-cold-process-{coldPhase}.json" : "backup-smoke.json");

            var source = Path.Combine(profile, "source-a");
            var outside = Path.Combine(profile, "source-b", "excluded.sav");
            var target = Path.Combine(source, "slot.sav");
            var originalDirectory = Path.Combine(profile, "original-source-a");
            Require(!Directory.Exists(originalDirectory) && !File.Exists(originalDirectory), "Restore target has already been prepared.");
            RejectReparse(target); RejectReparse(outside);
            var original = Digest(target);
            var untouched = Digest(outside);
            evidence["A"] = a.ToString("D");
            evidence["B"] = b.ToString("D");
            evidence["ProfileId"] = profileId;
            evidence["PipeName"] = prefix;
            evidence["StartUtc"] = DateTime.UtcNow.ToString("O");
            evidence["OriginalSHA256"] = original;
            evidence["OtherGameSHA256"] = untouched;
            evidence["Stage"] = "locate-embedded-dashboard";

            var window = Application.Current.MainWindow;
            var desktop = Process.GetCurrentProcess();
            Require(window != null && Eq(desktop.ProcessName, "Playnite.DesktopApp"), "Not Playnite desktop.");
            evidence["HostPid"] = desktop.Id;
            await WaitFor(() => new WindowInteropHelper(window).Handle != IntPtr.Zero && (!cold || window!.IsVisible),
                "A loaded host window was not found.");
            var windowTick = Stopwatch.GetTimestamp();
            // Use the host's own sidebar command with the actual View item, never create a substitute dashboard.
            OpenSaveCenter();
            FrameworkElement? view = null;
            await WaitFor(() => (view = Nodes(window!).OfType<FrameworkElement>()
                .FirstOrDefault(n => n.IsLoaded && n.IsVisible && n.GetType().FullName == "GameSaveCenter.Playnite.Views.DashboardView")) != null,
                "No visible embedded dashboard.");
            var dashboard = view!;
            Require(ReferenceEquals(Window.GetWindow(dashboard), window), "Dashboard belongs to a different window.");
            var assembly = dashboard.GetType().Assembly;
            var commit = Environment.GetEnvironmentVariable("GSC_BUILD_COMMIT");
            Require(!string.IsNullOrEmpty(commit)
                && assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true,
                "Loaded product identity differs.");
            evidence["Commit"] = commit!;
            evidence["PluginSHA256"] = Digest(assembly.Location);
            var vm = Value(dashboard, "ViewModelForAudit");
            var plugin = Value(dashboard, "PluginForAudit");
            var settings = Value(plugin, "Settings");
            foreach (var flag in new[] { "EnableCloudUpload", "EnableLocalMirror", "EnableMediaSync", "EnableProcessDetection", "EnableSessionSavePathDetection" })
                Require(Equals(Value(settings, flag), false), flag + " must be off.");
            Require(Eq((string)Value(settings, "LudusaviBackupDirectory"), Path.Combine(profile, "fixture-saves"))
                && Eq((string)Value(settings, "LudusaviExecutable"), Path.Combine(profile, "ludusavi", "ludusavi.exe"))
                && Eq((string)Value(settings, "MediaArchiveDirectory"), Path.Combine(profile, "fixture-media"))
                && string.IsNullOrEmpty((string)Value(settings, "RcloneDestination"))
                && string.IsNullOrEmpty((string)Value(settings, "RcloneExecutable")), "Unsafe product settings.");
            var archive = Path.Combine(profile, "fixture-saves");
            RejectReparse(archive);
            Require(!Directory.EnumerateFileSystemEntries(archive).Any(), "Archive root was not initially empty.");

            async Task Select(Guid id, int expected)
            {
                Workspace(dashboard, "Saves");
                Set(vm, "SaveTabIndex", 0);
                var picker = Value(vm, "GamePicker");
                object? game = null;
                await WaitFor(() => (game = Items(picker, "Items").Select(x => Value(x, "Game"))
                    .SingleOrDefault(x => GameIs(x, id))) != null, "Synthetic game did not reach the shared picker.");
                Set(vm, "SelectedGame", game);
                await WaitFor(() => GameIs(Value(vm, "SelectedGame"), id)
                    && Equals(Value(vm, "IsBusy"), false) && Equals(Value(vm, "BackupHistoryHasActiveFilters"), false)
                    && Convert.ToInt32(Value(vm, "BackupHistoryTotalCount")) == expected
                    && Grid(dashboard)?.Items.Count == expected,
                    "Unexpected game/history after workspace entry.");
            }

            evidence["Stage"] = "create-via-production-button";
            await Select(a, 0);
            ButtonBase? backup = null;
            await WaitFor(() => (backup = FindAction(dashboard, vm, "BackupSelectedCommand", "立即备份当前游戏")) != null,
                "Current-game backup did not become executable.");
            Require(GameIs(Value(vm, "SelectedGame"), a), "The current game changed before backup.");
            if (cold)
            {
                // A real enabled production control is observed, never invoked in benchmark mode.
                bool Actionable()
                {
                    if (backup == null || !backup.IsVisible || !backup.IsEnabled || backup.ActualWidth <= 0 || backup.ActualHeight <= 0
                        || !ReferenceEquals(Window.GetWindow(backup), window) || PresentationSource.FromVisual(backup) == null
                        || !GameIs(Value(vm, "SelectedGame"), a) || !Equals(Value(vm, "IsBusy"), false)
                        || !Equals(Value(vm, "IsWorkerOffline"), false) || backup.Command?.CanExecute(backup.CommandParameter) != true)
                        return false;
                    var point = backup.TranslatePoint(new Point(backup.ActualWidth / 2, backup.ActualHeight / 2), window);
                    return window.InputHitTest(point) is Visual target && (ReferenceEquals(target, backup) || backup.IsAncestorOf(target));
                }
                var present = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
                var controlTick = 0L;
                EventHandler observeFrame = (_, __) =>
                {
                    // A fallback or obscured button never marks a sample ready.
                    try { if (Actionable()) present.TrySetResult(Stopwatch.GetTimestamp()); }
                    catch (Exception exception) { present.TrySetException(exception); }
                };
                try
                {
                    await WaitFor(Actionable, "The real current-game backup button was not actionable.", 12);
                    controlTick = Stopwatch.GetTimestamp();
                    CompositionTarget.Rendering += observeFrame;
                    await WaitFor(() => present.Task.IsCompleted, "No subsequent WPF rendering callback with the action still usable.", 12);
                }
                finally { CompositionTarget.Rendering -= observeFrame; }
                var rendered = await present.Task;
                Require(Digest(target) == original && Digest(outside) == untouched
                    && !Directory.EnumerateFileSystemEntries(archive).Any(), "The observation-only probe changed a fixture payload.");
                Require(coldStart < windowTick && windowTick <= controlTick && controlTick <= rendered, "Non-monotonic process timing.");
                evidence["ClockFrequency"] = Stopwatch.Frequency;
                evidence["BeforeProcessStartTicks"] = coldStart;
                evidence["ObservedWindowTicks"] = windowTick;
                evidence["ActionableTicks"] = controlTick;
                evidence["WpfRenderingTicks"] = rendered;
                evidence["Stage"] = "actionable-render-observed";
                evidence["Status"] = "passed";
                return;
            }
            Capture(dashboard, directory, "backup-smoke-00-empty");
            Invoke(backup!);
            await WaitFor(() => Grid(dashboard)?.Items.Count == 1 && Equals(Value(vm, "IsBusy"), false)
                && GameIs(Value(vm, "SelectedGame"), a), "The backup did not surface automatically; no manual refresh was used.", 100);
            var first = Grid(dashboard)!.Items[0];
            var version = (string)Value(first, "BackupId");
            var zip = (string)Value(first, "ArchivePath");
            var count = Convert.ToInt32(Value(first, "FileCount"));
            Require(!string.IsNullOrWhiteSpace(version) && GameIs(first, a) && count == 1 && Eq(Path.GetFileName(zip), version),
                "The surfaced history version has the wrong identity or file count.");
            Require(IsChild(zip, archive), "Archive escaped the isolated root.");
            RejectReparse(zip);
            using (var contents = ZipFile.OpenRead(zip))
            {
                var member = contents.Entries.Single(x => x.Name.Length != 0);
                using var data = member.Open();
                Require(member.Name == "slot.sav" && Hash(data) == original, "Original archive bytes did not match.");
            }
            var zipHash = Digest(zip);
            evidence["BackupId"] = version;
            evidence["BackupSHA256"] = zipHash;
            await Reveal(dashboard, a, version);
            Capture(dashboard, directory, "backup-smoke-01-created");

            evidence["Stage"] = "reopen-history";
            Workspace(dashboard, "Overview");
            await Task.Delay(350);
            Require(Grid(dashboard) == null, "The history surface did not close when leaving the workspace.");
            await Select(b, 0);
            Capture(dashboard, directory, "backup-smoke-02-other-game");
            await Select(a, 1);
            var row = await Reveal(dashboard, a, version);
            Capture(dashboard, directory, "backup-smoke-03-reopened");
            evidence["Reopen"] = "workspace away, other game verified empty, re-enter target game";

            evidence["Stage"] = "restore-via-production-dialog";
            // Preserve the original tree and restore into a NEW directory at the exact mapped path.
            Require(Digest(target) == original && Digest(outside) == untouched, "Scope changed before restore.");
            Directory.Move(source, originalDirectory);
            Directory.CreateDirectory(source);
            File.WriteAllText(target, "synthetic live state before restore", new UTF8Encoding(false));
            var changed = Digest(target);
            evidence["TargetBeforeRestoreSHA256"] = changed;
            Grid(dashboard)!.SelectedItem = row;
            ButtonBase? restore = FindAction(dashboard, vm, "RestoreCommand", "安全恢复所选版本");
            if (restore == null)
            {
                var details = Nodes(dashboard).OfType<ButtonBase>()
                    .FirstOrDefault(x => x.Name == "SaveHistoryCompactDetailsButton" && x.IsVisible && x.IsEnabled
                        && (x.Content as string)?.StartsWith("查看版本详情", StringComparison.Ordinal) == true);
                if (details != null) Invoke(details);
            }
            await WaitFor(() => (restore = FindAction(dashboard, vm, "RestoreCommand", "安全恢复所选版本")) != null,
                "The real restore button was not available.");
            Require(GameIs(Value(vm, "SelectedGame"), a)
                && Equals(Value(Value(vm, "SelectedBackup"), "BackupId"), version), "Wrong game or version at restore.");
            Invoke(restore!);
            Button? confirm = null;
            TextBlock? title = null;
            TextBox? targetDirectories = null;
            var matchingSamples = 0;
            await WaitFor(() =>
            {
                pendingCancel = dashboard.FindName("DialogCancelButton") as Button;
                confirm = dashboard.FindName("DialogConfirmButton") as Button;
                title = dashboard.FindName("DialogTitleText") as TextBlock;
                targetDirectories = dashboard.FindName("DialogRestoreTargetDirectories") as TextBox;
                var state = BackupSmokeRestoreConfirmationGate.Observe(
                    confirm?.IsVisible == true && confirm.IsEnabled
                        && pendingCancel?.IsVisible == true && pendingCancel.IsEnabled,
                    title?.Text, confirm?.Content as string,
                    GameIs(Value(vm, "SelectedGame"), a)
                        && Equals(Value(Value(vm, "SelectedBackup"), "BackupId"), version),
                    targetDirectories?.IsVisible == true && targetDirectories.IsLoaded
                        && PresentationSource.FromVisual(targetDirectories) != null,
                    targetDirectories?.Text, source);
                // No path or arbitrary dialog text is copied to the public failure artifact.
                evidence["RestoreConfirmationObservation"] = state.ToString();
                evidence["RestoreConfirmationTargetBinding"] =
                    targetDirectories?.GetBindingExpression(TextBox.TextProperty)?.Status.ToString() ?? "missing";
                matchingSamples = state == BackupSmokeRestoreConfirmationGate.Observation.ExactTarget
                    ? matchingSamples + 1 : 0;
                evidence["RestoreConfirmationMatchingSamples"] = matchingSamples;
                return matchingSamples >= 2;
            }, "The production confirmation did not resolve exactly the new synthetic directory.");
            Require(targetDirectories?.IsVisible == true && Eq(targetDirectories.Text.Trim().Replace('/', '\\').TrimEnd('\\'), source),
                "The production confirmation did not resolve exactly the new synthetic directory.");
            Require(title?.Text == "GameSaveCenter 安全恢复" && Equals(confirm!.Content, "开始安全恢复")
                && GameIs(Value(vm, "SelectedGame"), a) && Equals(Value(Value(vm, "SelectedBackup"), "BackupId"), version),
                "Refusing to confirm a dialog for a different action or target.");
            Require(Digest(target) == changed && Digest(Path.Combine(originalDirectory, "slot.sav")) == original
                && Digest(outside) == untouched, "A source changed before explicit confirmation.");
            Capture(dashboard, directory, "backup-smoke-04-confirmation");
            Invoke(confirm!);
            pendingCancel = null;

            await WaitFor(() => Equals(Value(vm, "IsBusy"), false) && File.Exists(target) && Digest(target) == original,
                "Real restore did not complete with the expected hash.", 100);
            // Re-enter the actual history read path; do not insert SQLite rows.
            Workspace(dashboard, "Overview");
            await Task.Delay(350);
            await Select(b, 0);
            await Select(a, 2);
            Require(Grid(dashboard)!.Items.Cast<object>().Any(x => GameIs(x, a) && Equals(Value(x, "BackupId"), version)),
                "Original version missing after restore.");
            var safety = Grid(dashboard)!.Items.Cast<object>().Single(x => GameIs(x, a)
                && Equals(Value(x, "IsPreRestore"), true) && Equals(Value(x, "IsLocked"), true));
            var safetyZip = (string)Value(safety, "ArchivePath");
            Require(IsChild(safetyZip, archive), "Protection archive escaped the isolated root.");
            RejectReparse(safetyZip);
            using (var contents = ZipFile.OpenRead(safetyZip))
            {
                var member = contents.Entries.Single(x => x.Name.Length != 0);
                using var data = member.Open();
                Require(member.Name == "slot.sav" && Hash(data) == changed, "PreRestore does not preserve the previous target state.");
                var reportedFiles = Convert.ToInt64(Value(safety, "FileCount"));
                var reportedBytes = Convert.ToInt64(Value(safety, "TotalBytes"));
                Require(reportedFiles == 1 && reportedBytes == member.Length,
                    "Protection history payload metadata does not match the verified ZIP.");
                evidence["LockedPreRestoreFiles"] = reportedFiles;
                evidence["LockedPreRestoreBytes"] = reportedBytes;
            }
            Require(Digest(zip) == zipHash && Digest(Path.Combine(originalDirectory, "slot.sav")) == original
                && Digest(target) == original && Digest(outside) == untouched
                && Directory.GetFileSystemEntries(source).Length == 1, "Restore scope or file identity changed.");
            Capture(dashboard, directory, "backup-smoke-05-restored");
            evidence["RestoredSHA256"] = Digest(target);
            evidence["OtherGameFinalSHA256"] = Digest(outside);
            evidence["LockedPreRestoreId"] = (string)Value(safety, "BackupId");
            evidence["Stage"] = "complete";
            evidence["Status"] = "passed";
        }
        catch (Exception exception)
        {
            evidence["Diagnostic"] = exception.GetBaseException().Message;
            if (pendingCancel?.IsVisible == true && pendingCancel.IsEnabled)
            {
                try { Invoke(pendingCancel); }
                catch { /* Do not fall back to physical/system inputs. */ }
            }
        }
        finally
        {
            if (resultPath != null)
            {
                try
                {
                    evidence["EndUtc"] = DateTime.UtcNow.ToString("O");
                    using (var result = new FileStream(resultPath + ".tmp", FileMode.CreateNew, FileAccess.Write))
                        Json().WriteObject(result, evidence);
                    File.Move(resultPath + ".tmp", resultPath);
                }
                catch (Exception exception)
                {
                    global::Playnite.SDK.LogManager.GetLogger().Warn("Backup smoke did not publish its result: " + exception.Message);
                }
            }
        }
    }

    private static string AssertBackupSmokeProfile(string directory, string runId, string configurationPath, out string profileId)
    {
        Require(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
            && Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
            && Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") == "Nikilua/GameSaveCenter"
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_REAL_HOST_AUDIT")), "Wrong runner or concurrent audit mode.");
        Require(Guid.TryParseExact(runId, "D", out var run) && run != Guid.Empty, "No scoped run ID.");
        var workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "";
        Require(Path.IsPathRooted(workspace), "No checkout root.");
        var profile = Path.GetFullPath(Path.Combine(workspace, ".tmp", "backup-smoke-" + run.ToString("N")));
        Require(Eq(configurationPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), profile)
            && Eq(directory, Path.Combine(profile, "audit-fixtures")), "Unexpected host configuration or evidence directory.");
        RejectReparse(profile);
        RejectReparse(directory);
        var markerName = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
        RejectReparse(markerName);
        Dictionary<string, object> marker;
        using (var stream = File.OpenRead(markerName))
            marker = (Dictionary<string, object>)Json().ReadObject(stream);
        Require(Convert.ToInt32(marker["SchemaVersion"]) == 2 && Equals(marker["CreatedBy"], "backup-smoke-ci")
            && Eq((string)marker["ProfilePath"], profile) && Eq((string)marker["RepositoryRoot"], workspace)
            && Guid.TryParse((string)marker["ProfileId"], out _), "Wrong isolation marker.");
        profileId = (string)marker["ProfileId"];
        return profile;
    }

    private static void OpenSaveCenter()
    {
        var type = Type.GetType("Playnite.DesktopApp.DesktopApplication, Playnite.DesktopApp", throwOnError: true)!;
        var app = type.GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null, null);
        var main = Value(app, "MainModel");
        var entry = Items(main, "SidebarItems").Single(x =>
            Equals(Value(Value(x, "SideItem"), "Title"), "GameSaveCenter") && Value(Value(x, "SideItem"), "Type").ToString() == "View");
        var command = (ICommand)Value(main, "SelectSidebarViewCommand");
        Require(command.CanExecute(entry), "Playnite sidebar cannot open GameSaveCenter.");
        command.Execute(entry);
    }

    private static async Task<object> Reveal(FrameworkElement view, Guid id, string version)
    {
        object? row = null;
        await WaitFor(() =>
        {
            var grid = Grid(view);
            row = grid?.Items.Cast<object>().SingleOrDefault(x => GameIs(x, id) && Equals(Value(x, "BackupId"), version));
            if (row == null || grid == null) return false;
            grid.ScrollIntoView(row);
            grid.UpdateLayout();
            return grid.ItemContainerGenerator.ContainerFromItem(row) is DataGridRow visual
                && visual.IsVisible && visual.ActualHeight > 0 && PresentationSource.FromVisual(visual) != null;
        }, "Version was not represented by a realised WPF row.");
        return row!;
    }

    private static void Workspace(FrameworkElement view, string value)
    {
        var method = view.GetType().GetMethod("ApplyWorkspaceForAudit", BindingFlags.Instance | BindingFlags.NonPublic)!;
        method.Invoke(view, new[] { Enum.Parse(method.GetParameters()[0].ParameterType, value) });
    }

    private static DataGrid? Grid(DependencyObject view)
        => Nodes(view).OfType<DataGrid>().FirstOrDefault(x => x.Name == "SaveHistoryGrid" && x.IsVisible);
    private static ButtonBase? FindAction(DependencyObject view, object vm, string property, string name)
        => Nodes(view).OfType<ButtonBase>().FirstOrDefault(x => x.IsVisible && x.IsEnabled
            && ReferenceEquals(x.Command, Value(vm, property)) && AutomationProperties.GetName(x) == name);
    private static void Invoke(ButtonBase button)
    {
        Require(button.IsVisible && button.IsEnabled, "The button is not available.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        Require(peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider, "Button has no invoke pattern.");
        ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
    }

    private static void Capture(FrameworkElement view, string dir, string label)
    {
        view.UpdateLayout();
        var w = (int)Math.Ceiling(view.ActualWidth);
        var h = (int)Math.Ceiling(view.ActualHeight);
        Require(w > 0 && h > 0 && w <= 4096 && h <= 4096, "Invalid hosted screenshot size.");
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new FileStream(Path.Combine(dir, label + ".png"), FileMode.CreateNew);
        png.Save(output);
    }

    private static async Task WaitFor(Func<bool> ready, string failure, int seconds = 40)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            if (ready()) return;
            await Task.Delay(200);
        } while (clock.Elapsed.TotalSeconds < seconds);
        throw new TimeoutException(failure);
    }
    private static void Require(bool good, string why)
    {
        if (!good) throw new InvalidOperationException(why);
    }
    private static IEnumerable<DependencyObject> Nodes(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var n in Nodes(VisualTreeHelper.GetChild(root, i)))
                yield return n;
    }
    private static bool GameIs(object? row, Guid id) => Guid.TryParse(Value(row, "PlayniteId") as string, out var actual) && actual == id;
    private static IEnumerable<object> Items(object? obj, string name) => ((IEnumerable)Value(obj, name)).Cast<object>();
    private static object Value(object? obj, string name) =>
        obj?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null)!;
    private static void Set(object obj, string name, object? value) =>
        obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(obj, value, null);
    private static bool Eq(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    private static bool IsChild(string path, string root) => Path.IsPathRooted(path)
        && Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    private static void RejectReparse(string path)
    {
        for (var current = Path.GetFullPath(path); !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
            Require((File.GetAttributes(current) & FileAttributes.ReparsePoint) == 0, "Reparse point is not allowed.");
    }
    private static string Digest(string path) { using var input = File.OpenRead(path); return Hash(input); }
    private static string Hash(Stream stream) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
    private static DataContractJsonSerializer Json() => new DataContractJsonSerializer(typeof(Dictionary<string, object>),
        new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
}
