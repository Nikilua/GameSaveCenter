using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.ViewModels;

/// <summary>Describes verified engine inputs without treating discovery decisions as active rules.</summary>
internal static class SavePathWorkspaceGuidance
{
    internal const string ChooseGame = "先在上方选择游戏，再读取或扫描此游戏的存档目录。";

    public static string Describe(GameStatusDto? game, SaveCandidateCountsDto? candidates, bool hasDrafts)
    {
        if (game == null) return ChooseGame;

        var hasHistory = game.BackupVersionCount > 0 || game.LastBackupUtc.HasValue;
        if (game.ProtectionRule == ProtectionRuleState.Failed)
            return hasHistory ? "当前规则不可用；已有历史版本保留。请检查目录并重新校验。"
                : "当前规则不可用，请检查目录并重新校验。";
        if (game.ProtectionRule == ProtectionRuleState.NoData)
            return "规则已生效，但未找到可备份文件。请检查目录并重新校验。";
        if (game.ProtectionRule == ProtectionRuleState.Ready)
        {
            var current = hasHistory ? "当前规则可备份，已有历史版本。" : "已找到可备份文件，尚无历史版本。";
            if (hasDrafts)
                current += hasHistory
                    ? "另有草稿尚未启用；已有历史不代表草稿目录已备份。请展开自定义规则核对。"
                    : "另有草稿尚未启用，请展开自定义规则核对。";
            if (candidates?.Review > 0 && candidates.Pending > 0)
                return current + $"另有 {candidates.Review} 条待复核、{candidates.Pending} 条待确认候选。";
            if (candidates?.Review > 0)
                return current + $"另有 {candidates.Review} 条待复核候选。";
            if (candidates?.Pending > 0)
                return current + $"另有 {candidates.Pending} 条待确认候选。";
            return current;
        }
        if (hasDrafts)
            return "有尚未启用的草稿。请展开自定义规则，核对并确认。";
        if (candidates?.Review > 0)
            return "有旧决定待复核；请先检查候选依据，再预览规则。";
        if (candidates?.Pending > 0 || game.ProtectionRule == ProtectionRuleState.DiscoveryOnly)
            return "发现可能的存档目录；检查候选依据并预览规则后，才可确认启用。";
        if (game.ProtectionRule == ProtectionRuleState.Unverified || candidates == null)
            return "存档位置尚未核实。可以立即扫描，或校验已配置的规则。";
        return "暂未找到可用存档位置。可以立即扫描或选择一个已知目录。";
    }
}
