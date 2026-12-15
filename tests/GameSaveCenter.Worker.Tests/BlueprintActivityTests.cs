using System.Collections.Generic;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Services;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class BlueprintActivityTests
{
    [Fact]
    public void SuccessfulIgnoreIsAPathDecisionAndNotAWorkerFailure()
    {
        var names = new Dictionary<string, string> { ["A"] = "同名", ["B"] = "同名" };
        var audit = new AuditLogEntryDto
        {
            Category = "Detection", Message = "Rejected save path candidate", DetailJson = "{\"PlayniteId\":\"B\"}"
        };
        var ignored = DashboardService.MapLibraryActivity(audit, names);
        Assert.True(ignored.IsSavePathEvent);
        Assert.Equal("B", ignored.PlayniteId);
        Assert.Equal("Info", ignored.Result);
        Assert.Contains("已忽略", ignored.Summary);
        audit.Message = "识别失败";
        Assert.Equal("Failed", DashboardService.MapLibraryActivity(audit, names).Result);
        audit.Category = "Protection";
        Assert.False(DashboardService.MapLibraryActivity(audit, names).IsSavePathEvent);
    }
}
