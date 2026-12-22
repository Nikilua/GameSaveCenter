using System;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.ViewModels
{
    public enum OverviewTotalsState
    {
        Loading,
        Ready,
        Stale,
        Unavailable
    }

    /// <summary>Formats overview scope and numeric state without turning an unloaded snapshot into zero.</summary>
    public static class OverviewSnapshotDisplay
    {
        // The worker obtains all four index metrics in one SQL snapshot. Do not mix
        // live-looking defaults into a missing cohort, or discard a real cached zero.
        public static OverviewTotalsState TotalsState(bool hasTotals, bool snapshotLoaded, bool stale, bool offline)
        {
            if (hasTotals) return stale || offline ? OverviewTotalsState.Stale : OverviewTotalsState.Ready;
            return snapshotLoaded || stale || offline ? OverviewTotalsState.Unavailable : OverviewTotalsState.Loading;
        }

        // WorkerHealthy defaults to false even when no snapshot has ever arrived.
        // A failed refresh alone does not distinguish an offline Worker from a timeout.
        public static bool HasOfflineEvidence(bool snapshotLoaded, bool workerOffline)
            => snapshotLoaded && workerOffline;

        public static string TotalsUnavailableNotice(bool snapshotLoaded, bool hasOfflineEvidence)
            => !snapshotLoaded
                ? "尚未取得快照，无法显示全库统计。"
                : hasOfflineEvidence
                    ? "后台服务离线，暂无可显示的全库统计。"
                    : "未能读取全库统计。最近游玩、任务和活动仍可单独显示。";

        public static string Count(bool loaded, int value)
            => loaded ? value.ToString() : "—";

        public static string Scope(bool loaded, DateTime generatedUtc)
            => loaded
                ? $"全库 · Playnite 游戏库 · {UpdatedRelative(loaded, generatedUtc)}"
                : "全库 · 尚未加载；数字显示 —，不代表 0";

        public static string CurrentGameScope(bool loaded, DateTime generatedUtc)
            => loaded
                ? $"当前游戏 · 与全库快照同步 · {UpdatedRelative(loaded, generatedUtc)}"
                : "当前游戏 · 尚未加载；数字显示 —，不代表 0";

        public static string Updated(bool loaded, DateTime generatedUtc)
            => UpdatedFull(loaded, generatedUtc);

        public static string UpdatedRelative(bool loaded, DateTime generatedUtc)
            => loaded && generatedUtc != default(DateTime)
                ? $"更新于 {TimeDisplayFormatter.Relative(generatedUtc, DateTime.UtcNow)}"
                : "更新时间未知";

        public static string UpdatedFull(bool loaded, DateTime generatedUtc)
            => loaded && generatedUtc != default(DateTime)
                ? $"更新于 {TimeDisplayFormatter.Full(generatedUtc)}"
                : "更新时间未知";

        public static string LibraryHeading(bool loaded, bool stale, DateTime generatedUtc)
        {
            if (!loaded) return stale ? "尚未取得快照" : "正在读取…";
            var updated = UpdatedRelative(loaded, generatedUtc);
            return stale ? $"上次快照 · {updated}" : updated;
        }

        public static string UpdatedRawUtc(bool loaded, DateTime generatedUtc)
            => loaded && generatedUtc != default(DateTime)
                ? TimeDisplayFormatter.RawUtc(generatedUtc)
                : "未记录 UTC 时间";
    }
}
