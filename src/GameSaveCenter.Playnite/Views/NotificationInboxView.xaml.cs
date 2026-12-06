using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace GameSaveCenter.Playnite.Views
{
    /// <summary>Global, bounded inbox for durable task and session notifications.</summary>
    public partial class NotificationInboxView : UserControl
    {
        private bool isApplyingResponsiveLayout;
        private bool? compactLayout;
        private bool? stackedScopeActions;
        private bool? compactDenseFilters;
        private bool compactInspectorOpen;

        public NotificationInboxView()
        {
            InitializeComponent();
            NotificationGameScopeComboBox.AddHandler(
                Keyboard.PreviewKeyDownEvent,
                new KeyEventHandler(OnNotificationGameScopePreviewKeyDown),
                handledEventsToo: true);
            SizeChanged += OnSizeChanged;
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
            => ApplyResponsiveLayout(ActualWidth, ActualHeight);

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
            => ApplyResponsiveLayout(e.NewSize.Width, e.NewSize.Height);

        public void ApplyResponsiveLayout(double width, double height)
        {
            if (isApplyingResponsiveLayout || double.IsNaN(width) || double.IsInfinity(width)) return;
            var useCompact = width < 980;
            var stackActions = useCompact && width < 580;
            var useCompactDenseFilters = useCompact && width >= 680;
            if (compactLayout == useCompact && stackedScopeActions == stackActions && compactDenseFilters == useCompactDenseFilters) return;

            isApplyingResponsiveLayout = true;
            try
            {
                compactLayout = useCompact;
                stackedScopeActions = stackActions;
                compactDenseFilters = useCompactDenseFilters;
                if (useCompactDenseFilters && TryFindResource("GscTableRowHeightCompact") is double compactRowHeight)
                    Resources["GscTableRowHeight"] = compactRowHeight;
                else
                    Resources.Remove("GscTableRowHeight");
                if (useCompact)
                {
                    compactInspectorOpen = false;
                    NotificationListColumn.Width = new GridLength(1, GridUnitType.Star);
                    NotificationInspectorGap.Width = new GridLength(0);
                    NotificationInspectorColumn.Width = new GridLength(0);
                    NotificationFilterGrid.ColumnDefinitions[1].Width = useCompactDenseFilters
                        ? new GridLength(128)
                        : new GridLength(1, GridUnitType.Star);
                    NotificationFilterGrid.ColumnDefinitions[2].Width = useCompactDenseFilters
                        ? new GridLength(128)
                        : new GridLength(0);
                    NotificationCompactInspectorRow.Height = new GridLength(0);
                    Grid.SetRowSpan(NotificationTableFrame, 1);
                    Grid.SetColumn(NotificationInspectorCard, 0);
                    Grid.SetColumnSpan(NotificationInspectorCard, 3);
                    Grid.SetRow(NotificationInspectorCard, 1);
                    Grid.SetRowSpan(NotificationInspectorCard, 1);
                    NotificationInspectorCard.Visibility = Visibility.Collapsed;
                    NotificationCompactDetailsButton.Visibility = Visibility.Visible;
                    NotificationCompactDetailsButton.Content = "查看详情";

                    NotificationInboxSearchHost.MinWidth = 0;
                    Grid.SetColumn(NotificationInboxSearchHost, 0);
                    Grid.SetColumnSpan(NotificationInboxSearchHost, useCompactDenseFilters ? 1 : 5);
                    Grid.SetRow(NotificationInboxSearchHost, 0);
                    NotificationSeverityFilterComboBox.MinWidth = 0;
                    NotificationTimeFilterComboBox.MinWidth = 0;
                    Grid.SetRow(NotificationSeverityFilterComboBox, useCompactDenseFilters ? 0 : 1);
                    Grid.SetColumn(NotificationSeverityFilterComboBox, useCompactDenseFilters ? 1 : 0);
                    Grid.SetRow(NotificationTimeFilterComboBox, useCompactDenseFilters ? 0 : 1);
                    Grid.SetColumn(NotificationTimeFilterComboBox, useCompactDenseFilters ? 2 : 1);
                    Grid.SetColumnSpan(NotificationTimeFilterComboBox, 1);
                    Grid.SetRow(NotificationScopeActionsGrid, useCompactDenseFilters ? 1 : 2);
                    Grid.SetRow(NotificationInboxRefreshButton, useCompactDenseFilters ? 0 : 1);
                    Grid.SetColumn(NotificationInboxRefreshButton, 3);
                    Grid.SetRow(NotificationCompactDetailsButton, useCompactDenseFilters ? 0 : 1);
                    Grid.SetColumn(NotificationCompactDetailsButton, 4);
                    NotificationInboxSearchHost.Margin = useCompactDenseFilters
                        ? new Thickness(0, 0, 8, 0)
                        : new Thickness(0, 0, 0, 7);
                    NotificationSeverityFilterComboBox.Margin = useCompactDenseFilters
                        ? new Thickness(0, 0, 4, 0)
                        : new Thickness(0, 0, 8, 0);
                    NotificationTimeFilterComboBox.Margin = new Thickness(0, 0, useCompactDenseFilters ? 4 : 8, 0);
                }
                else
                {
                    NotificationListColumn.Width = new GridLength(1, GridUnitType.Star);
                    NotificationInspectorGap.Width = new GridLength(14);
                    NotificationInspectorColumn.Width = new GridLength(320);
                    NotificationFilterGrid.ColumnDefinitions[1].Width = new GridLength(170);
                    NotificationFilterGrid.ColumnDefinitions[2].Width = new GridLength(150);
                    NotificationInboxSearchHost.Margin = new Thickness(0, 0, 10, 0);
                    NotificationSeverityFilterComboBox.Margin = new Thickness(0, 0, 8, 0);
                    NotificationTimeFilterComboBox.Margin = new Thickness(0, 0, 8, 0);
                    NotificationCompactInspectorRow.Height = new GridLength(0);
                    Grid.SetRowSpan(NotificationTableFrame, 2);
                    NotificationInspectorCard.Visibility = Visibility.Visible;
                    Grid.SetColumn(NotificationInspectorCard, 2);
                    Grid.SetColumnSpan(NotificationInspectorCard, 1);
                    Grid.SetRow(NotificationInspectorCard, 0);
                    Grid.SetRowSpan(NotificationInspectorCard, 2);

                    NotificationInboxSearchHost.MinWidth = 160;
                    Grid.SetColumn(NotificationInboxSearchHost, 0);
                    Grid.SetColumnSpan(NotificationInboxSearchHost, 1);
                    Grid.SetRow(NotificationInboxSearchHost, 0);
                    NotificationSeverityFilterComboBox.MinWidth = 120;
                    NotificationTimeFilterComboBox.MinWidth = 120;
                    Grid.SetRow(NotificationSeverityFilterComboBox, 0);
                    Grid.SetColumn(NotificationSeverityFilterComboBox, 1);
                    Grid.SetRow(NotificationTimeFilterComboBox, 0);
                    Grid.SetColumn(NotificationTimeFilterComboBox, 2);
                    Grid.SetColumnSpan(NotificationTimeFilterComboBox, 1);
                    Grid.SetRow(NotificationScopeActionsGrid, 1);
                    Grid.SetRow(NotificationInboxRefreshButton, 0);
                    Grid.SetColumn(NotificationInboxRefreshButton, 3);
                    NotificationCompactDetailsButton.Visibility = Visibility.Collapsed;
                    NotificationInboxSearchHost.Margin = new Thickness(0, 0, 10, 0);
                }

                Grid.SetRow(NotificationReadActions, stackActions ? 1 : 0);
                Grid.SetColumn(NotificationReadActions, stackActions ? 0 : 2);
                Grid.SetColumnSpan(NotificationReadActions, stackActions ? 3 : 1);
                NotificationReadActions.Margin = stackActions
                    ? new Thickness(0, 4, 0, 0)
                    : new Thickness(8, 0, 0, 0);
            }
            finally
            {
                isApplyingResponsiveLayout = false;
            }
        }

        private void OnClearFiltersClick(object sender, RoutedEventArgs e)
        {
            NotificationInboxSearchTextBox.SetCurrentValue(TextBox.TextProperty, string.Empty);
            NotificationGameScopeComboBox.SetCurrentValue(ComboBox.SelectedIndexProperty, 1);
            NotificationSeverityFilterComboBox.SetCurrentValue(ComboBox.SelectedIndexProperty, 0);
            NotificationTimeFilterComboBox.SetCurrentValue(ComboBox.SelectedIndexProperty, 0);
            NotificationInboxSearchTextBox.Focus();
        }

        private void OnNotificationGameScopePreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not ComboBox scope) return;

            if (e.Key == Key.Space && !scope.IsDropDownOpen)
            {
                e.Handled = true;
                scope.IsDropDownOpen = true;
                return;
            }

            if (e.Key != Key.Escape) return;

            // WPF closes the popup in its normal key handler, but the Playnite host can
            // leave keyboard focus on the window. Restore it after that close completes.
            // Registering with handledEventsToo keeps this recovery after the ComboBox
            // class handler has already processed Escape.
            scope.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!scope.IsLoaded || !scope.IsVisible || !scope.IsEnabled || scope.IsDropDownOpen) return;
                scope.Focus();
                Keyboard.Focus(scope);
            }));
        }

        private void OnCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (compactLayout != true) return;
            compactInspectorOpen = !compactInspectorOpen;
            NotificationInspectorCard.Visibility = compactInspectorOpen ? Visibility.Visible : Visibility.Collapsed;
            NotificationCompactInspectorRow.Height = compactInspectorOpen
                ? new GridLength(Math.Max(150, Math.Min(210, ActualHeight * 0.32)))
                : new GridLength(0);
            NotificationCompactDetailsButton.Content = compactInspectorOpen ? "收起详情" : "查看详情";
        }
    }
}
