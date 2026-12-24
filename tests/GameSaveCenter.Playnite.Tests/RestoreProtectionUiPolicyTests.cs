using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class RestoreProtectionUiPolicyTests
{
    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    public void UndoRequiresGenuineProtectionForTheSelectedGame(
        bool locked, bool created, bool reused, bool expected)
    {
        var row = Version("Game-A", "version-2");
        row.IsLocked = locked;
        row.IsPreRestore = created;
        row.IsReusedRestoreProtection = reused;

        Assert.Equal(expected, RestoreProtectionUiPolicy.HasUndoCandidate("game-a", new[] { row }));
        Assert.False(RestoreProtectionUiPolicy.HasUndoCandidate("Game-B", new[] { row }));
        Assert.False(RestoreProtectionUiPolicy.HasUndoCandidate(null, new[] { row }));
        row.BackupId = " ";
        Assert.False(RestoreProtectionUiPolicy.HasUndoCandidate("Game-A", new[] { row }));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TaskProtectionLinkFollowsExactlyTheReportGameAndVersion(bool created, bool reused)
    {
        var report = new RestoreReportDto
        {
            PlayniteId = "Game-A",
            PreRestoreBackupId = "version-2",
            PreRestoreCreated = created,
            PreRestoreReused = reused,
        };

        Assert.True(RestoreProtectionUiPolicy.HasReportTarget(report));
        Assert.True(RestoreProtectionUiPolicy.IsExactReportTarget(report, Page(Version("game-a", "version-2"))));
        Assert.False(RestoreProtectionUiPolicy.IsExactReportTarget(report, Page(Version("Game-B", "version-2"))));
        Assert.False(RestoreProtectionUiPolicy.IsExactReportTarget(report, Page(Version("Game-A", "older-version"))));
        Assert.False(RestoreProtectionUiPolicy.IsExactReportTarget(report, Page()));
        Assert.False(RestoreProtectionUiPolicy.IsExactReportTarget(report,
            Page(Version("Game-A", "version-2"), Version("Game-B", "version-2"))));

        report.PreRestoreBackupId = " ";
        Assert.False(RestoreProtectionUiPolicy.HasReportTarget(report));
        report.PreRestoreBackupId = "version-2";
        report.PlayniteId = " ";
        Assert.False(RestoreProtectionUiPolicy.HasReportTarget(report));
        report.PlayniteId = "Game-A";
        report.PreRestoreCreated = false;
        report.PreRestoreReused = false;
        Assert.False(RestoreProtectionUiPolicy.HasReportTarget(report));
    }

    [Fact]
    public void SnapshotRefreshReplacesAnUnchangedIdentityWhenTheReuseMarkerChanges()
    {
        var previousVersion = Version("Game-A", "version-2");
        var refreshedVersion = Version("Game-A", "version-2");
        Assert.True(SnapshotComparers.Backup(previousVersion, refreshedVersion));
        refreshedVersion.IsReusedRestoreProtection = true;
        Assert.False(SnapshotComparers.Backup(previousVersion, refreshedVersion));

        var previousTask = Task();
        var refreshedTask = Task();
        Assert.True(SnapshotComparers.Task(previousTask, refreshedTask));
        refreshedTask.RestoreReport!.PreRestoreReused = true;
        Assert.False(SnapshotComparers.Task(previousTask, refreshedTask));
    }

    private static BackupVersionDto Version(string game, string id) => new()
    {
        PlayniteId = game,
        BackupId = id,
        LudusaviName = "同名游戏",
        IsLocked = true,
    };

    private static BackupVersionPageDto Page(params BackupVersionDto[] rows) => new()
    {
        Items = new System.Collections.Generic.List<BackupVersionDto>(rows),
        TotalCount = rows.Length,
    };

    private static TaskStatusDto Task() => new()
    {
        TaskId = "restore-task",
        RestoreReport = new RestoreReportDto { PlayniteId = "Game-A", PreRestoreBackupId = "version-2" },
    };
}
