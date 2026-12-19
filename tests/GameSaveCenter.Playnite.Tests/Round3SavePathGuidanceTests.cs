using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class Round3SavePathGuidanceTests
{
    [Fact]
    public void ReadyHistoryCannotHideAnUnconfirmedDraft()
    {
        var current = new GameStatusDto { ProtectionRule = ProtectionRuleState.Ready, BackupVersionCount = 1 };
        var guidance = SavePathWorkspaceGuidance.Describe(current, new SaveCandidateCountsDto(), true);
        Assert.Contains("当前规则可备份", guidance);
        Assert.Contains("已有历史版本", guidance);
        Assert.Contains("草稿尚未启用", guidance);
        Assert.Contains("不代表草稿目录已备份", guidance);
    }

    [Fact]
    public void ReadyRuleDoesNotHideTheUnpagedPendingAndReviewCounts()
    {
        var current = new GameStatusDto { ProtectionRule = ProtectionRuleState.Ready };
        var guidance = SavePathWorkspaceGuidance.Describe(current, new SaveCandidateCountsDto
        {
            Pending = 101, Review = 2, Rejected = 5, Accepted = 8
        }, false);
        Assert.Contains("已找到可备份文件", guidance);
        Assert.Contains("101 条待确认", guidance);
        Assert.Contains("2 条待复核", guidance);
        Assert.DoesNotContain("5 条", guidance);
        Assert.DoesNotContain("8 条", guidance);
    }

    [Fact]
    public void FailedRuleDoesNotHideTheExistingHistoryOrTreatItAsCurrentProtection()
    {
        var current = new GameStatusDto { ProtectionRule = ProtectionRuleState.Failed, BackupVersionCount = 2 };
        var guidance = SavePathWorkspaceGuidance.Describe(current, null, false);
        Assert.Contains("当前规则不可用", guidance);
        Assert.Contains("已有历史版本保留", guidance);
        Assert.Contains("重新校验", guidance);
        Assert.DoesNotContain("当前规则可备份", guidance);
    }

    [Fact]
    public void UnknownCandidateSnapshotDoesNotInventZeroResults()
    {
        var current = new GameStatusDto { ProtectionRule = ProtectionRuleState.Ready };
        var guidance = SavePathWorkspaceGuidance.Describe(current, null, false);
        Assert.DoesNotContain("0 条", guidance);
        Assert.DoesNotContain("无候选", guidance);
    }
}
