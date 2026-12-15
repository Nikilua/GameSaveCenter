using System;
using System.Collections.Generic;
using System.Linq;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Core.Services;

/// <summary>Builds the human-readable confirmation preview for batch protection changes.</summary>
public static class ProtectionRecommendationPreview
{
    public static IReadOnlyList<RecentProtectionItem> Select(IEnumerable<RecentProtectionItem> items)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));

        return items
            .Where(item => item != null && item.IsSelectable && item.IsSelected && !string.IsNullOrWhiteSpace(item.PlayniteId))
            .GroupBy(item => item.PlayniteId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Take(100)
            .ToList();
    }

    public static void RestoreSelection(IEnumerable<RecentProtectionItem> previous, IEnumerable<RecentProtectionItem> current)
    {
        var retained = new HashSet<string>(previous.Where(x => x.IsSelected && x.IsSelectable).Select(x => x.PlayniteId),
            StringComparer.OrdinalIgnoreCase);
        foreach (var item in current)
            item.IsSelected = item.IsSelectable && retained.Contains(item.PlayniteId);
    }

    // Older Workers returned only a count. Never guess which subset changed after a partial result.
    public static bool HasCompleteResult(IReadOnlyCollection<string> selected, ApplyRecommendedProtectionResultDto result)
    {
        if (result == null || result.AppliedIds == null || result.Failures == null
            || result.Count != result.AppliedIds.Count || result.FailedCount != result.Failures.Count
            || result.SkippedCount < 0 || result.Count + result.FailedCount + result.SkippedCount != selected.Count)
            return false;
        var pending = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
        return result.AppliedIds.All(pending.Remove)
            && result.Failures.All(failure => failure != null && pending.Remove(failure.PlayniteId));
    }

    public static string Build(IEnumerable<RecentProtectionItem> items)
    {
        var selected = Select(items);
        if (selected.Count == 0) return "请先选择需要启用自动保护的游戏。";

        var changes = selected.Select(item =>
            $"{(string.IsNullOrWhiteSpace(item.GameName) ? "未命名游戏" : item.GameName)} → 推荐自动保护（游戏中 + 游戏退出后）"
            + (item.NeedsConfiguration ? "，仍需配置规则" : string.Empty));

        return $"将修改 {selected.Count} 个游戏：{Environment.NewLine}{Environment.NewLine}"
            + string.Join(Environment.NewLine, changes)
            + Environment.NewLine + Environment.NewLine
            + "确认后只更新这些游戏的自动保护开关，不会执行备份、恢复或覆盖现有其他策略设置。已有的媒体或上传设置将随策略生效。开启策略不代表已有可恢复版本。";
    }
}
