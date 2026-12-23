using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using TrainerButton = GameSaveCenter.Playnite.Controls.Button;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // The only caller has already verified the exact hosted profile, private Worker,
    // fresh A0/B1 fixture, and both ordinary original frames. Only the Light wide lane
    // may exercise absent/available again; Dark's separate draft probe is unaffected.
    private static async Task CaptureV6MissingInertFileAsync(DashboardView dashboard, TrainerCenterView view,
        TabControl tabs, TabItem bound, ListBox list, string outputRoot, string profile, string source,
        string commit, Guid run, Guid a, Guid b, string toolId, string versionId, string digest, Process host)
    {
        const string expectedHash = "8C3426EFBE49A7F925E7C5752F93096574CEDE5C5F4462A9C8661C640A901E19";
        const string readyMessage = "所选版本文件已就绪";
        const string missingMessage = "文件缺失。可回到导入区重新导入该工具。";
        var actionBudget = TimeSpan.FromSeconds(6);
        var cleanupBudget = TimeSpan.FromSeconds(3);
        var action = Stopwatch.StartNew();
        var model = dashboard.ViewModelForAudit;
        var frames = new List<object>();
        var status = "not-verified";
        var stage = "preflight";
        string? failure = null, cleanupFailure = null, evidence = null, parked = null;
        bool moved = false, restored = false, beforeScope = false, missingScope = false, restoredScope = false;
        int reloads = 0;
        var availability = view.FindName("TrainerVersionAvailability") as TextBlock;
        var launch = view.FindName("TrainerLaunchGameToolButton") as TrainerButton;

        try
        {
            var nextEvidence = Path.Combine(outputRoot, "v6-trainer-missing-file");
            var expectedOutput = Path.Combine(Path.GetFullPath(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? ""),
                "artifacts", "ui-qa", "blueprint-host");
            Require(PickerEqualPath(outputRoot, expectedOutput) && IsV6PlainDescendant(nextEvidence, outputRoot)
                && IsAbsent(nextEvidence), "unverified-or-reused-evidence-directory");
            Directory.CreateDirectory(nextEvidence);
            evidence = nextEvidence;
            Require(DateTime.UtcNow - host.StartTime.ToUniversalTime() + actionBudget + cleanupBudget < TimeSpan.FromSeconds(132),
                "not-enough-original-host-report-time");
            Require(run != Guid.Empty && a != Guid.Empty && b != Guid.Empty && a != b &&
                Guid.TryParseExact(toolId, "N", out _) && Guid.TryParseExact(versionId, "N", out _)
                && string.Equals(digest, expectedHash, StringComparison.OrdinalIgnoreCase), "inert-fixture-identity-invalid");

            var seed = Path.Combine(profile, "audit-fixtures");
            var exactSource = Path.Combine(seed, "gsc-v6-inert.ct");
            parked = Path.Combine(seed, "gsc-v6-inert." + run.ToString("N") + ".audit-parked");
            Require(PickerEqualPath(source, exactSource) && IsV6PlainDescendant(source, profile)
                && IsV6PlainDescendant(parked, profile) && IsAbsent(parked)
                && SameInertBytes(source), "inert-file-or-sibling-not-safe");

            stage = "verify-real-ready-before";
            await VerifyWorkerAsync(available: true, action, actionBudget);
            beforeScope = true;
            await WaitForUiAsync(available: true, action, actionBudget);

            stage = "park-known-inert-file";
            // Same directory + two-argument Move: no copy, deletion, or overwrite.
            Limit(action, actionBudget);
            Require(HasOriginalMount() && IsV6PlainDescendant(source, profile) && IsV6PlainDescendant(parked, profile)
                && SameInertBytes(source) && IsAbsent(parked), "inert-file-changed-before-move");
            File.Move(source, parked);
            moved = true;
            Require(IsAbsent(source) && SameInertBytes(parked), "parked-file-or-original-path-mismatch");

            stage = "read-private-worker-missing";
            await VerifyWorkerAsync(available: false, action, actionBudget);
            missingScope = true;

            stage = "refresh-and-capture-production-missing";
            await ReloadProductionAsync(available: false, action, actionBudget);
            Capture("missing", available: false, action, actionBudget);
        }
        catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
        {
            failure = Failure(ex);
        }
        finally
        {
            if (moved && parked != null)
            {
                var cleanup = Stopwatch.StartNew();
                try
                {
                    // Restore before awaiting anything, even when the probe timed out.
                    // If the original is unexpectedly occupied, leave the exact parked
                    // bytes in place and report failure; never overwrite either path.
                    Require(IsV6PlainDescendant(source, profile) && IsV6PlainDescendant(parked, profile)
                        && IsAbsent(source) && SameInertBytes(parked), "restore-precondition-failed-parked-file-retained");
                    File.Move(parked, source);
                    restored = IsAbsent(parked) && SameInertBytes(source);
                    Require(restored, "restored-original-path-or-bytes-not-verified");
                    await VerifyWorkerAsync(available: true, cleanup, cleanupBudget);
                    restoredScope = true;
                    await ReloadProductionAsync(available: true, cleanup, cleanupBudget);
                    if (failure == null)
                    {
                        Capture("restored", available: true, cleanup, cleanupBudget);
                        status = "verified";
                        stage = "complete";
                    }
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    cleanupFailure = Failure(ex);
                }
            }

            if (evidence != null)
            {
                try
                {
                    UiDiagnosticsExporters.WriteJson(new { Status = status, Stage = stage, Failure = failure, CleanupFailure = cleanupFailure,
                        Commit = commit, Run = run, Theme = "Light", A = a, B = b, ToolId = toolId, VersionId = versionId, FileSha256 = digest,
                        Source = "EmbeddedPlaynite-ProductionTrainer-RealPrivateWorker-AtomicInertFileMove",
                        BeforeWorkerA0B1Ready = beforeScope, MissingWorkerA0B1 = missingScope, RestoredWorkerA0B1Ready = restoredScope,
                        FileParked = moved, OriginalPathAndBytesRestored = moved ? restored : (bool?)null,
                        ParkedLeaf = moved ? Path.GetFileName(parked) : null, ProductionReadInvocations = reloads,
                        LaunchInvoked = false, RelocateInvoked = false, WorkerMutationInvoked = false,
                        ElapsedMs = action.ElapsedMilliseconds, Frames = frames }, Path.Combine(evidence, "missing-file.json"));
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    Logger.Warn("Optional V6 inert-file receipt failed: " + ex.GetType().Name);
                }
            }
        }

        bool HasOriginalMount() => model.CurrentWorkspace == WorkspaceKind.Trainers && view.IsVisible && tabs.IsVisible
            && ReferenceEquals(tabs.SelectedItem, bound) && list.IsVisible && list.Items.Count == 1
            && Guid.TryParse(model.SelectedGame?.PlayniteId, out var selected) && selected == b
            && dashboard.ActualWidth >= 1279 && dashboard.ActualWidth <= 1281
            && dashboard.ActualHeight >= 799 && dashboard.ActualHeight <= 801;

        bool SameVersion(GameToolVersionDto? value, bool available) => value != null && value.ToolId == toolId
            && value.VersionId == versionId && value.VersionName == "V6 Local Fixture"
            && value.IsAvailable == available && PickerEqualPath(value.EntryPath, source)
            && string.Equals(value.FileSha256, digest, StringComparison.OrdinalIgnoreCase);

        bool SameTool(GameToolDto? value, bool available) => value != null && value.ToolId == toolId
            && value.PlayniteId == b.ToString("D") && value.ToolType == GameToolType.CheatTable
            && value.SourceType == GameToolSourceType.Manual && value.DisplayName == "GSC Audit 空白工具"
            && !value.Enabled && !value.AutoStart && !value.RequiresAdmin && !value.CloseOnGameExit
            && !value.IsExternalReference && value.ActiveVersionId == versionId
            && value.Versions.Count == 1 && SameVersion(value.ActiveVersion, available);

        bool SameInertBytes(string path)
        {
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                return false;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length != 81) return false; // Guard the byte length of the exact inert source.
            using var sha = SHA256.Create();
            return string.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""), expectedHash, StringComparison.Ordinal);
        }

        async Task VerifyWorkerAsync(bool available, Stopwatch clock, TimeSpan budget)
        {
            Task<GameToolDto[]> Read(Guid id) => dashboard.PluginForAudit.RequestAsync<GameToolDto[]>(MessageTypes.ListGameTools,
                new GameQueryDto { PlayniteId = id.ToString("D") }, Limit(clock, budget));
            var storedB = await Read(b);
            var storedA = await Read(a);
            Require(storedA.Length == 0 && storedB.Length == 1 && SameTool(storedB[0], available),
                available ? "worker-did-not-report-exact-ready-b-and-empty-a" : "worker-did-not-report-exact-missing-b-and-empty-a");
        }

        async Task ReloadProductionAsync(bool available, Stopwatch clock, TimeSpan budget)
        {
            await UntilAsync(() => HasOriginalMount() && !model.IsBusy && model.LoadDetailsCommand.CanExecute(null),
                clock, budget, "original-mounted-trainer-read-unavailable");
            reloads++;
            model.LoadDetailsCommand.Execute(null);
            await WaitForUiAsync(available, clock, budget);
        }

        Task WaitForUiAsync(bool available, Stopwatch clock, TimeSpan budget) =>
            UntilAsync(() => UiMatches(available), clock, budget,
                available ? "production-ready-state-not-observed" : "production-missing-state-not-observed");

        bool UiMatches(bool available)
        {
            if (!HasOriginalMount() || model.IsBusy || !SameTool(model.SelectedGameTool, available)
                || !SameVersion(model.SelectedGameToolVersion, available)
                || list.SelectedItem is not GameToolDto item || !SameTool(item, available)
                || availability == null || launch == null)
                return false;
            var state = availability.Text;
            var row = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
            return state == (available ? readyMessage : missingMessage)
                && AutomationProperties.GetName(availability) == state && HasHostedViewportArea(availability, dashboard)
                && launch.IsEnabled == available && model.LaunchGameToolCommand.CanExecute(null) == available
                && HasHostedViewportArea(launch, dashboard)
                && !FindVisualChildren<TrainerButton>(view).Any(x => x.IsVisible
                    && AutomationProperties.GetName(x) == "重新定位所选外部启动项")
                && row != null && HasHostedViewportArea(row, dashboard)
                && FindVisualChildren<TextBlock>(row).Any(t => t.Text == item.FileStateDisplay && HasHostedViewportArea(t, dashboard));
        }

        async Task UntilAsync(Func<bool> done, Stopwatch clock, TimeSpan budget, string failureReason)
        {
            var render = Stopwatch.StartNew();
            var remaining = Limit(clock, budget);
            if (done()) return;
            while (await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, render, remaining, _ => { }, "v6-inert-file"))
                if (done()) return;
            throw new TimeoutException(failureReason);
        }

        void Capture(string name, bool available, Stopwatch clock, TimeSpan budget)
        {
            Limit(clock, budget);
            Require(UiMatches(available), "production-state-changed-before-frame");
            var file = name + ".png";
            var path = Path.Combine(evidence!, file);
            UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
            Limit(clock, budget);
            using var sha = SHA256.Create();
            frames.Add(new { Image = file, PngSha256 = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""),
                Actual = new { dashboard.ActualWidth, dashboard.ActualHeight },
                InspectorState = availability!.Text, RowState = model.SelectedGameTool.FileStateDisplay,
                LaunchEnabled = launch!.IsEnabled, RelocateVisible = false, Available = available });
        }

        static bool IsAbsent(string path)
        {
            try { File.GetAttributes(path); return false; }
            catch (FileNotFoundException) { return true; }
        }

        static void Require(bool observed, string reason)
        {
            if (!observed) throw new InvalidOperationException(reason);
        }

        static TimeSpan Limit(Stopwatch clock, TimeSpan budget)
        {
            var left = budget - clock.Elapsed;
            if (left <= TimeSpan.Zero) throw new TimeoutException("v6-inert-file-independent-budget");
            return left < TimeSpan.FromSeconds(1.5) ? left : TimeSpan.FromSeconds(1.5);
        }

        static string Failure(Exception ex) =>
            ex is InvalidOperationException or TimeoutException ? ex.Message : ex.GetType().Name;
    }
}
