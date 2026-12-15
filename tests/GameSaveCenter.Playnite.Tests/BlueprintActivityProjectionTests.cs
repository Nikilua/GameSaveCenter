using System;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class BlueprintActivityProjectionTests
{
    [Fact]
    public void PreIndexAuditAndWrongGameReferenceCannotOfferAVersion()
    {
        var snapshot = new DashboardSnapshotDto();
        snapshot.RecentActivities.Add(new ActivityEntryDto { Kind = "Backup", Result = "Succeeded", PlayniteId = "A" });
        Assert.Empty(LibraryActivity.Recent(snapshot));

        var task = new TaskStatusDto
        {
            TaskType = "Backup", GameId = "A", TaskId = "task", State = TaskState.Succeeded,
            SourceReferences = { new TaskSourceReferenceDto
                { Kind = TaskSourceReferenceKind.BackupVersion, PlayniteId = "B", StableId = "same" } }
        };
        snapshot.RecentTasks.Add(task);
        Assert.Null(Assert.Single(LibraryActivity.Recent(snapshot)).Version);
        task.SourceReferences.Add(new TaskSourceReferenceDto { Kind = TaskSourceReferenceKind.BackupVersion, PlayniteId = "A", StableId = "same" });
        task.BackupResult = new BackupResultDto { LocalState = "Succeeded", CloudState = "Failed" };
        var row = Assert.Single(LibraryActivity.Recent(snapshot));
        Assert.Equal("A", row.Version?.PlayniteId);
        Assert.Equal("Warning", row.Result);
        Assert.Equal("查看版本", row.ActionLabel);
    }

    [Fact]
    public void PendingTasksDoNotDisplaceRealPathAndFailureDestinations()
    {
        var snapshot = new DashboardSnapshotDto();
        snapshot.RecentTasks.Add(new TaskStatusDto { TaskId = "running", State = TaskState.Running, CreatedUtc = DateTime.UtcNow });
        snapshot.RecentTasks.Add(new TaskStatusDto { TaskId = "failed", State = TaskState.Failed, CreatedUtc = DateTime.UtcNow.AddMinutes(-1) });
        snapshot.RecentActivities.Add(new ActivityEntryDto { IsSavePathEvent = true, PlayniteId = "A", CreatedUtc = DateTime.UtcNow });
        var rows = LibraryActivity.Recent(snapshot);
        Assert.Equal("查看路径", rows[0].ActionLabel);
        Assert.Equal("A", rows[0].GameId);
        Assert.Equal("查看原因", rows[1].ActionLabel);
        Assert.Equal("failed", rows[1].TaskId);
    }
}
