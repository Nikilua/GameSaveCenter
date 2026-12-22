using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // Only the existing isolated, synthetic workspace lane calls this. Observe the
    // real UIA provider and focus; never call Invoke, Execute, or any native input.
    private static async Task<object> ObserveHostedHomeFocusAsync(
        DashboardView dashboard, OverviewView view, Window host, Guid fixtureGame)
    {
        var vm = dashboard.ViewModelForAudit;
        var page = view.FindName("OverviewStackScrollSurface") as ScrollViewer;
        var originalFocus = Keyboard.FocusedElement as FrameworkElement;
        var originalWorkspace = vm.CurrentWorkspace;
        var originalOffset = page?.VerticalOffset ?? 0;
        var originalHorizontalOffset = page?.HorizontalOffset ?? 0;
        if (originalWorkspace != WorkspaceKind.Overview || !IsFixtureSelected())
            return new { Status = "synthetic-home-identity-unverified" };

        var viewport = page == null ? null : FindVisualChildren<ScrollContentPresenter>(page)
            .FirstOrDefault(candidate => candidate.TemplatedParent == page);
        var library = view.FindName("Library") as OverviewLibraryPanel;
        var banner = library?.FindName("GameBanner") as BlueprintGameBanner;
        var bannerScope = (banner?.FindName("Scope") as TextBlock)?.Text;
        var bannerTitle = (banner?.FindName("Title") as TextBlock)?.Text;
        var bannerIdentity = banner?.DataContext is DashboardViewModel owner && ReferenceEquals(owner, vm)
            && string.Equals(bannerTitle, vm.SelectedGame?.Name, StringComparison.Ordinal)
            && bannerScope == "当前游戏";
        var bannerActions = banner?.FindName("Actions") as FrameworkElement;
        var current = bannerActions == null ? null : FindVisualChildren<ButtonBase>(bannerActions)
            .SingleOrDefault(action => action.IsVisible && (ReferenceEquals(action.Command, vm.BackupSelectedCommand)
                || ReferenceEquals(action.Command, vm.FindCurrentGamePathsCommand)));
        var toolbar = view.FindName("OverviewHomeToolbar") as FrameworkElement;
        var global = toolbar == null ? null : FindVisualChildren<ButtonBase>(toolbar)
            .SingleOrDefault(action => ReferenceEquals(action.Command, vm.BackupAllCommand));
        var priority = view.FindName("OverviewPriorityActionButton") as ButtonBase;
        var currentRoute = current == null ? "missing" : ReferenceEquals(current.Command, vm.BackupSelectedCommand)
            ? "backup-selected-game" : "find-paths-for-selected-game";
        var distinctScopes = current?.Command != null && global?.Command != null
            && !ReferenceEquals(current.Command, global.Command);
        var priorityBound = priority?.Command != null && ReferenceEquals(priority.Command, vm.OverviewPriorityActionCommand);
        var viewportBounds = BoundsInDashboard(viewport);
        var currentObservation = Describe(current);
        var globalObservation = Describe(global);
        var priorityObservation = Describe(priority);
        var metricsCard = library?.FindName("TotalsCard") as FrameworkElement;
        var firstMetrics = ObserveMetrics();
        var readableMetrics = firstMetrics;
        var metricsScrollAttempted = false;
        var canRestoreFocus = originalFocus?.IsLoaded == true && originalFocus.IsVisible && originalFocus.IsEnabled
            && Window.GetWindow(originalFocus) == host;
        var focusAttempted = false;
        var focusReached = false;
        var focusRestored = false;
        var offsetsRestored = false;
        string? failure = null;
        try
        {
            if (canRestoreFocus && priorityObservation.FirstViewport && priorityObservation.CenterHitsControl
                && priorityObservation.Focusable && priorityObservation.Enabled)
            {
                var peer = UIElementAutomationPeer.CreatePeerForElement(priority!);
                if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider && peer.IsKeyboardFocusable())
                {
                    focusAttempted = true;
                    peer.SetFocus();
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    focusReached = ReferenceEquals(Keyboard.FocusedElement, priority);
                }
            }
            // The original pixels and coordinates have already been recorded.
            // If necessary, inspect the real metrics with the existing page scroll.
            if (page != null && page.ScrollableHeight > 0 && !viewportBounds.IsEmpty
                && firstMetrics.Any(metric => !metric.InViewport)
                && IsFixtureSelected() && vm.CurrentWorkspace == originalWorkspace)
            {
                var cardBounds = BoundsInDashboard(metricsCard);
                if (!cardBounds.IsEmpty && cardBounds.Bottom > viewportBounds.Bottom)
                {
                    metricsScrollAttempted = true;
                    page.ScrollToVerticalOffset(page.VerticalOffset + cardBounds.Bottom - viewportBounds.Bottom + 2);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    readableMetrics = ObserveMetrics();
                }
            }
        }
        catch (Exception exception)
        {
            failure = exception.GetType().Name;
        }
        finally
        {
            try
            {
                if (focusAttempted && canRestoreFocus && originalFocus!.IsLoaded && originalFocus.IsVisible
                    && originalFocus.IsEnabled && Window.GetWindow(originalFocus) == host)
                    Keyboard.Focus(originalFocus);
                if (focusAttempted || metricsScrollAttempted)
                {
                    page?.ScrollToVerticalOffset(originalOffset);
                    page?.ScrollToHorizontalOffset(originalHorizontalOffset);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                }
                focusRestored = canRestoreFocus && ReferenceEquals(Keyboard.FocusedElement, originalFocus);
                offsetsRestored = page != null && Math.Abs(page.VerticalOffset - originalOffset) <= 0.5
                    && Math.Abs(page.HorizontalOffset - originalHorizontalOffset) <= 0.5;
            }
            catch (Exception exception)
            {
                failure ??= exception.GetType().Name;
            }
        }

        var scopeUnchanged = vm.CurrentWorkspace == originalWorkspace && IsFixtureSelected();
        var metricsReadable = vm.Snapshot.LibraryBackupTotals != null && readableMetrics.All(metric =>
            metric.InViewport && metric.TextFits && !metric.IsOffscreen && !string.IsNullOrWhiteSpace(metric.Text)
            && metric.Text == metric.AutomationName);
        var passed = bannerIdentity && distinctScopes && priorityBound && priorityObservation.HasInvokePattern
            && currentObservation.FirstViewport && globalObservation.FirstViewport
            && focusReached && focusRestored && offsetsRestored && scopeUnchanged && metricsReadable && failure == null;
        return new
        {
            Status = passed ? "verified" : "not-verified",
            Input = "WPF UIA SetFocus and read-only page scrolling; no physical input or business invocation",
            Failure = failure, FixtureGameId = fixtureGame.ToString("D"), BannerTitle = bannerTitle, BannerScope = bannerScope,
            BannerIdentityVerified = bannerIdentity, CurrentGameAction = currentRoute, BackupScopesDistinct = distinctScopes,
            CurrentGameActionObservation = currentObservation, GlobalBackupActionObservation = globalObservation,
            PriorityActionObservation = priorityObservation, PriorityCommandMatches = priorityBound,
            FocusAttempted = focusAttempted, FocusReached = focusReached, SafeOriginalFocus = canRestoreFocus,
            FocusRestored = focusRestored, OffsetsRestored = offsetsRestored, WorkspaceAndGameUnchanged = scopeUnchanged,
            MetricsScrollAttempted = metricsScrollAttempted, MetricsFirstViewport = firstMetrics,
            MetricsAfterOptionalScroll = readableMetrics, AllFourMetricsReadable = metricsReadable,
            Viewport = viewportBounds.IsEmpty ? null : new
                { viewportBounds.X, viewportBounds.Y, viewportBounds.Width, viewportBounds.Height }
        };

        bool IsFixtureSelected()
            => Guid.TryParse(vm.SelectedGame?.PlayniteId, out var selected) && selected == fixtureGame;

        Rect BoundsInDashboard(FrameworkElement? item)
            => item?.IsLoaded != true || !item.IsVisible || item.ActualWidth <= 0 || item.ActualHeight <= 0
                ? Rect.Empty
                : item.TransformToVisual(dashboard).TransformBounds(new Rect(item.RenderSize));

        bool FitsViewport(Rect rectangle)
            => !rectangle.IsEmpty && !viewportBounds.IsEmpty
                && rectangle.Left >= viewportBounds.Left - .5 && rectangle.Top >= viewportBounds.Top - .5
                && rectangle.Right <= viewportBounds.Right + .5 && rectangle.Bottom <= viewportBounds.Bottom + .5;

        HomeMetricObservation[] ObserveMetrics() => new[] { "BackedUpGames", "Versions", "IndexedBytes", "Candidates" }
            .Select(name =>
            {
                if (library?.FindName(name) is not TextBlock text || !text.IsVisible || text.ActualWidth <= 0
                    || string.IsNullOrWhiteSpace(text.Text))
                    return new HomeMetricObservation { Name = name };
                var peer = UIElementAutomationPeer.CreatePeerForElement(text);
                var rect = BoundsInDashboard(text);
                var measure = new FormattedText(text.Text, text.Language.GetSpecificCulture(), text.FlowDirection,
                    new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                    text.FontSize, text.Foreground ?? Brushes.Black, VisualTreeHelper.GetDpi(text).PixelsPerDip);
                return new HomeMetricObservation
                {
                    Name = name, Text = text.Text, AutomationName = peer?.GetName() ?? AutomationProperties.GetName(text),
                    IsOffscreen = peer?.IsOffscreen() ?? true, InViewport = FitsViewport(rect),
                    TextFits = measure.WidthIncludingTrailingWhitespace <= text.ActualWidth + .5
                        && measure.Height <= text.ActualHeight + .5,
                    Y = rect.IsEmpty ? (double?)null : rect.Y, Height = rect.IsEmpty ? (double?)null : rect.Height
                };
            }).ToArray();

        HomeFocusObservation Describe(ButtonBase? button)
        {
            if (button == null) return new HomeFocusObservation();
            var rectangle = BoundsInDashboard(button);
            var firstViewport = FitsViewport(rectangle);
            var hit = firstViewport ? dashboard.InputHitTest(new Point(
                rectangle.X + rectangle.Width / 2, rectangle.Y + rectangle.Height / 2)) as DependencyObject : null;
            var centerHitsControl = hit is Visual && (ReferenceEquals(hit, button) || button.IsAncestorOf(hit));
            var peer = UIElementAutomationPeer.CreatePeerForElement(button);
            return new HomeFocusObservation
            {
                X = rectangle.IsEmpty ? (double?)null : rectangle.X,
                Y = rectangle.IsEmpty ? (double?)null : rectangle.Y,
                Width = rectangle.IsEmpty ? (double?)null : rectangle.Width,
                Height = rectangle.IsEmpty ? (double?)null : rectangle.Height,
                AutomationName = peer?.GetName() ?? AutomationProperties.GetName(button),
                FirstViewport = firstViewport, CenterHitsControl = centerHitsControl, Enabled = button.IsEnabled,
                Focusable = button.Focusable, HasInvokePattern = peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider
            };
        }
    }

    private sealed class HomeMetricObservation
    {
        public string Name { get; set; } = string.Empty;
        public string? Text { get; set; }
        public string? AutomationName { get; set; }
        public double? Y { get; set; }
        public double? Height { get; set; }
        public bool IsOffscreen { get; set; } = true;
        public bool InViewport { get; set; }
        public bool TextFits { get; set; }
    }

    private sealed class HomeFocusObservation
    {
        public double? X { get; set; }
        public double? Y { get; set; }
        public double? Width { get; set; }
        public double? Height { get; set; }
        public string? AutomationName { get; set; }
        public bool FirstViewport { get; set; }
        public bool CenterHitsControl { get; set; }
        public bool Enabled { get; set; }
        public bool Focusable { get; set; }
        public bool HasInvokePattern { get; set; }
    }
}
