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

            var watch = Stopwatch.StartNew();
            while (toast.IsLoaded && toast.IsVisible && watch.Elapsed < TimeSpan.FromSeconds(2))
            {
                // Yield during the real closing animation; script success still depends
                // on the target's independent rendered center hit test afterward.
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (toast.IsLoaded && toast.IsVisible)
                    await Task.Delay(35);
            }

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
            return hit != null && (ReferenceEquals(hit, element) || element.IsAncestorOf(hit));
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

        static DependencyObject? ParentOf(DependencyObject child) => child switch
        {
            Visual or Visual3D => VisualTreeHelper.GetParent(child),
            FrameworkContentElement content => content.Parent ?? ContentOperations.GetParent(content),
            ContentElement content => ContentOperations.GetParent(content),
            _ => null
        };
    }
}
