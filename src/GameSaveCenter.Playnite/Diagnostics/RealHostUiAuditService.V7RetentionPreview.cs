using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // One opt-in, read-only production action after the original P2 captures. A1/B7
    // are indexed visual fixtures, not ZIP/restore proof. Never apply retention here.
    private static async Task CaptureHostedV7RetentionPreviewAsync(DashboardView dashboard, Window window,
        string outputRoot, string theme, Guid fixtureGame, JObject fixture)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") != "after-light-reduced"
            || theme != "Light"
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART")))
            return;

        var model = dashboard.ViewModelForAudit;
        var originalWorkspace = model.CurrentWorkspace;
        var clock = Stopwatch.StartNew();
        var actionBudget = TimeSpan.FromSeconds(6);
        var cleanupBudget = TimeSpan.FromSeconds(2);
        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT") ?? "";
        var stage = "verify-private-host";
        string? failure = null, cleanupFailure = null, evidence = null, imageHash = null, summary = null;
        Guid a = Guid.Empty, run = Guid.Empty, profileId = Guid.Empty;
        TabControl? tabs = null;
        TabItem? originalTab = null, retention = null;
        string? image = null;
        object? before = null, after = null;
        string[]? kept = null, candidates = null, protectedIds = null;
        bool started = false, restored = false, invoked = false, indexedUnchanged = false, previewVerified = false;
        int? hostPid = null, cacheCount = null, visibleKept = null, visibleCandidates = null;
        bool workerScopeVerified = false;
        var width = dashboard.ActualWidth;
        var height = dashboard.ActualHeight;

        try
        {
            var checkout = Path.GetFullPath(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "");
            var profile = Path.Combine(checkout, ".tmp", "blueprint-host-profile");
            var seed = Path.Combine(profile, "audit-fixtures");
            var expectedOutput = Path.Combine(checkout, "artifacts", "ui-qa", "blueprint-host");
            var markerFile = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
            var indexFixture = Path.Combine(seed, "history-fixture.json");
            var args = Environment.GetCommandLineArgs();
            var flag = Array.IndexOf(args, "--userdatadir");
            using var process = Process.GetCurrentProcess();
            Require(IsGenuinelyEmbeddedDashboard(dashboard) && ReferenceEquals(window, Application.Current.MainWindow)
                && process.ProcessName == "Playnite.DesktopApp"
                && PickerEqualPath(process.MainModule?.FileName, Environment.GetEnvironmentVariable("GSC_BLUEPRINT_HOST_EXE") ?? "")
                && flag > 0 && flag + 1 < args.Length && args.Count(x => x == "--userdatadir") == 1
                && PickerEqualPath(args[flag + 1], profile)
                && PickerEqualPath(dashboard.PluginForAudit.PlayniteApi.Paths.ConfigurationPath, profile)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY"), seed)
                && PickerEqualPath(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(outputRoot, expectedOutput)
                && IsV6PlainDescendant(expectedOutput, checkout) && IsV6PlainDescendant(markerFile, checkout)
                && IsV6PlainDescendant(indexFixture, checkout), "unverified-isolated-host-or-owned-path");
            hostPid = process.Id;
            var nextEvidence = Path.Combine(expectedOutput, "v7-maintenance-retention");
            Require(!Directory.Exists(nextEvidence) && !File.Exists(nextEvidence)
                && IsV6PlainDescendant(nextEvidence, checkout), "evidence-reuse-or-unsafe-path");
            Directory.CreateDirectory(nextEvidence);
            evidence = nextEvidence;
            Require(DateTime.UtcNow - process.StartTime.ToUniversalTime() + actionBudget + cleanupBudget < TimeSpan.FromSeconds(132),
                "not-enough-original-host-report-time");

            stage = "verify-same-index-fixture-and-private-pipe";
            const string pipePrefix = "GameSaveCenter.Worker.Audit.";
            var pipe = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME") ?? "";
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
                && PickerEqualPath((string?)marker["RepositoryRoot"], checkout) && PickerEqualPath((string?)marker["ProfilePath"], profile),
                "unverified-owned-profile-marker");
            var index = JObject.Parse(File.ReadAllText(indexFixture));
            Require(Guid.TryParse((string?)marker["ProfileId"], out profileId) && profileId != Guid.Empty
                && Guid.TryParse((string?)index["profileId"], out var indexProfile) && indexProfile == profileId
                && Guid.TryParse((string?)fixture["ProfileId"], out var mediaProfile) && mediaProfile == profileId
                && Guid.TryParse((string?)index["runId"], out run) && run != Guid.Empty
                && Guid.TryParse((string?)fixture["RunId"], out var mediaRun) && mediaRun == run
                && new[] { "GSC_UI_AUDIT_SEED_RUN_ID", "GSC_UI_AUDIT_HISTORY_FIXTURE", "GSC_UI_AUDIT_MEDIA_FIXTURE" }
                    .All(key => Guid.TryParse(Environment.GetEnvironmentVariable(key), out var active) && active == run)
                && (string?)index["status"] == "seeded"
                && (string?)index["source"] == "synthetic Worker history index, not archive or restore evidence"
                && (int?)index["rows"]?["A1"] == 1 && (int?)index["rows"]?["B7"] == 7
                && Guid.TryParse((string?)index["games"]?["A1"], out a) && a != Guid.Empty && a != fixtureGame
                && Guid.TryParse((string?)index["games"]?["B7"], out var b) && b != Guid.Empty && b == fixtureGame
                && Guid.TryParse((string?)fixture["A"], out var mediaA) && mediaA == a
                && Guid.TryParse((string?)fixture["B"], out var mediaB) && mediaB == b
                && (string?)fixture["Source"] == "IsolatedRealWorkerPrivateIpc"
                && (bool?)fixture["LocalOnly"] == true && (bool?)fixture["ExternalTransferEnabled"] == false && OnB(),
                "unverified-private-index-fixture-or-selected-B");
            var handshake = await Read<WorkerHandshakeDto>(MessageTypes.Handshake, new { });
            var settings = await Read<WorkerSettingsSnapshotDto>(MessageTypes.GetSettings, new { });
            Require(handshake.BuildIdentity == (string?)fixture["WorkerBuild"]
                && handshake.BuildIdentity.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                && PickerEqualPath(settings.DataDirectory, Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(settings.LudusaviBackupDirectory, Path.Combine(profile, "fixture-saves"))
                && PickerEqualPath(settings.MediaArchiveDirectory, Path.Combine(profile, "fixture-media"))
                && settings.CloudUploadQueuePaused && !settings.EnableCloudUpload && !settings.EnableLocalMirror
                && !settings.EnableProcessDetection && !settings.EnableSessionSavePathDetection
                && string.IsNullOrEmpty(settings.RcloneExecutable), "worker-outside-private-local-only-profile");
            workerScopeVerified = true;

            stage = "read-before-A1-B7";
            var beforeA = await ReadIndex(a, 1);
            var beforeB = await ReadIndex(fixtureGame, 7);
            var expected = new HashSet<string>(beforeB.Select(x => x.BackupId), StringComparer.Ordinal);
            var other = new HashSet<string>(beforeA.Select(x => x.BackupId), StringComparer.Ordinal);
            // The seeded first timestamp is shared; the six B-only IDs make B7
            // distinguishable from the one record for same-name A1.
            Require(expected.Count == 7 && other.Count == 1 && expected.Except(other).Count() == 6,
                "unexpected-index-identity-or-shared-ID-shape");
            before = new { A = IndexEvidence(beforeA), B = IndexEvidence(beforeB) };

            stage = "mount-production-retention";
            started = true;
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Maintenance);
            MaintenanceView? view = null;
            await Wait(() =>
            {
                view = FindVisualChildren<MaintenanceView>(dashboard).SingleOrDefault(x => x.IsLoaded && x.IsVisible);
                return OnB() && view != null && model.CurrentWorkspace == WorkspaceKind.Maintenance && !model.IsBusy;
            }, "maintenance-workspace-not-mounted", clock, actionBudget);
            var mounted = view ?? throw new InvalidOperationException("maintenance-workspace-not-mounted");
            tabs = mounted.FindName("MaintenanceTabControl") as TabControl;
            Require(tabs is { IsVisible: true, IsEnabled: true } && tabs.SelectedItem is TabItem, "maintenance-tabs-not-ready");
            originalTab = (TabItem)tabs!.SelectedItem;
            retention = tabs.Items.OfType<TabItem>().SingleOrDefault(t => t.IsEnabled && t.IsLoaded && t.Header as string == "保留策略");
            Require(retention != null, "production-retention-tab-not-found");
            tabs.SetCurrentValue(Selector.SelectedItemProperty, retention);
            FrameworkElement? top = null;
            await Wait(() =>
            {
                top = mounted.FindName("MaintenanceRetentionDemoTopLayout") as FrameworkElement;
                return Ready() && top is { IsLoaded: true, IsVisible: true };
            }, "production-retention-card-not-visible", clock, actionBudget);
            cacheCount = model.Backups.Count;
            Require(model.LastRetentionPreview == null, "existing-preview-cannot-be-used-as-this-action-result");
            var button = FindVisualChildren<ButtonBase>(top!).SingleOrDefault(item =>
                item.IsLoaded && item.IsVisible && item.IsEnabled && item.Content as string == "刷新预览"
                && ReferenceEquals(item.Command, model.PreviewRetentionCommand) && HasHostedViewportArea(item, dashboard));
            Require(button != null && model.PreviewRetentionCommand.CanExecute(null) && Ready(),
                "read-only-production-preview-command-is-not-actionable");
            var provider = UIElementAutomationPeer.CreatePeerForElement(button!)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            Require(provider != null, "preview-button-invoke-provider-unavailable");

            stage = "invoke-sole-read-only-preview";
            Limit(clock, actionBudget);
            provider!.Invoke();
            invoked = true;
            RetentionPreviewDto? preview = null;
            await Wait(() =>
            {
                preview = model.LastRetentionPreview;
                return Ready() && preview != null && !string.IsNullOrWhiteSpace(preview.Summary);
            }, "no-fresh-production-preview", clock, actionBudget);
            kept = preview!.KeepBackupIds.ToArray();
            candidates = preview.DeleteCandidateIds.ToArray();
            protectedIds = preview.ProtectedHealthBackupIds.ToArray();
            summary = preview.Summary;
            Require(kept.Length + candidates.Length == expected.Count && expected.SetEquals(kept.Concat(candidates))
                && !kept.Intersect(candidates, StringComparer.Ordinal).Any() && protectedIds.All(id => kept.Contains(id, StringComparer.Ordinal)),
                "actual-preview-does-not-partition-selected-B7");

            stage = "read-after-A1-B7";
            var afterA = await ReadIndex(a, 1);
            var afterB = await ReadIndex(fixtureGame, 7);
            after = new { A = IndexEvidence(afterA), B = IndexEvidence(afterB) };
            Require(JToken.DeepEquals(JToken.FromObject(before), JToken.FromObject(after)), "indexed-history-changed-after-preview");
            indexedUnchanged = true;

            stage = "check-on-screen-preview";
            var metrics = mounted.FindName("MaintenanceRetentionDemoMetrics") as UniformGrid;
            await Wait(() =>
            {
                if (!Ready() || !ReferenceEquals(model.LastRetentionPreview, preview) || model.RetentionSummary != summary
                    || metrics == null || !metrics.IsVisible
                    || !FindVisualChildren<TextBlock>(top!).Any(text => text.Text == summary && HasHostedViewportArea(text, dashboard)))
                    return false;
                var cells = metrics.Children.OfType<StackPanel>().ToArray();
                visibleKept = cells.Length == 3 ? VisibleCount(cells[1]) : null;
                visibleCandidates = cells.Length == 3 ? VisibleCount(cells[2]) : null;
                return visibleKept == kept.Length && visibleCandidates == candidates.Length;
            }, "preview-not-bound-to-visible-production-card", clock, actionBudget);
            previewVerified = true;
            Require(Math.Abs(dashboard.ActualWidth - width) <= 2 && Math.Abs(dashboard.ActualHeight - height) <= 2,
                "original-P2-dashboard-size-changed");
            Limit(clock, actionBudget);
            var png = Path.Combine(evidence, "01-B7-read-only-preview.png");
            UiDiagnosticsExporters.SavePng(dashboard, png, GetRenderScale(dashboard));
            Limit(clock, actionBudget);
            using var sha = SHA256.Create();
            imageHash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(png))).Replace("-", "");
            image = Path.GetFileName(png);
            stage = "complete";

            bool Ready() => OnB() && model.CurrentWorkspace == WorkspaceKind.Maintenance && !model.IsBusy
                && tabs is { IsVisible: true } && retention is { IsSelected: true } && ReferenceEquals(tabs.SelectedItem, retention);

            int? VisibleCount(Panel cell)
            {
                var value = cell.Children.OfType<TextBlock>().FirstOrDefault();
                return value != null && HasHostedViewportArea(value, dashboard)
                    && int.TryParse(value.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (int?)null;
            }
        }
        catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
        {
            failure = ReadOnlyFailure(ex);
            Logger.Warn("Optional V7 retention preview unavailable: " + stage + " / " + ex.GetType().Name);
        }
        finally
        {
            if (started)
            {
                try
                {
                    var cleanup = Stopwatch.StartNew();
                    if (tabs != null && originalTab != null)
                        tabs.SetCurrentValue(Selector.SelectedItemProperty, originalTab);
                    dashboard.ApplyWorkspaceForAudit(originalWorkspace);
                    await Wait(() => model.CurrentWorkspace == originalWorkspace && OnB()
                        && (tabs == null || originalTab == null || ReferenceEquals(tabs.SelectedItem, originalTab)),
                        "original-P2-route-not-restored", cleanup, cleanupBudget);
                    restored = true;
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    cleanupFailure = ReadOnlyFailure(ex);
                }
            }

            if (evidence != null)
            {
                try
                {
                    UiDiagnosticsExporters.WriteJson(new
                    {
                        Status = stage == "complete" && restored ? "verified" : "not-verified",
                        Stage = stage, Failure = failure, CleanupFailure = cleanupFailure, Commit = commit, Run = run,
                        A = a, B = fixtureGame, Theme = theme, HostPid = hostPid, ProfileId = profileId, WorkerScopeVerified = workerScopeVerified,
                        Input = "Embedded Playnite WPF UI Automation Invoke; P2 fixture route and tab setup; not physical input",
                        Source = "RealPrivateWorkerSQLiteSyntheticA1B7IndexedHistory",
                        BackupsCacheCountBeforeInvoke = cacheCount, Before = before, After = after,
                        PreviewInvoked = invoked, ExactB7PreviewBound = previewVerified, IndexedHistoryUnchanged = indexedUnchanged,
                        KeepBackupIds = kept, DeleteCandidateIds = candidates, ProtectedHealthBackupIds = protectedIds, Summary = summary,
                        VisibleKeep = visibleKept, VisibleDelete = visibleCandidates,
                        WidthDip = dashboard.ActualWidth, HeightDip = dashboard.ActualHeight,
                        Image = image, PngSha256 = imageHash, OriginalP2RouteRestored = restored, ElapsedMs = clock.ElapsedMilliseconds,
                        CleanupActionInvoked = false, CloudTransferInvoked = false, CanonicalArchiveBytesProved = false,
                        CrossGameTransitionExercised = false
                    }, Path.Combine(evidence, "preview.json"));
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    Logger.Warn("Optional V7 retention preview receipt could not be written: " + ex.GetType().Name);
                }
            }
        }

        bool OnB() => Guid.TryParse(model.SelectedGame?.PlayniteId, out var selected) && selected == fixtureGame;

        Task<T> Read<T>(string message, object query)
        {
            Require(message == MessageTypes.Handshake || message == MessageTypes.GetSettings || message == MessageTypes.ListBackupHistoryPage,
                "non-read-only-V7-diagnostic-endpoint");
            return dashboard.PluginForAudit.RequestAsync<T>(message, query, Limit(clock, actionBudget));
        }

        async Task<BackupVersionDto[]> ReadIndex(Guid game, int count)
        {
            Require(game != Guid.Empty && (game == a || game == fixtureGame) && OnB(), "unverified-read-only-index-game");
            // Explicitly use the filtered SQLite-only branch, which cannot reconcile disk
            // history even if an index row disappears during the experiment.
            var result = await Read<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage, new BackupHistoryPageQueryDto
            {
                PlayniteId = game.ToString("D"), Limit = 20,
                CreatedFromUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });
            Require(result.TotalCount == count && result.Items.Count == count && OnB()
                && result.Items.All(row => Guid.TryParse(row.PlayniteId, out var owner) && owner == game
                    && !string.IsNullOrWhiteSpace(row.BackupId) && string.IsNullOrEmpty(row.ArchivePath)),
                "indexed-A1-B7-count-owner-or-archive-boundary-mismatch");
            return result.Items.OrderBy(row => row.BackupId, StringComparer.Ordinal).ToArray();
        }

        async Task Wait(Func<bool> ready, string reason, Stopwatch budgetClock, TimeSpan budget)
        {
            var poll = Stopwatch.StartNew();
            var remaining = Limit(budgetClock, budget);
            if (ready()) return;
            while (await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, poll, remaining, _ => { }, "v7-retention-preview"))
                if (ready()) return;
            throw new TimeoutException(reason);
        }

        object IndexEvidence(IEnumerable<BackupVersionDto> rows) => rows.Select(row => new
        {
            row.PlayniteId, row.BackupId, row.CreatedUtc, row.TotalBytes, row.FileCount, row.IsLocked, row.IsPreRestore,
            row.Comment, row.SourceDevice, row.ArchivePath
        }).ToArray();

        static TimeSpan Limit(Stopwatch budgetClock, TimeSpan budget)
        {
            var remaining = budget - budgetClock.Elapsed;
            if (remaining <= TimeSpan.Zero) throw new TimeoutException("v7-read-only-preview-independent-budget");
            return remaining < TimeSpan.FromSeconds(1.5) ? remaining : TimeSpan.FromSeconds(1.5);
        }

        static string ReadOnlyFailure(Exception ex) =>
            ex is InvalidOperationException or TimeoutException ? ex.Message : ex.GetType().Name;

        static void Require(bool observed, string reason)
        {
            if (!observed) throw new InvalidOperationException(reason);
        }
    }
}
