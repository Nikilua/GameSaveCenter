using System;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V7MaintenanceInspectionStatusTests
{
    [Theory]
    [InlineData(true, "Failed", "最近验证失败")]
    [InlineData(true, "Running", "最近结果未提供")]
    [InlineData(false, "Running", "巡检中")]
    public void LiveInspectionDoesNotInventOrReplaceAHistoricalOutcome(
        bool hasPreviousCompletion, string workerStatus, string expectedStatus)
    {
        var started = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        var inspection = new HealthInspectionStateDto
        {
            Enabled = false,
            LastStartedUtc = started,
            LastCompletedUtc = hasPreviousCompletion ? started.AddMinutes(-60) : null,
            LastSuccessfulUtc = hasPreviousCompletion ? started.AddHours(-2) : null,
            LastStatus = workerStatus,
            LastSummary = "Worker 原始状态说明。"
        };

        Assert.True(inspection.IsRunning);
        var item = DashboardViewModel.BuildHealthInspectionAction(inspection);

        Assert.Equal(expectedStatus, item.StatusDisplay);
        Assert.Equal("查看巡检状态", item.ActionText);
        Assert.Equal("巡检已停用", item.NextAttemptDisplay);
        Assert.Equal(inspection.LastSummary, item.Detail);
        Assert.Equal(inspection.LastCompletedFullDisplay, item.LastAttemptFullDisplay);
        Assert.Equal(inspection.LastSuccessfulFullDisplay, item.LastVerifiedFullDisplay);
        Assert.False(item.IsRoutineHealthSummaryCompact);
    }
}
