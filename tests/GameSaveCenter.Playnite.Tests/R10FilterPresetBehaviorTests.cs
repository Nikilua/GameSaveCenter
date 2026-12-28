using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class R10FilterPresetBehaviorTests
{
    [Fact]
    public void InvalidAndLegacyPresetSettingsFallBackWithoutKeepingLiveObjects()
    {
        var validId = Guid.NewGuid().ToString("N");
        var settings = new GameSaveCenterSettings
        {
            FilterPresets = new()
            {
                new FilterPresetDefinition { Name = string.Empty },
                new FilterPresetDefinition { Name = "未知页面", Workspace = "Unknown" },
                new FilterPresetDefinition
                {
                    Id = validId,
                    Name = "失败任务",
                    Workspace = FilterPresetDefinition.TasksWorkspace,
                    TaskStatusFilter = "removed-state",
                    TaskHistoryScope = "removed-scope",
                    TaskHistoryRange = "removed-range"
                },
                new FilterPresetDefinition
                {
                    Id = validId,
                    Name = "重复项",
                    Workspace = FilterPresetDefinition.TasksWorkspace
                }
            }
        };

        var preset = Assert.Single(settings.FilterPresets);
        Assert.Equal(validId, preset.Id);
        Assert.Equal("全部", preset.TaskStatusFilter);
        Assert.Equal("最近任务", preset.TaskHistoryScope);
        Assert.Equal("全部时间", preset.TaskHistoryRange);
        Assert.All(typeof(FilterPresetDefinition).GetProperties(BindingFlags.Public | BindingFlags.Instance), property =>
            Assert.Equal(typeof(string), property.PropertyType));
    }

    [Fact]
    public void PresetSettingsRoundTripKeepsOnlyStableScalarFilterState()
    {
        var source = new GameSaveCenterSettings
        {
            FilterPresets = new()
            {
                new FilterPresetDefinition
                {
                    Name = "未归类媒体",
                    Workspace = FilterPresetDefinition.MediaWorkspace,
                    MediaInboxMode = "待归类",
                    MediaFilter = "录像",
                    MediaSearchText = "capture"
                }
            }
        };

        var json = JsonConvert.SerializeObject(source);
        var imported = JsonConvert.DeserializeObject<GameSaveCenterSettings>(json)!;
        var preset = Assert.Single(imported.FilterPresets);

        Assert.Equal("未归类媒体", preset.Name);
        Assert.Equal(FilterPresetDefinition.MediaWorkspace, preset.Workspace);
        Assert.Equal("待归类", preset.MediaInboxMode);
        Assert.Equal("录像", preset.MediaFilter);
        Assert.Equal("capture", preset.MediaSearchText);
        Assert.DoesNotContain("TaskStatusDto", json, StringComparison.Ordinal);
        Assert.DoesNotContain("MediaItemDto", json, StringComparison.Ordinal);
    }

    [Fact]
    public void TaskPresetToolbarInvokesBoundApplyCommandThroughRealButton()
    {
        RunSta(() =>
        {
            var view = new TaskCenterView();
            var binding = new TestPresetBinding();
            binding.TaskFilterPresets.Add(new FilterPresetDefinition
            {
                Name = "失败任务",
                Workspace = FilterPresetDefinition.TasksWorkspace,
                TaskStatusFilter = "失败"
            });
            view.DataContext = binding;

            using var host = new WindowHost(view);
            host.Window.UpdateLayout();

            var combo = (ComboBox)view.FindName("TaskFilterPresetComboBox")!;
            var apply = (Button)view.FindName("TaskFilterPresetApplyButton")!;
            var filters = (Grid)view.FindName("TaskFiltersPanel")!;
            view.ApplyResponsiveLayout(700, 640);
            combo.SelectedIndex = 0;
            host.Window.UpdateLayout();

            Assert.Equal(GridUnitType.Auto, filters.RowDefinitions[1].Height.GridUnitType);
            Assert.Same(binding.TaskFilterPresets[0], binding.SelectedTaskFilterPreset);
            Assert.True(apply.Command!.CanExecute(null));
            // WPF's RaiseEvent does not call ButtonBase.OnClick. Execute the command
            // already bound to the real instantiated button to verify the binding path.
            apply.Command.Execute(null);
            Assert.Equal(1, binding.ApplyCount);
        });
    }

    [Fact]
    public void ProductionTaskPresetSnapshotAppliesFiltersAndFallsBackWhenDynamicOptionsExpire()
    {
        RunSta(() =>
        {
            var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
            var tasks = new BatchObservableCollection<TaskStatusDto>();
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.Tasks), tasks);
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TasksView), CollectionViewSource.GetDefaultView(tasks));
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskStatusFilterOptions), new[] { "全部", "运行中", "等待中", "失败", "已完成" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskHistoryRangeOptions), new[] { "全部时间", "今天", "昨天", "近7天", "近30天" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskGameFilterOptions), new ObservableCollection<string> { "全部", "星界边境" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskTypeFilterOptions), new ObservableCollection<string> { "全部", "备份" });
            var searchRefresh = new DebouncedRefresh(() => { }, TimeSpan.FromHours(1));
            SetField(dashboard, "taskSearchRefresh", searchRefresh);
            SetField(dashboard, "taskHistoryQueryRefresh", new DebouncedRefresh(() => { }, TimeSpan.FromHours(1)));
            SetField(dashboard, "taskPageRequests", new LatestRequestCoordinator());
            SetField(dashboard, "taskHistoryActive", false);
            SetField(dashboard, "isBusy", true);
            SetField(dashboard, "taskNavigationGameName", string.Empty);

            try
            {
                SetField(dashboard, "taskSearchText", "capture");
                SetField(dashboard, "taskStatusFilter", "失败");
                SetField(dashboard, "taskGameFilter", "星界边境");
                SetField(dashboard, "taskTypeFilter", "备份");
                SetField(dashboard, "taskHistoryScope", "最近任务");
                SetField(dashboard, "taskHistoryRange", "全部时间");

                var snapshotMethod = typeof(DashboardViewModel).GetMethod("CreateTaskFilterPreset", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(snapshotMethod);
                var snapshot = Assert.IsType<FilterPresetDefinition>(snapshotMethod!.Invoke(dashboard, new object[] { "失败备份" }));
                Assert.Equal(FilterPresetDefinition.TasksWorkspace, snapshot.Workspace);
                Assert.Equal("capture", snapshot.TaskSearchText);
                Assert.Equal("失败", snapshot.TaskStatusFilter);
                Assert.Equal("星界边境", snapshot.TaskGameFilter);
                Assert.Equal("备份", snapshot.TaskTypeFilter);

                SetField(dashboard, "taskSearchText", string.Empty);
                SetField(dashboard, "taskStatusFilter", "全部");
                SetField(dashboard, "taskGameFilter", "全部");
                SetField(dashboard, "taskTypeFilter", "全部");
                SetField(dashboard, "selectedTaskFilterPreset", snapshot);
                var applyMethod = typeof(DashboardViewModel).GetMethod("ApplyTaskFilterPreset", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(applyMethod);
                applyMethod!.Invoke(dashboard, null);

                Assert.Equal("capture", dashboard.TaskSearchText);
                Assert.Equal("失败", dashboard.TaskStatusFilter);
                Assert.Equal("星界边境", dashboard.TaskGameFilter);
                Assert.Equal("备份", dashboard.TaskTypeFilter);
                Assert.Equal("已应用任务筛选预设“失败备份”", dashboard.StatusMessage);

                var stale = new FilterPresetDefinition
                {
                    Name = "旧选项",
                    Workspace = FilterPresetDefinition.TasksWorkspace,
                    TaskStatusFilter = "已移除状态",
                    TaskGameFilter = "已移除游戏",
                    TaskTypeFilter = "已移除类型"
                };
                SetField(dashboard, "taskSearchText", string.Empty);
                SetField(dashboard, "taskStatusFilter", "全部");
                SetField(dashboard, "taskGameFilter", "全部");
                SetField(dashboard, "taskTypeFilter", "全部");
                SetField(dashboard, "selectedTaskFilterPreset", stale);
                applyMethod.Invoke(dashboard, null);

                Assert.Equal("全部", dashboard.TaskStatusFilter);
                Assert.Equal("全部", dashboard.TaskGameFilter);
                Assert.Equal("全部", dashboard.TaskTypeFilter);
            }
            finally
            {
                searchRefresh.Cancel();
                ((LatestRequestCoordinator)GetField(dashboard, "taskPageRequests")!).Dispose();
                ((DebouncedRefresh)GetField(dashboard, "taskHistoryQueryRefresh")!).Cancel();
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReattachingTaskPageDoesNotReapplyTheSameViewFilterWhileLiveEditsAreUnsaved(bool withNamedView)
    {
        RunSta(() =>
        {
            var preset = new FilterPresetDefinition
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = "预设条件",
                Workspace = FilterPresetDefinition.TasksWorkspace,
                TaskSearchText = "preset-term",
                TaskStatusFilter = "失败"
            };
            var configuration = new ViewConfigurationDefinition
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = "任务工作表",
                WorkspaceKey = "tasks",
                FilterPresetId = preset.Id,
                SortColumnKey = "local-time",
                VisibleColumnKeys = new() { "local-time", "task", "state" }
            };
            var settings = new GameSaveCenterSettings
            {
                TaskSearchTextState = "persisted-term",
                TaskStatusFilterState = "等待中",
                FilterPresets = new() { preset },
                ViewConfigurations = new() { configuration }
            };
            if (withNamedView)
                settings.SetActiveViewConfigurationId("tasks", configuration.Id);

            var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
            SetAutoPropertyBackingField(plugin, nameof(GameSaveCenterPlugin.Settings), settings);
            Assert.Same(settings, plugin.Settings);
            var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
            SetField(dashboard, "plugin", plugin);
            var tasks = new BatchObservableCollection<TaskStatusDto>();
            // Mirror the production VM's initialized empty collections. Restoring even
            // the default game filter checks Games.Any; no game or Worker is needed.
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.Games), new BatchObservableCollection<GameStatusDto>());
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.Tasks), tasks);
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.SelectedTaskTimeline), new BatchObservableCollection<TaskTimelineEntryDto>());
            SetField(dashboard, "taskSummary", new TaskSummaryDto());
            SetField(dashboard, "snapshot", new DashboardSnapshotDto());
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TasksView), CollectionViewSource.GetDefaultView(tasks));
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskStatusFilterOptions), new[] { "全部", "运行中", "等待中", "失败", "已完成" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskHistoryScopeOptions), new[] { "最近任务", "全部历史" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskHistoryRangeOptions), new[] { "全部时间", "今天", "昨天", "近7天", "近30天" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskGameFilterOptions), new ObservableCollection<string> { "全部" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskTypeFilterOptions), new ObservableCollection<string> { "全部" });
            SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskFilterPresets), new ObservableCollection<FilterPresetDefinition> { preset });
            SetField(dashboard, "taskHistoryScope", "最近任务");
            SetField(dashboard, "taskHistoryRange", "全部时间");
            SetField(dashboard, "taskGameFilter", "全部");
            SetField(dashboard, "taskTypeFilter", "全部");
            SetField(dashboard, "persistTaskFilterState", true);
            SetField(dashboard, "isBusy", true); // no Worker slot in this controlled test
            SetField(dashboard, "commandRefreshScheduled", true);

            var searchRefresh = new DebouncedRefresh(() => { }, TimeSpan.FromHours(1));
            var queryRefresh = new DebouncedRefresh(() => { }, TimeSpan.FromHours(1));
            using var requests = new LatestRequestCoordinator();
            SetField(dashboard, "taskSearchRefresh", searchRefresh);
            SetField(dashboard, "taskHistoryQueryRefresh", queryRefresh);
            SetField(dashboard, "taskPageRequests", requests);
            // No persistence timer is injected: the settings snapshot deliberately stays
            // older than the live model during reattachment without racing a wall clock.
            var page = new TaskCenterView { DataContext = dashboard };
            try
            {
                // Raise the actual WPF lifecycle handlers used by the same cached page
                // in the workspace shell rather than creating a second view model.
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.Equal(withNamedView ? "preset-term" : "persisted-term", dashboard.TaskSearchText);
                Assert.Equal(withNamedView ? "失败" : "等待中", dashboard.TaskStatusFilter);
                Assert.Equal(withNamedView ? configuration.Id : string.Empty, settings.GetActiveViewConfigurationId("tasks"));

                var resets = 0;
                dashboard.TasksView.CollectionChanged += (_, change) =>
                {
                    if (change.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset) resets++;
                };
                SetField(dashboard, "pendingTaskDynamicFilterRestore", true);
                typeof(DashboardViewModel).GetMethod("RebuildTaskFilters", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(dashboard, null);
                Assert.Equal(1, resets);
                dashboard.TaskGameFilter = "星界边境";
                Assert.Equal(2, resets);
                dashboard.TaskGameFilter = "全部";

                dashboard.TaskSearchText = "live-unsaved-task";
                dashboard.TaskStatusFilter = "已完成";
                dashboard.TaskHistoryScope = "全部历史";
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

                Assert.Equal("live-unsaved-task", dashboard.TaskSearchText);
                Assert.Equal("已完成", dashboard.TaskStatusFilter);
                Assert.Equal("全部历史", dashboard.TaskHistoryScope);
                Assert.Equal("persisted-term", settings.TaskSearchTextState);
                Assert.Equal("等待中", settings.TaskStatusFilterState);
                Assert.Equal(withNamedView ? configuration.Id : string.Empty, settings.GetActiveViewConfigurationId("tasks"));

                // Verify the real ComboBox.SelectionChanged path, replacing only the
                // disk-write sink because this fixture has no Playnite settings store.
                var selector = Assert.IsType<ComboBox>(page.FindName("TaskViewConfigurationComboBox"));
                var controller = Assert.IsType<DataGridViewConfigurationController>(GetField(page, "viewConfigurationController"));
                var persistCalls = 0;
                SetField(controller, "persist", new Action(() => { persistCalls++; }));
                Assert.Equal(withNamedView ? 1 : 0, selector.SelectedIndex);
                selector.SelectedIndex = withNamedView ? 0 : 1;
                // Explicit view changes still apply the named preset or persisted defaults.
                Assert.Equal(withNamedView ? "persisted-term" : "preset-term", dashboard.TaskSearchText);
                Assert.Equal(withNamedView ? "等待中" : "失败", dashboard.TaskStatusFilter);
                Assert.Equal(withNamedView ? string.Empty : configuration.Id, settings.GetActiveViewConfigurationId("tasks"));
                Assert.Equal(1, persistCalls);
            }
            finally
            {
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                searchRefresh.Cancel();
                queryRefresh.Cancel();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
    }

    [Fact]
    public async Task CancellingPresetRenameOrDeleteLeavesSelectionAndStoredPresetUntouched()
    {
        await AssertCancelledPresetMutationIsUnchanged("RenameTaskFilterPresetAsync", "重命名筛选预设", "重命名", false, "新名称");
        await AssertCancelledPresetMutationIsUnchanged("DeleteTaskFilterPresetAsync", "删除筛选预设", "删除", true, "原名称");
    }

    [Fact]
    public void PresetBindingsAndApplicationRemainConnected()
    {
        var root = TestRepositoryContext.Root;
        var implementation = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.FilterPresets.cs"));
        var taskXaml = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        var mediaXaml = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));

        Assert.Contains("TaskFilterPresetApplyButton", taskXaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding DeleteTaskFilterPresetCommand}\"", taskXaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding ApplyMediaFilterPresetCommand}\"", mediaXaml, StringComparison.Ordinal);
        Assert.Contains("MediaInboxMode = preset.MediaInboxMode", implementation, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Task")]
    [InlineData("Media")]
    public async Task SavingNeverTruncatesSearchBeforeOverwrite(string workspace)
    {
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var original = new FilterPresetDefinition { Name = "常用" };
        var items = new ObservableCollection<FilterPresetDefinition> { original };
        SetAutoPropertyBackingField(dashboard, workspace + "FilterPresets", items);
        var prefix = workspace.ToLowerInvariant();
        SetField(dashboard, prefix + "FilterPresetNameDraft", original.Name);
        var search = new string('甲', 200);
        SetField(dashboard, prefix + "SearchText", search + "乙");
        var confirmations = 0;
        dashboard.FilterPresetConfirmationOverrideForAudit = (_, _, _, _, _) =>
        {
            confirmations++;
            return Task.FromResult(false);
        };
        var save = typeof(DashboardViewModel).GetMethod("Save" + workspace + "FilterPresetAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)save.Invoke(dashboard, null)!;
        Assert.Contains("200", dashboard.StatusMessage);
        Assert.Equal(search + "乙", GetField(dashboard, prefix + "SearchText"));
        Assert.Equal(0, confirmations);
        SetField(dashboard, prefix + "SearchText", " " + search + " ");
        if (workspace == "Task")
        {
            SetField(dashboard, "taskGameFilter", new string('游', 129));
            await (Task)save.Invoke(dashboard, null)!;
            Assert.Contains("128", dashboard.StatusMessage);
            Assert.Equal(0, confirmations);
            SetField(dashboard, "taskGameFilter", new string('游', 128));
        }
        await (Task)save.Invoke(dashboard, null)!;
        Assert.Equal(1, confirmations);
        Assert.Same(original, Assert.Single(items));
    }

    [Theory]
    [InlineData("Task")]
    [InlineData("Media")]
    public async Task SharedLimitRejectsOnlyNewPresetsAndKeepsBothLists(string workspace)
    {
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var tasks = new ObservableCollection<FilterPresetDefinition>();
        var media = new ObservableCollection<FilterPresetDefinition>();
        SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskFilterPresets), tasks);
        SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.MediaFilterPresets), media);
        for (var i = 0; i < 32; i++)
        {
            var list = i < 12 ? tasks : media;
            list.Add(new FilterPresetDefinition
            {
                Name = $"预设{i}",
                Workspace = i < 12 ? FilterPresetDefinition.TasksWorkspace : FilterPresetDefinition.MediaWorkspace
            });
        }
        var before = tasks.Concat(media).ToArray();
        var draft = workspace.ToLowerInvariant() + "FilterPresetNameDraft";
        var save = typeof(DashboardViewModel).GetMethod("Save" + workspace + "FilterPresetAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var confirmations = 0;
        dashboard.FilterPresetConfirmationOverrideForAudit = (_, _, _, _, _) =>
        {
            confirmations++;
            return Task.FromResult(false);
        };
        SetField(dashboard, draft, "新筛选");
        await (Task)save.Invoke(dashboard, null)!;
        Assert.Contains("合计最多保存 32 个", dashboard.StatusMessage);
        Assert.Equal("新筛选", GetField(dashboard, draft));
        Assert.Equal(0, confirmations);
        Assert.Equal(before, tasks.Concat(media));

        SetField(dashboard, draft, workspace == "Task" ? tasks.First().Name : media.Last().Name);
        await (Task)save.Invoke(dashboard, null)!;
        Assert.Equal(1, confirmations);
        Assert.Equal(before, tasks.Concat(media));
    }

    [Theory]
    [InlineData("Task")]
    [InlineData("Media")]
    public async Task LongPresetNamesNeverOverwriteTheMatchingPrefix(string workspace)
    {
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var original = new FilterPresetDefinition { Name = new string('甲', 48) };
        var items = new ObservableCollection<FilterPresetDefinition> { original };
        SetAutoPropertyBackingField(dashboard, workspace + "FilterPresets", items);
        SetField(dashboard, "selected" + workspace + "FilterPreset", original);
        var draft = workspace.ToLowerInvariant() + "FilterPresetNameDraft";
        var longName = original.Name + "乙";
        SetField(dashboard, draft, longName);
        var confirmations = 0;
        dashboard.FilterPresetConfirmationOverrideForAudit = (_, _, _, _, _) =>
        {
            confirmations++;
            SetField(dashboard, draft, "新输入");
            return Task.FromResult(true);
        };
        Task Invoke(string action) => (Task)typeof(DashboardViewModel)
            .GetMethod(action + workspace + "FilterPresetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dashboard, null)!;
        await Invoke("Save");
        Assert.Contains("最多 48", dashboard.StatusMessage);
        await Invoke("Rename");
        Assert.Contains("最多 48", dashboard.StatusMessage);
        Assert.Equal(longName, GetField(dashboard, draft));
        Assert.Equal(0, confirmations);

        SetField(dashboard, draft, original.Name);
        await Invoke("Save");
        Assert.Equal(1, confirmations);
        Assert.Contains("未覆盖", dashboard.StatusMessage);
        Assert.Equal("新输入", GetField(dashboard, draft));
        Assert.Same(original, Assert.Single(items));
    }

    [Theory]
    [InlineData("Task", "Delete")]
    [InlineData("Task", "Rename")]
    [InlineData("Media", "Delete")]
    [InlineData("Media", "Rename")]
    public async Task ChangingPresetWhileConfirmingKeepsTheNewSelection(string workspace, string action)
    {
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var original = new FilterPresetDefinition { Name = "原预设" };
        var other = new FilterPresetDefinition { Name = "另一预设" };
        var items = new ObservableCollection<FilterPresetDefinition> { original, other };
        SetAutoPropertyBackingField(dashboard, workspace + "FilterPresets", items);
        var selection = "selected" + workspace + "FilterPreset";
        SetField(dashboard, selection, original);
        SetField(dashboard, workspace.ToLowerInvariant() + "FilterPresetNameDraft", "新名称");
        var confirmation = new TaskCompletionSource<bool>();
        var prompt = string.Empty;
        dashboard.FilterPresetConfirmationOverrideForAudit = (_, message, _, _, _) =>
        {
            prompt = message;
            return confirmation.Task;
        };
        var mutation = typeof(DashboardViewModel).GetMethod(action + workspace + "FilterPresetAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (Task)mutation!.Invoke(dashboard, null)!;
        Assert.False(pending.IsCompleted);
        Assert.Equal(workspace == "Task" && action == "Delete", prompt.Contains("默认视图的筛选条件"));
        SetField(dashboard, selection, other);
        confirmation.SetResult(true);
        await pending;
        Assert.Same(other, GetField(dashboard, selection));
        Assert.Equal(2, items.Count);
        Assert.Same(original, items[0]);
        Assert.Contains(action == "Delete" ? "未删除" : "未重命名", dashboard.StatusMessage);
    }

    private static async Task AssertCancelledPresetMutationIsUnchanged(string methodName, string expectedTitle, string expectedConfirmText, bool expectedDangerous, string draft)
    {
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var selected = new FilterPresetDefinition
        {
            Name = "原名称",
            Workspace = FilterPresetDefinition.TasksWorkspace,
            TaskStatusFilter = "失败"
        };
        var other = new FilterPresetDefinition
        {
            Name = "另一个预设",
            Workspace = FilterPresetDefinition.TasksWorkspace
        };
        var presets = new ObservableCollection<FilterPresetDefinition> { selected, other };
        SetAutoPropertyBackingField(dashboard, nameof(DashboardViewModel.TaskFilterPresets), presets);
        SetField(dashboard, "selectedTaskFilterPreset", selected);
        SetField(dashboard, "taskFilterPresetNameDraft", draft);

        var confirmationCalled = false;
        dashboard.FilterPresetConfirmationOverrideForAudit = (title, message, confirmText, cancelText, isDangerous) =>
        {
            confirmationCalled = true;
            Assert.Equal(expectedTitle, title);
            Assert.Contains("原名称", message, StringComparison.Ordinal);
            Assert.Equal(expectedConfirmText, confirmText);
            Assert.Equal("取消", cancelText);
            Assert.Equal(expectedDangerous, isDangerous);
            return Task.FromResult(false);
        };

        var mutation = typeof(DashboardViewModel).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(mutation);
        var pending = (Task?)mutation!.Invoke(dashboard, null);
        Assert.NotNull(pending);
        await pending!;

        Assert.True(confirmationCalled);
        Assert.Equal(2, presets.Count);
        Assert.Same(selected, presets[0]);
        Assert.Same(other, presets[1]);
        Assert.Equal("原名称", selected.Name);
        Assert.Same(selected, dashboard.SelectedTaskFilterPreset);
        Assert.Equal(draft, dashboard.TaskFilterPresetNameDraft);
    }

    private static void SetAutoPropertyBackingField(object target, string propertyName, object value)
        => SetField(target, $"<{propertyName}>k__BackingField", value);

    private static void SetField(object target, string fieldName, object value)
        => FindFixtureField(target, fieldName).SetValue(target, value);

    private static object? GetField(object target, string fieldName)
        => FindFixtureField(target, fieldName).GetValue(target);

    private static FieldInfo FindFixtureField(object target, string fieldName)
    {
        var owner = target.GetType();
        var field = owner.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.True(field != null, $"Missing fixture field {owner.FullName}.{fieldName}.");
        return field!;
    }

    private sealed class TestPresetBinding
    {
        public ObservableCollection<FilterPresetDefinition> TaskFilterPresets { get; } = new();
        public FilterPresetDefinition? SelectedTaskFilterPreset { get; set; }
        public int ApplyCount { get; private set; }
        public ICommand ApplyTaskFilterPresetCommand { get; }

        public TestPresetBinding()
        {
            ApplyTaskFilterPresetCommand = new RelayCommand(_ => ApplyCount++);
        }
    }

    private sealed class WindowHost : IDisposable
    {
        public WindowHost(FrameworkElement content)
        {
            Window = new Window
            {
                Content = content,
                Width = 1000,
                Height = 720,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Opacity = 0.01
            };
            Window.Show();
            Window.UpdateLayout();
        }

        public Window Window { get; }

        public void Dispose()
        {
            Window.Close();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }
}
