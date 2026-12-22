using System;
using System.Collections.Generic;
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
        var originalInput = Keyboard.FocusedElement;
        var originalFocus = originalInput as FrameworkElement;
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
        var originalIdentity = DescribeFocus(originalInput);
        var originalPreservable = IsReplayable(originalFocus);
        var originalOnVisibleDashboard = originalFocus?.IsLoaded == true && originalFocus.IsVisible
            && InTree(dashboard, originalFocus);
        var baseline = originalPreservable ? originalFocus : null;
        var baselineStrategy = originalPreservable ? "preserved-real-focus" : "no-safe-origin";
        var fallbackTried = false;
        var focusAttempted = false;
        var focusReached = false;
        var focusRestored = false;
        var offsetsRestored = false;
        var focusAtPriority = DescribeFocus(null);
        var restoreAttempts = new List<object>();
        DependencyObject? baselineScope = null;
        string? failure = null;
        try
        {
            // Hosted route selection can leave keyboard focus on the Window or a prior
            // visual. Never replace a live Home/shell element, even if it cannot be replayed.
            // When the original is stale and the isolated host owns focus, establish an
            // explicit, real Home origin; do not invoke its command or modify the first PNG.
            if (baseline == null && !originalOnVisibleDashboard
                && (host.IsActive || host.IsKeyboardFocusWithin)
                && IsReplayable(current) && currentObservation.FirstViewport
                && currentObservation.CenterHitsControl && currentObservation.HasInvokePattern)
            {
                fallbackTried = true;
                var originPeer = UIElementAutomationPeer.CreatePeerForElement(current!);
                if (originPeer?.IsKeyboardFocusable() == true)
                {
                    originPeer.SetFocus();
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    if (ReferenceEquals(Keyboard.FocusedElement, current))
                    {
                        baseline = current;
                        baselineStrategy = "established-on-visible-current-game-action";
                    }
                }
            }

            if (baseline != null)
                baselineScope = FocusManager.GetFocusScope(baseline);

            if (baseline != null && !ReferenceEquals(baseline, priority) && IsFixtureSelected()
                && priorityObservation.FirstViewport && priorityObservation.CenterHitsControl
                && priorityObservation.Focusable && priorityObservation.Enabled)
            {
                var peer = UIElementAutomationPeer.CreatePeerForElement(priority!);
                if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider && peer.IsKeyboardFocusable())
                {
                    focusAttempted = true;
                    peer.SetFocus();
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    focusAtPriority = DescribeFocus(Keyboard.FocusedElement);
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
                // Refocusing while its original visual is clipped by our temporary
                // scroll can be refused, or WPF can move the page again after focusing.
                if (focusAttempted || metricsScrollAttempted || fallbackTried)
                    await RestoreOffsetsAsync();

                for (var attempt = 0; focusAttempted && baseline != null && attempt < 2; attempt++)
                {
                    if (!IsReplayable(baseline) || !ScopeMatches(baseline) || !IsFixtureSelected()
                        || vm.CurrentWorkspace != originalWorkspace)
                        break;
                    var method = "Keyboard.Focus";
                    if (attempt != 0 && UIElementAutomationPeer.CreatePeerForElement(baseline) is { } originPeer
                        && originPeer.IsKeyboardFocusable())
                    {
                        method = "UIA.SetFocus";
                        originPeer.SetFocus();
                    }
                    else
                    {
                        Keyboard.Focus(baseline);
                    }
                    var immediate = DescribeFocus(Keyboard.FocusedElement);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    if (!OffsetsMatch())
                        await RestoreOffsetsAsync();
                    var settled = DescribeFocus(Keyboard.FocusedElement);
                    var matchedBaseline = ReferenceEquals(Keyboard.FocusedElement, baseline) && ScopeMatches(baseline);
                    restoreAttempts.Add(new { Method = method, Immediate = immediate, Settled = settled, MatchedBaseline = matchedBaseline });
                    if (matchedBaseline && OffsetsMatch())
                        break;
                }

                offsetsRestored = OffsetsMatch();
                focusRestored = baseline != null && IsReplayable(baseline) && ScopeMatches(baseline)
                    && ReferenceEquals(Keyboard.FocusedElement, baseline);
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
            FocusAttempted = focusAttempted, FocusReached = focusReached, SafeOriginalFocus = originalPreservable,
            InitialFocus = originalIdentity, InitialOnVisibleDashboard = originalOnVisibleDashboard,
            BaselineStrategy = baselineStrategy, FallbackTried = fallbackTried, BaselineFocus = DescribeFocus(baseline),
            BaselineSameAsInitial = ReferenceEquals(baseline, originalFocus) && baseline != null,
            PriorityFocus = focusAtPriority, RestoreAttempts = restoreAttempts, FinalFocus = DescribeFocus(Keyboard.FocusedElement),
            StartOffsets = new { Vertical = originalOffset, Horizontal = originalHorizontalOffset },
            FinalOffsets = new { Vertical = page?.VerticalOffset, Horizontal = page?.HorizontalOffset },
            StartWorkspace = originalWorkspace.ToString(), FinalWorkspace = vm.CurrentWorkspace.ToString(),
            FocusRestored = focusRestored, OffsetsRestored = offsetsRestored, WorkspaceAndGameUnchanged = scopeUnchanged,
            MetricsScrollAttempted = metricsScrollAttempted, MetricsFirstViewport = firstMetrics,
            MetricsAfterOptionalScroll = readableMetrics, AllFourMetricsReadable = metricsReadable,
            Viewport = viewportBounds.IsEmpty ? null : new
                { viewportBounds.X, viewportBounds.Y, viewportBounds.Width, viewportBounds.Height }
        };

        static bool InTree(Visual root, FrameworkElement candidate)
            => ReferenceEquals(root, candidate) || root.IsAncestorOf(candidate);

        bool IsReplayable(FrameworkElement? candidate)
            => candidate?.IsLoaded == true && candidate.IsVisible && candidate.IsEnabled && candidate.Focusable
                && Window.GetWindow(candidate) == host && InTree(dashboard, candidate);

        bool ScopeMatches(FrameworkElement baselineElement)
            => baselineScope != null && ReferenceEquals(FocusManager.GetFocusScope(baselineElement), baselineScope);

        bool OffsetsMatch()
            => page != null && Math.Abs(page.VerticalOffset - originalOffset) <= .5
                && Math.Abs(page.HorizontalOffset - originalHorizontalOffset) <= .5;

        async Task RestoreOffsetsAsync()
        {
            if (page == null)
                return;
            page.ScrollToVerticalOffset(originalOffset);
            page.ScrollToHorizontalOffset(originalHorizontalOffset);
            await WaitForRenderAsync(dashboard.Dispatcher);
        }

        object DescribeFocus(IInputElement? input)
        {
            var element = input as FrameworkElement;
            var peer = element == null ? null : UIElementAutomationPeer.CreatePeerForElement(element);
            var scope = input is DependencyObject dependency ? FocusManager.GetFocusScope(dependency) : null;
            return new
            {
                Type = input?.GetType().Name,
                Name = element?.Name,
                AutomationId = element == null ? null : peer?.GetAutomationId() ?? AutomationProperties.GetAutomationId(element),
                IsLoaded = element?.IsLoaded == true, IsVisible = element?.IsVisible == true, Focusable = input?.Focusable == true,
                InHome = element != null && InTree(view, element), InDashboard = element != null && InTree(dashboard, element),
                SameHost = element != null && Window.GetWindow(element) == host,
                FocusScopeType = scope?.GetType().Name, FocusScopeName = (scope as FrameworkElement)?.Name,
                IsLogicalFocusForOwnScope = scope != null && ReferenceEquals(FocusManager.GetFocusedElement(scope), input)
            };
        }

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
