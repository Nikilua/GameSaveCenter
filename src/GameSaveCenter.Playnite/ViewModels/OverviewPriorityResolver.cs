using System;
using System.Linq;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.ViewModels
{
    /// <summary>Describes the single highest-priority action presented by the overview hero.</summary>
    public sealed class OverviewPriorityState
    {
        public OverviewPriorityState(string kind, string actionKind, string title, string description, string actionText)
        {
            Kind = kind;
            ActionKind = actionKind;
            Title = title;
            Description = description;
            ActionText = actionText;
        }

        public string Kind { get; }
        public string ActionKind { get; }
        public string Title { get; }
        public string Description { get; }
        public string ActionText { get; }
        public string ActionToolTip => Description;
    }

    /// <summary>
    /// Keeps overview hierarchy deterministic and independent from WPF. The first matching
    /// state owns the hero so the page never presents several competing "next" actions.
    /// </summary>
    public static class OverviewPriorityResolver
    {
        internal static string DescribeEnvironmentCheck(EnvironmentCheckReportDto report, bool pending)
        {
            if (report.CheckedUtc != default(DateTime) && !report.IsReady)
            {
                if (report.Items?.Any(item => item.Key == "ludusavi" && item.State == EnvironmentCheckState.Failed) == true)
                    return "请在设置中搜索“Ludusavi”，核对可执行文件路径，保存后再点“运行检查”。";
                return "展开检查明细，处理未通过的项目后再点“运行检查”。";
            }
            if (!pending) return "可随时重新检查备份工具和目录。检查不会创建游戏备份。";
            if (report.CheckedUtc == default(DateTime))
                return "先检查备份工具和目录。也可以跳过，稍后在维护中心检查。";
            return report.WarningCount > 0
                ? "请先查看检查明细中的提醒，确认后可点“完成设置”。"
                : "检查已通过。展开检查明细，点击“完成设置”即可结束首次设置。";
        }

        public static OverviewPriorityState Resolve(DashboardSnapshotDto snapshot, bool isOnboardingPending)
            => Resolve(snapshot, isOnboardingPending, null);

        internal static OverviewPriorityState Resolve(DashboardSnapshotDto snapshot, bool isOnboardingPending,
            EnvironmentCheckReportDto? check)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            if (!snapshot.WorkerHealthy)
            {
                return new OverviewPriorityState(
                    "Worker",
                    "Maintenance",
                    "后台服务需要处理",
                    "后台服务当前不可用，先打开维护中心检查服务状态。",
                    "打开维护中心");
            }

            if (isOnboardingPending)
            {
                if (check != null && check.CheckedUtc != default(DateTime))
                {
                    if (!check.IsReady)
                        return new OverviewPriorityState("Onboarding", "EnvironmentCheck",
                            $"{check.FailedCount} 项环境检查未通过",
                            "在维护中心查看失败原因，处理后再点“运行检查”。", "查看检查结果");
                    return new OverviewPriorityState("Onboarding", "EnvironmentCheck",
                        "首次设置待确认",
                        check.WarningCount > 0
                            ? $"检查中有 {check.WarningCount} 项提醒。查看后可点“完成设置”。"
                            : "请核对检查结果，再点“完成设置”。测试备份需单独启动。",
                        "继续设置");
                }
                return new OverviewPriorityState(
                    "Onboarding",
                    "EnvironmentCheck",
                    "首次备份前检查环境",
                    "在维护中心检查备份工具和存储目录。检查不会创建游戏备份。",
                    "前往环境检查");
            }

            var cloud = snapshot.CloudTransfers ?? new CloudTransferSummaryDto();
            if (cloud.AttentionCount > 0)
            {
                return new OverviewPriorityState(
                    "Cloud",
                    "CloudQueue",
                    $"{cloud.AttentionCount} 项云端任务需要处理",
                    "云端队列中有失败、认证或待重试记录，打开队列查看具体原因。",
                    "查看云端队列");
            }

            if (snapshot.TaskSummary?.FailedCount > 0)
            {
                return new OverviewPriorityState(
                    "Tasks",
                    "Tasks",
                    $"{snapshot.TaskSummary.FailedCount} 项任务等待处理",
                    "任务中心有失败记录，先打开失败筛选查看原因和可重试动作。",
                    "查看失败任务");
            }

            if (snapshot.ManagedGames <= 0)
            {
                return new OverviewPriorityState(
                    "Empty",
                    "Refresh",
                    "还没有可管理的游戏",
                    "当前快照没有读到可管理的 Playnite 游戏；刷新游戏库后再继续。",
                    "刷新游戏库");
            }

            if (!snapshot.LudusaviAvailable)
            {
                return new OverviewPriorityState(
                    "BackupTool", "EnvironmentCheck", "备份工具暂不可用",
                    "当前无法备份或恢复存档。请在设置中核对 Ludusavi 路径，再运行环境检查。",
                    "前往环境检查");
            }

            var games = snapshot.Games ?? new System.Collections.Generic.List<GameStatusDto>();
            var unmatchedCount = games.Count(game => game != null && !game.LudusaviMatched);
            if (unmatchedCount > 0)
            {
                return new OverviewPriorityState(
                    "Unmatched",
                    "GamePicker",
                    $"{unmatchedCount} 个游戏尚未匹配存档",
                    "先在游戏选框中查看未匹配项；选定游戏后可进入诊断并重试匹配。",
                    "查看未匹配游戏");
            }

            var backupableCount = games.Count(game => game != null
                && game.LudusaviMatched
                && game.BackupVersionCount <= 0
                && !game.LastBackupUtc.HasValue);
            if (backupableCount > 0)
            {
                return new OverviewPriorityState(
                    "Backupable",
                    "GamePicker",
                    $"{backupableCount} 个游戏还没有本地备份",
                    "先筛出可备份游戏并选定目标，再使用现有的立即备份；不会自动写入存档。",
                    "查看可备份游戏");
            }

            if (snapshot.UnassignedMediaCount > 0)
            {
                return new OverviewPriorityState(
                    "Media",
                    "Media",
                    $"{snapshot.UnassignedMediaCount} 项媒体待归类",
                    "待归类媒体不会自动归入游戏，先确认目标游戏后再应用归类。",
                    "打开媒体中心");
            }

            if (snapshot.WarningGames > 0)
            {
                return new OverviewPriorityState(
                    "Attention",
                    "Attention",
                    $"{snapshot.WarningGames} 个游戏需要注意",
                    "打开关注中心查看具体原因和建议处理方式。",
                    "查看关注项");
            }

            return new OverviewPriorityState(
                "Healthy",
                "Refresh",
                "整体状态安全",
                "当前没有更高优先级事项；需要时可以刷新概览获取最新快照。",
                "刷新概览");
        }
    }
}
