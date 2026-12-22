using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // One opt-in, exact 1280-DIP B7 viewport of the existing private Playnite fixture.
    // Use real control providers, not property/VM assignment or OS input injection.
    private static async Task CaptureHostedHistoryTypeDateAsync(DashboardView dashboard, string directory, Guid gameId, string theme)
    {
        const string stem = "B7-1280x800-type-date-clear";
        var stages = new List<object>();
        var status = "not-verified";
        var stage = "unfiltered-baseline";
        string? error = null, cleanupError = null;
        var views = FindVisualChildren<SaveCenterView>(dashboard).Where(item => item.IsVisible).Take(2).ToArray();
        var view = views.Length == 1 ? views[0] : null;
        var grid = view?.FindName("SaveHistoryGrid") as DataGrid;
        var type = view?.FindName("SaveHistoryTypeFilter") as ComboBox;
        var date = view?.FindName("SaveHistoryRangeFilter") as ComboBox;
        var search = view?.FindName("SaveHistorySearchTextBox") as TextBox;
        var empty = view?.FindName("SaveHistoryNoResultsEmptyState") as FrameworkElement;
        var emptyClear = view?.FindName("SaveHistoryClearFiltersButton") as ButtonBase;
        var page = view?.FindName("SaveHistoryPageScrollViewer") as ScrollViewer;
        var offset = page?.VerticalOffset ?? 0;
        var gridScroll = grid == null ? null : FindVisualChildren<ScrollViewer>(grid).FirstOrDefault(viewer => viewer.Name == "DG_ScrollViewer");
        var gridOffset = gridScroll?.VerticalOffset ?? 0;
        var originalFocus = Keyboard.FocusedElement as FrameworkElement;
        string? focusBeforeCleanup = null;
        bool? focusRestored = null;
        var vm = dashboard.ViewModelForAudit;
        var baseline = grid?.Items.OfType<BackupVersionDto>().ToArray() ?? Array.Empty<BackupVersionDto>();
        var selected = (grid?.SelectedItem as BackupVersionDto)?.BackupId;
        var ids = baseline.Select(row => row.BackupId).ToArray();
        var changed = false;
        try
        {
            RequireFilter(view != null && grid != null && type != null && date != null && search != null
                && empty != null && emptyClear != null && page != null && !string.IsNullOrEmpty(selected)
                && HostedHistoryMatches(dashboard, gameId, 7) && ids.Length == 7
                && ids.Distinct(StringComparer.Ordinal).Count() == 7 && Clean(), "Unfiltered B7 and required controls are not verified.");
            RequireFilter(CanRestoreFocus(), "The original focus is not a visible, enabled control in the same isolated host.");
            var ordinary = Option(BackupHistoryTypeFilter.Ordinary);
            var snapshot = Option(BackupHistoryTypeFilter.PreRestore);
            RequireFilter(baseline.All(row => row.BackupHistoryType == ordinary.Key)
                && baseline.All(row => row.BackupHistoryType != snapshot.Key), "Observed B7 type distribution differs from this case.");
            var localNow = DateTime.Now;
            var noDay = new[] { BackupHistoryDateRange.Today, BackupHistoryDateRange.Yesterday }.FirstOrDefault(candidate =>
                baseline.All(row => !BackupHistoryDateRange.Matches(row, candidate, localNow)));
            RequireFilter(noDay != null, "Neither existing date option has a fully empty B7 fixture.");
            var fourth = baseline[3].BackupId;
            Record();

            stage = "ordinary-with-seven";
            changed = true;
            await SelectOptionAsync(type!, ordinary);
            await ObserveAsync(() => vm.BackupHistoryType == ordinary.Key && RowsAre(ids));
            Record();

            stage = "restore-snapshot-zero";
            await SelectOptionAsync(type!, snapshot);
            await ObserveAsync(() => vm.BackupHistoryType == snapshot.Key && IsFilteredZero());
            Record(SaveZero("type-zero"));
            stage = "clear-type-zero";
            await ClearAsync();
            Record();

            stage = "ordinary-and-search-one";
            await SelectOptionAsync(type!, ordinary);
            await PrepareAsync(search!);
            var value = UIElementAutomationPeer.CreatePeerForElement(search!)?.GetPattern(PatternInterface.Value) as IValueProvider;
            RequireFilter(value != null && !value.IsReadOnly, "History search Value provider is unavailable.");
            value!.SetValue(fourth);
            await ObserveAsync(() => vm.BackupHistoryType == ordinary.Key && search!.Text == fourth && RowsAre(new[] { fourth }));
            Record();

            stage = "ordinary-date-search-zero";
            await SelectOptionAsync(date!, noDay!);
            await ObserveAsync(() => vm.BackupHistoryRange == noDay && vm.BackupHistoryHasActiveRange
                && vm.BackupHistoryType == ordinary.Key && search!.Text == fourth && IsFilteredZero());
            Record(SaveZero("combined-zero"));
            stage = "clear-all-and-restore-seven";
            await ClearAsync();
            Record();
            status = "verified-type-date-search-zero-and-clear";
        }
        catch (Exception exception)
        {
            error = exception.Message;
            Logger.Warn("Hosted history filter replay stopped at " + stage + ": " + exception);
        }
        finally
        {
            try
            {
                if (changed && !Clean() && IsFixtureGame())
                    await ClearAsync();
                if (changed && Clean() && IsFixtureGame())
                {
                    if ((grid!.SelectedItem as BackupVersionDto)?.BackupId != selected)
                        FindSelectionProvider(grid, grid.Items.OfType<BackupVersionDto>().Single(row => row.BackupId == selected))?.Select();
                    page!.ScrollToVerticalOffset(offset);
                    gridScroll?.ScrollToVerticalOffset(gridOffset);
                    await ObserveAsync(() => Clean() && RowsAre(ids) && vm.SelectedBackup?.BackupId == selected
                        && (grid.SelectedItem as BackupVersionDto)?.BackupId == selected);

                    // The real Clear button deliberately puts keyboard focus in the grid.
                    // Let its queued Input work finish, then restore the actual pre-probe control.
                    await dashboard.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input).Task;
                    focusBeforeCleanup = DescribeHostedHistoryFocus(Keyboard.FocusedElement);
                    RequireFilter(CanRestoreFocus() && HasHostedViewportArea(originalFocus!, dashboard),
                        "The original focus target is no longer visible in the isolated B7 viewport.");
                    if (!ReferenceEquals(Keyboard.FocusedElement, originalFocus))
                    {
                        var peer = UIElementAutomationPeer.CreatePeerForElement(originalFocus!);
                        RequireFilter(peer != null && peer.IsKeyboardFocusable(), "The original focus target has no usable UIA peer.");
                        peer!.SetFocus();
                    }
                    page.ScrollToVerticalOffset(offset);
                    gridScroll?.ScrollToVerticalOffset(gridOffset);
                    await ObserveAsync(() => ReferenceEquals(Keyboard.FocusedElement, originalFocus)
                        && Math.Abs(page.VerticalOffset - offset) <= .1
                        && Math.Abs((gridScroll?.VerticalOffset ?? 0) - gridOffset) <= .1);
                    focusRestored = true;
                }
                else if (changed)
                    throw new InvalidOperationException("The private B7 filter state was not restored.");
            }
            catch (Exception exception)
            {
                focusRestored = false;
                cleanupError = exception.Message;
            }
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = cleanupError != null ? "cleanup-unverified" : status, Stage = stage, Error = error, CleanupError = cleanupError,
                Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"), Theme = theme,
                GameId = gameId, Scope = "current B7 Worker-loaded page; no all-history indexed query",
                OriginalFocus = DescribeHostedHistoryFocus(originalFocus), FocusBeforeCleanup = focusBeforeCleanup,
                FinalFocus = DescribeHostedHistoryFocus(Keyboard.FocusedElement), OriginalFocusRestored = focusRestored,
                Input = "hosted WPF UI Automation expand/selection/value/invoke; not OS keyboard or physical input",
                ViewportDip = new { Width = dashboard.ActualWidth, Height = dashboard.ActualHeight }, Stages = stages
            }, Path.Combine(directory, stem + ".json"));
        }

        KeyValuePair<BackupHistoryTypeFilter, string> Option(BackupHistoryTypeFilter key) => vm.BackupHistoryTypeOptions.Single(item => item.Key == key);
        bool IsFixtureGame() => Guid.TryParse(vm.SelectedGame?.PlayniteId, out var actual) && actual == gameId;
        bool CanRestoreFocus() => IsFixtureGame() && originalFocus is { IsLoaded: true, IsVisible: true, IsEnabled: true, Focusable: true }
            && dashboard.IsAncestorOf(originalFocus) && Window.GetWindow(dashboard) is { IsActive: true } host
            && ReferenceEquals(Window.GetWindow(originalFocus), host);
        bool Clean() => !vm.BackupHistoryHasActiveFilters && !vm.BackupHistoryHasNoFilterResults
            && vm.BackupHistoryType == BackupHistoryTypeFilter.All && vm.BackupHistoryRange == BackupHistoryDateRange.All
            && search?.Text == string.Empty;
        bool RowsAre(string[] expected) => IsFixtureGame() && !vm.IsBusy && vm.BackupHistoryTotalCount == 7 && grid != null
            && grid.Items.Count == expected.Length && grid.Items.OfType<BackupVersionDto>().Select(row => row.BackupId).SequenceEqual(expected)
            && grid.Items.OfType<BackupVersionDto>().All(row => Guid.TryParse(row.PlayniteId, out var owner) && owner == gameId);
        bool IsFilteredZero() => vm.BackupHistoryHasActiveFilters && vm.BackupHistoryHasNoFilterResults && RowsAre(Array.Empty<string>())
            && empty != null && AutomationProperties.GetName(empty) == "没有匹配的存档版本" && HasHostedViewportArea(empty, dashboard);

        async Task ObserveAsync(Func<bool> expected)
        {
            for (var pass = 0; pass < 12; pass++)
            {
                await WaitForRenderAsync(dashboard.Dispatcher);
                if (expected()) return;
            }
            throw new InvalidOperationException("The expected hosted visual/filter state was not observed.");
        }

        async Task PrepareAsync(FrameworkElement element)
        {
            RequireFilter(IsFixtureGame() && element.IsEnabled && element.IsVisible, "B7 or an enabled real filter control disappeared.");
            element.BringIntoView();
            await WaitForRenderAsync(dashboard.Dispatcher);
            var center = element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), dashboard);
            var hit = dashboard.InputHitTest(center) as DependencyObject;
            RequireFilter(HasHostedViewportArea(element, dashboard) && hit != null
                && (ReferenceEquals(hit, element) || element.IsAncestorOf(hit)), "The real filter control is not in the viewport or is obstructed.");
        }

        async Task SelectOptionAsync(ComboBox combo, object item)
        {
            await PrepareAsync(combo);
            var peer = UIElementAutomationPeer.CreatePeerForElement(combo);
            var popup = peer?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
            RequireFilter(popup != null && !combo.IsDropDownOpen, "The filter ComboBox has no closed ExpandCollapse provider.");
            try
            {
                popup!.Expand();
                await ObserveAsync(() => combo.IsDropDownOpen
                    && combo.ItemContainerGenerator.ContainerFromItem(item) is ComboBoxItem container && container.IsVisible && container.IsEnabled);
                var actual = peer!.GetChildren()?.OfType<ItemAutomationPeer>().SingleOrDefault(candidate => Equals(candidate.Item, item));
                var provider = actual?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                RequireFilter(IsFixtureGame() && provider != null, "The real filter option has no SelectionItem provider.");
                provider!.Select();
                await ObserveAsync(() => Equals(combo.SelectedItem, item) && provider.IsSelected);
            }
            finally
            {
                if (combo.IsDropDownOpen) popup!.Collapse();
            }
            await ObserveAsync(() => !combo.IsDropDownOpen && Equals(combo.SelectedItem, item));
        }

        async Task ClearAsync()
        {
            var control = emptyClear?.IsVisible == true ? emptyClear
                : FindVisualChildren<ButtonBase>(view!).SingleOrDefault(button => button.IsVisible
                    && AutomationProperties.GetName(button) == "清除当前历史筛选");
            RequireFilter(control != null && ReferenceEquals(control.Command, vm.ClearBackupHistoryFiltersCommand),
                "A genuine visible clear-filter control was not found.");
            await PrepareAsync(control!);
            var invoke = UIElementAutomationPeer.CreatePeerForElement(control!)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            RequireFilter(invoke != null, "The clear-filter button has no Invoke provider.");
            invoke!.Invoke();
            await ObserveAsync(() => Clean() && RowsAre(ids));
        }

        string SaveZero(string suffix)
        {
            var name = stem + "-" + suffix + ".png";
            UiDiagnosticsExporters.SavePng(dashboard, Path.Combine(directory, name), GetRenderScale(dashboard));
            return name;
        }

        void Record(string? png = null) => stages.Add(new
        {
            Stage = stage, Type = vm.BackupHistoryType.ToString(), Date = vm.BackupHistoryRange, Search = search?.Text,
            Active = vm.BackupHistoryHasActiveFilters, FilteredEmpty = vm.BackupHistoryHasNoFilterResults,
            Count = grid?.Items.Count, Total = vm.BackupHistoryTotalCount, Image = png,
            VersionIds = grid?.Items.OfType<BackupVersionDto>().Select(row => row.BackupId).ToArray()
        });

        static void RequireFilter(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
