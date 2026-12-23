using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V5TaskRetrySnapshotBehaviorTests
{
    private const string GameId = "37ef4a7b-1e89-48fc-9bf7-c632a0cb6271";
    private const string GameName = "合成同名游戏";

    [Fact]
    public void ConfirmedTaskSnapshotRetainsItsTypedMediaRouteAndRootIssueDespiteLiveChanges()
    {
        var row = Row("media-original", "Media", 2);
        var originalReference = Assert.Single(row.SourceReferences);
        row.SourceReferences.Add(new TaskSourceReferenceDto
        {
            Kind = TaskSourceReferenceKind.Game, PlayniteId = GameId, StableId = GameId,
            DisplayName = GameName, Detail = "合成记录"
        });
        var candidate = Assert.Single(Capture(new[] { row }, out var duplicate, out var ineligible));
        Assert.Equal(0, duplicate);
        Assert.Equal(0, ineligible);

        originalReference.StableId = "Save:other-game";
        originalReference.PlayniteId = "other-game";
        originalReference.DisplayName = "changed";
        row.SourceReferences.Clear();
        row.TaskId = "changed-task";
        row.GameId = "changed-game";
        row.NotificationIssueId = "changed-issue";

        var first = Snapshot(candidate);
        Assert.Equal("media-original", first.TaskId);
        Assert.Equal(GameId, first.GameId);
        Assert.Equal("issue-media-original", IssueId(first));
        Assert.True(IsMediaRoute(first));
        Assert.Equal(2, first.SourceReferences.Count);
        var reference = first.SourceReferences[0];
        Assert.Equal(TaskSourceReferenceKind.CloudTransfer, reference.Kind);
        Assert.Equal("Media:" + GameId, reference.StableId);
        Assert.Equal(GameId, reference.PlayniteId);
        Assert.Equal("Media queue", reference.DisplayName);
        Assert.Equal("Media route", reference.Detail);
        Assert.Equal(TaskSourceReferenceKind.Game, first.SourceReferences[1].Kind);
        Assert.Equal(GameId, first.SourceReferences[1].StableId);

        reference.StableId = "Save:changed-after-materialization";
        first.SourceReferences.Clear();
        var next = Snapshot(candidate);
        Assert.True(IsMediaRoute(next));
        Assert.Equal(2, next.SourceReferences.Count);
        Assert.Equal("Media:" + GameId, next.SourceReferences[0].StableId);
        Assert.Equal("issue-media-original", IssueId(next));
    }

    [Fact]
    public void SameGameAndTaskTypeRetryEachCloudRouteButStillDedupeItsOlderDuplicate()
    {
        var media = Row("media-new", "Media", 4);
        var saves = Row("save-new", "Save", 3);
        saves.NotificationIssueId = string.Empty; // legacy root issue falls back to original task ID
        var rows = new[] { Row("media-old", "Media", 2), Row("save-old", "Save", 1), saves, media };
        var snapshot = Capture(rows, out var duplicate, out var ineligible).Select(Snapshot).ToArray();
        Assert.Equal(2, duplicate);
        Assert.Equal(0, ineligible);
        Assert.Equal(new[] { "media-new", "save-new" }, snapshot.Select(row => row.TaskId));
        Assert.All(snapshot, row =>
        {
            Assert.Equal(GameId, row.GameId);
            Assert.Equal("CloudUpload", row.TaskType);
        });
        Assert.True(IsMediaRoute(snapshot[0]));
        Assert.False(IsMediaRoute(snapshot[1]));
        Assert.Equal("issue-media-new", IssueId(snapshot[0]));
        Assert.Equal("save-new", IssueId(snapshot[1]));
    }

    private static TaskStatusDto Row(string id, string kind, int ordinal) => new()
    {
        TaskId = id,
        GameId = GameId,
        GameName = GameName,
        TaskType = "CloudUpload",
        State = TaskState.Failed,
        NotificationIssueId = "issue-" + id,
        CreatedUtc = new DateTime(2026, 12, 21, 12, 0, ordinal, DateTimeKind.Utc),
        SourceReferences = new List<TaskSourceReferenceDto>
        {
            new TaskSourceReferenceDto
            {
                Kind = TaskSourceReferenceKind.CloudTransfer, StableId = kind + ":" + GameId,
                PlayniteId = GameId, DisplayName = kind + " queue", Detail = kind + " route"
            }
        }
    };

    private static object[] Capture(IReadOnlyList<TaskStatusDto> rows, out int duplicate, out int ineligible)
    {
        var inputs = new object[] { rows, 0, 0 };
        var result = (IEnumerable)Call("CaptureRetryBatchCandidates", inputs);
        duplicate = (int)inputs[1];
        ineligible = (int)inputs[2];
        return result.Cast<object>().ToArray();
    }

    private static TaskStatusDto Snapshot(object candidate)
        => (TaskStatusDto)candidate.GetType().GetMethod("ToTaskSnapshot")!.Invoke(candidate, null)!;

    // Run the two same predicates the actual Worker request dispatcher branches on;
    // no Playnite instance, IPC connection, genuine retry, filesystem or cloud.
    private static bool IsMediaRoute(TaskStatusDto task)
        => (bool)Call("IsCloudRetryType", task.TaskType, task.ErrorCode)
           && (bool)Call("HasMediaCloudSource", task.SourceReferences);

    private static string IssueId(TaskStatusDto task) => (string)Call("GetNotificationIssueId", task);

    private static object Call(string method, params object?[] args)
        => typeof(DashboardViewModel).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, args)!;
}
