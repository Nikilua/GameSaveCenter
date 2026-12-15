using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Services;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class BackupResultLayerTests
{
    [Theory]
    [InlineData("""{"games":{}}""", true)]
    [InlineData("""{"games":{},"errors":{"someGamesFailed":true}}""", false)]
    [InlineData("""{"games":{"B":{}}}""", false)]
    [InlineData("{}", false)]
    public void SuccessfulFirstInventoryRequiresExplicitEmptyGames(string raw, bool expected)
    {
        using var document = System.Text.Json.JsonDocument.Parse(raw);
        var result = LudusaviCommandResult.SuccessResult(document.RootElement, "", 0);
        Assert.Equal(expected, BackupOrchestrator.IsMissingTitle(result, "A"));
    }

    [Theory]
    [InlineData("""{"errors":{"unknownGames":["A"]},"games":{}}""", 1, true)]
    [InlineData("""{"errors":{"unknownGames":["A"]},"games":{}}""", 2, false)]
    [InlineData("""{"errors":{"unknownGames":["B"]},"games":{}}""", 1, false)]
    [InlineData("""{"errors":{"unknownGames":["A","B"]},"games":{}}""", 1, false)]
    [InlineData("""{"errors":{"unknownGames":["A"],"someGamesFailed":true},"games":{}}""", 1, false)]
    [InlineData("""{"errors":{"unknownGames":["A"]},"games":{"B":{}}}""", 1, false)]
    [InlineData("invalid", 1, false)]
    public void FailedInventoryIsNotAnEmptyHistoryUnlessOnlyTheRequestedGameIsUnknown(string raw, int exit, bool expected)
    {
        var result = LudusaviCommandResult.Failure("LUDUSAVI_EXIT", "test", exit, raw);
        Assert.Equal(expected, BackupOrchestrator.IsMissingTitle(result, "A"));
    }

    [Theory]
    [InlineData("New", "new", true)]
    [InlineData("Different", "new,old", true)]
    [InlineData("Different", "new", true)] // the provider pruned an older backup
    [InlineData("Different", "old", false)]
    [InlineData("New", "old", false)]
    [InlineData("Different", "old,new", false)]
    [InlineData("Different", "new,another,old", false)]
    [InlineData("Same", "old", false)]
    [InlineData("Unknown", "new", false)]
    public void ScanCanDescribeOnlyOneNewLatestArchive(string change, string ids, bool expected)
    {
        var rows = ids.Split(',').Select(id => new BackupVersionDto { BackupId = id }).ToArray();
        Assert.Equal(expected, BackupOrchestrator.IsConfirmedSnapshotTarget(change, BackupStorageFormat.Zip,
            new HashSet<string> { "old" }, rows));
    }

    [Theory]
    [InlineData(BackupStorageFormat.Simple, ".", false, true)]
    [InlineData(BackupStorageFormat.Simple, ".", true, false)]
    [InlineData(BackupStorageFormat.Simple, "old", false, false)]
    [InlineData(BackupStorageFormat.Zip, ".", false, false)]
    public void OnlyTheUnlockedSimpleCurrentCopyMayReuseAnId(BackupStorageFormat format, string id, bool locked, bool expected)
    {
        var row = new BackupVersionDto { BackupId = id, IsLocked = locked };
        Assert.Equal(expected, BackupOrchestrator.IsConfirmedSnapshotTarget("Different", format,
            new HashSet<string> { id }, new[] { row }));
    }

    [Theory]
    [InlineData("RetryScheduled", true, true, false, "云端上传排队")]
    [InlineData("Failed", true, true, false, "云端镜像失败")]
    [InlineData("AuthenticationRequired", true, true, false, "云端认证需处理")]
    [InlineData("Transferring", true, false, false, "云端传输中")]
    [InlineData("Uploaded", false, false, true, "待远端校验")]
    [InlineData("RemoteVerified", false, false, false, "远端已校验")]
    [InlineData("Disabled", false, false, false, "本地备份已成功")]
    public void LocalSuccessAndCloudStateRemainSeparatelyActionable(
        string cloudState,
        bool expectedPartialSuccess,
        bool expectedRetry,
        bool expectedVerify,
        string expectedDisplay)
    {
        var result = new BackupResultDto
        {
            LocalState = "Succeeded",
            CloudState = cloudState
        };

        Assert.True(result.LocalBackupSucceeded);
        Assert.Equal(expectedPartialSuccess, result.IsPartialSuccess);
        Assert.Equal(expectedRetry, result.CanRetryCloudUpload);
        Assert.Equal(expectedVerify, result.CanVerifyRemote);
        Assert.Contains(expectedDisplay, result.StateDisplay);

        if (expectedRetry)
            Assert.Contains("不会重新创建本地备份", result.RemediationDisplay);
        else
            Assert.DoesNotContain("重试云端上传", result.RemediationDisplay);
    }

    [Fact]
    public void FailedLocalBackupDoesNotExposeCloudRemediationAsSuccess()
    {
        var result = new BackupResultDto
        {
            LocalState = "Failed",
            CloudState = "RetryScheduled"
        };

        Assert.True(result.HasResult);
        Assert.False(result.LocalBackupSucceeded);
        Assert.False(result.IsPartialSuccess);
        Assert.False(result.CanRetryCloudUpload);
        Assert.Equal("本地备份未完成", result.StateDisplay);
    }
}
