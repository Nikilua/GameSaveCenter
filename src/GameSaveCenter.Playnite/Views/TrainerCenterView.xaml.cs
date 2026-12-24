using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    public partial class TrainerCenterView : UserControl
    {
        private double responsiveWidth;
        private double responsiveHeight;
        private bool isApplyingLayout;
        private bool trainerInspectorOpen;
        private readonly WrapPanelRowGapController trainerPendingImportActionRowGap;
        private readonly WrapPanelRowGapController trainerInstalledToolActionRowGap;

        private readonly ConditionalWeakTable<GameToolDto, object> originalToolValues = new();
        private FrameworkElement? importOrigin;
        private FrameworkElement? selectionFill;

        public TrainerCenterView()
        {
            InitializeComponent();
            trainerPendingImportActionRowGap = new WrapPanelRowGapController(TrainerPendingImportActions);
            trainerInstalledToolActionRowGap = new WrapPanelRowGapController(TrainerInstalledToolActions);
            TrainerToolsSettingsScrollViewer.IsVisibleChanged += OnTrainerInspectorIsVisibleChanged;
            TrainerPendingBanner.IsVisibleChanged += (_, _) => Enter(TrainerPendingBanner, GscMotion.Transition, 6);
            Unloaded += (_, _) =>
            {
                TrainerToolsSettingsScrollViewer.MaxHeight = double.PositiveInfinity;
                GscMotion.Normalize(TrainerEditorContent);
                GscMotion.Normalize(TrainerPendingBanner);
                if (selectionFill != null) GscMotion.Normalize(selectionFill);
                selectionFill = null;
            };
        }

        private void Enter(FrameworkElement element, TimeSpan duration, double offset = 0)
        {
            GscMotion.Normalize(element);
            if (element.IsVisible && Window.GetWindow(this)?.WindowState != WindowState.Minimized &&
                GscMotion.IsEnabled(AdaptiveThemePaletteFactory.GetMotionEnabledActive(this)))
                GscMotion.AnimateEntrance(element, offset, duration, duration);
        }

        private void OnTrainerImportOrigin(object sender, RoutedEventArgs e)
            => importOrigin = sender as FrameworkElement;

        private void OnMoreToolsClick(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement source || source.ContextMenu == null) return;
            source.ContextMenu.PlacementTarget = source;
            source.ContextMenu.Placement = PlacementMode.Bottom;
            source.ContextMenu.IsOpen = true;
        }

        private void OnCustomImportClick(object sender, RoutedEventArgs e)
            => importOrigin = MoreImportsButton;

        private void OnCancelImportClick(object sender, RoutedEventArgs e)
        {
            // Button.Click precedes ICommand.Execute. Do not steal focus on a rejected cancellation.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!IsLoaded || DataContext is not DashboardViewModel vm || vm.HasPendingGameToolEntrySelection) return;
                TrainerWorkspaceTabs.SelectedIndex = 0;
                FocusElement(importOrigin ?? TrainerToolsList);
            }));
        }

        // The dashboard binds in-place DTOs, then replaces them after a successful reload.
        // Never share an unsaved-state marker between games, tools or refreshed DTOs.
        private static object ToolValues(GameToolDto tool) => new
        {
            tool.DisplayName, tool.Enabled, tool.AutoStart, tool.RequiresAdmin, tool.CloseOnGameExit,
            tool.ActiveVersionId, tool.IfAlreadyRunning, tool.RiskCategory, tool.AllowUnknownToolWithAntiCheat,
            tool.LaunchDelaySeconds, WorkingDirectory = tool.ActiveVersion?.WorkingDirectory, Arguments = tool.ActiveVersion?.Arguments
        };

        private void OnTrainerSourceUpdated(object sender, DataTransferEventArgs e) => UpdateSaveIndicator();

        internal TrainerToolSwitchDraft? CapturePendingGameSwitch()
        {
            if (TrainerToolsList.SelectedItem is not GameToolDto tool) return null;
            // This field commits on LostFocus; the picker can be opened by a keyboard
            // shortcut before that happens. Apply the same binding validation now, not a save.
            if (TrainerLaunchDelayBox.IsKeyboardFocusWithin)
                TrainerLaunchDelayBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            var values = ToolValues(tool);
            var hasValidationError = Validation.GetHasError(TrainerLaunchDelayBox);
            return hasValidationError || !Equals(originalToolValues.GetValue(tool, ToolValues), values)
                ? new TrainerToolSwitchDraft(tool, values, TrainerLaunchDelayBox.Text, hasValidationError)
                : null;
        }

        internal bool HasSameDraft(TrainerToolSwitchDraft draft)
            => ReferenceEquals(TrainerToolsList.SelectedItem, draft.Tool)
                && Equals(ToolValues(draft.Tool), draft.Values)
                && string.Equals(TrainerLaunchDelayBox.Text, draft.DelayText, StringComparison.Ordinal)
                && Validation.GetHasError(TrainerLaunchDelayBox) == draft.HasValidationError;

        private void UpdateSaveIndicator()
        {
            if (TrainerSaveSettings == null || TrainerToolsList == null) return;
            var dirty = TrainerToolsList.SelectedItem is GameToolDto tool &&
                !Equals(originalToolValues.GetValue(tool, ToolValues), ToolValues(tool));
            TrainerSaveSettings.SetResourceReference(StyleProperty,
                dirty ? "GscWpfUiPrimaryActionButton" : "GscWpfUiActionButton");
            TrainerSaveSettings.Content = dirty ? "保存设置 *" : "保存设置";
        }

        private void OnClearSearchTextBoxClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement source && source.Tag is TextBox textBox)
            {
                textBox.Clear();
                textBox.Focus();
                Keyboard.Focus(textBox);
            }
            e.Handled = true;
        }

        private void OnTrainerInspectorIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (isApplyingLayout || !IsLoaded || responsiveWidth <= 0 || responsiveHeight <= 0)
                return;

            ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
        }

        private void OnTrainerCatalogSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count == 0 || DataContext is not DashboardViewModel viewModel)
                return;

            if (viewModel.LoadTrainerReleasesCommand.CanExecute(null))
                viewModel.LoadTrainerReleasesCommand.Execute(null);
        }

        private void OnToolDragOver(object sender, DragEventArgs e)
        {
            e.Effects = CanDropTool(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnToolDrop(object sender, DragEventArgs e)
        {
            if (!CanDropTool(e.Data) || DataContext is not DashboardViewModel viewModel)
                return;
            var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            var path = files[0];
            importOrigin = TrainerToolsList;
            viewModel.ImportDroppedGameTool(path);
            e.Handled = true;
        }

        private static bool CanDropTool(IDataObject data)
        {
            if (!data.GetDataPresent(DataFormats.FileDrop)) return false;
            var files = data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length != 1) return false;
            var path = files[0];
            return File.Exists(path) || Directory.Exists(path);
        }

        public void ApplyResponsiveLayout(double width, double height)
        {
            if (isApplyingLayout) return;
            isApplyingLayout = true;
            try
            {
                var wasWide = responsiveWidth >= 960;
                responsiveWidth = width;
                responsiveHeight = height;
                var tableMinHeight = TableDensityPolicy.CalculateMinimumGridHeight(this);
                TrainerToolsTable.MinHeight = tableMinHeight;
                TrainerToolsList.MinHeight = tableMinHeight;
                TrainerCatalogResultsPanel.MinHeight = tableMinHeight;
                TrainerCatalogReleasesPanel.MinHeight = tableMinHeight;
                InstalledToolsLayout.HorizontalAlignment = HorizontalAlignment.Stretch;
                InstalledToolsLayout.VerticalAlignment = VerticalAlignment.Stretch;
                TrainerReleasesLayout.HorizontalAlignment = HorizontalAlignment.Stretch;
                TrainerReleasesLayout.VerticalAlignment = VerticalAlignment.Stretch;
                var inspectorWidth = InstalledToolsLayout.TryFindResource("GscInspectorWidth") is GridLength gl ? gl : new GridLength(360);
                // Keep the demo-aligned 560–680 DIP search rhythm on desktop, but let the
                // input shrink before the host reaches the Narrow fallback.  The form is
                // presentation-only; the existing binding and search command are untouched.
                var searchWidth = Math.Max(260, Math.Min(680, width - (width < 960 ? 200 : 320)));
                TrainerSearchBoxHost.Width = searchWidth;
                TrainerSearchBoxHost.MinWidth = 0;
                TrainerSearchTextBox.Width = searchWidth;
                TrainerSearchTextBox.MinWidth = 0;
                var importWidth = Math.Max(240, Math.Min(520, width - 360));
                TrainerImportEntryComboBox.Width = importWidth;
                TrainerImportEntryComboBox.MinWidth = 0;
                // Leave room for localized toolbar labels independently of the editor breakpoint.
                var stackInstalled = width < 980;
                var compactEditor = width < 960;
                trainerInstalledToolActionRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);
                // This confirmation strip remains two rows even in a very wide host
                // because its prompt and selector retain their own reading width.
                // Keep the vertical breathing room whenever the pending strip exists.
                trainerPendingImportActionRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap);

                // The shell picker already identifies the game. Keep imports leading and
                // let the compact toolbar span the full width so all actions can wrap
                // without clipping; any introductory drop hint follows the action row.
                Grid.SetRow(TrainerToolsToolbar, stackInstalled ? 1 : 0);
                Grid.SetColumnSpan(TrainerToolsToolbar, stackInstalled ? 2 : 1);
                TrainerToolsToolbar.HorizontalAlignment = stackInstalled
                    ? HorizontalAlignment.Stretch
                    : HorizontalAlignment.Left;
                Grid.SetRow(TrainerToolsDropHint, stackInstalled ? 2 : 1);

                var hasSelection = TrainerToolsList.SelectedItem != null;
                if (!hasSelection || !compactEditor) trainerInspectorOpen = false;
                else if (TrainerEditor.IsKeyboardFocusWithin && wasWide) trainerInspectorOpen = true;
                var showInspector = hasSelection && (!compactEditor || trainerInspectorOpen);
                var drawer = compactEditor && showInspector;
                TrainerToolsCompactDetailsButton.Visibility = compactEditor && hasSelection ? Visibility.Visible : Visibility.Collapsed;
                TrainerToolsCompactDetailsButton.Content = drawer ? "收起工具详情 ›" : "查看工具详情 ›";
                TrainerEditorBack.Visibility = drawer ? Visibility.Visible : Visibility.Collapsed;
                TrainerToolsSettingsScrollViewer.Visibility = showInspector ? Visibility.Visible : Visibility.Collapsed;
                TrainerToolsTable.IsEnabled = !drawer;
                TrainerToolsTable.Visibility = drawer && width < 680 ? Visibility.Hidden : Visibility.Visible;
                InstalledToolsLayout.ColumnDefinitions[1].Width = new GridLength(!compactEditor && showInspector ? 16 : 0);
                InstalledToolsLayout.ColumnDefinitions[2].Width = !compactEditor && showInspector
                    ? new GridLength(58d / 42d, GridUnitType.Star)
                    : new GridLength(0);
                // A compact editor needs the full height on short hosts. Keep a pending
                // import in front of the user instead of covering its confirmation controls.
                var fullHeightDrawer = drawer && height < 540 && TrainerPendingBanner.Visibility != Visibility.Visible;
                Grid.SetColumnSpan(TrainerToolHeader, 3);
                Grid.SetColumnSpan(TrainerPendingBanner, 3);
                TrainerToolHeader.IsEnabled = !fullHeightDrawer;
                TrainerToolHeader.Visibility = fullHeightDrawer && width < 680 ? Visibility.Hidden : Visibility.Visible;
                Grid.SetColumn(TrainerEditor, compactEditor ? 0 : 2);
                Grid.SetRow(TrainerEditor, fullHeightDrawer ? 0 : 2);
                Grid.SetRowSpan(TrainerEditor, fullHeightDrawer ? 4 : 2);
                TrainerEditor.HorizontalAlignment = drawer && width >= 680 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
                TrainerEditor.Width = drawer && width >= 680 ? 480 : double.NaN;

                // The editor footer stays in its own Auto row, including when a short host scrolls the form.
                Grid.SetRowSpan(TrainerToolsSettingsScrollViewer, TrainerInstalledToolActions.Visibility == Visibility.Collapsed ? 2 : 1);
                var installedHeight = InstalledToolsLayout.ActualHeight > 0 ? InstalledToolsLayout.ActualHeight : Math.Max(320, height - 200);
                var installedInspectorHeight = Math.Max(160, Math.Min(420, installedHeight - tableMinHeight - 72));
                TrainerToolsSettingsScrollViewer.MaxHeight = showInspector && stackInstalled
                    ? Math.Max(installedInspectorHeight, installedHeight - TrainerToolHeader.ActualHeight - TrainerInstalledToolActions.ActualHeight)
                    : double.PositiveInfinity;
                foreach (Grid field in TrainerFormFields.Children)
                {
                    Grid.SetColumnSpan(field.Children[0], compactEditor ? 2 : 1);
                    Grid.SetColumn(field.Children[1], compactEditor ? 0 : 1);
                    Grid.SetColumnSpan(field.Children[1], compactEditor ? 2 : 1);
                    Grid.SetRow(field.Children[1], compactEditor ? 1 : 0);
                }

                var stackReleases = width < 960;
            TrainerReleasesLayout.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
            TrainerReleasesLayout.RowDefinitions[1].Height = stackReleases
                ? GridLength.Auto
                : new GridLength(0);
            TrainerReleasesLayout.ColumnDefinitions[1].Width = stackReleases
                ? new GridLength(0)
                : new GridLength(14);
            TrainerReleasesLayout.ColumnDefinitions[2].Width = stackReleases
                ? new GridLength(0)
                : inspectorWidth;
            Grid.SetRow(TrainerCatalogReleasesPanel, 0);
            Grid.SetColumn(TrainerCatalogReleasesPanel, 0);
            Grid.SetColumnSpan(TrainerCatalogReleasesPanel, stackReleases ? 3 : 1);
            Grid.SetRow(TrainerReleaseInfoPanel, stackReleases ? 1 : 0);
            Grid.SetColumn(TrainerReleaseInfoPanel, stackReleases ? 0 : 2);
            Grid.SetColumnSpan(TrainerReleaseInfoPanel, stackReleases ? 3 : 1);
            TrainerCatalogReleasesPanel.Margin = new Thickness(0);
            var releasesHeight = TrainerReleasesLayout.ActualHeight > 0 ? TrainerReleasesLayout.ActualHeight : Math.Max(320, height - 200);
            var releaseInspectorHeight = Math.Max(160, Math.Min(420, releasesHeight - tableMinHeight - 10));
            TrainerReleaseInfoScrollViewer.MaxHeight = stackReleases
                ? releaseInspectorHeight
                : double.PositiveInfinity;
            TrainerReleaseInfoPanel.Margin = stackReleases
                ? new Thickness(0, 10, 0, 0)
                : new Thickness(0);
            }
            finally
            {
                isApplyingLayout = false;
            }
        }

        private void OnTrainerToolsSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            trainerInspectorOpen = false;
            UpdateSaveIndicator();
            if (IsLoaded && responsiveWidth > 0 && responsiveHeight > 0)
                ApplyResponsiveLayout(responsiveWidth, responsiveHeight);
            if (!IsLoaded) return;
            if (selectionFill != null) GscMotion.Normalize(selectionFill);
            selectionFill = null;
            if (TrainerToolsList.SelectedIndex < 0) return;
            if (TrainerToolsList.ItemContainerGenerator.ContainerFromIndex(TrainerToolsList.SelectedIndex) is ListBoxItem row &&
                row.IsLoaded && System.Windows.Media.VisualTreeHelper.GetChildrenCount(row) > 0 &&
                row.Template?.FindName("SelectionFill", row) is FrameworkElement fill)
            {
                selectionFill = fill;
                Enter(fill, GscMotion.Selection);
            }
            Enter(TrainerEditorContent, GscMotion.Fast);
        }

        private void OnTrainerToolsCompactDetailsClick(object sender, RoutedEventArgs e)
        {
            if (TrainerToolsList.SelectedItem == null) return;
            trainerInspectorOpen = !trainerInspectorOpen;
            ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth, responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusElement(trainerInspectorOpen ? TrainerToolsSettingsScrollViewer : TrainerToolsCompactDetailsButton);
        }

        private void OnTrainerInspectorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !trainerInspectorOpen)
                return;

            trainerInspectorOpen = false;
            ApplyResponsiveLayout(responsiveWidth > 0 ? responsiveWidth : ActualWidth, responsiveHeight > 0 ? responsiveHeight : ActualHeight);
            FocusElement(TrainerToolsCompactDetailsButton);
            e.Handled = true;
        }

        private static void FocusElement(UIElement element)
        {
            if (!element.IsVisible || !element.IsEnabled)
                return;

            element.Focus();
            Keyboard.Focus(element);
        }
    }
}
