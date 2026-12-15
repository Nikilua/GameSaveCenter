using System.Collections.Generic;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class BackupHistoryRefreshTrackerTests
{
    [Fact]
    public void PendingRefreshSurvivesBusyFailureAndNewerArrival()
    {
        var tracker = new BackupHistoryRefreshTracker();
        tracker.Request("game-a");
        var first = tracker.Capture("GAME-A");
        Assert.True(first > 0);
        Assert.Equal(0, tracker.Capture("game-b"));

        // A busy or failed load never completes the captured revision.
        Assert.Equal(first, tracker.Capture("game-a"));
        tracker.Request("game-a");
        var second = tracker.Capture("game-a");
        tracker.Request("game-b");
        tracker.Complete("game-a", first);
        Assert.Equal(second, tracker.Capture("game-a"));
        tracker.Complete("GAME-A", second);
        Assert.Equal(0, tracker.Capture("game-a"));
        Assert.True(tracker.Capture("game-b") > 0);
    }

    [Fact]
    public void FeedCursorDoesNotSkipEventsBeyondThePageLimit()
    {
        var feed = new TaskChangeFeedDto
        {
            LatestSequence = 250,
            Changes = new List<TaskChangeEventDto> { new() { Sequence = 99 }, new() { Sequence = 100 } }
        };
        Assert.Equal(100, BackupHistoryRefreshTracker.NextTaskSequence(feed));
        feed.ResetRequired = true;
        Assert.Equal(250, BackupHistoryRefreshTracker.NextTaskSequence(feed));
        feed.ResetRequired = false;
        feed.Changes.Clear();
        Assert.Equal(250, BackupHistoryRefreshTracker.NextTaskSequence(feed));
    }
}
