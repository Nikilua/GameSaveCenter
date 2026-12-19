using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Data;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class Round3TaskPageResultStateTests
{
    [Fact]
    public void RemoteZeroPreservesTheNoMatchesStateAndClearingRecoversTheUnfilteredTask()
    {
        RunSta(() =>
        {
            var model = CreateModel();
            var known = new TaskStatusDto { TaskId = "known-succeeded-task", State = TaskState.Succeeded };
            model.Tasks.Add(known);
            CompletePage(model);
            Assert.Equal("Ready", model.TaskPageState);
            Assert.Same(known, Assert.Single(model.Tasks));

            // This models the real Worker page contract: replacing the backing rows
            // with a filtered response is different from querying an empty task store.
            SetField(model, "taskSearchText", known.TaskId);
            SetField(model, "taskStatusFilter", "失败");
            SetField(model, "taskHistoryScope", "全部历史");
            model.Tasks.Clear();
            CompletePage(model);
            Assert.Equal(known.TaskId, model.TaskSearchText);
            Assert.Equal("失败", model.TaskStatusFilter);
            Assert.Equal("FilterEmpty", model.TaskPageState);

            Invoke(model, "ClearTaskFilters");
            model.Tasks.Add(known);
            CompletePage(model);
            Assert.False(model.TaskHasActiveFilters);
            Assert.Equal("Ready", model.TaskPageState);
            Assert.Same(known, Assert.Single(model.Tasks));
        });
    }

    [Theory]
    [InlineData("最近任务")]
    [InlineData("全部历史")]
    public void EmptyUnfilteredStoreDoesNotUseTheNoMatchesPresenter(string scope)
    {
        RunSta(() =>
        {
            var model = CreateModel();
            SetField(model, "taskHistoryScope", scope);
            CompletePage(model);
            Assert.Equal("Empty", model.TaskPageState);
        });
    }

    private static DashboardViewModel CreateModel()
    {
        // Execute production VM state and WPF collection behavior, isolated from
        // host bootstrap/startup IPC. The hosted probe separately exercises the pipe.
        var model = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var tasks = new BatchObservableCollection<TaskStatusDto>();
        SetField(model, "<Tasks>k__BackingField", tasks);
        SetField(model, "<TasksView>k__BackingField", CollectionViewSource.GetDefaultView(tasks));
        SetField(model, "taskSearchText", "");
        SetField(model, "taskStatusFilter", "全部");
        SetField(model, "taskGameFilter", "全部");
        SetField(model, "taskTypeFilter", "全部");
        SetField(model, "taskHistoryScope", "最近任务");
        SetField(model, "taskHistoryRange", "全部时间");
        SetField(model, "taskSearchRefresh", new DebouncedRefresh(() => { }, TimeSpan.FromHours(1)));
        SetField(model, "taskHistoryQueryRefresh", new DebouncedRefresh(() => { }, TimeSpan.FromHours(1)));
        SetField(model, "taskPageRequests", new LatestRequestCoordinator());
        return model;
    }

    private static void CompletePage(DashboardViewModel model) => Invoke(model, "CompleteTaskPageLoad");

    private static void Invoke(DashboardViewModel model, string name)
        => typeof(DashboardViewModel).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(model, null);

    private static void SetField(DashboardViewModel model, string name, object value)
        => typeof(DashboardViewModel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, value);

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { error = exception; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Task-page STA test did not complete.");
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
