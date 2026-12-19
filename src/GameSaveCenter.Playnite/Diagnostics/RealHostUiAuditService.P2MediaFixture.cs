using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
                    || (int?)data["FixtureVersion"] != 2
                    || !Guid.TryParse((string?)data["A"], out var other) || other == game || other == Guid.Empty
                    || (data["Media"] as JArray)?.Count != 11 || (data["Inbox"] as JArray)?.Count != 2
                    || (int?)data["SummaryB"]?["screenshotCount"] != 10
                    || (int?)data["SummaryB"]?["videoCount"] != 1)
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
        var expectedSummary = fixture["SummaryB"];
        var seed = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
        var archiveRoot = Path.GetFullPath(Path.Combine(seed!, "..", "fixture-media")) + Path.DirectorySeparatorChar;
        bool InFixtureArchive(string path) => Path.IsPathRooted(path)
            && Path.GetFullPath(path).StartsWith(archiveRoot, StringComparison.OrdinalIgnoreCase);
        var model = dashboard.ViewModelForAudit;
        var deadline = DateTime.UtcNow.AddSeconds(4);
        object evidence;
        object? interaction = null;
        var probePassed = true;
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
                && displayed.All(item => InFixtureArchive(item.ArchivePath) && (inbox
                    ? item.ClassificationState == "Inbox" && string.IsNullOrEmpty(item.PlayniteId)
                    : item.ClassificationState == "Assigned" && Guid.TryParse(item.PlayniteId, out var owner) && owner == game))
                && rows.All(row => expected.Any(item => (string?)item["MediaId"] == row.MediaId
                    && string.Equals((string?)item["Sha256"], row.Sha256, StringComparison.OrdinalIgnoreCase)
                    && (long?)item["Bytes"] == row.SizeBytes));
            var selected = Guid.TryParse(model.SelectedGame?.PlayniteId, out var selection) && selection == game;
            var summary = model.MediaSummary;
            var summaryMatches = summary.TotalCount == (int?)expectedSummary?["totalCount"]
                && summary.ScreenshotCount == (int?)expectedSummary?["screenshotCount"]
                && summary.VideoCount == (int?)expectedSummary?["videoCount"]
                && summary.TotalBytes == (long?)expectedSummary?["totalBytes"];
            var visibleThumbnails = rows.Count(row => row.VisibleDecodedThumbnail);
            var verified = selected && matches && summaryMatches && visibleThumbnails > 0;
            // Run real bound controls only on wide captures. Narrow capture must remain at
            // the first viewport even though most fixture rows are intentionally virtualized.
            if (verified && !inbox && interaction == null && dashboard.ActualWidth >= 1200 && control is ListBox list)
                (probePassed, interaction) = await ProbeHostedMediaControlsAsync(dashboard, view, list, expected, fixture);
            evidence = new { Status = verified && probePassed ? "verified" : "row-summary-thumbnail-or-interaction-unverified",
                Control = controlName, ExpectedRows = expected.Count, Rows = rows, SelectedGameMatches = selected,
                RowIdsAndDigestsMatch = matches, VisibleDecodedThumbnails = visibleThumbnails, SummaryMatches = summaryMatches,
                Summary = new { summary.TotalCount, summary.ScreenshotCount, summary.VideoCount, summary.TotalBytes },
                Interaction = interaction, Input = "EmbeddedWpfNavigationWithHostedFixture" };
            if (verified)
                return evidence;
            await Task.Delay(90);
        } while (DateTime.UtcNow < deadline);
        return evidence;
    }

    private static async Task<(bool Passed, object Evidence)> ProbeHostedMediaControlsAsync(
        DashboardView dashboard, UserControl view, ListBox list, JArray expected, JObject fixture)
    {
        var model = dashboard.ViewModelForAudit;
        var gridMode = view.FindName("MediaGridMode") as RadioButton;
        var listMode = view.FindName("MediaListMode") as RadioButton;
        var add = view.FindName("MediaComparisonAddButton") as ButtonBase;
        var clear = view.FindName("MediaComparisonClearButton") as ButtonBase;
        var panel = view.FindName("MediaComparisonWorkspace") as FrameworkElement;
        var firstImage = view.FindName("MediaComparisonFirstImage") as AsyncThumbnailImage;
        var secondImage = view.FindName("MediaComparisonSecondImage") as AsyncThumbnailImage;
        var originalSelection = (list.SelectedItem as MediaItemDto)?.MediaId;
        var wasGrid = gridMode?.IsChecked == true;
        var gameB = model.SelectedGame;
        var gameA = model.Games.FirstOrDefault(x => Guid.TryParse(x.PlayniteId, out var id)
            && id == Guid.Parse((string)fixture["A"]!));
        var displayed = list.Items.OfType<MediaItemDto>().ToArray();
        MediaItemDto? Find(string name) => displayed.FirstOrDefault(x =>
            expected.Any(item => (string?)item["FileName"] == name && (string?)item["MediaId"] == x.MediaId));
        bool Select(MediaItemDto item)
        {
            if (!list.Items.Contains(item)) return false;
            list.SetCurrentValue(Selector.SelectedItemProperty, item);
            list.ScrollIntoView(item);
            return list.SelectedItem is MediaItemDto selected && selected.MediaId == item.MediaId;
        }
        var probeDeadline = DateTime.UtcNow.AddSeconds(12);
        async Task<bool> WaitAsync(Func<bool> ready)
        {
            var end = DateTime.UtcNow.AddSeconds(3);
            if (probeDeadline < end) end = probeDeadline;
            do
            {
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (ready()) return true;
                await Task.Delay(60);
            } while (DateTime.UtcNow < end);
            return false;
        }
        async Task<string?> PreviewAsync(MediaItemDto item, string want)
        {
            if (!Select(item)) return null;
            MediaThumbnailPreview? preview = null;
            await WaitAsync(() =>
            {
                var container = list.ItemContainerGenerator.ContainerFromItem(item);
                preview = container == null ? null : FindVisualChildren<MediaThumbnailPreview>(container)
                    .FirstOrDefault(candidate => string.Equals(candidate.SourcePath, item.ArchivePath, StringComparison.OrdinalIgnoreCase));
                return preview?.PreviewState == want && HasHostedViewportArea(preview, dashboard)
                    && (want == "Ready" || preview.IsPlaceholderVisible);
            });
            return preview?.PreviewState == want && HasHostedViewportArea(preview, dashboard)
                && (want == "Ready" || preview.IsPlaceholderVisible) ? want : null;
        }
        static bool Execute(ButtonBase button)
        {
            if (!button.IsVisible || !button.IsEnabled || button.Command?.CanExecute(button.CommandParameter) != true) return false;
            button.Command.Execute(button.CommandParameter);
            return true;
        }
        static bool Ready(AsyncThumbnailImage? image, MediaItemDto item) =>
            image?.PreviewState == "Ready" && image.Source is BitmapSource { PixelWidth: > 0, PixelHeight: > 0 }
            && string.Equals(image.SourcePath, item.ArchivePath, StringComparison.OrdinalIgnoreCase);

        var first = Find("capture-01.png");
        var eighthCapture = Find("capture-08.png");
        var bad = Find("capture-corrupt.png");
        var video = Find("capture-video.avi");
        var expectedIds = expected.Select(row => (string?)row["MediaId"]).ToArray();
        var rowsById = displayed.ToDictionary(item => item.MediaId, StringComparer.Ordinal);
        var decoded = new System.Collections.Generic.List<string>();
        string? badState = null, videoState = null;
        var anchor = false;
        var videoExcluded = false;
        var compared = false;
        var switchedToEmpty = false;
        var switchedBack = false;
        var restoreSelection = false;
        try
        {
            if (gridMode != null && listMode != null && add != null && clear != null && panel != null
                && first != null && eighthCapture != null && bad != null && video != null
                && gameA != null && gameB != null && model.MediaComparisonItems.Count == 0)
            {
                foreach (var row in expected.Where(row => (string?)row["Preview"] == "Ready"))
                {
                    if (rowsById.TryGetValue((string)row["MediaId"]!, out var item)
                        && await PreviewAsync(item, "Ready") == "Ready")
                        decoded.Add(item.MediaId);
                }
                badState = await PreviewAsync(bad, "Failed");
                videoState = await PreviewAsync(video, "Video");
                videoExcluded = videoState == "Video" && Execute(add) && model.MediaComparisonItems.Count == 0;

                if (Select(eighthCapture))
                {
                    listMode.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                    anchor = await WaitAsync(() => listMode.IsChecked == true
                        && model.SelectedMedia?.MediaId == eighthCapture.MediaId
                        && (list.SelectedItem as MediaItemDto)?.MediaId == eighthCapture.MediaId);
                    gridMode.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                    anchor = anchor && await WaitAsync(() => gridMode.IsChecked == true
                        && (list.SelectedItem as MediaItemDto)?.MediaId == eighthCapture.MediaId);
                }

                if (Select(first) && Execute(add) && Select(eighthCapture) && Execute(add))
                    compared = await WaitAsync(() => panel.IsVisible && model.MediaComparisonWorkspaceOpen
                        && model.MediaComparisonItems.Select(x => x.MediaId).SequenceEqual(new[] { first.MediaId, eighthCapture.MediaId })
                        && Ready(firstImage, first) && Ready(secondImage, eighthCapture));
                if (model.MediaComparisonItems.Count > 0) Execute(clear);

                model.SelectedGame = gameA;
                switchedToEmpty = await WaitAsync(() => model.SelectedGame?.PlayniteId == gameA.PlayniteId
                    && model.MediaDetailsState == "Empty" && model.MediaSummary.TotalCount == 0
                    && list.Items.Count == 0 && model.SelectedMedia == null);
                model.SelectedGame = gameB;
                switchedBack = await WaitAsync(() => model.SelectedGame?.PlayniteId == gameB.PlayniteId
                    && list.Items.OfType<MediaItemDto>().Select(item => item.MediaId).OrderBy(id => id).SequenceEqual(expectedIds.OrderBy(id => id)));
            }
        }
        finally
        {
            if (gameB != null && model.SelectedGame?.PlayniteId != gameB.PlayniteId) model.SelectedGame = gameB;
            if (clear != null && model.MediaComparisonItems.Count > 0) Execute(clear);
            (wasGrid ? gridMode : listMode)?.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            restoreSelection = await WaitAsync(() =>
            {
                var restored = list.Items.OfType<MediaItemDto>().FirstOrDefault(item => item.MediaId == originalSelection)
                    ?? list.Items.OfType<MediaItemDto>().FirstOrDefault();
                if (restored == null || model.SelectedGame?.PlayniteId != gameB?.PlayniteId)
                    return false;
                if (originalSelection != null)
                    return restored.MediaId == originalSelection && Select(restored);
                list.SetCurrentValue(Selector.SelectedItemProperty, null);
                list.ScrollIntoView(restored);
                return list.SelectedItem == null;
            });
        }
        var passed = decoded.Count == 9 && badState == "Failed" && videoState == "Video" && videoExcluded
            && anchor && compared && switchedToEmpty && switchedBack && restoreSelection;
        return (passed, new
        {
            Status = passed ? "verified" : "failed", DecodedMediaIds = decoded.ToArray(), BadPreviewState = badState,
            VideoPreviewState = videoState, VideoExcludedFromComparison = videoExcluded, GridListAnchorRestored = anchor,
            ComparisonDecoded = compared, SwitchedToEmptyTwin = switchedToEmpty, ReturnedToFixtureRows = switchedBack,
            InitialSelectionRestored = restoreSelection, Input = "HostedProgrammaticProductionControls"
        });
    }
}
