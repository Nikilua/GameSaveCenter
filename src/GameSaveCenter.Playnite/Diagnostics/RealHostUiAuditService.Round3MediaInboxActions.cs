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
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // This moves only two verified synthetic archive copies. The held file handle
    // injects a real Windows sharing failure without changing any bytes or settings.
    private static async Task CaptureRound3MediaInboxActionsAsync(DashboardView dashboard, string outputRoot,
        Guid fixtureGame, JObject fixture)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") != "after"
            || !Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var run)
            || run == Guid.Empty || !Guid.TryParse((string?)fixture["RunId"], out var recordedRun) || run != recordedRun
            || !Guid.TryParse((string?)fixture["B"], out var b) || b != fixtureGame
            || (bool?)fixture["LocalOnly"] != true || (bool?)fixture["ExternalTransferEnabled"] != false)
            return;

        var model = dashboard.ViewModelForAudit;
        var evidenceDir = Path.Combine(outputRoot, "round3-media-inbox-actions");
        Directory.CreateDirectory(evidenceDir);
        var frames = new List<object>();
        var status = "failed";
        var stage = "verify-profile";
        string? failure = null;
        FileStream? blockedArchive = null;
        var overlay = dashboard.FindName("DialogOverlay") as FrameworkElement;
        var title = dashboard.FindName("DialogTitleText") as TextBlock;
        var message = dashboard.FindName("DialogMessageText") as TextBlock;
        var cancel = dashboard.FindName("DialogCancelButton") as ButtonBase;
        var confirm = dashboard.FindName("DialogConfirmButton") as ButtonBase;

        void Require(bool observed, string expectation)
        {
            if (!observed) throw new InvalidOperationException(expectation);
        }

        async Task Wait(string expectation, Func<bool> test)
        {
            var clock = Stopwatch.StartNew();
            do
            {
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (test()) return;
                await Task.Delay(60);
            } while (clock.Elapsed < TimeSpan.FromSeconds(7));
            throw new TimeoutException(expectation);
        }

        void Invoke(ButtonBase button)
        {
            Require(button.IsVisible && button.IsEnabled && HasHostedViewportArea(button, dashboard), "Production button is not visible or enabled.");
            var action = UIElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            Require(action != null, "Production button has no Invoke pattern.");
            action!.Invoke();
        }

        bool OnTarget() => Guid.TryParse(model.SelectedGame?.PlayniteId, out var selected) && selected == fixtureGame;
        string Digest(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty);
        }
        bool Matches(MediaItemDto item, string path) =>
            string.Equals(item.Sha256, Digest(path), StringComparison.OrdinalIgnoreCase);
        bool IsScoped(string path, string root)
        {
            if (!Path.IsPathRooted(path)) return false;
            var full = Path.GetFullPath(path);
            var scope = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            if (!full.StartsWith(scope + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            for (string? entry = full; entry != null; entry = Path.GetDirectoryName(entry))
            {
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) return false;
                if (string.Equals(entry, scope, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        try
        {
            var seed = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
            Require(!string.IsNullOrWhiteSpace(seed), "Fixture root is missing.");
            var profile = Path.GetFullPath(Path.Combine(seed!, ".."));
            var markerPath = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
            Require(IsScoped(markerPath, profile), "Isolated profile marker is not a regular descendant file.");
            var marker = JObject.Parse(File.ReadAllText(markerPath));
            Require((string?)marker["CreatedBy"] == "blueprint-host-ci" && (int?)marker["SchemaVersion"] == 2
                && string.Equals((string?)marker["ProfilePath"], profile, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse((string?)marker["ProfileId"], out var profileId) && profileId != Guid.Empty
                && Guid.TryParse((string?)fixture["ProfileId"], out var fixtureProfileId) && profileId == fixtureProfileId
                && overlay != null && cancel != null && confirm != null && title != null && message != null && OnTarget(),
                "Verified isolated profile or embedded confirmation controls are missing.");
            var inputRoot = Path.Combine(seed!, "media-input");
            var pendingRoot = Path.Combine(profile, "fixture-media", "_Inbox", "Pending");
            var assignedRoot = Path.Combine(profile, "fixture-media", "_ById", fixtureGame.ToString("N"));

            stage = "real-inbox-rows";
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Media);
            var view = await WaitForP2ViewAsync(dashboard, typeof(MediaCenterView), WorkspaceKind.Media)
                ?? throw new InvalidOperationException("Production media view was not shown.");
            var tabs = view.FindName("MediaTabControl") as TabControl
                ?? throw new InvalidOperationException("Production media tabs were not shown.");
            var inbox = tabs.Items.OfType<TabItem>().Single(x => ResolveTabHeaderName(x, tabs.Items.IndexOf(x)) == "待归类");
            var library = tabs.Items.OfType<TabItem>().Single(x => ResolveTabHeaderName(x, tabs.Items.IndexOf(x)) == "当前游戏媒体");
            tabs.SetCurrentValue(Selector.SelectedItemProperty, inbox);
            var grid = view.FindName("MediaInboxGrid") as DataGrid
                ?? throw new InvalidOperationException("Production inbox grid was not found.");
            var assign = view.FindName("MediaInboxAssignSelectedButton") as ButtonBase
                ?? throw new InvalidOperationException("Production assignment button was not found.");
            MediaItemDto[] Rows() => grid.Items.OfType<MediaItemDto>().ToArray();
            await Wait("The two verified synthetic pending rows did not load.", () =>
                inbox.IsSelected && grid.IsVisible && OnTarget() && !model.IsBusy
                && model.MediaInboxMode == "待归类" && !model.HasMediaInboxBatchFailures && Rows().Length == 2);
            var expected = (JArray)fixture["Inbox"]!;
            MediaItemDto Match(string name)
            {
                var known = expected.Single(x => (string?)x["FileName"] == name);
                var actual = Rows().Single(x => x.MediaId == (string?)known["MediaId"]);
                Require(actual.Kind == MediaKind.Screenshot && actual.ClassificationState == "Inbox"
                    && string.IsNullOrEmpty(actual.PlayniteId) && actual.SizeBytes == (long?)known["Bytes"]
                    && string.Equals(actual.Sha256, (string?)known["Sha256"], StringComparison.OrdinalIgnoreCase)
                    && actual.FileName == name && IsScoped(actual.OriginalPath, inputRoot)
                    && IsScoped(actual.ArchivePath, pendingRoot)
                    && Matches(actual, actual.OriginalPath) && Matches(actual, actual.ArchivePath),
                    "A selected row does not match the preflight or its exact isolated bytes.");
                return actual;
            }
            var good = Match("inbox-01.png");
            var blocked = Match("inbox-02.png");
            Require(good.MediaId != blocked.MediaId && good.Sha256 != blocked.Sha256,
                "The two exact synthetic inputs are not distinct.");

            int[] assignmentAuditCounts = Array.Empty<int>();
            async Task CheckAssignmentAudit(int expectedGood, int expectedBlocked)
            {
                var logs = await dashboard.PluginForAudit.RequestAsync<List<AuditLogEntryDto>>(
                    MessageTypes.GetLogs, new { }, TimeSpan.FromSeconds(5));
                var assignedIds = logs.Where(x => x.Category == "Media" && x.Message == "媒体已人工归类")
                    .Select(x => JObject.Parse(x.DetailJson)).Where(x => Guid.TryParse((string?)x["PlayniteId"], out var owner)
                        && owner == fixtureGame).Select(x => (string?)x["MediaId"]).ToArray();
                assignmentAuditCounts = new[] { assignedIds.Count(x => x == good.MediaId), assignedIds.Count(x => x == blocked.MediaId) };
                Require(assignmentAuditCounts.SequenceEqual(new[] { expectedGood, expectedBlocked }),
                    "The private Worker audit does not match the exact assignment count for each selected ID.");
            }

            void Record(string scenario)
            {
                var image = scenario + ".png";
                var path = Path.Combine(evidenceDir, image);
                UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
                var dpi = VisualTreeHelper.GetDpi(dashboard);
                frames.Add(new
                {
                    Scenario = scenario, InboxVisible = inbox.IsSelected && grid.IsVisible,
                    VisibleIds = inbox.IsSelected ? Rows().Select(x => x.MediaId).ToArray() : Array.Empty<string>(),
                    SelectedIds = inbox.IsSelected ? grid.SelectedItems.OfType<MediaItemDto>().Select(x => x.MediaId).ToArray() : Array.Empty<string>(),
                    FailureIds = model.MediaInboxBatchFailures.Select(x => x.MediaId).ToArray(),
                    SameTarget = OnTarget(), Good = good.MediaId, Blocked = blocked.MediaId,
                    AssignmentAuditCounts = assignmentAuditCounts,
                    WidthDip = dashboard.ActualWidth, HeightDip = dashboard.ActualHeight,
                    ScaleX = dpi.DpiScaleX, ScaleY = dpi.DpiScaleY, Image = image, PngSha256 = Digest(path)
                });
            }

            async Task OpenAssignment()
            {
                Require(OnTarget() && inbox.IsSelected && Rows().Select(x => x.MediaId).OrderBy(x => x)
                    .SequenceEqual(new[] { good.MediaId, blocked.MediaId }.OrderBy(x => x)), "The inbox changed before confirmation.");
                grid.SelectedItems.Clear();
                grid.SelectedItems.Add(good);
                grid.SelectedItems.Add(blocked);
                assign.BringIntoView();
                await Wait("The actual multi-selection was not actionable.", () => grid.SelectedItems.Count == 2
                    && assign.IsEnabled && HasHostedViewportArea(assign, dashboard));
                Invoke(assign);
                await Wait("The expected assignment confirmation did not appear.", () => overlay!.IsVisible
                    && title!.Text == "批量归类媒体" && confirm!.Content as string == "归类所选"
                    && message!.Text.IndexOf(model.SelectedGame.PlayniteId, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            stage = "cancel-is-read-only";
            await OpenAssignment();
            Invoke(cancel!);
            await Wait("Cancelling the real confirmation did not return to the stable two-row inbox.",
                () => !overlay!.IsVisible && !model.IsBusy && OnTarget() && Rows().Length == 2);
            Require(Matches(good, good.ArchivePath) && Matches(blocked, blocked.ArchivePath)
                && Matches(good, good.OriginalPath) && Matches(blocked, blocked.OriginalPath)
                && !model.HasMediaInboxBatchFailures, "Cancellation changed the archive or displayed a completed batch.");
            await CheckAssignmentAudit(0, 0);
            Record("01-cancel-keeps-both");

            stage = "one-real-sharing-failure";
            blockedArchive = new FileStream(blocked.ArchivePath, FileMode.Open, FileAccess.Read, FileShare.None);
            await OpenAssignment();
            Invoke(confirm!);
            await Wait("Partial assignment did not leave exactly the failed row and failed ID.",
                () => !overlay!.IsVisible && !model.IsBusy && OnTarget() && Rows().Select(x => x.MediaId).SequenceEqual(new[] { blocked.MediaId })
                    && model.MediaInboxBatchFailures.Select(x => x.MediaId).SequenceEqual(new[] { blocked.MediaId }));
            blockedArchive.Dispose();
            blockedArchive = null;
            Require(!File.Exists(good.ArchivePath) && Matches(blocked, blocked.ArchivePath)
                && Matches(good, good.OriginalPath) && Matches(blocked, blocked.OriginalPath)
                && !string.IsNullOrWhiteSpace(model.MediaInboxBatchFailures.Single().ErrorMessage),
                "Partial assignment did not preserve the failed archive and both sources.");
            await CheckAssignmentAudit(1, 0);

            stage = "retry-only-failed";
            var retry = FindVisualChildren<ButtonBase>(view).Single(x => x.IsVisible
                && AutomationProperties.GetName(x) == "仅重试媒体失败项");
            retry.BringIntoView();
            await Wait("The actual retry action was not reachable.", () => retry.IsEnabled && HasHostedViewportArea(retry, dashboard));
            Record("02-one-assigned-one-failed");
            Invoke(retry);
            await Wait("The expected retry confirmation did not appear.", () => overlay!.IsVisible
                && title!.Text == "仅重试媒体失败项" && confirm!.Content as string == "重试失败项"
                && message!.Text.Contains(blocked.MediaId) && !message.Text.Contains(good.MediaId)
                && message.Text.IndexOf(model.SelectedGame.PlayniteId, StringComparison.OrdinalIgnoreCase) >= 0);
            Invoke(confirm!);
            await Wait("Retry did not complete and remove the last pending row.", () =>
                !overlay!.IsVisible && !model.IsBusy && OnTarget() && Rows().Length == 0 && !model.HasMediaInboxBatchFailures);
            Require(!File.Exists(blocked.ArchivePath), "The successful retry left an obsolete pending archive.");
            await CheckAssignmentAudit(1, 1);
            Record("03-only-failure-retried");

            stage = "real-assigned-media";
            tabs.SetCurrentValue(Selector.SelectedItemProperty, library);
            var libraryGrid = view.FindName("MediaGrid") as ListBox
                ?? throw new InvalidOperationException("Production media grid was not found.");
            var originalAssigned = ((JArray)fixture["Media"]!).Select(x => (string?)x["MediaId"]).ToArray();
            var allExpected = originalAssigned.Concat(new[] { good.MediaId, blocked.MediaId }).OrderBy(x => x).ToArray();
            await Wait("The real game library did not display the 13 exact IDs after retry.",
                () => library.IsSelected && libraryGrid.IsVisible && OnTarget() && !model.IsBusy
                    && libraryGrid.Items.OfType<MediaItemDto>().Select(x => x.MediaId).OrderBy(x => x).SequenceEqual(allExpected));
            foreach (var original in new[] { good, blocked })
            {
                var assigned = libraryGrid.Items.OfType<MediaItemDto>().Single(x => x.MediaId == original.MediaId);
                Require(Guid.TryParse(assigned.PlayniteId, out var owner) && owner == fixtureGame && assigned.ClassificationState == "Assigned"
                    && assigned.SizeBytes == original.SizeBytes && assigned.Sha256 == original.Sha256
                    && IsScoped(assigned.ArchivePath, assignedRoot) && IsScoped(assigned.OriginalPath, inputRoot)
                    && Matches(original, assigned.ArchivePath) && Matches(original, assigned.OriginalPath),
                    "Post-retry ownership or actual file bytes did not match.");
            }
            Record("04-assigned-exact-ids-and-bytes");
            status = "verified";
            stage = "complete";
        }
        catch (Exception ex)
        {
            failure = ex is InvalidOperationException or TimeoutException ? ex.Message : ex.GetType().Name;
            Logger.Warn("Hosted synthetic media inbox action probe failed at " + stage + ": " + ex);
        }
        finally
        {
            blockedArchive?.Dispose();
            // Cancel only an explicitly recognized pending fixture confirmation,
            // never approve any generic or unrelated dialog while unwinding.
            if (overlay?.IsVisible == true && cancel?.IsEnabled == true && OnTarget()
                && (title?.Text == "批量归类媒体" || title?.Text == "仅重试媒体失败项"))
            {
                try { Invoke(cancel); }
                catch (Exception ex) { Logger.Warn("Hosted media fixture dialog could not cancel: " + ex.GetType().Name); }
            }
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = status, Stage = stage, Failure = failure, Frames = frames,
                Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"), Target = fixtureGame,
                FixtureRun = run, Input = "HostedProgrammaticProductionControls", RealWorker = true
            }, Path.Combine(evidenceDir, "result.json"));
        }
    }
}
