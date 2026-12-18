using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    // Keep this experiment distinct from both the ordinary one-directory smoke and the
    // ignore/restart fixture. These two native rules are preconfigured, not enabled by UI.
    private static async void RunRound3DualRestore(string directory, string runId, Guid a, Guid b, string configurationPath)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request") return;
        var evidence = new Dictionary<string, object>
        {
            ["RunId"] = runId, ["Status"] = "failed", ["Fixture"] = "two-preconfigured-native-save-paths",
            ["StartUtc"] = DateTime.UtcNow.ToString("O"), ["Stage"] = "verify-dual-fixture",
            ["A"] = a.ToString("D"), ["B"] = b.ToString("D"),
            ["Input"] = "Embedded Playnite WPF UI Automation buttons, scoped model selection; not physical input or rule enablement"
        };
        string? resultPath = null;
        Button? pendingCancel = null;
        FrameworkElement? view = null;
        try
        {
            Require(a != b && a != Guid.Empty && b != Guid.Empty, "Wrong owned game identities.");
            var profile = AssertBackupSmokeProfile(directory, runId, configurationPath, out var profileId);
            resultPath = Path.Combine(directory, "backup-smoke.json");
            var pipe = "GscBackupSmoke." + Guid.Parse(runId).ToString("N");
            var archiveRoot = Path.Combine(profile, "fixture-saves");
            Require(Eq(Environment.GetEnvironmentVariable("GameSaveCenter__PipeName"), pipe)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), pipe + ".Events")
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__LudusaviBackupDirectory"), archiveRoot),
                "Wrong private Worker scope.");
            var sources = new[] { Path.Combine(profile, "source-a"), Path.Combine(profile, "source-z") };
            var targets = sources.Select(source => Path.Combine(source, "slot.sav")).ToArray();
            var outside = Path.Combine(profile, "source-b", "excluded.sav");
            foreach (var file in targets) RejectReparse(file);
            RejectReparse(outside);
            Require(sources.All(source => Directory.GetFileSystemEntries(source).Length == 1)
                && File.ReadAllText(targets[0]) == "synthetic original A" && File.ReadAllText(targets[1]) == "synthetic original Z distinct"
                && File.ReadAllText(outside) == "synthetic other game B", "Unexpected synthetic sources.");
            var original = targets.Select(Digest).ToArray();
            var untouched = Digest(outside);
            evidence["ProfileId"] = profileId;
            evidence["PipeName"] = pipe;
            evidence["OriginalFirstSHA256"] = original[0];
            evidence["OriginalSecondSHA256"] = original[1];
            evidence["OtherGameSHA256"] = untouched;
            var desktop = Process.GetCurrentProcess();
            var window = Application.Current.MainWindow;
            Require(window != null && Eq(desktop.ProcessName, "Playnite.DesktopApp"), "Not isolated Playnite desktop.");
            evidence["HostPid"] = desktop.Id;
            await WaitFor(() => new WindowInteropHelper(window).Handle != IntPtr.Zero, "Host window unavailable.");
            OpenSaveCenter();
            FrameworkElement? shown = null;
            await WaitFor(() => (shown = Nodes(window!).OfType<FrameworkElement>()
                .FirstOrDefault(n => n.IsLoaded && n.IsVisible && n.GetType().FullName == "GameSaveCenter.Playnite.Views.DashboardView")) != null,
                "No visible production dashboard.");
            var dashboard = shown!;
            var assembly = dashboard.GetType().Assembly;
            var commit = Environment.GetEnvironmentVariable("GSC_BUILD_COMMIT");
            Require(ReferenceEquals(Window.GetWindow(dashboard), window) && !string.IsNullOrEmpty(commit)
                && assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true,
                "Wrong embedded product identity.");
            evidence["Commit"] = commit!;
            evidence["PluginSHA256"] = Digest(assembly.Location);
            view = dashboard;
            var vm = Value(dashboard, "ViewModelForAudit");
            var settings = Value(Value(dashboard, "PluginForAudit"), "Settings");
            foreach (var flag in new[] { "EnableCloudUpload", "EnableLocalMirror", "EnableMediaSync", "EnableProcessDetection", "EnableSessionSavePathDetection" })
                Require(Equals(Value(settings, flag), false), flag + " must be off.");
            Require(Eq(Value(settings, "LudusaviBackupDirectory") as string, archiveRoot)
                && Eq(Value(settings, "LudusaviExecutable") as string, Path.Combine(profile, "ludusavi", "ludusavi.exe"))
                && Eq(Value(settings, "MediaArchiveDirectory") as string, Path.Combine(profile, "fixture-media"))
                && string.IsNullOrEmpty(Value(settings, "RcloneDestination") as string)
                && string.IsNullOrEmpty(Value(settings, "RcloneExecutable") as string), "Unsafe production options.");
            RejectReparse(archiveRoot);
            Require(!Directory.EnumerateFileSystemEntries(archiveRoot).Any(), "Archive root is not fresh and empty.");

            bool Current(Guid id) => Equals(Value(vm, "IsBusy"), false) && GameIs(Value(vm, "SelectedGame"), id);
            async Task Select(Guid id, int expected)
            {
                Workspace(dashboard, "Saves");
                Set(vm, "SaveTabIndex", 0);
                object? game = null;
                await WaitFor(() => (game = Items(Value(vm, "GamePicker"), "Items").Select(x => Value(x, "Game"))
                    .SingleOrDefault(x => GameIs(x, id))) != null, "Owned game did not reach the picker.");
                Set(vm, "SelectedGame", game);
                await WaitFor(() => Current(id) && Equals(Value(vm, "BackupHistoryHasActiveFilters"), false)
                    && Convert.ToInt32(Value(vm, "BackupHistoryTotalCount")) == expected
                    && Grid(dashboard)?.Items.Count == expected
                    && Grid(dashboard)!.Items.Cast<object>().All(item => GameIs(item, id)), "Wrong game/history in the loaded production workspace.");
            }
            string CheckZip(object row, string[] hashes, long bytes)
            {
                var path = (string)Value(row, "ArchivePath");
                Require(GameIs(row, a) && IsChild(path, archiveRoot) && Eq(Path.GetFileName(path), Value(row, "BackupId") as string)
                    && Convert.ToInt32(Value(row, "FileCount")) == 2 && Convert.ToInt64(Value(row, "TotalBytes")) == bytes,
                    "Unexpected game/archive identity or manifest size.");
                RejectReparse(path);
                using var zip = ZipFile.OpenRead(path);
                var files = zip.Entries.Where(entry => entry.Name.Length != 0).ToArray();
                Require(files.Length == 2, "ZIP must contain both and only the two owned save files.");
                for (var i = 0; i < targets.Length; i++)
                {
                    var suffix = "/" + Path.GetFileName(sources[i]) + "/slot.sav";
                    var entry = files.Single(member => member.FullName.Replace('\\', '/').EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                    using var data = entry.Open();
                    Require(Hash(data) == hashes[i], "The named ZIP member does not match the owned file bytes.");
                }
                Require(files.Sum(file => file.Length) == bytes, "ZIP uncompressed size differs from the total.");
                return path;
            }
            long CurrentBytes() => targets.Sum(path => new FileInfo(path).Length);
            bool BytesMatch(string[] two) => targets.Select(Digest).SequenceEqual(two) && Digest(outside) == untouched;
            async Task<object> Backup(int count, string? previous = null)
            {
                ButtonBase? backup = null;
                await WaitFor(() => Current(a) && (backup = FindAction(dashboard, vm, "BackupSelectedCommand", "立即备份当前游戏")) != null,
                    "The production current-game backup button is unavailable.");
                Invoke(backup!);
                await WaitFor(() => Current(a) && Grid(dashboard)?.Items.Count == count
                    && Grid(dashboard)!.Items.Cast<object>().All(item => GameIs(item, a)), "Automatic history did not surface the new version.", 100);
                return Grid(dashboard)!.Items.Cast<object>().Single(item => !Equals(Value(item, "BackupId"), previous));
            }

            evidence["Stage"] = "production-backup-v1";
            await Select(a, 0);
            Capture(dashboard, directory, "backup-smoke-00-empty");
            var first = await Backup(1);
            var firstId = (string)Value(first, "BackupId");
            var firstZip = CheckZip(first, original, CurrentBytes());
            var firstDigest = Digest(firstZip);
            evidence["BackupId"] = firstId;
            evidence["BackupSHA256"] = firstDigest;
            await Reveal(dashboard, a, firstId);
            Capture(dashboard, directory, "backup-smoke-01-two-payloads");
            evidence["Stage"] = "production-backup-v2";
            await Task.Delay(1150);
            File.WriteAllText(targets[0], "version two synthetic A", new UTF8Encoding(false));
            File.WriteAllText(targets[1], "version two synthetic Z distinct", new UTF8Encoding(false));
            var versionTwo = targets.Select(Digest).ToArray();
            var second = await Backup(2, firstId);
            var secondId = (string)Value(second, "BackupId");
            var secondZip = CheckZip(second, versionTwo, CurrentBytes());
            var secondDigest = Digest(secondZip);
            evidence["SecondBackupId"] = secondId;
            evidence["SecondBackupSHA256"] = secondDigest;
            Capture(dashboard, directory, "backup-smoke-02-second-version");
            evidence["Stage"] = "reopen-two-version-history";
            Workspace(dashboard, "Overview");
            await WaitFor(() => Grid(dashboard) == null, "Production history stayed open after navigating away.");
            await Select(b, 0);
            await Select(a, 2);
            await Reveal(dashboard, a, firstId);
            await Reveal(dashboard, a, secondId);
            Capture(dashboard, directory, "backup-smoke-03-reopened");
            Require(BytesMatch(versionTwo), "Owned sources changed while verifying history.");

            evidence["Stage"] = "prepare-unbacked-live-state";
            // Do not mistake this positive scenario for the exact-current=v2 refusal.
            // Keep the entire version-two source trees and create new isolated targets.
            for (var i = 0; i < sources.Length; i++)
            {
                RejectReparse(sources[i]);
                var preserved = Path.Combine(profile, "preserved-source-" + i);
                Require(!Directory.Exists(preserved) && !File.Exists(preserved), "A staging folder already exists.");
                Directory.Move(sources[i], preserved);
                Directory.CreateDirectory(sources[i]);
                RejectReparse(sources[i]);
                File.WriteAllText(targets[i], "unbacked live version after v2 to protect " + i + new string('x', i), new UTF8Encoding(false));
            }
            var live = targets.Select(Digest).ToArray();
            var liveBytes = CurrentBytes();
            evidence["LiveFirstSHA256"] = live[0];
            evidence["LiveSecondSHA256"] = live[1];

            bool CorrectSelection() => GameIs(Value(vm, "SelectedGame"), a)
                && Equals(Value(Value(vm, "SelectedBackup"), "BackupId"), firstId);
            bool ExactTargets(TextBox? control)
            {
                if (control?.IsVisible != true || !control.IsLoaded || PresentationSource.FromVisual(control) == null) return false;
                var displayed = control.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(path => path.Trim().Replace('/', '\\').TrimEnd('\\')).ToArray();
                return displayed.Length == sources.Length
                    && new HashSet<string>(displayed, StringComparer.OrdinalIgnoreCase).SetEquals(sources);
            }
            async Task<Button> OpenExactRestore()
            {
                Grid(dashboard)!.SelectedItem = await Reveal(dashboard, a, firstId);
                ButtonBase? restore = FindAction(dashboard, vm, "RestoreCommand", "安全恢复所选版本");
                if (restore == null)
                {
                    var details = Nodes(dashboard).OfType<ButtonBase>().FirstOrDefault(x => x.Name == "SaveHistoryCompactDetailsButton"
                        && x.IsVisible && x.IsEnabled && (x.Content as string)?.StartsWith("查看版本详情", StringComparison.Ordinal) == true);
                    if (details != null) Invoke(details);
                }
                await WaitFor(() => Current(a) && CorrectSelection()
                    && (restore = FindAction(dashboard, vm, "RestoreCommand", "安全恢复所选版本")) != null,
                    "The production restore button or exact selection was unavailable.");
                Invoke(restore!);
                Button? confirm = null;
                var samples = 0;
                await WaitFor(() =>
                {
                    var title = dashboard.FindName("DialogTitleText") as TextBlock;
                    var cancel = dashboard.FindName("DialogCancelButton") as Button;
                    confirm = dashboard.FindName("DialogConfirmButton") as Button;
                    var targetDirectories = dashboard.FindName("DialogRestoreTargetDirectories") as TextBox;
                    var isRestoreDialog = title?.Text == "GameSaveCenter 安全恢复"
                        && confirm?.IsVisible == true && confirm.IsEnabled && Equals(confirm.Content, "开始安全恢复")
                        && cancel?.IsVisible == true && cancel.IsEnabled && Equals(cancel.Content, "取消");
                    pendingCancel = isRestoreDialog ? cancel : null;
                    var exact = isRestoreDialog && CorrectSelection() && ExactTargets(targetDirectories);
                    samples = exact ? samples + 1 : 0;
                            evidence["RestoreConfirmationMatchingSamples"] = samples;
                    return samples >= 2;
                }, "The production dialog did not resolve exactly the two owned restore destinations.");
                Require(CorrectSelection() && ExactTargets(dashboard.FindName("DialogRestoreTargetDirectories") as TextBox)
                    && BytesMatch(live), "Scope or live bytes changed before explicit confirmation.");
                return confirm!;
            }

            evidence["Stage"] = "cancel-production-restore";
            await OpenExactRestore();
            Capture(dashboard, directory, "backup-smoke-04-cancel-preview");
            Invoke(pendingCancel!);
            await WaitFor(() => Current(a) && (dashboard.FindName("DialogConfirmButton") as Button)?.IsVisible != true,
                "Cancelling the production dialog did not return to history.");
            pendingCancel = null;
            Require(BytesMatch(live) && Grid(dashboard)?.Items.Count == 2
                && Directory.GetFiles(archiveRoot, "*.zip", SearchOption.AllDirectories).Length == 2
                && Digest(firstZip) == firstDigest && Digest(secondZip) == secondDigest, "Cancel affected files or archives.");
            evidence["CancelWroteNothing"] = true;

            evidence["Stage"] = "confirm-production-restore";
            var verifiedConfirm = await OpenExactRestore();
            Capture(dashboard, directory, "backup-smoke-05-two-exact-targets");
            Require(CorrectSelection() && ExactTargets(dashboard.FindName("DialogRestoreTargetDirectories") as TextBox)
                && BytesMatch(live), "Refusing to confirm a different action or target.");
            Invoke(verifiedConfirm);
            pendingCancel = null;
            await WaitFor(() => Current(a) && targets.All(File.Exists) && BytesMatch(original), "Real restore did not recover both SHA-256 values.", 100);
            Workspace(dashboard, "Overview");
            await WaitFor(() => Grid(dashboard) == null, "Production history stayed open after navigating away.");
            await Select(b, 0);
            await Select(a, 3);
            var safety = Grid(dashboard)!.Items.Cast<object>().Single(item =>
                GameIs(item, a) && Equals(Value(item, "IsPreRestore"), true) && Equals(Value(item, "IsLocked"), true));
            var safeZip = CheckZip(safety, live, liveBytes);
            var safeId = (string)Value(safety, "BackupId");
            Require(safeId != firstId && safeId != secondId && Digest(firstZip) == firstDigest && Digest(secondZip) == secondDigest
                && Digest(Path.Combine(profile, "preserved-source-0", "slot.sav")) == versionTwo[0]
                && Digest(Path.Combine(profile, "preserved-source-1", "slot.sav")) == versionTwo[1]
                && sources.All(source => Directory.GetFileSystemEntries(source).Length == 1) && BytesMatch(original),
                "Canonical archive, preserved sources, or restore scope changed.");
            await Reveal(dashboard, a, safeId);
            Capture(dashboard, directory, "backup-smoke-06-restored");
            evidence["LockedPreRestoreFiles"] = (int)Value(safety, "FileCount");
            evidence["LockedPreRestoreBytes"] = liveBytes;
            evidence["LockedPreRestoreId"] = safeId;
            evidence["LockedPreRestoreSHA256"] = Digest(safeZip);
            evidence["RestoredFirstSHA256"] = Digest(targets[0]);
            evidence["RestoredSecondSHA256"] = Digest(targets[1]);
            evidence["OtherGameFinalSHA256"] = Digest(outside);
            evidence["Stage"] = "complete";
            evidence["Status"] = "passed";
        }
        catch (Exception exception)
        {
            evidence["Diagnostic"] = exception.GetBaseException().Message;
            if (pendingCancel?.IsVisible == true && pendingCancel.IsEnabled)
            {
                try { Invoke(pendingCancel); }
                catch { /* No fallback to physical/system inputs. */ }
            }
            if (view?.IsVisible == true)
            {
                try { Capture(view, directory, "backup-smoke-failed"); }
                catch { /* Preserve original diagnosis. */ }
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
                    global::Playnite.SDK.LogManager.GetLogger().Warn("Dual restore fixture did not publish its result: " + exception.Message);
                }
            }
        }
    }
}
