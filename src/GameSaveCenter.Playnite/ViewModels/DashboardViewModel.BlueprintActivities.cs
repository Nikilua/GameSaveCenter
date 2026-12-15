using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.ViewModels
{
    // A Backup audit records the tool's *intermediate* output before indexing.
    // Only completed tasks with a durable reference can offer version navigation.
    internal sealed class LibraryActivity
    {
        private readonly TaskStatusDto? task;
        private readonly ActivityEntryDto? detection;
        private readonly DateTime timestamp;

        private LibraryActivity(TaskStatusDto row)
        {
            task = row;
            timestamp = row.FinishedUtc ?? row.CreatedUtc;
            if (row.TaskType == "Backup" && !string.IsNullOrWhiteSpace(row.GameId)
                && (row.State == TaskState.Succeeded || row.BackupResult?.LocalBackupSucceeded == true))
            {
                Version = row.SourceReferences?.FirstOrDefault(source => source != null && source.HasStableIdentity
                    && source.Kind == TaskSourceReferenceKind.BackupVersion
                    && string.Equals(source.PlayniteId, row.GameId, StringComparison.OrdinalIgnoreCase));
            }
        }

        private LibraryActivity(ActivityEntryDto entry)
        {
            detection = entry;
            timestamp = entry.CreatedUtc;
        }

        public static LibraryActivity[] Recent(DashboardSnapshotDto snapshot)
            => snapshot.RecentTasks
                .Where(row => !string.IsNullOrWhiteSpace(row.TaskId) && row.State is TaskState.Succeeded or TaskState.Failed)
                .Select(row => new LibraryActivity(row))
                .Concat(snapshot.RecentActivities.Where(entry => entry.IsSavePathEvent && !string.IsNullOrWhiteSpace(entry.PlayniteId))
                    .Select(entry => new LibraryActivity(entry)))
                .OrderByDescending(row => row.timestamp).Take(2).ToArray();

        public string GameId => task?.GameId ?? detection!.PlayniteId;
        public string GameName => task == null ? detection!.GameName : string.IsNullOrWhiteSpace(task.GameName) ? "全局" : task.GameName;
        public string TaskId => task?.TaskId ?? string.Empty;
        public TaskSourceReferenceDto? Version { get; }
        public string Summary => task == null ? detection!.Summary :
            task.HasPartialSuccess ? task.BackupResult!.StateDisplay :
            string.IsNullOrWhiteSpace(task.FailureSummary) ? task.TaskTypeDisplay : $"{task.TaskTypeDisplay} · {task.FailureSummary}";
        public string Result => task == null ? detection!.Result : task.HasPartialSuccess ? "Warning" : task.State.ToString();
        public string ResultDisplay => task == null ? detection!.ResultDisplay : task.HasPartialSuccess ? "需关注" : task.StateDisplay;
        public string ActionLabel => task == null ? "查看路径" : Version != null ? "查看版本" : task.State == TaskState.Failed ? "查看原因" : "查看任务";
        public string CreatedRelativeDisplay => TimeDisplayFormatter.Relative(timestamp, DateTime.UtcNow);
        public string CreatedFullDisplay => TimeDisplayFormatter.Full(timestamp);
        public string AccessibleName => $"{GameName} · {Summary} · {ResultDisplay} · {ActionLabel}";
    }

    public sealed partial class DashboardViewModel
    {
        private ICommand? openLibraryActivity;
        public ICommand OpenLibraryActivityCommand => openLibraryActivity ??= new RelayCommand(
            value => Run(() => OpenLibraryActivityAsync((LibraryActivity)value!)),
            value => !IsBusy && value is LibraryActivity);

        private async Task OpenLibraryActivityAsync(LibraryActivity activity)
        {
            var originalGame = SelectedGame?.PlayniteId;
            bool Current() => CurrentWorkspace == WorkspaceKind.Overview &&
                string.Equals(originalGame, SelectedGame?.PlayniteId, StringComparison.OrdinalIgnoreCase);

            if (activity.Version == null && activity.TaskId.Length > 0)
            {
                var tasks = await plugin.RequestAsync<TaskPageDto>(MessageTypes.GetTaskPage,
                    new TaskQueryDto { Limit = 1, ExactTaskId = activity.TaskId });
                if (!Current()) return;
                var task = TaskSourceNavigationResolver.ResolveExactTask(activity.TaskId, tasks?.Items);
                if (task == null) { StatusMessage = "此任务已清理或无法读取。"; return; }
                PushNavigationReturnTarget("返回首页", "最近活动");
                FocusExactTask(task.TaskId);
                return;
            }

            var source = activity.Version;
            BackupVersionPageDto? page = null;
            if (source != null)
            {
                page = await ReadExactHistoryVersionAsync(activity.GameId, source.StableId);
                if (!Current()) return;
                if (page.Items.Count != 1 || page.Items[0].BackupId != source.StableId ||
                    !string.Equals(page.Items[0].PlayniteId, activity.GameId, StringComparison.OrdinalIgnoreCase))
                {
                    StatusMessage = "该版本已不可用，未改选其他版本。";
                    return;
                }
                if (BackupHistoryHasActiveFilters && !await plugin.ConfirmAsync("定位存档版本",
                    "清除历史筛选并只显示此次备份吗？不会执行恢复。", "定位版本", "保留筛选")) return;
            }
            if (!Current()) return;
            var game = Games.FirstOrDefault(row => string.Equals(row.PlayniteId, activity.GameId, StringComparison.OrdinalIgnoreCase));
            if (game == null) { StatusMessage = "活动对应的游戏已不在当前库中。"; return; }
            PushNavigationReturnTarget("返回首页", "最近活动");
            SelectedGame = game;
            SaveTabIndex = page == null ? 1 : 0;
            CurrentWorkspace = WorkspaceKind.Saves;
            // This command already owns the busy gate. Do not queue another Run()
            // through RequestWorkspaceLoad: it would be rejected while this read is active.
            await LoadDetailsAsync(expectedGameId: game.PlayniteId);
            if (page != null && CurrentWorkspace == WorkspaceKind.Saves && SaveTabIndex == 0 && IsSelectedGame(game.PlayniteId))
                FocusHistoryVersion(page, "最近活动关联的存档版本");
        }
    }
}
