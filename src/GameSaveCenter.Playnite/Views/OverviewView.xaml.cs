using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.Views
{
    /// <summary>
    /// Physical overview workspace extracted from DashboardView. The public layout
    /// accessors keep the existing responsive coordinator and command bindings intact
    /// while the remaining workspaces are migrated incrementally.
    /// </summary>
    public partial class OverviewView : UserControl
    {
        private bool uiAnimationsEnabled = true;

        public OverviewView()
        {
            InitializeComponent();
            // The risk card remains in this view's XAML namescope for focus, commands
            // and layout. Move that same instance once, before the first layout pass.
            Library.PlacePriorityAfterGame(OverviewHeroAndGameRow);
            OverviewTodayHeroCard.SizeChanged += (_, change) =>
            {
                if (change.WidthChanged) LayoutPriorityAction(change.NewSize.Width);
            };
            NumericChangeFeedback.SetMotionEnabled(this, true);
        }

        /// <summary>
        /// Mirrors the dashboard motion gate so hover and counter feedback stay
        /// render-only and respect the user's animation/transparency preferences. The
        /// dashboard refreshes this flag whenever theme, settings or system parameters
        /// change.
        /// </summary>
        public bool UiAnimationsEnabled
        {
            get => uiAnimationsEnabled;
            set
            {
                uiAnimationsEnabled = value;
                NumericChangeFeedback.SetMotionEnabled(this, value);
            }
        }

        private void OnStatCardMouseEnter(object sender, MouseEventArgs e)
            => AnimateTranslate(sender as FrameworkElement, 0, -3, GscMotion.MotionDurationKind.Normal);

        private void OnStatCardMouseLeave(object sender, MouseEventArgs e)
            => AnimateTranslate(sender as FrameworkElement, 0, 0, GscMotion.MotionDurationKind.Normal);

        private void AnimateTranslate(FrameworkElement? element, double x, double y, GscMotion.MotionDurationKind kind)
        {
            if (element == null || !GscMotion.IsEnabled(UiAnimationsEnabled)) return;
            GscMotion.AnimateTranslate(element, x, y, kind);
        }

        public GridLength OverviewCompactSecondaryRowHeight
        {
            get => OverviewCompactSecondaryRow.Height;
            set => OverviewCompactSecondaryRow.Height = value;
        }

        public ColumnDefinition OverviewPrimaryColumnDefinition => OverviewPrimaryColumn;
        public ColumnDefinition OverviewGutterColumnDefinition => OverviewGutterColumn;
        public ColumnDefinition OverviewSecondaryColumnDefinition => OverviewSecondaryColumn;
        public UIElement OverviewPrimaryPanelElement => OverviewPrimaryPanel;
        public UIElement OverviewSecondaryPanelElement => OverviewSecondaryPanel;
        public Panel OverviewSecondaryScrollViewerElement => OverviewSecondaryScrollViewer;
        public Panel OverviewRiskScrollViewerElement => OverviewRiskScrollViewer;
        public Panel OverviewMetricPanelElement => OverviewMetricPanel;

        public void ApplyResponsiveColumns(bool stack)
        {
            OverviewPrimaryLayoutRow.Height = stack
                ? GridLength.Auto
                : new GridLength(1, GridUnitType.Star);
            // The top hero/metrics flow spans the complete workspace. The lower
            // activity/risk arrangement follows the UiLab's readable fixed rail:
            // flexible primary content plus a readable risk rail. The rail is wider
            // than the old 330 DIP inspector so the Demo's game-level risk cards do
            // not collapse their status and action text at maximized size.
            OverviewPrimaryColumn.Width = new GridLength(1, GridUnitType.Star);
            OverviewGutterColumn.Width = new GridLength(stack ? 0 : 14);
            OverviewSecondaryColumn.Width = stack
                ? new GridLength(0)
                : new GridLength(410);
            OverviewFlowPrimaryColumn.Width = new GridLength(1, GridUnitType.Star);
            OverviewFlowGutterColumn.Width = new GridLength(stack ? 0 : 14);
            OverviewFlowSecondaryColumn.Width = stack
                ? new GridLength(0)
                : new GridLength(410);
            // The secondary column is a top-anchored inspector for the lower activity
            // row, not a vertically centered companion to the primary flow. Set this in
            // code as well as XAML because a Playnite host theme can replace inherited
            // alignment defaults during a live template refresh.
            OverviewSecondaryScrollViewer.VerticalAlignment = VerticalAlignment.Top;
            OverviewSecondaryPanel.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(OverviewPrimaryPanel, 0);
            Grid.SetColumn(OverviewPrimaryPanel, 0);
            Grid.SetColumnSpan(OverviewPrimaryPanel, 3);
            // In the wide layout the right rail starts beside recent tasks and spans
            // the recent-task/global-activity rows. In the compact layout it becomes
            // a single full-width row after the primary flow; keeping this in the same
            // measured grid prevents it from falling to an implicit/out-of-range row.
            // OverviewActivityColumn occupies rows 3-4. The compact risk rail must
            // start on the dedicated row after that span; placing it on row 4 makes
            // WPF arrange the risk and activity surfaces on top of each other.
            Grid.SetRow(OverviewSecondaryScrollViewer, stack ? 5 : 3);
            Grid.SetColumn(OverviewSecondaryScrollViewer, stack ? 0 : 2);
            Grid.SetColumnSpan(OverviewSecondaryScrollViewer, stack ? 3 : 1);
            Grid.SetRowSpan(OverviewSecondaryScrollViewer, stack ? 1 : 2);
            OverviewSecondaryPanel.Margin = stack
                ? new Thickness(0, 14, 0, 0)
                : new Thickness(0);
        }

        public void ApplyResponsiveWidth(double width)
        {
            // The metric pills size to their content and wrap naturally, so a compact
            // window no longer needs to force fixed column counts that clip the values.
            // Use the measured primary column when available: the Overview page may have
            // a secondary risk column, so the full Dashboard width overstates the space
            // available to the workbench and would let the toolbar/current-game row clip.
            var primaryWidth = OverviewPrimaryPanel?.ActualWidth > 0
                ? OverviewPrimaryPanel.ActualWidth
                : Math.Max(320d, width);
            var activityWidth = OverviewFlowPrimaryColumn?.ActualWidth > 0
                ? OverviewFlowPrimaryColumn.ActualWidth
                : primaryWidth;

            if (OverviewHomeToolbarActions != null)
            {
                var stackActions = primaryWidth < 720;
                OverviewHomeToolbarActions.Orientation = Orientation.Horizontal;
                OverviewHomeToolbarActions.HorizontalAlignment = stackActions
                    ? HorizontalAlignment.Stretch
                    : HorizontalAlignment.Right;
                OverviewHomeToolbarActionsRow.Height = stackActions
                    ? GridLength.Auto
                    : new GridLength(0);
                Grid.SetRow(OverviewHomeToolbarActions, stackActions ? 1 : 0);
                Grid.SetColumn(OverviewHomeToolbarActions, stackActions ? 0 : 1);
                Grid.SetColumnSpan(OverviewHomeToolbarActions, stackActions ? 2 : 1);
                OverviewHomeToolbarActions.Margin = stackActions
                    ? new Thickness(0, 12, 0, 0)
                    : new Thickness(12, 0, 0, 0);
            }

            if (OverviewActivityTimelineList != null)
            {
                var compactActivity = activityWidth < 900;
                OverviewActivityTimelineList.Tag = compactActivity ? "Compact" : "Wide";
            }

            if (OverviewHeroAndGameRow != null)
            {
                Grid.SetRow(OverviewTodayHeroCard, 0);
                Grid.SetColumn(OverviewTodayHeroCard, 0);
                Grid.SetColumnSpan(OverviewTodayHeroCard, 3);
                OverviewHeroGameCompactRow.Height = new GridLength(0);

                var heroWidth = OverviewTodayHeroCard.ActualWidth > 0
                    ? OverviewTodayHeroCard.ActualWidth
                    : Math.Max(320d, primaryWidth);
                LayoutPriorityAction(heroWidth);
            }
        }

        private void LayoutPriorityAction(double heroWidth)
        {
            var compactHero = heroWidth < 720d;
            OverviewTodayHeroCard.Padding = heroWidth < 560
                ? new Thickness(12, 7, 12, 7)
                : new Thickness(14, 8, 14, 8);
            OverviewPriorityActionButton.MinWidth = heroWidth < 560 ? 112 : 132;
            Grid.SetRow(OverviewPriorityActionButton, compactHero ? 1 : 0);
            Grid.SetColumn(OverviewPriorityActionButton, compactHero ? 0 : 1);
            Grid.SetColumnSpan(OverviewPriorityActionButton, compactHero ? 2 : 1);
            OverviewPriorityActionButton.Margin = compactHero
                ? new Thickness(0, 10, 0, 0)
                : new Thickness(16, 0, 0, 0);
            Grid.SetRow(OverviewHeroStatusPills, compactHero ? 2 : 1);
        }

        public void ApplyResponsiveHeight(double height, bool stack)
        {
            Library.SetViewportHeight(height);
            // The root page scroll surface owns cross-section overflow. The risk card
            // is intentionally bounded, and its long findings/protection lists own
            // only their local overflow so a large data set cannot grow the homepage
            // without limit or cover the controls below it.
            OverviewStackScrollSurface.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;

            // Keep the compact priority summary actionable while leaving first-screen
            // space for recent tasks and pending work instead of duplicate counters.
            var compactFirstViewport = height > 0 && height < 560;
            OverviewTodayHeroCard.MinHeight = compactFirstViewport ? 52 : 64;
            OverviewTodayHeroCard.Padding = compactFirstViewport
                ? new Thickness(12, 6, 12, 6)
                : OverviewTodayHeroCard.Padding;
            OverviewTodayHeroEyebrow.Visibility = compactFirstViewport ? Visibility.Collapsed : Visibility.Visible;
            OverviewTodayHeroDescription.Visibility = compactFirstViewport ? Visibility.Collapsed : Visibility.Visible;

            // Give the risk rail a useful reading window on tall/maximized hosts while
            // keeping a finite viewport on short windows. The Demo uses one compact list
            // surface in the risk card, so this is the only local scroll boundary; the
            // findings card and page flow remain outside that list.
            // In the stacked layout the risk card has the full content column and can
            // afford a taller, bounded viewport. In the side rail keep the shorter
            // limit so the page's primary content remains visible.
            var riskViewportHeight = stack
                ? Clamp(height - 220d, 380d, 560d)
                : Clamp(height - 320d, 300d, 480d);
            OverviewRiskViewport.MaxHeight = riskViewportHeight;
        }

        private void OnProtectionSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is not GameSaveCenter.Playnite.ViewModels.DashboardViewModel viewModel)
            {
                return;
            }

            foreach (var addedItem in e.AddedItems)
            {
                if (addedItem is not GameSaveCenter.Core.Services.RecentProtectionItem item
                    || !viewModel.OpenProtectionItemCommand.CanExecute(item))
                {
                    continue;
                }

                // The Demo selects the whole compact card rather than rendering a
                // checkbox or a per-row action button. Keep the existing command path
                // by routing card selection to the same real game-selection command.
                viewModel.OpenProtectionItemCommand.Execute(item);
            }
        }

        private void OnShowRecentAccessClick(object sender, RoutedEventArgs e)
        {
            OverviewRecentAccessCard.Visibility = Visibility.Visible;
            OverviewRecentActivityCard.Visibility = Visibility.Collapsed;
        }

        private void OnShowRecentTasksClick(object sender, RoutedEventArgs e)
        {
            OverviewRecentAccessCard.Visibility = Visibility.Collapsed;
            OverviewRecentActivityCard.Visibility = Visibility.Visible;
        }

        private static double Clamp(double value, double minimum, double maximum)
            => value < minimum ? minimum : value > maximum ? maximum : value;
    }
}
