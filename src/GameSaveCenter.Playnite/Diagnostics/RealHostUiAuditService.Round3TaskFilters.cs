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
        var status = "failed";
        var stage = "initial";
        string? failure = null;
        var view = initialView;
        bool? hadMoreOpen = null;
        bool? restored = null;
        var interactive = false;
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
                    if (test()) return;
                } while (clock.Elapsed < TimeSpan.FromSeconds(7));
                throw new TimeoutException(expectation);
            }

            Task ExpectPage(DateTime? previous, string expectation, Func<bool> result)
                => Wait(expectation, () => !model.IsTaskPageLoading && !model.TaskPageLoadFailed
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

            stage = "all-history-exact-id";
            var more = Control<Expander>("TaskMoreFiltersExpander");
            hadMoreOpen = more.IsExpanded;
            RequireHostedTaskFilter(more.IsVisible && more.IsEnabled, "Additional filters are not reachable.");
            if (!hadMoreOpen.Value)
            {
                var expand = UIElementAutomationPeer.CreatePeerForElement(more)?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
                RequireHostedTaskFilter(expand != null, "More filters has no expand pattern.");
                expand!.Expand();
                await Wait("More filters did not expand.", () => more.IsExpanded && Control<ComboBox>("TaskHistoryScopeComboBox").IsVisible);
            }
            interactive = true;
            var prior = model.TaskPageLastUpdatedUtc;
            Pick("TaskHistoryScopeComboBox", "全部历史");
            SetSearch(taskId);
            await ExpectPage(prior, "Exact-ID history query did not settle to the known real task.",
                () => model.TaskHistoryScope == "全部历史" && model.TaskSearchText == taskId && RowIds().SequenceEqual(new[] { taskId })
                    && model.TaskTotalCount == 1);

            stage = "combined-after-navigation";
            prior = model.TaskPageLastUpdatedUtc;
            Pick("TaskStatusFilterComboBox", "已完成");
            await ExpectPage(prior, "Exact ID + completed status did not settle together.",
                () => model.TaskStatusFilter == "已完成" && model.TaskSearchText == taskId && RowIds().SequenceEqual(new[] { taskId }));
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Overview);
            await Wait("Leaving Tasks did not change workspace.", () => model.CurrentWorkspace == WorkspaceKind.Overview && !view.IsVisible);
            dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Tasks);
            view = await WaitForP2ViewAsync(dashboard, typeof(TaskCenterView), WorkspaceKind.Tasks)
                ?? throw new InvalidOperationException("Tasks did not reopen.");
            await Wait("Returning to Tasks did not retain both filters and the result ID.",
                () => model.TaskSearchText == taskId && model.TaskStatusFilter == "已完成"
                    && Control<TextBox>("TaskSearchTextBox").Text == taskId
                    && Equals(Control<ComboBox>("TaskStatusFilterComboBox").SelectedItem, "已完成")
                    && RowIds().SequenceEqual(new[] { taskId }));
            Record("02-combined-filters-retained", true);

            stage = "server-no-match";
            prior = model.TaskPageLastUpdatedUtc;
            Pick("TaskStatusFilterComboBox", "失败");
            await ExpectPage(prior, "Mismatched failed status did not settle to zero results.",
                () => model.TaskStatusFilter == "失败" && model.TaskSearchText == taskId && RowIds().Length == 0
                    && model.TaskTotalCount == 0 && model.TaskHasActiveFilters);
            // The server's empty result is *not* evidence that an unfiltered task
            // page is empty: the known successful task was observed moments ago.
            var falseEmpty = model.TaskPageState != "FilterEmpty" || !States().Contains("FilterEmpty");
            Record("03-no-results-after-worker-reply", !falseEmpty);

            stage = "clear-and-recover";
            prior = model.TaskPageLastUpdatedUtc;
            InvokeClear();
            await ExpectPage(prior, "The real Clear button did not recover the known result.",
                () => !model.TaskHasActiveFilters && RowIds().Contains(taskId) && model.TaskStatusFilter == "全部"
                    && Control<TextBox>("TaskSearchTextBox").Text.Length == 0);
            restored = true;
            Record("04-real-clear-restored", true);
            status = falseEmpty ? "failed" : "passed";
            failure = falseEmpty ? "A settled filtered no-result page rendered the no-records state or lacked its no-results presenter." : null;
            stage = falseEmpty ? "server-no-match-state" : "complete";

            void InvokeClear()
            {
                var clear = Control<ButtonBase>("TaskClearFiltersButton");
                RequireHostedTaskFilter(clear.IsVisible && clear.IsEnabled && AutomationProperties.GetName(clear) == "清除任务筛选"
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
