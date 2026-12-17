using System;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class P2HomeSnapshotHeadingTests
{
    [Fact]
    public void HeadingDistinguishesLiveOldAndNeverReceivedSnapshots()
    {
        Assert.Equal("正在读取…", OverviewSnapshotDisplay.LibraryHeading(false, false, default));
        Assert.Equal("尚未取得快照", OverviewSnapshotDisplay.LibraryHeading(false, true, default));
        Assert.Equal("更新时间未知", OverviewSnapshotDisplay.LibraryHeading(true, false, default));
        var utc = DateTime.UtcNow.AddMinutes(-20);
        Assert.StartsWith("更新于 ", OverviewSnapshotDisplay.LibraryHeading(true, false, utc));
        Assert.StartsWith("上次快照 · 更新于 ", OverviewSnapshotDisplay.LibraryHeading(true, true, utc));
    }
}
