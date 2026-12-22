using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rectangle = System.Windows.Shapes.Rectangle;
using System.Threading;
using GameSaveCenter.Playnite.Converters;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    private static async Task CaptureHostedHistoryFixturesAsync(DashboardView dashboard, string outputRoot, string theme)
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"), out var requested)
            || !Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var seederRun)
            || requested != seederRun
            || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted")
            return;

        var directory = Path.Combine(outputRoot, "history-fixture-embedded");
        Directory.CreateDirectory(directory);
        var results = new List<object>();
        var detailResults = new List<object>();
        var artResults = new List<object>();
        var artMode = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART");
        var artAfter = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART_PHASE") == "after";
        var followGameArtwork = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_GAME_ARTWORK_DISABLED") != "1";
        try
        {
            var window = Window.GetWindow(dashboard);
            using var process = Process.GetCurrentProcess();
            if (window == null || !IsGenuinelyEmbeddedDashboard(dashboard)
                || !ReferenceEquals(window, Application.Current?.MainWindow)
                || !string.Equals(process.ProcessName, "Playnite.DesktopApp", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The selected window is not the embedded in-process Playnite desktop.");

            var fixture = await ReadHostedHistoryFixturesAsync(requested);
            var games = fixture["games"] as JObject ?? throw new InvalidOperationException("The fixture manifest has no games.");
            var art = fixture["visualArt"] as JObject;
            if (!string.IsNullOrEmpty(artMode) && !string.Equals((string?)art?["mode"], artMode, StringComparison.Ordinal))
                throw new InvalidOperationException("The hosted history artwork mode did not match its isolated seed evidence.");
            if (!Guid.TryParse((string?)games["A1"], out var a) || !Guid.TryParse((string?)games["B7"], out var b) || a == Guid.Empty || b == Guid.Empty || a == b)
                throw new InvalidOperationException("The fixture manifest does not declare two distinct game IDs.");
            var model = dashboard.ViewModelForAudit;
            var oldGame = model.SelectedGame;
            var oldTab = model.SaveTabIndex;
            var oldState = window.WindowState;
            var oldSizeToContent = window.SizeToContent;
            var oldWidth = window.Width;
            var oldHeight = window.Height;
            try
            {
                dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Saves);
                model.SaveTabIndex = 0;
                foreach (var target in new[] { (Label: "A1", Id: a, Count: 1), (Label: "B7", Id: b, Count: 7) })
                {
                    if (!await SelectHostedHistoryFixtureAsync(dashboard, target.Id, target.Count))
                    {
                        results.Add(new { target.Label, target.Id, target.Count, Status = "history-count-or-selection-not-verified" });
                        continue;
                    }

                    if (art != null)
                    {
                        var withB7 = target.Label == "B7";
                        var cover = model.GetLibraryArtwork(target.Id.ToString("D"), cover: true);
                        var background = model.GetLibraryArtwork(target.Id.ToString("D"), cover: false);
                        var expectBackground = withB7 && artMode == "full";
                        var expectCover = withB7 && (artMode == "full" || artMode == "cover-only");
                        var deadline = DateTime.UtcNow.AddSeconds(5);
                        while (expectBackground && followGameArtwork && model.SelectedGameBackground == null && DateTime.UtcNow < deadline)
                            await Task.Delay(50);
                        if ((artAfter && model.IsHistoryGameArtworkEnabled != followGameArtwork)
                            || (model.SelectedGameBackground != null) != (expectBackground && followGameArtwork)
                            || (cover != null && File.Exists(cover)) != expectCover
                            || (background != null && File.Exists(background)) != expectBackground)
                            throw new InvalidOperationException("The isolated SDK artwork did not reach the selected game's production data source.");
                    }

                    foreach (var size in new[] { (1600d, 900d), (1280d, 800d), (980d, 640d), (620d, 500d) })
                    {
                        window.WindowState = WindowState.Normal;
                        window.SizeToContent = SizeToContent.Manual;
                        await WaitForRenderAsync(dashboard.Dispatcher);
                        for (var pass = 0; pass < 3; pass++)
                        {
                            window.Width = Math.Max(window.MinWidth, window.ActualWidth + size.Item1 - dashboard.ActualWidth);
                            window.Height = Math.Max(window.MinHeight, window.ActualHeight + size.Item2 - dashboard.ActualHeight);
                            await WaitForRenderAsync(dashboard.Dispatcher);
                            dashboard.UpdateLayout();
                            if (Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2)
                                break;
                        }

                        var dimensionMatch = Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2;
                        if (!HostedHistoryMatches(dashboard, target.Id, target.Count))
                        {
                            results.Add(new { target.Label, target.Id, target.Count, Width = size.Item1, Height = size.Item2, Status = "invalidated-after-resize" });
                            continue;
                        }
                        var png = Path.Combine(directory, $"{target.Label}-{size.Item1:0}x{size.Item2:0}-requested.png");
                        var scale = GetRenderScale(dashboard);
                        UiDiagnosticsExporters.SavePng(dashboard, png, scale);
                        HistoryFirstScreenProbe.Write(dashboard, Path.ChangeExtension(png, ".history.json"),
                            "EmbeddedPlaynite-HostedSyntheticHistory", scale, target.Label,
                            Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"));
                        results.Add(new { target.Label, target.Id, target.Count, Width = size.Item1, Height = size.Item2,
                            ActualWidth = dashboard.ActualWidth, ActualHeight = dashboard.ActualHeight, theme,
                            Image = Path.GetFileName(png), Status = dimensionMatch ? "measured-exact-content-size" : "actual-size-differs",
                            WorkArea = new { Width = SystemParameters.WorkArea.Width, Height = SystemParameters.WorkArea.Height },
                            Host = new { window.Width, window.Height, window.ActualWidth, window.ActualHeight,
                                window.MinWidth, window.MinHeight, MaxWidth = Finite(window.MaxWidth), MaxHeight = Finite(window.MaxHeight) },
                            RequiredWindowWidth = size.Item1 + window.ActualWidth - dashboard.ActualWidth,
                            RequiredWindowHeight = size.Item2 + window.ActualHeight - dashboard.ActualHeight });
                        if (target.Label == "B7")
                        {
                            detailResults.Add(await CaptureHostedHistoryDetailsAsync(dashboard, directory, Path.GetFileNameWithoutExtension(png),
                                target.Id, dimensionMatch, art, artResults, artAfter, followGameArtwork));
                            if (size == (1280d, 800d))
                            {
                                await CaptureHostedHistoryFourthRowAsync(dashboard, directory, target.Id, dimensionMatch, theme);
                                if (art == null && dimensionMatch && Environment.GetEnvironmentVariable("GSC_UI_AUDIT_REAL_PICKER_POINTER") == "1")
                                    await CaptureHostedHistoryTypeDateAsync(dashboard, directory, target.Id, theme);
                            }
                        }
                    }
                }
                await CaptureHostedP2WorkspaceSamplesAsync(dashboard, window, outputRoot, theme, b);
                // Run native input after all existing synthetic captures so an obstructed
                // desktop cannot invalidate the screenshot/history evidence.
                if (Environment.GetEnvironmentVariable("GSC_UI_AUDIT_REAL_PICKER_POINTER") == "1")
                {
                    dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Saves);
                    model.SaveTabIndex = 0;
                    if (!await SelectHostedHistoryFixtureAsync(dashboard, b, 7))
                        throw new InvalidOperationException("The private B7 history was not ready for native pointer verification.");
                    foreach (var size in new[] { (620, 500), (1280, 800), (1600, 900) })
                    {
                        window.WindowState = WindowState.Normal;
                        window.SizeToContent = SizeToContent.Manual;
                        await WaitForRenderAsync(dashboard.Dispatcher);
                        for (var pass = 0; pass < 3; pass++)
                        {
                            window.Width = Math.Max(window.MinWidth, window.ActualWidth + size.Item1 - dashboard.ActualWidth);
                            window.Height = Math.Max(window.MinHeight, window.ActualHeight + size.Item2 - dashboard.ActualHeight);
                            await WaitForRenderAsync(dashboard.Dispatcher);
                            dashboard.UpdateLayout();
                            if (Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2)
                                break;
                        }
                        var exact = Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2;
                        await CaptureNativePickerAsync(dashboard, window, outputRoot, theme, b, size.Item1, size.Item2, exact);
                    }
                }
            }
            finally
            {
                window.Width = oldWidth;
                window.Height = oldHeight;
                window.SizeToContent = oldSizeToContent;
                window.WindowState = oldState;
                model.SelectedGame = oldGame!;
                model.SaveTabIndex = oldTab;
            }
        }
        catch (Exception exception)
        {
            Logger.Warn("Hosted history fixture capture was incomplete: " + exception);
            results.Add(new
            {
                Status = "fixture-or-host-unverified", Diagnostic = exception.GetType().Name,
                FixtureProbeSeconds = GetHostedHistoryFixtureWaitSeconds()
            });
        }
        finally
        {
            UiDiagnosticsExporters.WriteJson(results, Path.Combine(directory, "fixture-captures.json"));
            UiDiagnosticsExporters.WriteJson(detailResults, Path.Combine(directory, "detail-captures.json"));
            if (!string.IsNullOrEmpty(artMode))
                UiDiagnosticsExporters.WriteJson(artResults, Path.Combine(directory, "v1-art-observations.json"));
        }
    }

    private static double? Finite(double value) => double.IsInfinity(value) ? (double?)null : value;

    // Replay the existing compact UI button on the verified embedded host. These pictures
    // are not initial-screen measurements or evidence of physical input.
    private static async Task<object> CaptureHostedHistoryDetailsAsync(
        DashboardView dashboard, string directory, string stem, Guid gameId, bool requestedSizeMatched,
        JObject? art, List<object> artResults, bool artAfter, bool followGameArtwork)
    {
        const string input = "verified-host-routed-button-click; not physical input";
        var saves = FindVisualChildren<SaveCenterView>(dashboard).FirstOrDefault(view => view.IsVisible);
        var button = saves?.FindName("SaveHistoryCompactDetailsButton") as ButtonBase;
        var wideButton = saves?.FindName("SaveHistoryWideDetailsButton") as ButtonBase;
        var closeButton = saves?.FindName("SaveHistoryCloseInspectorButton") as ButtonBase;
        var inspector = saves?.FindName("SaveHistoryInspectorFrame") as FrameworkElement;
        var grid = saves?.FindName("SaveHistoryGrid") as DataGrid;
        var table = saves?.FindName("SaveHistoryTableFrame") as FrameworkElement;
        var scroll = saves?.FindName("SaveHistoryPageScrollViewer") as ScrollViewer;
        var offset = scroll?.VerticalOffset ?? 0;
        var selected = (grid?.SelectedItem as BackupVersionDto)?.BackupId;
        var toastObstructions = new List<object>();
        HistoryGameArtObservation? closedCover = null, closedBackground = null;
        string? closed = null, opened = null;
        string? openLabel = null, closeLabel = null, closeControl = null, focusBeforeOpen = null;
        var status = "details-toggle-unavailable-in-this-layout";
        if (button == null || inspector == null || string.IsNullOrEmpty(selected))
            return new { stem, requestedSizeMatched, input, status, closed, opened };

        if (table != null && ReferenceEquals(table.Parent, inspector.Parent)
            && Grid.GetRow(inspector) == Grid.GetRow(table) && Grid.GetColumn(inspector) > Grid.GetColumn(table))
        {
            // The open desktop layout is still selection-driven, but its return button
            // now collapses the pane and reveals the distinct desktop reopen control.
            var tableInViewport = grid != null && HasHostedViewportArea(grid, dashboard);
            var inspectorInViewport = HasHostedViewportArea(inspector, dashboard);
            var sameSelection = SameSelection();
            var versionIdInViewport = WideVersionIdInViewport();
            var compactToggleHidden = button.Visibility == Visibility.Collapsed;
            var persistentLayoutObserved = tableInViewport && inspectorInViewport && sameSelection
                && versionIdInViewport && compactToggleHidden;
            if (persistentLayoutObserved && wideButton != null && closeButton != null)
                return await ReplayWideDetailsAsync(wideButton, closeButton);
            return new { stem, requestedSizeMatched, input = "verified-host-layout-observation; no input",
                status = persistentLayoutObserved ? "persistent-layout-confirmed-open-close-not-verified" : "persistent-layout-unverified",
                ContractStatus = "open-close-and-return-focus-not-verified",
                closed, opened, SelectedBackupId = selected, TableInViewport = tableInViewport,
                InspectorInViewport = inspectorInViewport, SelectionRetained = sameSelection,
                VersionIdInViewport = versionIdInViewport, CompactToggleHidden = compactToggleHidden,
                PersistentImage = persistentLayoutObserved ? stem + ".png" : null,
                OpenCloseVerified = false, InspectorRestoredClosed = (bool?)null, FocusRestoredToOpenControl = (bool?)null };
        }

        try
        {
            if (inspector.IsVisible)
                await TryCloseAsync();
            await PrepareReplayAsync(button);
            if (!inspector.IsVisible && CanReplay(button) && SameSelection())
            {
                openLabel = Label(button);
                closed = await SaveClosedVariantAsync();
                focusBeforeOpen = DescribeHostedHistoryFocus(Keyboard.FocusedElement);
                await ToggleAsync(button, true);
                if (inspector.IsVisible && SameSelection())
                {
                    if (closeButton?.IsVisible == true)
                        await RevealAsync(closeButton);
                    else
                        await RevealAsync(inspector);
                    if (HasHostedViewportArea(inspector, dashboard) && SameSelection())
                    {
                        var genuineClose = await FindCloseAsync();
                        if (genuineClose != null)
                        {
                            closeLabel = Label(genuineClose);
                            closeControl = genuineClose.Name;
                            opened = await SaveOpenedVariantAsync();
                        }
                    }
                }
            }
            status = opened == null ? "details-states-or-viewport-unverified" : "verified-existing-toggle";
        }
        catch (InvalidOperationException exception)
        {
            Logger.Warn("Hosted history detail replay could not be completed: " + exception);
            status = "details-replay-invalidated";
        }
        finally
        {
            if (inspector.IsVisible && SameSelection())
                await TryCloseAsync();
            scroll?.ScrollToVerticalOffset(offset);
            await WaitForRenderAsync(dashboard.Dispatcher);
        }
        var restored = !inspector.IsVisible && SameSelection();
        if (!restored)
            status = "details-close-or-selection-restoration-unverified";
        return new { stem, requestedSizeMatched, input, status, closed, opened, SelectedBackupId = selected,
            OpenControl = button.Name, OpenLabel = openLabel, CloseControl = closeControl, CloseLabel = closeLabel,
            InspectorRestoredClosed = !inspector.IsVisible, SelectionRestored = SameSelection(),
            FocusRestoredToOpenControl = button.IsKeyboardFocusWithin,
            FocusBeforeOpen = focusBeforeOpen, FocusAfterClose = DescribeHostedHistoryFocus(Keyboard.FocusedElement),
            FourthRowAndFilterExercised = false, ToastObstructions = toastObstructions };

        bool WideVersionIdInViewport() => FindVisualChildren<TextBlock>(inspector).Any(text =>
            AutomationProperties.GetName(text) == "所选版本编号"
            && string.Equals(text.Text, selected, StringComparison.Ordinal)
            && HasHostedViewportArea(text, dashboard));

        async Task<object> ReplayWideDetailsAsync(ButtonBase reopen, ButtonBase close)
        {
            var wideStatus = "wide-close-control-not-hit-testable";
            var collapsedWithSameSelection = false;
            var focusOnReopen = false;
            var reopenedWithSameSelection = false;
            var focusOnClose = false;
            try
            {
                await PrepareReplayAsync(close);
                if (CanReplay(close) && SameSelection())
                {
                    closeLabel = Label(close);
                    await ToggleAsync(close, false);
                    collapsedWithSameSelection = !inspector.IsVisible && SameSelection();
                    focusOnReopen = reopen.IsKeyboardFocusWithin;
                    if (collapsedWithSameSelection)
                        closed = await SaveClosedVariantAsync();
                    await PrepareReplayAsync(reopen);
                    wideStatus = !collapsedWithSameSelection ? "wide-close-or-selection-unverified" : "wide-reopen-control-not-hit-testable";
                    if (collapsedWithSameSelection && CanReplay(reopen))
                    {
                        openLabel = Label(reopen);
                        await ToggleAsync(reopen, true);
                        reopenedWithSameSelection = inspector.IsVisible && SameSelection()
                            && grid != null && HasHostedViewportArea(grid, dashboard)
                            && HasHostedViewportArea(inspector, dashboard) && WideVersionIdInViewport();
                        focusOnClose = close.IsKeyboardFocusWithin;
                        if (reopenedWithSameSelection)
                            opened = await SaveOpenedVariantAsync();
                        wideStatus = !reopenedWithSameSelection ? "wide-reopen-or-selection-unverified"
                            : !focusOnReopen || !focusOnClose ? "wide-keyboard-focus-restoration-unverified"
                            : "verified-existing-wide-toggle";
                    }
                }
            }
            catch (Exception exception)
            {
                Logger.Warn("Hosted wide history detail replay could not be completed: " + exception);
                wideStatus = "wide-detail-replay-invalidated";
            }
            finally
            {
                try
                {
                    if (!inspector.IsVisible && SameSelection())
                    {
                        await PrepareReplayAsync(reopen);
                        if (CanReplay(reopen))
                            await ToggleAsync(reopen, true);
                    }
                    scroll?.ScrollToVerticalOffset(offset);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                }
                catch (Exception exception)
                {
                    Logger.Warn("Hosted wide history detail replay cleanup could not be completed: " + exception);
                    wideStatus = "wide-detail-initial-layout-restoration-unverified";
                }
            }

            var initialLayoutRestored = inspector.IsVisible && SameSelection();
            if (!initialLayoutRestored && wideStatus == "verified-existing-wide-toggle")
                wideStatus = "wide-detail-initial-layout-restoration-unverified";
            var verified = requestedSizeMatched && wideStatus == "verified-existing-wide-toggle"
                && opened != null && closed != null;
            return new
            {
                stem, requestedSizeMatched, input, status = wideStatus,
                ContractStatus = verified ? "verified-on-hosted-wpf-input-path" : "open-close-and-return-focus-not-verified",
                closed, opened, SelectedBackupId = selected,
                OpenControl = reopen.Name, OpenLabel = openLabel, CloseControl = close.Name, CloseLabel = closeLabel,
                CollapsedWithSameSelection = collapsedWithSameSelection,
                ReopenedWithSameSelection = reopenedWithSameSelection,
                FocusRestoredToOpenControl = focusOnReopen, FocusMovedToCloseControl = focusOnClose,
                SelectionRestored = initialLayoutRestored, InitialOpenLayoutRestored = initialLayoutRestored,
                OpenCloseVerified = verified, ToastObstructions = toastObstructions
            };
        }

        string Label(ButtonBase candidate)
        {
            var label = AutomationProperties.GetName(candidate);
            return string.IsNullOrWhiteSpace(label) ? candidate.Content as string ?? string.Empty : label;
        }

        bool CanReplay(ButtonBase candidate)
        {
            if (!candidate.IsEnabled || string.IsNullOrWhiteSpace(Label(candidate)) || !HasHostedViewportArea(candidate, dashboard))
                return false;
            var center = candidate.TranslatePoint(new Point(candidate.ActualWidth / 2, candidate.ActualHeight / 2), dashboard);
            var hit = dashboard.InputHitTest(center) as DependencyObject;
            return hit != null && (ReferenceEquals(hit, candidate) || candidate.IsAncestorOf(hit));
        }

        async Task<ButtonBase?> FindCloseAsync()
        {
            // In the current P1 layout the overlay owns this control and can cover
            // the original trigger. Never click through it or bypass it with a flag.
            if (closeButton != null)
            {
                await PrepareReplayAsync(closeButton);
                return CanReplay(closeButton) ? closeButton : null;
            }
            await PrepareReplayAsync(button);
            return CanReplay(button) ? button : null; // Legacy layout only.
        }

        async Task TryCloseAsync()
        {
            var target = await FindCloseAsync();
            if (target != null && SameSelection())
                await ToggleAsync(target, false);
        }

        async Task PrepareReplayAsync(ButtonBase control)
        {
            await RevealAsync(control);
            if (!CanReplay(control))
                await ClearHistoryReplayToastAsync(dashboard, control, directory, stem, toastObstructions);
        }

        async Task RevealAsync(FrameworkElement element)
        {
            if (element.IsVisible && !HasHostedViewportArea(element, dashboard))
            {
                element.BringIntoView();
                await WaitForRenderAsync(dashboard.Dispatcher);
            }
        }

        async Task ToggleAsync(ButtonBase control, bool visible)
        {
            control.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            for (var pass = 0; pass < 12; pass++)
            {
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (inspector.IsVisible == visible && (!visible || inspector.Opacity >= 0.99))
                    break;
            }
        }

        bool SameSelection() => HostedHistoryMatches(dashboard, gameId, 7)
            && string.Equals((grid?.SelectedItem as BackupVersionDto)?.BackupId, selected, StringComparison.Ordinal);

        async Task<string> SaveClosedVariantAsync()
        {
            if (artAfter && art != null)
            {
                var mode = (string?)art["mode"];
                var cover = saves?.FindName("SaveHistoryCoverArt") as BlueprintGameArtwork;
                var background = saves?.FindName("SaveHistoryBackgroundArt") as BlueprintGameArtwork;
                (closedCover, closedBackground) = await CaptureClosedHistoryGameArtworkAsync(
                    dashboard, gameId, cover, background, followGameArtwork,
                    expectCover: mode == "full" || mode == "cover-only", expectBackground: mode == "full");
            }
            return SaveVariant("closed");
        }

        async Task<string> SaveOpenedVariantAsync()
        {
            if (art == null)
                return SaveVariant("open");

            var model = dashboard.ViewModelForAudit;
            var mode = (string?)art["mode"];
            var full = mode == "full";
            var image = FindVisualChildren<AsyncThumbnailImage>(inspector).FirstOrDefault(candidate =>
                AutomationProperties.GetName(candidate) == "存档封面预览");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (full && (model.CurrentBackupCover.State != BackupCoverState.Available || image?.Source == null)
                && DateTime.UtcNow < deadline)
                await Task.Delay(50);
            await WaitForRenderAsync(dashboard.Dispatcher);
            var cover = model.CurrentBackupCover;
            var decoded = image?.Source != null && image.PreviewState == "Ready";
            var imageInViewport = decoded && HasHostedViewportArea(image!, dashboard);
            var selectedMatches = SelectedFixtureMatches();
            var valid = selectedMatches && (model.SelectedGameBackground != null) == (full && followGameArtwork)
                && (full ? cover.State == BackupCoverState.Available && cover.MediaId == "gsc-v1-visual-b7-cover" && decoded
                    : cover.State == BackupCoverState.None && !decoded)
                && (!artAfter || (SameSelection() && closedCover?.Verified == true && closedBackground?.Verified == true));
            var png = SaveVariant("open");
            artResults.Add(new
            {
                Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"),
                Mode = mode, Stem = stem, Image = png, GameId = gameId, GameKey = (string?)art["gameKey"],
                SelectedBackupId = selected, RequestedSizeMatched = requestedSizeMatched,
                ActualWidth = dashboard.ActualWidth, ActualHeight = dashboard.ActualHeight,
                ParentScrollOffset = scroll?.VerticalOffset, InspectorOpen = inspector.IsVisible,
                ShellBackgroundDecoded = model.SelectedGameBackground != null,
                Phase = artAfter ? "after" : "before", FollowGameArtwork = followGameArtwork,
                // The header can be clipped when open at 1280. Measurements come from the matched CLOSED image.
                HistoryGameCover = closedCover, HistoryGameBackground = closedBackground,
                // On the unmodified History baseline the cover is a verified SDK source, not a required new view slot.
                SdkGameCoverAvailable = (string?)art["assets"]?["cover"]?["sdkReference"] is { Length: > 0 },
                VersionCoverState = cover.State.ToString(), VersionCoverDecoded = decoded,
                VersionCoverInViewport = imageInViewport, Status = valid ? "verified" : "art-or-selection-unverified"
            });
            return png;

            bool SelectedFixtureMatches() => SameSelection() &&
                string.Equals(selected, (string?)art["selectedVersion"], StringComparison.Ordinal);
        }

        string SaveVariant(string state)
        {
            var png = Path.Combine(directory, stem + "-details-" + state + ".png");
            var scale = GetRenderScale(dashboard);
            UiDiagnosticsExporters.SavePng(dashboard, png, scale);
            HistoryFirstScreenProbe.Write(dashboard, Path.ChangeExtension(png, ".history.json"),
                "EmbeddedPlaynite-HostedSyntheticHistory", scale, "B7-details-" + state,
                Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"));
            return Path.GetFileName(png);
        }
    }

    private sealed class HistoryGameArtObservation
    {
        public bool Verified { get; set; }
        public string Source { get; set; } = string.Empty;
        public bool IsVisible { get; set; }
        public bool HasDecodedImage { get; set; }
        public bool ActualPixelsMatchSdkSource { get; set; }
        public bool InViewport { get; set; }
        public double ActualWidth { get; set; }
        public double ActualHeight { get; set; }
        public int PixelWidth { get; set; }
        public int PixelHeight { get; set; }
    }

    private static async Task<(HistoryGameArtObservation Cover, HistoryGameArtObservation Background)>
        CaptureClosedHistoryGameArtworkAsync(DashboardView dashboard, Guid gameId, BlueprintGameArtwork? cover,
            BlueprintGameArtwork? background, bool follow, bool expectCover, bool expectBackground)
    {
        var wantCover = follow && expectCover;
        var wantBackground = follow && expectBackground;
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(5) &&
               ((wantCover && cover != null && !Ready(cover)) || (wantBackground && background != null && !Ready(background))))
            await Task.Delay(35);
        await WaitForRenderAsync(dashboard.Dispatcher);
        var visibleCover = await ReadAsync(cover, BlueprintArtworkSource.CoverOnly, wantCover);
        var visibleBackground = await ReadAsync(background, BlueprintArtworkSource.BackgroundOnly, wantBackground);
        return (visibleCover, visibleBackground);

        bool Ready(BlueprintGameArtwork control) => CurrentRectangle(control) is Rectangle r
            && r.Fill is ImageBrush && r.Opacity >= 0.99;

        Rectangle? CurrentRectangle(BlueprintGameArtwork element) => element.Children.OfType<Rectangle>().LastOrDefault();

        async Task<HistoryGameArtObservation> ReadAsync(BlueprintGameArtwork? layer, BlueprintArtworkSource source, bool shouldDecode)
        {
            var result = new HistoryGameArtObservation { Source = layer?.Source.ToString() ?? "missing" };
            if (layer == null || !layer.IsLoaded || layer.Source != source
                || !string.Equals(layer.Game?.PlayniteId, gameId.ToString("D"), StringComparison.OrdinalIgnoreCase)
                || !ReferenceEquals(layer.Owner, dashboard.ViewModelForAudit) || layer.IsHitTestVisible)
                return result;

            var current = CurrentRectangle(layer);
            var image = (current?.Fill as ImageBrush)?.ImageSource as BitmapSource;
            result.IsVisible = layer.IsVisible;
            result.HasDecodedImage = layer.HasVisibleArtwork && image != null;
            result.InViewport = result.HasDecodedImage && current!.Opacity >= 0.99
                && HasHostedViewportArea(current, dashboard);
            result.ActualWidth = layer.ActualWidth;
            result.ActualHeight = layer.ActualHeight;
            result.PixelWidth = image?.PixelWidth ?? 0;
            result.PixelHeight = image?.PixelHeight ?? 0;
            if (!shouldDecode)
            {
                // In the preference-off case the seeded bytes still exist, but no decorative
                // image may be decoded or linger even in the old cross-fade rectangle.
                result.Verified = !layer.HasVisibleArtwork
                    && !layer.Children.OfType<Rectangle>().Any(rectangle => rectangle.Fill is ImageBrush)
                    && layer.Visibility == (follow ? Visibility.Visible : Visibility.Collapsed);
                return result;
            }

            var path = dashboard.ViewModelForAudit.GetLibraryArtwork(gameId.ToString("D"),
                cover: source == BlueprintArtworkSource.CoverOnly);
            if (path == null || image == null || !result.InViewport)
                return result;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                var requested = (int)Math.Min(2048, Math.Ceiling(layer.ActualWidth * VisualTreeHelper.GetDpi(layer).DpiScaleX / 128) * 128);
                var expected = await AsyncThumbnailLoader.LoadAsync(path, requested, timeout.Token, preserveSourceSize: true);
                result.ActualPixelsMatchSdkSource = expected != null
                    && (ReferenceEquals(image, expected) || HaveSameFixturePixels(image, expected));
                result.Verified = result.ActualPixelsMatchSdkSource && result.IsVisible && result.HasDecodedImage;
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
            return result;
        }
    }

    private static bool HaveSameFixturePixels(BitmapSource actual, BitmapSource expected)
    {
        if (actual.PixelWidth != expected.PixelWidth || actual.PixelHeight != expected.PixelHeight
            || actual.PixelWidth <= 0 || actual.PixelHeight <= 0 || actual.PixelWidth > 2048 || actual.PixelHeight > 2048)
            return false;
        int stride = checked(actual.PixelWidth * 4);
        var actualPixels = new byte[checked(stride * actual.PixelHeight)];
        var expectedPixels = new byte[actualPixels.Length];
        new FormatConvertedBitmap(actual, PixelFormats.Bgra32, null, 0).CopyPixels(actualPixels, stride, 0);
        new FormatConvertedBitmap(expected, PixelFormats.Bgra32, null, 0).CopyPixels(expectedPixels, stride, 0);
        return actualPixels.SequenceEqual(expectedPixels);
    }

    private static bool HasHostedViewportArea(FrameworkElement element, FrameworkElement viewport)
    {
        if (!element.IsLoaded || !element.IsVisible || !viewport.IsAncestorOf(element))
            return false;
        Rect Local(FrameworkElement item) => item.TransformToAncestor(viewport).TransformBounds(new Rect(item.RenderSize));
        var bounds = Local(element);
        bounds.Intersect(new Rect(viewport.RenderSize));
        for (DependencyObject? node = element; node != null && !ReferenceEquals(node, viewport); node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement ancestor)
            {
                if (ancestor.ClipToBounds || ancestor is ScrollContentPresenter)
                    bounds.Intersect(Local(ancestor));
                var clip = VisualTreeHelper.GetClip(ancestor);
                if (clip != null)
                    bounds.Intersect(ancestor.TransformToAncestor(viewport).TransformBounds(clip.Bounds));
            }
        }
        return !bounds.IsEmpty && bounds.Width > 6 && bounds.Height > 6;
    }

    private static async Task<JObject> ReadHostedHistoryFixturesAsync(Guid run)
    {
        var seedDirectory = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
        if (string.IsNullOrWhiteSpace(seedDirectory))
            throw new InvalidOperationException("The fixture must come from an isolated seeder run.");

        var manifest = Path.Combine(seedDirectory, "history-fixture.json");
        // Keep a little headroom for writing the private history fixture after
        // a slow hosted Playnite startup. This never changes the nonce/status checks.
        var waitSeconds = GetHostedHistoryFixtureWaitSeconds();
        var deadline = DateTime.UtcNow.AddSeconds(waitSeconds);
        do
        {
            if (File.Exists(manifest))
            {
                var document = JObject.Parse(File.ReadAllText(manifest));
                if (!Guid.TryParse((string?)document["runId"], out var actual) || actual != run
                    || !string.Equals((string?)document["status"], "seeded", StringComparison.Ordinal))
                    throw new InvalidOperationException("The fixture manifest run was not verified.");
                return document;
            }
            await Task.Delay(150);
        } while (DateTime.UtcNow < deadline);
        throw new TimeoutException($"The isolated Worker fixture manifest was not produced within {waitSeconds} seconds.");
    }

    private static int GetHostedHistoryFixtureWaitSeconds()
    {
        var hostedBlueprintFixture = Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE")
            is "after" or "after-light-reduced" or "after-wide"
            && Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") == "pull_request"
            && Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") == "Nikilua/GameSaveCenter"
            && Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") == "dot/ui-blueprint-20261215"
            && Environment.GetEnvironmentVariable("GITHUB_BASE_REF") == "main";
        return hostedBlueprintFixture ? 145 : 65;
    }

    private static async Task<bool> SelectHostedHistoryFixtureAsync(DashboardView dashboard, Guid id, int expected)
    {
        var model = dashboard.ViewModelForAudit;
        var selected = false;
        var refreshed = false;
        var deadline = DateTime.UtcNow.AddSeconds(20);
        do
        {
            var item = model.GamePicker.Items.FirstOrDefault(candidate =>
                Guid.TryParse(candidate.Game.PlayniteId, out var guid) && guid == id);
            if (!selected && item != null)
            {
                model.SaveTabIndex = 0;
                model.SelectedGame = item.Game;
                selected = true;
            }
            await WaitForRenderAsync(dashboard.Dispatcher);
            if (selected && HostedHistoryMatches(dashboard, id, expected))
                return true;
            if (selected && !refreshed && model.BackupHistoryTotalCount != expected
                && model.LoadDetailsCommand.CanExecute(null))
            {
                model.LoadDetailsCommand.Execute(null);
                refreshed = true;
            }
            await Task.Delay(125);
        } while (DateTime.UtcNow < deadline);
        return false;
    }

    private static string? DescribeHostedHistoryFocus(IInputElement? element)
        => element is FrameworkElement control ? control.GetType().Name + "#" + control.Name : element?.GetType().Name;

    private static bool HostedHistoryMatches(DashboardView dashboard, Guid id, int expected)
    {
        var vm = dashboard.ViewModelForAudit;
        if (!Guid.TryParse(vm.SelectedGame?.PlayniteId, out var selected) || selected != id
            || vm.IsBusy || vm.BackupHistoryHasActiveFilters || vm.BackupHistoryTotalCount != expected)
            return false;
        var saves = FindVisualChildren<SaveCenterView>(dashboard).FirstOrDefault(view => view.IsVisible);
        return saves?.FindName("SaveHistoryGrid") is DataGrid grid && grid.Items.Count == expected
            && grid.Items.OfType<BackupVersionDto>().Count(row => Guid.TryParse(row.PlayniteId, out var rowId) && rowId == id) == expected
            && (grid.SelectedItem == null ||
                (grid.SelectedItem is BackupVersionDto selectedRow && Guid.TryParse(selectedRow.PlayniteId, out var selectedRowId) && selectedRowId == id));
    }
}
