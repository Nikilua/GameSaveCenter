using Xunit;
using static GameSaveCenter.Playnite.HostAuditSeeder.BackupSmokeRestoreConfirmationGate;

namespace GameSaveCenter.Playnite.Tests;

public sealed class BackupSmokeRestoreConfirmationGateTests
{
    private const string Expected = @"D:\isolated\source-a";

    [Theory]
    [InlineData(@"D:\isolated\source-a", Observation.ExactTarget)]
    [InlineData(@"d:/ISOLATED/source-a/", Observation.ExactTarget)]
    [InlineData(@"D:\isolated\source-a-copy", Observation.TargetMismatch)]
    [InlineData("D:\\isolated\\source-a\nD:\\isolated\\source-b", Observation.TargetMismatch)]
    [InlineData(@"D:\isolated\source-b\..\source-a", Observation.TargetMismatch)]
    [InlineData("目标目录未知", Observation.WorkerPreviewUnknown)]
    [InlineData("", Observation.TargetNotBound)]
    [InlineData(null, Observation.TargetNotBound)]
    public void TargetAllowsOnlyTheExactVisibleSyntheticDirectory(string? text, Observation result)
        => Assert.Equal(result, Observe(true, "GameSaveCenter 安全恢复", "开始安全恢复", true, true, text, Expected));

    [Theory]
    [InlineData(false, "GameSaveCenter 安全恢复", "开始安全恢复", true, true, Observation.DialogNotReady)]
    [InlineData(true, "确认", "开始安全恢复", true, true, Observation.WrongDialog)]
    [InlineData(true, "GameSaveCenter 安全恢复", "关闭", true, true, Observation.WrongDialog)]
    [InlineData(true, "GameSaveCenter 安全恢复", "开始安全恢复", false, true, Observation.SelectionChanged)]
    [InlineData(true, "GameSaveCenter 安全恢复", "开始安全恢复", true, false, Observation.TargetControlNotReady)]
    public void ExactTextCannotSatisfyAnUnreadyOrWrongDialog(bool ready, string title, string label,
        bool selectionMatches, bool targetReady, Observation result)
        => Assert.Equal(result, Observe(ready, title, label, selectionMatches, targetReady, Expected, Expected));
}
