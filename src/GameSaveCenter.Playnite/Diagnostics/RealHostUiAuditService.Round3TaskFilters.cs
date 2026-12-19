using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // One finite probe on the exact Worker task already created by the verified
    // synthetic host fixture. No new simulated business rows or task commands.
    private static async Task CaptureRound3TaskFiltersAsync(
        DashboardView dashboard, UserControl initialView, string outputRoot, string taskId)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") != "after"
            || !Guid.TryParseExact(taskId, "N", out _))
            return;

        var model = dashboard.ViewModelForAudit;
        var dir = Path.Combine(outputRoot, "round3-task-filters");
        Directory.CreateDirectory(dir);
        var evidence = new List<object>();
        var waits = new List<object>();
        var probeClock = Stopwatch.StartNew();
        var status = "failed";
        var stage = "initial";
        string? failure = null;
        var view = initialView;
        bool? hadMoreOpen = null;
        bool? restored = null;
        var interactive = false;
        bool? filteredEmptyObserved = null;
        bool? navigationRetained = null;
        string? clearRoute = null;
        try
        {
            DataGrid Grid() => Control<DataGrid>("TaskGrid");
            T Control<T>(string name) where T : FrameworkElement
                => view.FindName(name) as T ?? throw new InvalidOperationException("Missing production control " + name);
            string[] RowIds() => Grid().Items.OfType<TaskStatusDto>().Select(item => item.TaskId).ToArray();
            string[] States() => FindVisualChildren<WorkspaceStatePresenter>(view)
                .Where(control => control.IsVisible).Select(control => control.State).ToArray();

            async Task Wait(string expectation, Func<bool> test)
            {
                var clock = Stopwatch.StartNew();
                do
                {
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    if (test())
                    {
                        waits.Add(new { Stage = stage, Expectation = expectation, ElapsedMs = clock.ElapsedMilliseconds, Matched = true });
                        return;
                    }
                } while (clock.Elapsed < TimeSpan.FromSeconds(7));
                waits.Add(new { Stage = stage, Expectation = expectation, ElapsedMs = clock.ElapsedMilliseconds, Matched = false });
                throw new TimeoutException(expectation);
            }

            Task ExpectPage(DateTime? previous, string expectation, Func<bool> result)
                => Wait(expectation, () => !model.IsBusy && !model.IsTaskPageLoading && !model.TaskPageLoadFailed
                    && model.TaskPageLastUpdatedUtc.HasValue
                    && (!previous.HasValue || model.TaskPageLastUpdatedUtc.Value > previous.Value)
                    && result());

            void Pick(string name, string value)
            {
                var control = Control<ComboBox>(name);
                RequireHostedTaskFilter(control.IsVisible && control.IsEnabled && control.Items.Contains(value),
                    "Combo is not live or the option is missing: " + name);
                control.SetCurrentValue(Selector.SelectedItemProperty, value);
                control.GetBindingExpression(Selector.SelectedItemProperty)!.UpdateSource();
            }

            void SetSearch(string value)
            {
                var search = Control<TextBox>("TaskSearchTextBox");
                RequireHostedTaskFilter(search.IsVisible && search.IsEnabled, "Search input not available.");
                search.SetCurrentValue(TextBox.TextProperty, value);
                search.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            }

            void Record(string scenario, bool observed)
            {
                var image = scenario + ".png";
                var path = Path.Combine(dir, image);
                UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
                using var sha = SHA256.Create();
                using var file = File.OpenRead(path);
                var dpi = VisualTreeHelper.GetDpi(dashboard);
                evidence.Add(new
                {
                    Scenario = scenario, ExpectedObserved = observed,
                    KnownTaskVisible = RowIds().Contains(taskId), VisibleResultIds = RowIds(),
                    SelectedTaskId = model.SelectedTask?.TaskId, model.TaskTotalCount, model.TaskLoadedSummary,
                    model.TaskStatusFilter, SearchIsExactKnownId = model.TaskSearchText == taskId,
                    model.TaskHistoryScope, model.TaskHistoryRange,
                    SearchControlHasExactKnownId = Control<TextBox>("TaskSearchTextBox").Text == taskId,
                    StatusControlSelection = Control<ComboBox>("TaskStatusFilterComboBox").SelectedItem as string,
                    PersistedSearchHasExactKnownId = model.PluginSettings.TaskSearchTextState == taskId,
                    PersistedStatus = model.PluginSettings.TaskStatusFilterState,
                    PersistedScope = model.PluginSettings.TaskHistoryScopeState,
                    model.IsTaskPageLoading, model.TaskPageLoadFailed, model.IsBusy,
                    model.TaskHasActiveFilters, model.TaskPageState, VisiblePresenters = States(),
                    model.TaskPageLastUpdatedUtc, WidthDip = dashboard.ActualWidth, HeightDip = dashboard.ActualHeight,
                    ScaleX = dpi.DpiScaleX, ScaleY = dpi.DpiScaleY,
                    Image = image, PngSha256 = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty)
                });
            }

            await Wait("Known Worker success did not render on the default page.", () =>
                view.IsVisible && model.CurrentWorkspace == WorkspaceKind.Tasks && !model.TaskHasActiveFilters
                && Grid().Items.OfType<TaskStatusDto>().Any(task => task.TaskId == taskId && task.State == TaskState.Succeeded));
            Record("01-default-real-worker-task", true);

            await FilterToKnownTask();
            Record("02-combined-real-worker-result", true);

            // Exercise the no-match path before navigation: a navigation failure cannot
            // otherwise tell us whether the Worker returned zero or which presenter won.
            stage = "server-no-match";
            var disclosure = Control<Expander>("TaskMoreFiltersExpander");
            var collapse = UIElementAutomationPeer.CreatePeerForElement(disclosure)?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
            RequireHostedTaskFilter(collapse != null, "More filters has no collapse pattern.");
            collapse!.Collapse();
            await Wait("Expanded filters still cover the task table.", () => !disclosure.IsExpanded);
            var prior = model.TaskPageLastUpdatedUtc;
            Pick("TaskStatusFilterComboBox", "失败");
            await ExpectPage(prior, "Mismatched failed status did not settle to zero results.",
                () => model.TaskHistoryScope == "全部历史" && model.TaskStatusFilter == "失败"
                    && model.TaskSearchText == taskId && RowIds().Length == 0
                    && model.TaskTotalCount == 0 && model.TaskHasActiveFilters);
            var activePresenter = FindVisualChildren<WorkspaceStatePresenter>(view)
                .SingleOrDefault(control => control.IsVisible && control.State == "FilterEmpty");
            filteredEmptyObserved = model.TaskPageState == "FilterEmpty" && activePresenter != null
                && !States().Contains("Empty");
            Record("03-no-results-after-worker-reply", filteredEmptyObserved.Value);

            stage = "clear-and-recover";
            prior = model.TaskPageLastUpdatedUtc;
            // Assert and use the presenter's own Clear when it exists. An incorrect
            // Empty result is still marked red even if the secondary toolbar can recover.
            if (activePresenter != null)
            {
                var inline = FindVisualChildren<ButtonBase>(activePresenter).SingleOrDefault(control => control.Name == "RetryButton")
                    ?? throw new InvalidOperationException("The visible filter-empty presenter has no inline Clear.");
                InvokeClear(inline, "清除筛选");
                clearRoute = "inline-filter-empty";
            }
            else
            {
                InvokeClear(Control<ButtonBase>("TaskClearFiltersButton"), "清除任务筛选");
                clearRoute = "toolbar-after-missing-inline-clear";
            }
            await ExpectPage(prior, "The real Clear button did not recover the known result.",
                () => !model.TaskHasActiveFilters && RowIds().Contains(taskId) && model.TaskStatusFilter == "全部"
                    && model.TaskHistoryScope == "最近任务" && Control<TextBox>("TaskSearchTextBox").Text.Length == 0);
            restored = true;
            Record("04-real-clear-restored", true);

            await FilterToKnownTask();
            restored = false;
            stage = "combined-after-navigation";
            Record("05-before-navigation", true);
            Navigate("NavOverview", "打开首页");
            await Wait("Leaving Tasks did not change workspace.", () => model.CurrentWorkspace == WorkspaceKind.Overview && !view.IsVisible);
            Navigate("NavTasks", "打开任务中心");
            view = await WaitForP2ViewAsync(dashboard, typeof(TaskCenterView), WorkspaceKind.Tasks)
                ?? throw new InvalidOperationException("Tasks did not reopen.");
            try
            {
                await Wait("Returning to Tasks did not retain both filters and the result ID.",
                    () => !model.IsTaskPageLoading && model.TaskHistoryScope == "全部历史"
                        && model.TaskSearchText == taskId && model.TaskStatusFilter == "已完成"
                        && Control<TextBox>("TaskSearchTextBox").Text == taskId
                        && Equals(Control<ComboBox>("TaskStatusFilterComboBox").SelectedItem, "已完成")
                        && RowIds().SequenceEqual(new[] { taskId }));
                navigationRetained = true;
            }
            catch (TimeoutException)
            {
                navigationRetained = false;
            }
            Record("06-after-navigation", navigationRetained.Value);

            stage = "final-clear";
            if (model.TaskHasActiveFilters)
            {
                prior = model.TaskPageLastUpdatedUtc;
                InvokeClear(Control<ButtonBase>("TaskClearFiltersButton"), "清除任务筛选");
                await ExpectPage(prior, "Final Clear did not restore the synthetic default.",
                    () => !model.TaskHasActiveFilters && RowIds().Contains(taskId));
            }
            restored = true;
            status = filteredEmptyObserved == true && navigationRetained == true ? "passed" : "failed";
            stage = status == "passed" ? "complete" : "observed-regressions";
            failure = status == "failed"
                ? string.Join(" ", new[]
                {
                    filteredEmptyObserved == false ? "Settled filtered zero rendered the wrong presenter." : null,
                    navigationRetained == false ? "Navigation did not retain the filters and result ID." : null
                }.Where(message => message != null))
                : null;

            async Task FilterToKnownTask()
            {
                stage = "all-history-exact-id";
                var more = Control<Expander>("TaskMoreFiltersExpander");
                if (!hadMoreOpen.HasValue) hadMoreOpen = more.IsExpanded;
                RequireHostedTaskFilter(more.IsVisible && more.IsEnabled, "Additional filters are not reachable.");
                if (!more.IsExpanded)
                {
                    var expand = UIElementAutomationPeer.CreatePeerForElement(more)?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
                    RequireHostedTaskFilter(expand != null, "More filters has no expand pattern.");
                    expand!.Expand();
                    await Wait("More filters did not expand.", () => more.IsExpanded && Control<ComboBox>("TaskHistoryScopeComboBox").IsVisible);
                }
                interactive = true;
                var before = model.TaskPageLastUpdatedUtc;
                Pick("TaskHistoryScopeComboBox", "全部历史");
                SetSearch(taskId);
                await ExpectPage(before, "Exact-ID history query did not settle to the known real task.",
                    () => model.TaskHistoryScope == "全部历史" && model.TaskSearchText == taskId
                        && RowIds().SequenceEqual(new[] { taskId }) && model.TaskTotalCount == 1);

                stage = "combined-real-worker-result";
                before = model.TaskPageLastUpdatedUtc;
                Pick("TaskStatusFilterComboBox", "已完成");
                await ExpectPage(before, "Exact ID + completed status did not settle together.",
                    () => model.TaskStatusFilter == "已完成" && model.TaskSearchText == taskId && RowIds().SequenceEqual(new[] { taskId }));
            }

            void Navigate(string elementName, string accessibleName)
            {
                var nav = FindVisualChildren<RadioButton>(dashboard).SingleOrDefault(control => control.Name == elementName);
                RequireHostedTaskFilter(nav != null && nav.IsVisible && nav.IsEnabled
                    && AutomationProperties.GetName(nav) == accessibleName, "The actual navigation control is unavailable: " + elementName);
                var select = UIElementAutomationPeer.CreatePeerForElement(nav!)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
                RequireHostedTaskFilter(select != null, "Navigation has no selection automation pattern: " + elementName);
                select!.Select();
            }

            void InvokeClear(ButtonBase clear, string accessibleName)
            {
                RequireHostedTaskFilter(clear.IsVisible && clear.IsEnabled && AutomationProperties.GetName(clear) == accessibleName
                    && ReferenceEquals(clear.Command, model.ClearTaskFiltersCommand)
                    && clear.Command.CanExecute(clear.CommandParameter), "The accessible production Clear command is not reachable.");
                var peer = UIElementAutomationPeer.CreatePeerForElement(clear)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                RequireHostedTaskFilter(peer != null, "Clear has no invoke pattern.");
                peer!.Invoke();
            }
        }
        catch (Exception exception)
        {
            failure = exception is InvalidOperationException or TimeoutException ? exception.Message : exception.GetType().Name;
            if (interactive && model.TaskHasActiveFilters)
            {
                // In the private fixture only, restore failed probes to their verified
                // default before the remainder of the screenshot audit proceeds.
                if (model.ClearTaskFiltersCommand.CanExecute(null))
                {
                    model.ClearTaskFiltersCommand.Execute(null);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    restored = !model.TaskHasActiveFilters;
                }
            }
        }
        finally
        {
            if (hadMoreOpen.HasValue && view.FindName("TaskMoreFiltersExpander") is Expander expander)
                expander.SetCurrentValue(Expander.IsExpandedProperty, hadMoreOpen.Value);
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = status, Stage = stage, Failure = failure, RestoredDefaultFilters = restored,
                FilteredEmptyObserved = filteredEmptyObserved, NavigationRetainedFilters = navigationRetained, ClearRoute = clearRoute,
                ElapsedMs = probeClock.ElapsedMilliseconds, Waits = waits,
                Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"),
                TaskId = taskId, Source = "EmbeddedPlaynite-ProductionControls-RealPrivateWorkerTaskQuery",
                Input = "WPF controls and automation providers; no physical input and no task command",
                Scenarios = evidence
            }, Path.Combine(dir, "task-filter-evidence.json"));
        }
    }

    private static void RequireHostedTaskFilter(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
