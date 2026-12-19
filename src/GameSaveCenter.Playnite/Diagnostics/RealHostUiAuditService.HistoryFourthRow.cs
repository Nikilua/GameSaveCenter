using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // Called only for the B7 fixture in the existing isolated, embedded Playnite audit.
    private static async Task CaptureHostedHistoryFourthRowAsync(
        DashboardView dashboard, string directory, Guid gameId, bool requestedSizeMatched, string theme)
    {
        const string stem = "B7-1280x800-fourth-row-filter";
        var stages = new List<object>();
        var toastObstructions = new List<object>();
        var status = "not-run";
        string? cleanupError = null;
        string? captureError = null;
        string? operationError = null;
        var saves = FindVisualChildren<SaveCenterView>(dashboard).FirstOrDefault(view => view.IsVisible);
        var grid = saves?.FindName("SaveHistoryGrid") as DataGrid;
        var search = saves?.FindName("SaveHistorySearchTextBox") as TextBox;
        var open = saves?.FindName("SaveHistoryCompactDetailsButton") as ButtonBase;
        var close = saves?.FindName("SaveHistoryCloseInspectorButton") as ButtonBase;
        var inspector = saves?.FindName("SaveHistoryInspectorFrame") as FrameworkElement;
        var page = saves?.FindName("SaveHistoryPageScrollViewer") as ScrollViewer;
        var vm = dashboard.ViewModelForAudit;
        var originalSelection = grid?.SelectedItem as BackupVersionDto;
        var originalSearch = search?.Text;
        var originalOffset = page?.VerticalOffset ?? 0;
        var inner = grid == null ? null : FindVisualChildren<ScrollViewer>(grid).FirstOrDefault(viewer => viewer.Name == "DG_ScrollViewer");
        var originalInnerOffset = inner?.VerticalOffset ?? 0;
        BackupVersionDto? fourth = null;
        IValueProvider? searchProvider = null;
        var opened = false;

        try
        {
            status = "actual-content-size-does-not-match";
            if (!requestedSizeMatched)
                return;
            status = "required-compact-controls-or-baseline-unavailable";
            if (grid == null || search == null || open == null || close == null || inspector == null
                || page == null || !open.IsVisible || inspector.IsVisible || !HostedHistoryMatches(dashboard, gameId, 7))
                return;
            Capture("01-unfiltered-list");

            status = "fourth-current-row-not-realized-or-visible";
            fourth = grid.Items[3] as BackupVersionDto;
            if (fourth == null || !Guid.TryParse(fourth.PlayniteId, out var owner) || owner != gameId || !RowInViewport(3))
                return;
            status = "fourth-row-selection-provider-unavailable";
            if (FindSelectionProvider(grid, fourth) is not ISelectionItemProvider selection)
                return;
            status = "fourth-row-selection-not-observed";
            selection.Select();
            await WaitForRenderAsync(dashboard.Dispatcher);
            if (!selection.IsSelected || !SelectedFourth() || !RowInViewport(3))
                return;
            Capture("02-fourth-row-selected");

            status = "details-launcher-not-hit-testable-or-focused";
            await PrepareReplayAsync(open);
            if (!CanReplay(open) || !open.Focus() || Keyboard.Focus(open) != open)
                return;
            status = "details-open-or-selected-version-unverified";
            opened = true;
            await ReplayAsync(open, true);
            if (!inspector.IsVisible || !SelectedFourth() || !HasHostedViewportArea(inspector, dashboard))
                return;
            Capture("03-fourth-row-details-open");

            status = "history-search-not-hit-testable-or-focused";
            await PrepareReplayAsync(search);
            if (!CanReplay(search) || !search.Focus() || Keyboard.Focus(search) != search)
                return;
            status = "history-search-value-provider-unavailable";
            searchProvider = UIElementAutomationPeer.CreatePeerForElement(search)?.GetPattern(PatternInterface.Value) as IValueProvider;
            if (searchProvider == null || searchProvider.IsReadOnly)
                return;
            status = "filter-did-not-retain-fourth-row-as-sole-match";
            searchProvider.SetValue(fourth.BackupId);
            await WaitForAsync(FilterRetainsFourth);
            if (!FilterRetainsFourth())
                return;
            status = "details-disappeared-before-explicit-close";
            if (!inspector.IsVisible)
                return;
            await PrepareReplayAsync(close);
            Capture("04-filter-applied-details-open");

            status = "details-close-control-not-hit-testable";
            if (!CanReplay(close))
                return;
            status = "details-did-not-close";
            await ReplayAsync(close, false);
            if (inspector.IsVisible)
                return;
            status = "filter-or-selected-row-not-restored-after-close";
            if (!FilterRetainsFourth() || !RowInViewport(0))
                return;
            status = "focus-did-not-return-to-details-launcher";
            if (!open.IsKeyboardFocusWithin)
                return;
            status = "verified-fourth-row-filter-close-and-focus";
            Capture("05-filter-and-fourth-row-retained");
        }
        catch (Exception exception)
        {
            // Keep the failed step and live state; the normal 1280/980/620 capture remains independent.
            operationError = exception.GetType().Name;
            Logger.Warn("Hosted history fourth-row replay stopped at " + status + ": " + exception);
        }
        finally
        {
            if (status != "verified-fourth-row-filter-close-and-focus")
                Capture("failure-last-observed");
            try
            {
                if (opened && inspector?.IsVisible == true && close != null)
                {
                    await PrepareReplayAsync(close);
                    if (CanReplay(close))
                        await ReplayAsync(close, false);
                }

                if (searchProvider != null && !string.Equals(search?.Text, originalSearch, StringComparison.Ordinal))
                {
                    searchProvider.SetValue(originalSearch ?? string.Empty);
                    await WaitForAsync(() => HostedHistoryMatches(dashboard, gameId, 7));
                }
                if (grid != null && originalSelection != null
                    && !string.Equals((grid.SelectedItem as BackupVersionDto)?.BackupId, originalSelection.BackupId, StringComparison.Ordinal))
                {
                    var item = grid.Items.OfType<BackupVersionDto>().FirstOrDefault(row => row.BackupId == originalSelection.BackupId);
                    if (item != null)
                        FindSelectionProvider(grid, item)?.Select();
                }
                page?.ScrollToVerticalOffset(originalOffset);
                inner?.ScrollToVerticalOffset(originalInnerOffset);
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (requestedSizeMatched && fourth != null && (!HostedHistoryMatches(dashboard, gameId, 7)
                    || !string.Equals((grid?.SelectedItem as BackupVersionDto)?.BackupId, originalSelection?.BackupId, StringComparison.Ordinal)
                    || inspector?.IsVisible == true))
                    cleanupError = "original-list-state-not-restored";
            }
            catch (Exception exception)
            {
                cleanupError = exception.GetType().Name;
                Logger.Warn("Hosted history fourth-row cleanup could not finish: " + exception);
            }
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = status, OperationError = operationError, CaptureError = captureError, CleanupError = cleanupError,
                Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"),
                Theme = theme, RequestedSizeMatched = requestedSizeMatched,
                ViewportDip = new { Width = dashboard.ActualWidth, Height = dashboard.ActualHeight },
                Input = "hosted WPF UI Automation selection/value and hit-tested routed button clicks; not physical input",
                FourthVersionId = fourth?.BackupId,
                FourthRowFilterCloseVerified = status == "verified-fourth-row-filter-close-and-focus"
                    && operationError == null && captureError == null && cleanupError == null,
                Stages = stages, ToastObstructions = toastObstructions
            }, Path.Combine(directory, stem + ".json"));
        }

        bool SelectedFourth() => fourth != null && grid?.SelectedItem is BackupVersionDto item
            && string.Equals(item.BackupId, fourth.BackupId, StringComparison.Ordinal)
            && string.Equals(vm.SelectedBackup?.BackupId, fourth.BackupId, StringComparison.Ordinal)
            && Guid.TryParse(vm.SelectedGame?.PlayniteId, out var selectedGame) && selectedGame == gameId;

        bool FilterRetainsFourth() => SelectedFourth() && grid?.Items.Count == 1
            && grid.Items[0] is BackupVersionDto match && string.Equals(match.BackupId, fourth?.BackupId, StringComparison.Ordinal)
            && vm.BackupHistoryHasActiveFilters && vm.BackupHistoryTotalCount == 7
            && string.Equals(search?.Text, fourth?.BackupId, StringComparison.Ordinal);

        bool RowInViewport(int index) => grid?.ItemContainerGenerator.ContainerFromIndex(index) is DataGridRow row
            && HasHostedViewportArea(row, dashboard);

        bool CanReplay(FrameworkElement element)
        {
            if (!element.IsEnabled || !HasHostedViewportArea(element, dashboard))
                return false;
            var center = element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), dashboard);
            var hit = dashboard.InputHitTest(center) as DependencyObject;
            return hit != null && (ReferenceEquals(hit, element) || element.IsAncestorOf(hit));
        }

        async Task RevealAsync(FrameworkElement element)
        {
            if (element.IsVisible && !CanReplay(element))
            {
                element.BringIntoView();
                await WaitForRenderAsync(dashboard.Dispatcher);
            }
        }

        async Task PrepareReplayAsync(FrameworkElement control)
        {
            await RevealAsync(control);
            if (!CanReplay(control))
                await ClearHistoryReplayToastAsync(dashboard, control, directory, stem, toastObstructions);
        }

        async Task ReplayAsync(ButtonBase control, bool visible)
        {
            control.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await WaitForAsync(() => inspector?.IsVisible == visible && (!visible || inspector!.Opacity >= .99));
        }

        async Task WaitForAsync(Func<bool> condition)
        {
            for (var pass = 0; pass < 12; pass++)
            {
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (condition()) return;
            }
        }

        void Capture(string stage)
        {
            string? image = null;
            try
            {
                var png = Path.Combine(directory, stem + "-" + stage + ".png");
                var scale = GetRenderScale(dashboard);
                UiDiagnosticsExporters.SavePng(dashboard, png, scale);
                image = Path.GetFileName(png);
                HistoryFirstScreenProbe.Write(dashboard, Path.ChangeExtension(png, ".history.json"),
                    "EmbeddedPlaynite-HostedSyntheticHistory", scale, stage, Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"));
            }
            catch (Exception exception)
            {
                captureError = exception.GetType().Name;
                Logger.Warn("Hosted history fourth-row capture could not finish at " + stage + ": " + exception);
            }
            stages.Add(new
            {
                Stage = stage, Image = image, InspectorVisible = inspector?.IsVisible,
                SelectedVersionId = (grid?.SelectedItem as BackupVersionDto)?.BackupId,
                SelectedIndex = grid?.SelectedIndex, RenderedListCount = grid?.Items.Count,
                Search = search?.Text, ActiveFilter = vm.BackupHistoryHasActiveFilters,
                PageOffset = page?.VerticalOffset, InnerGridOffset = inner?.VerticalOffset,
                RowInViewport = grid?.SelectedIndex >= 0 && RowInViewport(grid.SelectedIndex),
                FocusOnLauncher = open?.IsKeyboardFocusWithin,
                FocusedElement = (Keyboard.FocusedElement as FrameworkElement)?.Name
            });
        }
    }

    private static ISelectionItemProvider? FindSelectionProvider(DataGrid grid, BackupVersionDto item)
        => UIElementAutomationPeer.CreatePeerForElement(grid)?.GetChildren()
            ?.OfType<DataGridItemAutomationPeer>()
            .FirstOrDefault(peer => ReferenceEquals(peer.Item, item))
            ?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
}
