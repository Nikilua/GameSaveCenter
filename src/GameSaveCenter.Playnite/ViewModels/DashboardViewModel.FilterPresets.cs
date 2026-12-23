using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using GameSaveCenter.Playnite.Settings;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private FilterPresetDefinition? selectedTaskFilterPreset;
        private FilterPresetDefinition? selectedMediaFilterPreset;
        private string taskFilterPresetNameDraft = string.Empty;
        private string mediaFilterPresetNameDraft = string.Empty;
        private bool persistTaskFilterState = true;
        private string defaultTaskFilterPresetIdForView = string.Empty;

        /// <summary>Lets isolated interaction tests answer preset confirmations without opening host UI.</summary>
        internal Func<string, string, string, string, bool, Task<bool>>? FilterPresetConfirmationOverrideForAudit { get; set; }
        internal Func<string, string, string, string, bool, Task<bool>>? ViewConfigurationConfirmationOverrideForAudit { get; set; }

        public ObservableCollection<FilterPresetDefinition> TaskFilterPresets { get; } = new ObservableCollection<FilterPresetDefinition>();
        public ObservableCollection<FilterPresetDefinition> MediaFilterPresets { get; } = new ObservableCollection<FilterPresetDefinition>();

        public FilterPresetDefinition? SelectedTaskFilterPreset
        {
            get => selectedTaskFilterPreset;
            set
            {
                SetValue(ref selectedTaskFilterPreset, value);
                if (value != null)
                    TaskFilterPresetNameDraft = value.Name;
                RaiseCommandStates();
            }
        }

        public FilterPresetDefinition? SelectedMediaFilterPreset
        {
            get => selectedMediaFilterPreset;
            set
            {
                SetValue(ref selectedMediaFilterPreset, value);
                if (value != null)
                    MediaFilterPresetNameDraft = value.Name;
                RaiseCommandStates();
            }
        }

        public string TaskFilterPresetNameDraft
        {
            get => taskFilterPresetNameDraft;
            set
            {
                SetValue(ref taskFilterPresetNameDraft, value ?? string.Empty);
                RaiseCommandStates();
            }
        }

        public string MediaFilterPresetNameDraft
        {
            get => mediaFilterPresetNameDraft;
            set
            {
                SetValue(ref mediaFilterPresetNameDraft, value ?? string.Empty);
                RaiseCommandStates();
            }
        }

        internal void InitializeFilterPresets()
        {
            TaskFilterPresets.Clear();
            MediaFilterPresets.Clear();
            foreach (var preset in plugin.Settings.FilterPresets ?? new List<FilterPresetDefinition>())
            {
                var normalized = FilterPresetDefinition.Normalize(preset);
                if (normalized == null) continue;
                if (normalized.Workspace == FilterPresetDefinition.TasksWorkspace)
                    TaskFilterPresets.Add(normalized);
                else if (normalized.Workspace == FilterPresetDefinition.MediaWorkspace)
                    MediaFilterPresets.Add(normalized);
            }
        }

        private FilterPresetDefinition CreateTaskFilterPreset(string name)
        {
            return new FilterPresetDefinition
            {
                Name = name,
                Workspace = FilterPresetDefinition.TasksWorkspace,
                TaskSearchText = TaskSearchText,
                TaskStatusFilter = TaskStatusFilter,
                TaskGameFilter = TaskGameFilter,
                TaskTypeFilter = TaskTypeFilter,
                TaskHistoryScope = TaskHistoryScope,
                TaskHistoryRange = TaskHistoryRange
            };
        }

        private FilterPresetDefinition CreateMediaFilterPreset(string name)
        {
            return new FilterPresetDefinition
            {
                Name = name,
                Workspace = FilterPresetDefinition.MediaWorkspace,
                MediaSearchText = MediaSearchText,
                MediaFilter = MediaFilter,
                MediaInboxMode = MediaInboxMode
            };
        }

        private void ApplyTaskFilterPreset()
        {
            var preset = SelectedTaskFilterPreset;
            if (preset == null) return;

            TaskSearchText = preset.TaskSearchText;
            TaskStatusFilter = TaskStatusFilterOptions.Contains(preset.TaskStatusFilter) ? preset.TaskStatusFilter : "全部";
            TaskGameFilter = TaskGameFilterOptions.Contains(preset.TaskGameFilter) ? preset.TaskGameFilter : "全部";
            TaskTypeFilter = TaskTypeFilterOptions.Contains(preset.TaskTypeFilter) ? preset.TaskTypeFilter : "全部";
            TaskHistoryScope = preset.TaskHistoryScope;
            TaskHistoryRange = preset.TaskHistoryRange;
            StatusMessage = $"已应用任务筛选预设“{preset.Name}”";
        }

        internal string GetSelectedTaskFilterPresetId()
            => SelectedTaskFilterPreset?.Id ?? string.Empty;

        internal string CaptureTaskFilterStateFingerprint()
            => CreateTaskFilterStateFingerprint(
                TaskSearchText,
                TaskStatusFilter,
                TaskGameFilter,
                TaskTypeFilter,
                TaskHistoryScope,
                TaskHistoryRange);

        internal string GetTaskFilterPresetFingerprint(string presetId)
        {
            var preset = string.IsNullOrWhiteSpace(presetId)
                ? null
                : TaskFilterPresets.FirstOrDefault(item => string.Equals(item.Id, presetId, StringComparison.Ordinal));
            if (preset != null)
            {
                return CreateTaskFilterStateFingerprint(
                    preset.TaskSearchText,
                    preset.TaskStatusFilter,
                    preset.TaskGameFilter,
                    preset.TaskTypeFilter,
                    preset.TaskHistoryScope,
                    preset.TaskHistoryRange);
            }

            var settings = plugin.Settings;
            return CreateTaskFilterStateFingerprint(
                settings.TaskSearchTextState ?? string.Empty,
                TaskStatusFilterOptions.Contains(settings.TaskStatusFilterState) ? settings.TaskStatusFilterState : "全部",
                TaskGameFilterOptions.Contains(settings.TaskGameFilterState) ? settings.TaskGameFilterState : "全部",
                TaskTypeFilterOptions.Contains(settings.TaskTypeFilterState) ? settings.TaskTypeFilterState : "全部",
                TaskHistoryScopeOptions.Contains(settings.TaskHistoryScopeState) ? settings.TaskHistoryScopeState : "最近任务",
                TaskHistoryRangeOptions.Contains(settings.TaskHistoryRangeState) ? settings.TaskHistoryRangeState : "全部时间");
        }

        private static string CreateTaskFilterStateFingerprint(
            string? search,
            string? status,
            string? game,
            string? type,
            string? historyScope,
            string? historyRange)
        {
            var values = new[] { search, status, game, type, historyScope, historyRange };
            return string.Join("|", values.Select(value =>
            {
                var normalized = value ?? string.Empty;
                return $"{normalized.Length}:{normalized}";
            }));
        }

        internal void ApplyTaskFilterPresetById(string presetId)
        {
            if (string.IsNullOrWhiteSpace(presetId))
            {
                RestoreDefaultTaskFiltersForView();
                return;
            }
            var preset = TaskFilterPresets.FirstOrDefault(item => string.Equals(item.Id, presetId, StringComparison.Ordinal));
            if (preset == null)
            {
                RestoreDefaultTaskFiltersForView();
                StatusMessage = "关联的任务筛选预设已不存在，已使用默认视图的筛选条件。可选择其他预设后保存视图。";
                return;
            }
            SelectedTaskFilterPreset = preset;
            ApplyTaskFilterPreset();
        }

        internal void SetTaskViewConfigurationFilterPersistenceEnabled(bool enabled)
        {
            if (persistTaskFilterState == enabled) return;
            if (!enabled)
                defaultTaskFilterPresetIdForView = SelectedTaskFilterPreset?.Id ?? string.Empty;
            persistTaskFilterState = enabled;
            if (enabled)
                uiStateSave?.Schedule();
        }

        private void RestoreDefaultTaskFiltersForView()
        {
            var settings = plugin.Settings;
            TaskSearchText = settings.TaskSearchTextState ?? string.Empty;
            TaskStatusFilter = TaskStatusFilterOptions.Contains(settings.TaskStatusFilterState)
                ? settings.TaskStatusFilterState
                : "全部";
            TaskHistoryScope = TaskHistoryScopeOptions.Contains(settings.TaskHistoryScopeState)
                ? settings.TaskHistoryScopeState
                : "最近任务";
            TaskHistoryRange = TaskHistoryRangeOptions.Contains(settings.TaskHistoryRangeState)
                ? settings.TaskHistoryRangeState
                : "全部时间";
            pendingTaskGameFilter = settings.TaskGameFilterState ?? "全部";
            pendingTaskTypeFilter = settings.TaskTypeFilterState ?? "全部";
            pendingTaskDynamicFilterRestore = true;
            RebuildTaskFilters();
            SelectedTaskFilterPreset = TaskFilterPresets.FirstOrDefault(item =>
                string.Equals(item.Id, defaultTaskFilterPresetIdForView, StringComparison.Ordinal));
            TaskFilterPresetNameDraft = SelectedTaskFilterPreset?.Name ?? string.Empty;
        }

        internal Task<bool> ConfirmViewConfigurationMutationAsync(
            string title,
            string message,
            string confirmText,
            string cancelText,
            bool isDangerous)
        {
            var confirmationOverride = ViewConfigurationConfirmationOverrideForAudit;
            return confirmationOverride != null
                ? confirmationOverride(title, message, confirmText, cancelText, isDangerous)
                : plugin.ConfirmAsync(title, message, confirmText, cancelText, isDangerous);
        }

        internal void ReportViewConfigurationStatus(string message)
            => StatusMessage = message ?? string.Empty;

        private void ApplyMediaFilterPreset()
        {
            var preset = SelectedMediaFilterPreset;
            if (preset == null) return;

            MediaInboxMode = preset.MediaInboxMode;
            MediaSearchText = preset.MediaSearchText;
            MediaFilter = MediaFilterOptions.Contains(preset.MediaFilter) ? preset.MediaFilter : "全部";
            StatusMessage = $"已应用媒体筛选预设“{preset.Name}”";
        }

        private async Task SaveTaskFilterPresetAsync()
        {
            try
            {
                if (!TryReadPresetName(TaskFilterPresetNameDraft, "任务", out var name)) return;
                if (!CanStoreSearchText(TaskSearchText)) return;
                if (TaskGameFilter?.Trim().Length > FilterPresetDefinition.MaximumTaskOptionLength ||
                    TaskTypeFilter?.Trim().Length > FilterPresetDefinition.MaximumTaskOptionLength)
                {
                    StatusMessage = $"游戏或任务类型名称超过 {FilterPresetDefinition.MaximumTaskOptionLength} 个字符，未保存预设。请更换筛选项后重试。";
                    return;
                }

                var snapshot = FilterPresetDefinition.Normalize(CreateTaskFilterPreset(name));
                if (snapshot == null) throw new InvalidOperationException("任务筛选预设内容无效。");
                var existing = TaskFilterPresets.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    if (!await ConfirmFilterPresetMutationAsync("覆盖筛选预设", $"已存在同名任务筛选预设“{name}”。是否覆盖？", "覆盖", "取消").ConfigureAwait(true))
                        return;
                    if (!CanOverwritePreset(TaskFilterPresets, existing, TaskFilterPresetNameDraft, name)) return;
                    snapshot.Id = existing.Id;
                    ReplacePreset(TaskFilterPresets, existing, snapshot);
                }
                else
                {
                    if (!CanAddFilterPreset()) return;
                    TaskFilterPresets.Add(snapshot);
                }

                SelectedTaskFilterPreset = snapshot;
                TaskFilterPresetNameDraft = snapshot.Name;
                PersistFilterPresets();
                ConfirmSuccess($"已保存任务筛选预设“{snapshot.Name}”");
            }
            catch (Exception error)
            {
                ReportDashboardFailure(error, true);
            }
        }

        private async Task SaveMediaFilterPresetAsync()
        {
            try
            {
                if (!TryReadPresetName(MediaFilterPresetNameDraft, "媒体", out var name)) return;
                if (!CanStoreSearchText(MediaSearchText)) return;

                var snapshot = FilterPresetDefinition.Normalize(CreateMediaFilterPreset(name));
                if (snapshot == null) throw new InvalidOperationException("媒体筛选预设内容无效。");
                var existing = MediaFilterPresets.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    if (!await ConfirmFilterPresetMutationAsync("覆盖筛选预设", $"已存在同名媒体筛选预设“{name}”。是否覆盖？", "覆盖", "取消").ConfigureAwait(true))
                        return;
                    if (!CanOverwritePreset(MediaFilterPresets, existing, MediaFilterPresetNameDraft, name)) return;
                    snapshot.Id = existing.Id;
                    ReplacePreset(MediaFilterPresets, existing, snapshot);
                }
                else
                {
                    if (!CanAddFilterPreset()) return;
                    MediaFilterPresets.Add(snapshot);
                }

                SelectedMediaFilterPreset = snapshot;
                MediaFilterPresetNameDraft = snapshot.Name;
                PersistFilterPresets();
                ConfirmSuccess($"已保存媒体筛选预设“{snapshot.Name}”");
            }
            catch (Exception error)
            {
                ReportDashboardFailure(error, true);
            }
        }

        private async Task RenameTaskFilterPresetAsync()
        {
            await RenameFilterPresetAsync(TaskFilterPresets, SelectedTaskFilterPreset, TaskFilterPresetNameDraft, value => SelectedTaskFilterPreset = value, "任务").ConfigureAwait(true);
        }

        private async Task RenameMediaFilterPresetAsync()
        {
            await RenameFilterPresetAsync(MediaFilterPresets, SelectedMediaFilterPreset, MediaFilterPresetNameDraft, value => SelectedMediaFilterPreset = value, "媒体").ConfigureAwait(true);
        }

        private async Task RenameFilterPresetAsync(
            ObservableCollection<FilterPresetDefinition> presets,
            FilterPresetDefinition? selected,
            string draft,
            Action<FilterPresetDefinition> setSelected,
            string workspaceName)
        {
            try
            {
                if (selected == null) return;
                if (!TryReadPresetName(draft, workspaceName, out var name)) return;
                if (string.Equals(name, selected.Name, StringComparison.Ordinal)) return;
                if (presets.Any(x => !ReferenceEquals(x, selected) && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    StatusMessage = $"已有同名{workspaceName}筛选预设，请使用其他名称。";
                    return;
                }
                var originalName = selected.Name;
                if (!await ConfirmFilterPresetMutationAsync("重命名筛选预设", $"是否将“{originalName}”重命名为“{name}”？", "重命名", "取消").ConfigureAwait(true))
                    return;
                var currentDraft = ReferenceEquals(presets, TaskFilterPresets) ? TaskFilterPresetNameDraft : MediaFilterPresetNameDraft;
                if (!IsCurrentPreset(presets, selected, originalName) || currentDraft.Trim() != name)
                {
                    StatusMessage = "所选预设或输入的名称已更改，未重命名。请核对后重试。";
                    return;
                }
                if (presets.Any(x => !ReferenceEquals(x, selected) && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    StatusMessage = $"已有同名{workspaceName}筛选预设，请使用其他名称。";
                    return;
                }

                var renamed = selected.Clone();
                renamed.Name = name;
                ReplacePreset(presets, selected, renamed);
                setSelected(renamed);
                PersistFilterPresets();
                ConfirmSuccess($"已重命名{workspaceName}筛选预设为“{name}”");
            }
            catch (Exception error)
            {
                ReportDashboardFailure(error, true);
            }
        }

        private async Task DeleteTaskFilterPresetAsync()
        {
            await DeleteFilterPresetAsync(TaskFilterPresets, SelectedTaskFilterPreset, value => SelectedTaskFilterPreset = value, "任务").ConfigureAwait(true);
        }

        private async Task DeleteMediaFilterPresetAsync()
        {
            await DeleteFilterPresetAsync(MediaFilterPresets, SelectedMediaFilterPreset, value => SelectedMediaFilterPreset = value, "媒体").ConfigureAwait(true);
        }

        private async Task DeleteFilterPresetAsync(
            ObservableCollection<FilterPresetDefinition> presets,
            FilterPresetDefinition? selected,
            Action<FilterPresetDefinition?> setSelected,
            string workspaceName)
        {
            try
            {
                if (selected == null) return;
                var originalName = selected.Name;
                var impact = ReferenceEquals(presets, TaskFilterPresets)
                    ? "再次打开关联视图时，将使用默认视图的筛选条件。"
                    : string.Empty;
                if (!await ConfirmFilterPresetMutationAsync("删除筛选预设", $"是否删除{workspaceName}筛选预设“{originalName}”？{impact}此操作不可自动恢复。", "删除", "取消", true).ConfigureAwait(true))
                    return;
                if (!IsCurrentPreset(presets, selected, originalName))
                {
                    StatusMessage = "所选筛选预设已更改，未删除。请核对后重试。";
                    return;
                }

                var index = presets.IndexOf(selected);
                presets.Remove(selected);
                setSelected(index >= 0 && index < presets.Count ? presets[index] : null);
                PersistFilterPresets();
                ConfirmSuccess($"已删除{workspaceName}筛选预设“{selected.Name}”");
            }
            catch (Exception error)
            {
                ReportDashboardFailure(error, true);
            }
        }

        private bool IsCurrentPreset(ObservableCollection<FilterPresetDefinition> presets, FilterPresetDefinition selected, string originalName)
            => ReferenceEquals(selected, ReferenceEquals(presets, TaskFilterPresets) ? SelectedTaskFilterPreset : SelectedMediaFilterPreset)
                && presets.Contains(selected) && selected.Name == originalName;

        private bool CanStoreSearchText(string? text)
        {
            if (text == null || text.Trim().Length <= FilterPresetDefinition.MaximumSearchLength) return true;
            StatusMessage = $"筛选预设最多保存 {FilterPresetDefinition.MaximumSearchLength} 个搜索字符。请缩短搜索内容后重试。";
            return false;
        }

        private bool CanAddFilterPreset()
        {
            // Both collections share one settings list. Overflow would drop the last media preset.
            if (TaskFilterPresets.Count + MediaFilterPresets.Count < FilterPresetDefinition.MaximumPresetCount)
                return true;

            StatusMessage = $"任务和媒体合计最多保存 {FilterPresetDefinition.MaximumPresetCount} 个筛选预设。请删除不用的预设，或使用已有名称覆盖。";
            return false;
        }

        private void PersistFilterPresets()
        {
            plugin.Settings.FilterPresets = TaskFilterPresets.Concat(MediaFilterPresets).Select(x => x.Clone()).ToList();
            plugin.SavePluginSettings(plugin.Settings);
        }

        private Task<bool> ConfirmFilterPresetMutationAsync(string title, string message, string confirmText, string cancelText, bool isDangerous = false)
        {
            var confirmationOverride = FilterPresetConfirmationOverrideForAudit;
            return confirmationOverride != null
                ? confirmationOverride(title, message, confirmText, cancelText, isDangerous)
                : plugin.ConfirmAsync(title, message, confirmText, cancelText, isDangerous);
        }

        private static void ReplacePreset(ObservableCollection<FilterPresetDefinition> presets, FilterPresetDefinition oldValue, FilterPresetDefinition newValue)
        {
            var index = presets.IndexOf(oldValue);
            if (index >= 0) presets[index] = newValue;
        }

        private bool CanOverwritePreset(ObservableCollection<FilterPresetDefinition> presets,
            FilterPresetDefinition existing, string draft, string name)
        {
            if (draft.Trim() == name && presets.Contains(existing) &&
                string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            StatusMessage = "预设或输入的名称已更改，未覆盖。请核对后重试。";
            return false;
        }

        private bool TryReadPresetName(string? value, string workspaceName, out string name)
        {
            name = (value ?? string.Empty).Trim();
            if (name.Length > 0 && name.Length <= FilterPresetDefinition.MaximumNameLength) return true;
            StatusMessage = name.Length == 0
                ? $"请输入{workspaceName}筛选预设名称。"
                : $"{workspaceName}筛选预设名称最多 {FilterPresetDefinition.MaximumNameLength} 个字符，请缩短后重试。";
            return false;
        }
    }
}
