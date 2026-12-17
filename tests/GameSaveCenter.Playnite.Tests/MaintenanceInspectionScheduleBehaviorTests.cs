using System;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class MaintenanceInspectionScheduleBehaviorTests
{
    [Theory]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    public void OverviewUsesEffectiveScheduleWithoutChangingTheLastResultOrManualAction(bool enabled, bool hasNextDue, bool running)
    {
        var previous = new DateTime(2020, 1, 21, 2, 0, 0, DateTimeKind.Utc);
        var state = new HealthInspectionStateDto
        {
            Enabled = enabled,
            NextDueUtc = hasNextDue ? previous.AddYears(12) : (DateTime?)null,
            LastSuccessfulUtc = previous,
            LastCompletedUtc = previous,
            LastStartedUtc = running ? previous.AddMinutes(2) : previous.AddMinutes(-2),
            LastStatus = "Ready",
            LastSummary = "保留这轮真实巡检结果。"
        };

        var item = DashboardViewModel.BuildHealthInspectionAction(state);

        var expectedRelative = enabled ? state.NextDueRelativeDisplay : "巡检已停用";
        var expectedFull = enabled ? state.NextDueFullDisplay : "巡检已停用";
        Assert.Equal(expectedRelative, item.NextAttemptDisplay);
        Assert.Equal(expectedFull, item.NextAttemptFullDisplay);
        Assert.EndsWith("下轮计划：" + expectedRelative, item.TimingDisplay);
        Assert.EndsWith("下轮计划：" + expectedFull, item.TimingFullDisplay);
        if (!enabled)
        {
            Assert.EndsWith(state.NextPlanRelativeDisplay, item.TimingDisplay);
            Assert.EndsWith(state.NextPlanFullDisplay, item.TimingFullDisplay);
            Assert.DoesNotContain(state.NextDueFullDisplay, item.TimingFullDisplay);
        }

        Assert.Equal("health-inspection", item.ItemId);
        Assert.Equal(MaintenanceActionKind.HealthInspection, item.ActionKind);
        Assert.Equal(state.LastStatusDisplay, item.StatusDisplay);
        Assert.Equal(state.LastSummary, item.Detail);
        Assert.Equal(state.LastSuccessfulFullDisplay, item.LastVerifiedFullDisplay);
        Assert.Equal(state.LastCompletedFullDisplay, item.LastAttemptFullDisplay);
        Assert.Equal(running ? "查看巡检状态" : "立即巡检", item.ActionText);
        Assert.Contains("不覆盖真实存档", item.ActionToolTip);
    }
}
