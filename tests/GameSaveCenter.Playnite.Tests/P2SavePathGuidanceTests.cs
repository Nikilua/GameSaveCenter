using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class P2SavePathGuidanceTests
{
    [Fact]
    public void GuidanceDoesNotTreatMatchedAcceptedOrDraftAsEnabled()
    {
        Assert.Contains("选择游戏", SavePathWorkspaceGuidance.Describe(null, null, false));
        var game = new GameStatusDto { LudusaviMatched = true, ProtectionRule = ProtectionRuleState.Missing };
        var accepted = new SaveCandidateCountsDto { Accepted = 2 };
        Assert.Contains("暂未找到", SavePathWorkspaceGuidance.Describe(game, accepted, false));
        Assert.Contains("尚未启用", SavePathWorkspaceGuidance.Describe(game, accepted, true));
        Assert.Contains("发现可能", SavePathWorkspaceGuidance.Describe(game, new SaveCandidateCountsDto { Pending = 1 }, false));
        Assert.Contains("待复核", SavePathWorkspaceGuidance.Describe(game, new SaveCandidateCountsDto { Review = 1 }, false));
    }

    [Fact]
    public void GuidanceDistinguishesNoFilesFirstBackupAndUnusableRuleWithExistingHistory()
    {
        var game = new GameStatusDto { ProtectionRule = ProtectionRuleState.NoData };
        Assert.Contains("未找到可备份文件", SavePathWorkspaceGuidance.Describe(game, null, false));
        game.ProtectionRule = ProtectionRuleState.Ready;
        Assert.Contains("尚无历史版本", SavePathWorkspaceGuidance.Describe(game, null, false));
        game.BackupVersionCount = 1;
        Assert.Contains("已有历史版本", SavePathWorkspaceGuidance.Describe(game, null, false));
        game.ProtectionRule = ProtectionRuleState.Failed;
        Assert.Contains("历史版本保留", SavePathWorkspaceGuidance.Describe(game, null, false));
    }
}
