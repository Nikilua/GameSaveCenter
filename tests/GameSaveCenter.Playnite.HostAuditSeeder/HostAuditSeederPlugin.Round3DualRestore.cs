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
        var equalPhase = Environment.GetEnvironmentVariable("GSC_ROUND4_EQUAL_RESTORE_PHASE");
        var equal = equalPhase == "before" || equalPhase == "after";
        if (!string.IsNullOrEmpty(equalPhase) && !equal) return;
        var restart = equalPhase == "after";
        var stem = equal ? "round4-equal-restore" : "backup-smoke";
        var evidence = new Dictionary<string, object>
        {
            ["RunId"] = runId, ["Status"] = "failed", ["Fixture"] = equal ? "two-native-paths-equal-current-v2" : "two-preconfigured-native-save-paths",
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
            resultPath = Path.Combine(directory, equal ? stem + "-" + equalPhase + ".json" : stem + ".json");
            if (equal)
            {
                Require(Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") == "dot/ui-blueprint-20261215"
                    && Environment.GetEnvironmentVariable("GITHUB_BASE_REF") == "main"
                    && Guid.TryParseExact(Environment.GetEnvironmentVariable("GSC_ROUND4_EQUAL_RESTORE_LAUNCH_ID"), "D", out var nonce)
                    && nonce != Guid.Empty, "Untrusted equal-current fixture or missing launch nonce.");
                evidence["Phase"] = equalPhase!;
                evidence["LaunchId"] = Environment.GetEnvironmentVariable("GSC_ROUND4_EQUAL_RESTORE_LAUNCH_ID")!;
            }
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
                && (restart || File.ReadAllText(targets[0]) == "synthetic original A" && File.ReadAllText(targets[1]) == "synthetic original Z distinct")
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
            if (!restart)
                Require(!Directory.EnumerateFileSystemEntries(archiveRoot).Any(), "Archive root is not fresh and empty.");

            bool Current(Guid id) => Equals(Value(vm, "IsBusy"), false) && GameIs(Value(vm, "SelectedGame"), id);
            async Task Select(Guid id, int expected)
            {
                Workspace(dashboard, "Saves");
                Set(vm, "SaveTabIndex", 0);
                object? game = null;
                await WaitFor(() => (game = Items(Value(vm, "GamePicker"), "Items").Select(x => Value(x, "Game"))
                    .SingleOrDefault(x => GameIs(x, id))) != null, "Owned game did not reach the picker.");
                if (equal)
                    Require(Equals(Value(game, "Name"), "GSC Audit Synthetic 001")
                        && (id != b || Equals(Value(game, "PlatformDisplay"), "Steam")),
                        "The production picker did not resolve the owned same-name identities and B's distinct platform.");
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
                // The pinned CLI publishes a display path with '/' separators on Windows.
                // Keep the already validated path in the filesystem representation for exact set comparisons.
                return Path.GetFullPath(path);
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

            string[] ZipPaths() => Directory.GetFiles(archiveRoot, "*.zip", SearchOption.AllDirectories);
            bool TwoExactZips(string first, string second)
            {
                var files = ZipPaths();
                return files.Length == 2 && !Eq(first, second)
                    && new HashSet<string>(files.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase)
                        .SetEquals(new[] { first, second });
            }

            async Task ProveReusedRow(string id)
            {
                var row = await Reveal(dashboard, a, id);
                Require(Equals(Value(row, "IsReusedRestoreProtection"), true) && Equals(Value(row, "IsLocked"), true)
                    && Equals(Value(row, "IsPreRestore"), false) && Equals(Value(row, "BackupTypeDisplay"), "复用保护版本")
                    && Equals(Value(row, "LockStateDisplay"), "已锁定"), "Existing v2 is not marked as locked reused protection.");
                var grid = Grid(dashboard)!;
                grid.SelectedItem = row;
                bool Shows(string prefix) => grid.ItemContainerGenerator.ContainerFromItem(row) is DataGridRow visual
                    && Nodes(visual).OfType<TextBlock>().Any(text =>
                        text.IsVisible && text.IsLoaded && text.ActualWidth > 0 && text.Text.StartsWith(prefix, StringComparison.Ordinal));
                await WaitFor(() => Shows("复用保护版本"), "The realised row did not display the reused-protection type.");
                var state = grid.Columns.Single(column => Equals(column.Header, "状态"));
                grid.ScrollIntoView(row, state);
                grid.UpdateLayout();
                await WaitFor(() => Shows("已锁定"), "The realised row did not display its locked state.");
                evidence["ReusedProtectionId"] = id;
                evidence["ReusedProtectionLocked"] = true;
                evidence["ReusedProtectionIsPreRestore"] = false;
                evidence["ReusedProtectionTypeLabel"] = "复用保护版本";
                evidence["ReusedProtectionLockLabel"] = "已锁定";
                evidence["CanonicalZipCountBeforeUndo"] = 2;
            }

            if (restart)
            {
                evidence["Stage"] = "verify-real-restart-and-protected-v2";
                var previous = Path.Combine(directory, stem + "-before.json");
                RejectReparse(previous);
                Dictionary<string, object> receipt;
                using (var stream = File.OpenRead(previous)) receipt = (Dictionary<string, object>)Json().ReadObject(stream);
                string Prior(string key) => (string)receipt[key];
                Require(Prior("Status") == "passed" && Prior("Stage") == "complete" && Prior("Phase") == "before"
                    && Prior("RunId") == runId && Prior("ProfileId") == profileId && Prior("PipeName") == pipe
                    && Prior("A") == a.ToString("D") && Prior("B") == b.ToString("D") && Prior("Commit") == commit
                    && Prior("PluginSHA256") == (string)evidence["PluginSHA256"] && Prior("LaunchId") != (string)evidence["LaunchId"]
                    && Convert.ToInt32(receipt["HostPid"]) != desktop.Id,
                    "The paired prior-launch receipt has the wrong identity or did not complete.");
                var previousId = Prior("BackupId");
                var v2Id = Prior("SecondBackupId");
                var v1 = new[] { Prior("OriginalFirstSHA256"), Prior("OriginalSecondSHA256") };
                var v2 = new[] { Prior("VersionTwoFirstSHA256"), Prior("VersionTwoSecondSHA256") };
                Require(previousId != v2Id && v1.Zip(v2, (x, y) => x != y).All(x => x)
                    && BytesMatch(v1) && untouched == Prior("OtherGameSHA256"),
                    "Reopened process did not see the restored v1 payload and untouched same-name neighbor.");
                await Select(b, 0);
                await Select(a, 2);
                var versionOne = await Reveal(dashboard, a, previousId);
                var versionTwoRow = await Reveal(dashboard, a, v2Id);
                var zipOne = CheckZip(versionOne, v1, Convert.ToInt64(receipt["VersionOneBytes"]));
                var zipTwo = CheckZip(versionTwoRow, v2, Convert.ToInt64(receipt["VersionTwoBytes"]));
                Require(TwoExactZips(zipOne, zipTwo) && Digest(zipOne) == Prior("BackupSHA256")
                    && Digest(zipTwo) == Prior("SecondBackupSHA256")
                    && Grid(dashboard)!.Items.Cast<object>().All(item => Equals(Value(item, "IsPreRestore"), false)),
                    "Exactly the original two unchanged ZIPs must survive the independent restart; no PreRestore may exist yet.");
                await ProveReusedRow(v2Id);
                Capture(dashboard, directory, stem + "-07-restarted-locked-v2");

                evidence["Stage"] = "confirm-production-undo";
                ButtonBase? undo = FindAction(dashboard, vm, "UndoRestoreCommand", "撤销最近恢复");
                if (undo == null)
                {
                    var details = Nodes(dashboard).OfType<ButtonBase>().FirstOrDefault(x =>
                        (x.Name == "SaveHistoryCompactDetailsButton" || x.Name == "SaveHistoryWideDetailsButton")
                        && x.IsVisible && x.IsEnabled && (x.Content as string)?.StartsWith("查看版本详情", StringComparison.Ordinal) == true);
                    if (details != null) Invoke(details);
                }
                await WaitFor(() => Current(a) && (undo = FindAction(dashboard, vm, "UndoRestoreCommand", "撤销最近恢复")) != null,
                    "The real Undo button did not enable for the persisted reused protection.");
                Require(BytesMatch(v1) && TwoExactZips(zipOne, zipTwo), "Owned contents changed before Undo.");
                Invoke(undo!);
                Button? confirmUndo = null;
                bool ExactUndo()
                {
                    var title = dashboard.FindName("DialogTitleText") as TextBlock;
                    var message = dashboard.FindName("DialogMessageText") as TextBlock;
                    confirmUndo = dashboard.FindName("DialogConfirmButton") as Button;
                    var cancel = dashboard.FindName("DialogCancelButton") as Button;
                    var active = title?.Text == "撤销恢复" && confirmUndo?.IsVisible == true && confirmUndo.IsEnabled
                        && Equals(confirmUndo.Content, "撤销恢复") && cancel?.IsVisible == true && cancel.IsEnabled
                        && Equals(cancel.Content, "取消");
                    pendingCancel = active ? cancel : null;
                    return active && message?.Text.Contains("游戏：GSC Audit Synthetic 001") == true
                        && message.Text.Contains("并先保护当前存档") && GameIs(Value(vm, "SelectedGame"), a);
                }
                await WaitFor(ExactUndo, "The real dangerous Undo confirmation did not identify game A.");
                Capture(dashboard, directory, stem + "-08-undo-confirm");
                Require(ExactUndo() && BytesMatch(v1) && TwoExactZips(zipOne, zipTwo)
                    && Digest(zipOne) == Prior("BackupSHA256") && Digest(zipTwo) == Prior("SecondBackupSHA256"),
                    "Refusing to confirm changed or unauthorized Undo.");
                Invoke(confirmUndo!);
                pendingCancel = null;
                await WaitFor(() => Current(a) && targets.All(File.Exists) && BytesMatch(v2),
                    "Production Undo did not restore both exact v2 hashes.", 100);
                Require(Digest(zipOne) == Prior("BackupSHA256") && Digest(zipTwo) == Prior("SecondBackupSHA256")
                    && sources.All(source => Directory.GetFileSystemEntries(source).Length == 1), "Undo modified a canonical ZIP or left unexpected targets.");
                Capture(dashboard, directory, stem + "-09-undone-v2");
                evidence["BackupId"] = previousId;
                evidence["SecondBackupId"] = v2Id;
                evidence["BackupSHA256"] = Digest(zipOne);
                evidence["SecondBackupSHA256"] = Digest(zipTwo);
                evidence["VersionTwoFirstSHA256"] = v2[0];
                evidence["VersionTwoSecondSHA256"] = v2[1];
                evidence["UndoneFirstSHA256"] = Digest(targets[0]);
                evidence["UndoneSecondSHA256"] = Digest(targets[1]);
                evidence["OtherGameFinalSHA256"] = Digest(outside);
                evidence["ArchiveCountAfterUndo"] = ZipPaths().Length;
                evidence["UndoThroughProductionUI"] = true;
                evidence["Status"] = "passed";
                evidence["Stage"] = "complete";
                return;
            }

            evidence["Stage"] = "production-backup-v1";
            await Select(a, 0);
            Capture(dashboard, directory, stem + "-00-empty");
            var first = await Backup(1);
            var firstId = (string)Value(first, "BackupId");
            var firstBytes = CurrentBytes();
            var firstZip = CheckZip(first, original, firstBytes);
            var firstDigest = Digest(firstZip);
            evidence["BackupId"] = firstId;
            evidence["BackupSHA256"] = firstDigest;
            await Reveal(dashboard, a, firstId);
            Capture(dashboard, directory, stem + "-01-two-payloads");
            evidence["Stage"] = "production-backup-v2";
            await Task.Delay(1150);
            File.WriteAllText(targets[0], "version two synthetic A", new UTF8Encoding(false));
            File.WriteAllText(targets[1], "version two synthetic Z distinct", new UTF8Encoding(false));
            var versionTwo = targets.Select(Digest).ToArray();
            var second = await Backup(2, firstId);
            var secondId = (string)Value(second, "BackupId");
            var secondBytes = CurrentBytes();
            var secondZip = CheckZip(second, versionTwo, secondBytes);
            var secondDigest = Digest(secondZip);
            evidence["SecondBackupId"] = secondId;
            evidence["SecondBackupSHA256"] = secondDigest;
            if (equal)
            {
                evidence["VersionOneBytes"] = firstBytes;
                evidence["VersionTwoBytes"] = secondBytes;
                evidence["VersionTwoFirstSHA256"] = versionTwo[0];
                evidence["VersionTwoSecondSHA256"] = versionTwo[1];
                evidence["InitialArchiveCount"] = ZipPaths().Length;
                evidence["V2InitiallyLocked"] = Value(second, "IsLocked");
                evidence["V2InitiallyReused"] = Value(second, "IsReusedRestoreProtection");
                Require(firstId != secondId && original.Zip(versionTwo, (x, y) => x != y).All(x => x),
                    "The two original backup IDs or payload hashes are not distinct.");
                Require(TwoExactZips(firstZip, secondZip), "The two checked ZIPs do not equal the owned archive inventory.");
                Require(Equals(evidence["V2InitiallyLocked"], false) && Equals(evidence["V2InitiallyReused"], false),
                    "V2 is already locked or marked as reused before the restore.");
            }
            Capture(dashboard, directory, stem + "-02-second-version");
            evidence["Stage"] = "reopen-two-version-history";
            Workspace(dashboard, "Overview");
            await WaitFor(() => Grid(dashboard) == null, "Production history stayed open after navigating away.");
            await Select(b, 0);
            await Select(a, 2);
            await Reveal(dashboard, a, firstId);
            await Reveal(dashboard, a, secondId);
            Capture(dashboard, directory, stem + "-03-reopened");
            Require(BytesMatch(versionTwo), "Owned sources changed while verifying history.");

            evidence["Stage"] = equal ? "verify-live-equals-v2" : "prepare-unbacked-live-state";
            if (equal)
            {
                Require(BytesMatch(versionTwo) && TwoExactZips(firstZip, secondZip)
                    && Digest(firstZip) == firstDigest && Digest(secondZip) == secondDigest, "Live files must still be exactly v2.");
                evidence["V2EqualBeforeRestore"] = true;
            }
            // Only the legacy positive makes a third, genuinely unbacked live version.
            for (var i = 0; !equal && i < sources.Length; i++)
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
            Capture(dashboard, directory, stem + "-04-cancel-preview");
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
            Capture(dashboard, directory, stem + "-05-two-exact-targets");
            Require(CorrectSelection() && ExactTargets(dashboard.FindName("DialogRestoreTargetDirectories") as TextBox)
                && BytesMatch(live), "Refusing to confirm a different action or target.");
            Invoke(verifiedConfirm);
            pendingCancel = null;
            await WaitFor(() => Current(a) && targets.All(File.Exists) && BytesMatch(original), "Real restore did not recover both SHA-256 values.", 100);
            Workspace(dashboard, "Overview");
            await WaitFor(() => Grid(dashboard) == null, "Production history stayed open after navigating away.");
            await Select(b, 0);
            await Select(a, equal ? 2 : 3);
            if (equal)
            {
                var checkedOne = await Reveal(dashboard, a, firstId);
                var checkedTwo = await Reveal(dashboard, a, secondId);
                Require(Eq(CheckZip(checkedOne, original, firstBytes), firstZip)
                    && Eq(CheckZip(checkedTwo, versionTwo, secondBytes), secondZip)
                    && TwoExactZips(firstZip, secondZip) && Digest(firstZip) == firstDigest && Digest(secondZip) == secondDigest
                    && Grid(dashboard)!.Items.Cast<object>().All(item => Equals(Value(item, "IsPreRestore"), false))
                    && sources.All(source => Directory.GetFileSystemEntries(source).Length == 1) && BytesMatch(original),
                    "The exact-current restore did not preserve the two canonical archives, v1 targets and B.");
                await ProveReusedRow(secondId);
                Capture(dashboard, directory, stem + "-06-restored-locked-v2");
                evidence["RestoredFirstSHA256"] = Digest(targets[0]);
                evidence["RestoredSecondSHA256"] = Digest(targets[1]);
                evidence["OtherGameFinalSHA256"] = Digest(outside);
                evidence["Stage"] = "complete";
                evidence["Status"] = "passed";
                return;
            }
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
            Capture(dashboard, directory, stem + "-06-restored");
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
                try { Capture(view, directory, stem + "-" + (equal ? equalPhase + "-" : "") + "failed"); }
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
