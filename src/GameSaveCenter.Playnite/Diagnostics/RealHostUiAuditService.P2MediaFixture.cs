using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // Called only for an already verified embedded window, hosted synthetic library,
    // fresh profile, exact Worker and Playnite plugin build, and private pipe.
    private static async Task<JObject?> ReadOptionalHostedMediaFixtureAsync(Guid fixtureGame)
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_MEDIA_FIXTURE"), out var requested)
            || !Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"), out var historyRun)
            || requested != historyRun)
            return null;

        var seed = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT");
        if (string.IsNullOrWhiteSpace(seed) || string.IsNullOrWhiteSpace(commit))
            return null;
        var path = Path.Combine(seed, "hosted-media-fixture.json");
        var deadline = DateTime.UtcNow.AddSeconds(12);
        do
        {
            if (File.Exists(path))
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    return null;
                var data = JObject.Parse(File.ReadAllText(path));
                if (!Guid.TryParse((string?)data["RunId"], out var actual) || actual != requested
                    || !Guid.TryParse((string?)data["B"], out var game) || game != fixtureGame
                    || !string.Equals((string?)data["Commit"], commit, StringComparison.OrdinalIgnoreCase)
                    || !BuildIdentity.ForAssembly(typeof(RealHostUiAuditService).Assembly).EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase)
                    || (string?)data["Source"] != "IsolatedRealWorkerPrivateIpc"
                    || (bool?)data["LocalOnly"] != true || (bool?)data["ExternalTransferEnabled"] != false
                    || (data["Media"] as JArray)?.Count != 1 || (data["Inbox"] as JArray)?.Count != 2)
                    return null;
                return data;
            }
            await Task.Delay(150);
        } while (DateTime.UtcNow < deadline);
        return null;
    }

    private static async Task<object> ObserveHostedMediaRowsAsync(
        DashboardView dashboard, UserControl view, string route, Guid game, JObject fixture)
    {
        var inbox = route == "inbox";
        var controlName = inbox ? "MediaInboxGrid" : "MediaGrid";
        var expected = (JArray)fixture[inbox ? "Inbox" : "Media"]!;
        var expectedBytes = (long?)fixture["SummaryB"]?["totalBytes"];
        var model = dashboard.ViewModelForAudit;
        var deadline = DateTime.UtcNow.AddSeconds(4);
        object evidence;
        do
        {
            await WaitForRenderAsync(dashboard.Dispatcher);
            var control = view.FindName(controlName) as ItemsControl;
            if (control?.IsLoaded != true || !control.IsVisible)
                control = FindVisualChildren<ItemsControl>(view).FirstOrDefault(candidate =>
                    candidate.Name == controlName && candidate.IsLoaded && candidate.IsVisible);
            var displayed = control?.Items.OfType<MediaItemDto>().ToArray() ?? Array.Empty<MediaItemDto>();
            var rows = displayed.Select(item =>
            {
                var container = control!.ItemContainerGenerator.ContainerFromItem(item);
                var thumbnail = container == null ? null : FindVisualChildren<AsyncThumbnailImage>(container)
                    .FirstOrDefault(image => string.Equals(image.SourcePath, item.ArchivePath, StringComparison.OrdinalIgnoreCase));
                var bitmap = thumbnail?.Source as BitmapSource;
                var decoded = thumbnail?.PreviewState == "Ready" && bitmap is { PixelWidth: > 0, PixelHeight: > 0 };
                var visible = decoded && thumbnail!.Opacity > .2 && HasHostedViewportArea(thumbnail, dashboard);
                return new { item.MediaId, item.Sha256, item.SizeBytes, item.ClassificationState,
                    ThumbnailState = thumbnail?.PreviewState, PixelWidth = bitmap?.PixelWidth, PixelHeight = bitmap?.PixelHeight,
                    VisibleDecodedThumbnail = visible };
            }).ToArray();
            var matches = control?.Items.Count == expected.Count && rows.Length == expected.Count
                && rows.Select(row => row.MediaId).Distinct(StringComparer.Ordinal).Count() == expected.Count
                && displayed.All(item => inbox
                    ? item.ClassificationState == "Inbox" && string.IsNullOrEmpty(item.PlayniteId)
                    : item.ClassificationState == "Assigned" && Guid.TryParse(item.PlayniteId, out var owner) && owner == game)
                && rows.All(row => expected.Any(item => (string?)item["MediaId"] == row.MediaId
                    && string.Equals((string?)item["Sha256"], row.Sha256, StringComparison.OrdinalIgnoreCase)
                    && (long?)item["Bytes"] == row.SizeBytes));
            var selected = Guid.TryParse(model.SelectedGame?.PlayniteId, out var selection) && selection == game;
            var summary = model.MediaSummary;
            var summaryMatches = summary.TotalCount == 1 && summary.ScreenshotCount == 1 && summary.TotalBytes == expectedBytes;
            var visibleThumbnails = rows.Count(row => row.VisibleDecodedThumbnail);
            var verified = selected && matches && summaryMatches && visibleThumbnails > 0;
            evidence = new { Status = verified ? "verified" : "row-summary-or-thumbnail-unverified",
                Control = controlName, ExpectedRows = expected.Count, Rows = rows, SelectedGameMatches = selected,
                RowIdsAndDigestsMatch = matches, VisibleDecodedThumbnails = visibleThumbnails, SummaryMatches = summaryMatches,
                Summary = new { summary.TotalCount, summary.ScreenshotCount, summary.TotalBytes },
                Input = "EmbeddedWpfNavigationAndReadOnlyProjection" };
            if (verified && visibleThumbnails == expected.Count)
                return evidence;
            await Task.Delay(90);
        } while (DateTime.UtcNow < deadline);
        return evidence;
    }
}
