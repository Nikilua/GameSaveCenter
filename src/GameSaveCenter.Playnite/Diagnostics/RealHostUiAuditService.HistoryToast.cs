using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    private static async Task ProbeHistoryToastAsync(DashboardView dashboard, string outputRoot)
    {
        var history = FindVisualChildren<SaveCenterView>(dashboard)
            .FirstOrDefault(view => HasHostedViewportArea(view.SaveHistorySummaryCard, dashboard));
        var header = history?.SaveHistorySummaryCard;
        var target = header == null ? null : FindVisualChildren<ButtonBase>(header)
            .Where(button => button.IsEnabled && button.Focusable && HasHostedViewportArea(button, dashboard))
            .OrderByDescending(button => button.Name == "SaveHistoryCompactDetailsButton" ||
                                         button.Name == "SaveHistoryWideDetailsButton")
            .ThenByDescending(button => Bounds(button).Right)
            .FirstOrDefault();
        var report = Path.Combine(outputRoot, "history-toast.json");
        if (target == null || header == null || history == null)
        {
            UiDiagnosticsExporters.WriteJson(new { Status = "no-enabled-history-action" }, report);
            return;
        }

        bool Hits(FrameworkElement element, Point point)
        {
            var hit = dashboard.InputHitTest(element.TranslatePoint(point, dashboard)) as DependencyObject;
            return HistoryHitBelongsTo(element, hit);
        }

        Rect Bounds(FrameworkElement element) =>
            element.TransformToAncestor(dashboard).TransformBounds(new Rect(element.RenderSize));

        bool[] SampleTarget()
        {
            var x = target.ActualWidth / 2;
            var y = target.ActualHeight / 2;
            return new[] { new Point(x, y), new Point(2, y), new Point(x * 2 - 2, y),
                new Point(x, 2), new Point(x, y * 2 - 2) }
                .Select(point => target.IsEnabled && HasHostedViewportArea(target, dashboard) && Hits(target, point)).ToArray();
        }

        var model = dashboard.ViewModelForAudit;
        var game = model.SelectedGame?.PlayniteId;
        var version = model.SelectedBackup?.BackupId;
        bool SameSelection() => !string.IsNullOrEmpty(game)
            && string.Equals(game, model.SelectedGame?.PlayniteId, StringComparison.OrdinalIgnoreCase)
            && version == model.SelectedBackup?.BackupId;

        var before = SampleTarget();
        var focused = target.Focus() && target.IsKeyboardFocused;
        var toast = dashboard.ShowHistoryToastForAudit();
        await Task.Delay(400);
        await WaitForRenderAsync(dashboard.Dispatcher);
        var close = FindVisualChildren<ButtonBase>(toast).FirstOrDefault(button =>
            AutomationProperties.GetName(button) == "关闭通知提示" &&
            Hits(button, new Point(button.ActualWidth / 2, button.ActualHeight / 2)));
        var hits = SampleTarget();
        var focusRetained = focused && target.IsKeyboardFocused;
        var selectionRetained = SameSelection();
        var bounds = Bounds(target);
        var card = Bounds(toast);
        var toolbar = Bounds(header);
        var overlapsHeaderActions = card.IntersectsWith(new Rect(toolbar.Left, 0, toolbar.Width, Math.Max(0, toolbar.Top)));
        var columns = FindVisualChildren<DataGridColumnHeadersPresenter>(history.SaveHistoryGrid)
            .FirstOrDefault(item => HasHostedViewportArea(item, dashboard));
        var empty = history.SaveHistoryEmptyStateSurface.IsVisible
            ? history.SaveHistoryEmptyStateSurface : history.SaveHistoryNoResultsEmptyState;
        var columnBounds = columns == null ? Rect.Empty : Bounds(columns);
        var emptyBounds = empty.IsVisible ? Bounds(empty) : Rect.Empty;
        double? headerGap = columns != null && empty.IsVisible
            ? emptyBounds.Top - columnBounds.Bottom : (double?)null;
        var emptyAction = FindVisualChildren<ButtonBase>(empty).FirstOrDefault(button => button.IsVisible);
        bool? actionHit = emptyAction == null ? (bool?)null : Hits(emptyAction,
            new Point(emptyAction.ActualWidth / 2, emptyAction.ActualHeight / 2));
        var clear = target.IsEnabled && toast.IsVisible && close != null && hits.All(hit => hit)
            && (!empty.IsVisible || headerGap >= 8) && actionHit != false
            && columns != null && !card.IntersectsWith(columnBounds) && !card.IntersectsWith(emptyBounds)
            && !card.IntersectsWith(bounds) && !card.IntersectsWith(toolbar) && !overlapsHeaderActions;
        UiDiagnosticsExporters.SavePng(dashboard, Path.Combine(outputRoot, "history-toast.png"), GetRenderScale(dashboard));
        var closeFocused = close != null && close.Focus() && close.IsKeyboardFocused;
        close?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await WaitForHistoryToastExitAsync(toast);
        await WaitForRenderAsync(dashboard.Dispatcher);
        var after = SampleTarget();
        var focusReturned = closeFocused && target.IsKeyboardFocused;
        var selectionStable = selectionRetained && SameSelection();
        UiDiagnosticsExporters.WriteJson(new
        {
            Status = clear && !toast.IsLoaded && before.All(hit => hit) && after.All(hit => hit)
                && focusRetained && focusReturned && selectionStable ? "clear" : "review",
            BeforeHits = before, AfterHits = after,
            TargetFocused = focused, FocusRetained = focusRetained, CloseFocused = closeFocused,
            OverlapsHeaderActions = overlapsHeaderActions,
            FocusReturned = focusReturned, SelectionStable = selectionStable, HadVersion = version != null,
            Target = string.IsNullOrEmpty(target.Name) ? AutomationProperties.GetName(target) : target.Name,
            ToolbarBounds = toolbar.ToString(), TargetBounds = bounds.ToString(),
            ColumnBounds = columnBounds.ToString(), EmptyBounds = emptyBounds.ToString(),
            HeaderToEmptyGap = headerGap, EmptyAction = emptyAction?.Name, EmptyActionHit = actionHit,
            ToastBounds = card.ToString(), CenterLeftRightTopBottom = hits, CloseHit = close != null,
            Closed = !toast.IsLoaded
        }, report);
    }

    private static async Task WaitForHistoryToastExitAsync(FeedbackToast toast)
    {
        var watch = Stopwatch.StartNew();
        while (toast.IsLoaded && toast.IsVisible && watch.Elapsed < TimeSpan.FromSeconds(2))
        {
            await WaitForRenderAsync(toast.Dispatcher);
            if (toast.IsLoaded && toast.IsVisible)
                await Task.Delay(35);
        }
    }

    // An isolated media fixture can create a real notification while this audit
    // captures history. Preserve it, then use its normal close affordance. Never
    // invoke the history control through the notification (or any other overlay).
    private static async Task ClearHistoryReplayToastAsync(DashboardView dashboard, FrameworkElement target,
        string directory, string stem, List<object> evidence)
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var toast = ToastCovering(target);
            if (toast == null)
                return;

            var title = AutomationProperties.GetName(toast);
            string? before = null;
            string? captureError = null;
            try
            {
                var png = Path.Combine(directory, $"{stem}-toast-before-{evidence.Count + 1:00}-{target.Name}.png");
                UiDiagnosticsExporters.SavePng(dashboard, png, GetRenderScale(dashboard));
                before = Path.GetFileName(png);
            }
            catch (Exception exception)
            {
                captureError = exception.GetType().Name;
                Logger.Warn("Hosted history toast obstruction capture failed: " + exception);
            }

            var close = FindVisualChildren<ButtonBase>(toast).FirstOrDefault(candidate =>
                AutomationProperties.GetName(candidate) == "关闭通知提示" && CenterHits(candidate));
            close?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            await WaitForHistoryToastExitAsync(toast);

            var stillVisible = toast.IsLoaded && toast.IsVisible;
            var targetHitTestable = CenterHits(target);
            evidence.Add(new
            {
                Control = target.Name,
                Toast = title,
                BeforeImage = before,
                CaptureError = captureError,
                Recovery = close != null ? "hit-tested-existing-toast-close-click" : "waited-for-toast-to-close",
                ToastStillVisible = stillVisible,
                TargetHitTestable = targetHitTestable,
                Status = targetHitTestable && !stillVisible ? "toast-closed-target-hit-testable"
                    : stillVisible ? "toast-close-not-observed" : "toast-closed-target-still-obstructed"
            });
            if (targetHitTestable || stillVisible)
                return;
        }

        DependencyObject? CenterHit(FrameworkElement element)
        {
            if (!element.IsEnabled || !HasHostedViewportArea(element, dashboard))
                return null;
            var center = element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), dashboard);
            return dashboard.InputHitTest(center) as DependencyObject;
        }

        bool CenterHits(FrameworkElement element)
        {
            var hit = CenterHit(element);
            return HistoryHitBelongsTo(element, hit);
        }

        FeedbackToast? ToastCovering(FrameworkElement element)
        {
            for (var hit = CenterHit(element); hit != null && !ReferenceEquals(hit, dashboard); hit = ParentOf(hit))
            {
                if (ReferenceEquals(hit, element))
                    return null;
                if (hit is FeedbackToast toast)
                    return toast;
            }
            return null;
        }

    }

    internal static bool HistoryHitBelongsTo(FrameworkElement target, DependencyObject? hit)
    {
        // InputHitTest can return a Run inside the button label, not just a Visual.
        for (; hit != null; hit = ParentOf(hit))
            if (ReferenceEquals(hit, target)) return true;
        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject child) => child switch
    {
        Visual or Visual3D => VisualTreeHelper.GetParent(child),
        FrameworkContentElement content => content.Parent ?? ContentOperations.GetParent(content),
        ContentElement content => ContentOperations.GetParent(content),
        _ => null
    };
}
