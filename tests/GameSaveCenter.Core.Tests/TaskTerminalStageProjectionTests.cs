using System;
using GameSaveCenter.Contracts;
using Xunit;

namespace GameSaveCenter.Core.Tests;

public sealed class TaskTerminalStageProjectionTests
{
    private const string MediaReport = "公共媒体扫描完成，自动归类 0 个，待人工归类 3 个";

    [Theory]
    [InlineData(TaskState.Succeeded, "已完成", "任务结果")]
    [InlineData(TaskState.Running, "扫描中", "当前阶段")]
    [InlineData(TaskState.Failed, "扫描中", "最后报告阶段")]
    [InlineData(TaskState.Cancelled, "扫描中", "最后报告阶段")]
    public void SameWorkerMessageAndProgressUseActualTaskState(TaskState state, string expectedStage, string expectedHeading)
    {
        var task = new TaskStatusDto
        {
            TaskType = "MediaInbox",
            State = state,
            StageMessage = MediaReport,
            ProgressPercent = 100
        };

        Assert.Equal(expectedStage, task.StageDisplay);
        Assert.Equal(expectedHeading, task.StageHeadingDisplay);
        Assert.Equal("最后报告：" + MediaReport, task.StageReportDisplay);
        Assert.Equal(MediaReport, task.StageMessage);
        Assert.Equal(TaskStageResolver.Scanning, task.StageKey);
    }

    [Fact]
    public void CompletedLocalBackupDoesNotClaimCloudSuccess()
    {
        var task = new TaskStatusDto
        {
            TaskType = "Backup",
            State = TaskState.Succeeded,
            StageMessage = "正在复制到云端",
            BackupResult = new BackupResultDto { LocalState = "Succeeded", CloudState = "Failed" }
        };

        Assert.Equal("本地已完成", task.StageDisplay);
        Assert.True(task.HasPartialSuccess);
        Assert.True(task.BackupResult!.CanRetryCloudUpload);
        Assert.Equal("最后报告：正在复制到云端", task.StageReportDisplay);
    }

    [Fact]
    public void SuccessfulTaskWithNoWorkerStageDoesNotInventAStageEvent()
    {
        var task = new TaskStatusDto { TaskId = "terminal-empty", State = TaskState.Succeeded };

        Assert.Equal("已完成", task.StageDisplay);
        Assert.True(task.HasKnownStage);
        Assert.Equal(TaskStageResolver.Unknown, task.StageKey);
        Assert.Empty(task.StageReportDisplay);
        var timeline = TaskTimelineBuilder.Build(task);
        Assert.DoesNotContain(timeline, entry => entry.Kind == "Stage");
        Assert.Contains(timeline, entry => entry.Kind == "Finished" && entry.Title == "已完成");
    }

    [Fact]
    public void TimelineRetainsTheLastReportedStageSeparateFromTheOutcome()
    {
        var task = new TaskStatusDto
        {
            TaskId = "terminal-media",
            TaskType = "MediaInbox",
            State = TaskState.Succeeded,
            StageMessage = MediaReport,
            FinishedUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc)
        };

        var timeline = TaskTimelineBuilder.Build(task);
        var stage = Assert.Single(timeline, entry => entry.Kind == "Stage");
        Assert.Equal("扫描中", stage.Title);
        Assert.Equal(MediaReport, stage.Detail);
        Assert.Contains(timeline, entry => entry.Kind == "Finished" && entry.Title == "已完成");
    }
}
