using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V5TaskAndNotificationScopeTests
{
    private const string GameA = "37ef4a7b-1e89-48fc-9bf7-c632a0cb6271";
    private const string GameB = "d27d5263-3dc2-42de-aa53-1b4700cb2d1f";
    private const string RemovedGame = "fdfdaab1-c721-4b50-a760-0767a190271e";
    private const string SharedName = "合成同名游戏";

    [Fact]
    public void VerifiedDiagnosticUsesTheSameExactGameInQueryAndLocalRows()
    {
        var target = FindingNavigationTargetResolver.ResolveTaskGame(
            new ValidationFindingDto { PlayniteId = GameA, GameName = "诊断记录中的旧名称", Code = "TASK_FAILED" },
            new[] { Game(GameA, GamePlatformKind.Steam), Game(GameB, GamePlatformKind.Gog) });
        Assert.True(target.IsExact);
        var dashboard = DashboardForScope(target);
        var query = Call<TaskQueryDto>(dashboard, "BuildTaskQuery", "page-cursor");
        Assert.Equal(GameA, query.GameId);
        Assert.Empty(query.GameName); // a rename must not exclude this game's original rows
        Assert.Equal(new[] { TaskState.Failed }, query.States);
        Assert.Equal("Backup", query.TaskType);
        Assert.Equal("page-cursor", query.Cursor);
        Assert.Contains("仅匹配已核定的游戏 ID", dashboard.TaskNavigationSourceSummary);
        Assert.True(Call<bool>(dashboard, "FilterTask", Row(GameA, "改名前的历史展示名")));
        Assert.False(Call<bool>(dashboard, "FilterTask", Row(GameB, SharedName)));
        Assert.False(Call<bool>(dashboard, "FilterTask", Row(string.Empty, SharedName)));
        Assert.False(Call<bool>(dashboard, "FilterTask", Row(GameA, SharedName, TaskState.Running)));

        SetField(dashboard, "taskGameFilter", "明确设置的额外名称过滤");
        var filtered = Call<TaskQueryDto>(dashboard, "BuildTaskQuery", string.Empty);
        Assert.Equal(GameA, filtered.GameId);
        Assert.Equal("明确设置的额外名称过滤", filtered.GameName);
    }

    [Fact]
    public void ActualBulkRetryPreviewCapturesOnlyEligibleStableTasksInTheExactResult()
    {
        var target = FindingNavigationTargetResolver.ResolveTaskGame(
            new ValidationFindingDto { PlayniteId = GameA, GameName = SharedName, Code = "TASK_FAILED" },
            new[] { Game(GameA, GamePlatformKind.Steam), Game(GameB, GamePlatformKind.Gog) });
        var dashboard = DashboardForScope(target);
        var latest = Row(GameA, SharedName);
        latest.TaskId = "A-new";
        latest.CreatedUtc = DateTime.UtcNow;
        var older = Row(GameA, "改名前的历史展示名");
        older.CreatedUtc = latest.CreatedUtc.AddDays(-1);
        var missing = Row(GameA, SharedName);
        missing.TaskId = string.Empty;
        var candidates = new[] { latest, older, missing, Row(GameB, SharedName), Row(string.Empty, SharedName),
            Row(GameA, SharedName, TaskState.Running) };
        var current = candidates.Where(row => Call<bool>(dashboard, "FilterTask", row)).ToList();
        Assert.Equal(3, current.Count);
        var capture = typeof(DashboardViewModel).GetMethod("CaptureRetryBatchCandidates", BindingFlags.Static | BindingFlags.NonPublic)!;
        var inputs = new object[] { current, 0, 0 };
        var plan = ((IEnumerable)capture.Invoke(null, inputs)!).Cast<object>().ToList();
        Assert.Equal(1, (int)inputs[1]);  // duplicate task in the same game and operation
        Assert.Equal(1, (int)inputs[2]);  // missing durable task ID
        latest.GameId = GameB;
        latest.TaskId = "changed-after-preview";
        var safeTarget = Assert.Single(plan);
        var snapshot = (TaskStatusDto)safeTarget.GetType().GetMethod("ToTaskSnapshot")!.Invoke(safeTarget, null)!;
        Assert.Equal("A-new", snapshot.TaskId);
        Assert.Equal(GameA, snapshot.GameId);
        Assert.Equal("Backup", snapshot.TaskType);
        Assert.Equal(SharedName, snapshot.GameName);
    }

    [Theory]
    [InlineData(RemovedGame)]
    [InlineData("")]
    public void UnverifiedOrMissingDiagnosticIdStillBrowsesOnlyByDiagnosticName(string diagnosticId)
    {
        var target = FindingNavigationTargetResolver.ResolveTaskGame(
            new ValidationFindingDto { PlayniteId = diagnosticId, GameName = SharedName, Code = "TASK_FAILED" },
            Array.Empty<GameStatusDto>());
        Assert.False(target.IsExact);
        Assert.True(target.IsAvailable);
        var dashboard = DashboardForScope(target);
        var query = Call<TaskQueryDto>(dashboard, "BuildTaskQuery", string.Empty);
        Assert.Empty(query.GameId);
        Assert.Equal(SharedName, query.GameName);
        Assert.Contains("仅按诊断名称浏览", dashboard.TaskNavigationSourceSummary);
        Assert.True(Call<bool>(dashboard, "FilterTask", Row(GameB, SharedName)));
        Assert.True(Call<bool>(dashboard, "FilterTask", Row(string.Empty, SharedName)));
        Assert.False(Call<bool>(dashboard, "FilterTask", Row(string.Empty, "无关的旧记录")));
    }

    [Fact]
    public async Task NotificationScopeCopyAndSubmittedIdsAgreeForTheSameNamedGames()
    {
        var chosen = Game(GameA, GamePlatformKind.Steam);
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        var records = new[]
        {
            Record("legacy-global", string.Empty), Record("B-only", GameB),
            Record("A-read", GameA, isRead: true), Record("A-unread", GameA)
        };
        var requests = new List<NotificationRecordIdsDto>();
        var actions = new NotificationInboxReadActions((type, payload) =>
        {
            Assert.Equal(MessageTypes.MarkNotificationRecordsRead, type);
            var ids = Assert.IsType<NotificationRecordIdsDto>(payload);
            requests.Add(ids);
            return Task.FromResult(ids.NotificationIds.Count);
        }, (_, _, _, _, _) => throw new InvalidOperationException("The read path must not enter deletion confirmation."));

        var all = NotificationInboxFilter.DescribeScope(NotificationInboxFilter.AllGames, chosen);
        Assert.Contains("全部游戏", all);
        Assert.Contains("未关联游戏", all);
        Assert.DoesNotContain("当前游戏：", all);
        var allCount = await actions.MarkVisibleAsReadAsync(Items(filterByGame: false));
        Assert.Equal(new[] { "legacy-global", "B-only", "A-unread" }, requests[0].NotificationIds);
        var allFeedback = NotificationInboxActionFeedback.VisibleReadCompleted(all, allCount).Message;
        Assert.Contains("范围：全部游戏", allFeedback);
        Assert.DoesNotContain("当前游戏：", allFeedback);

        var current = NotificationInboxFilter.DescribeScope(NotificationInboxFilter.CurrentGame, chosen);
        Assert.Contains(SharedName, current);
        Assert.Contains(chosen.PlatformDisplay, current);
        Assert.Contains("游戏 ID", current);
        var currentCount = await actions.MarkVisibleAsReadAsync(Items(filterByGame: true));
        Assert.Equal(new[] { "A-unread" }, requests[1].NotificationIds);
        Assert.Equal(1, currentCount);
        Assert.Contains("此范围暂时为空",
            NotificationInboxFilter.DescribeScope(NotificationInboxFilter.CurrentGame, Game(string.Empty, default)));

        List<NotificationInboxItem> Items(bool filterByGame) => records
            .Where(item => NotificationInboxFilter.Matches(item, null, null, now, filterByGame, chosen.PlayniteId))
            .Select(item => new NotificationInboxItem(item)).ToList();
        NotificationRecordDto Record(string id, string gameId, bool isRead = false) => new()
            { NotificationId = id, GameId = gameId, IsRead = isRead, CreatedUtc = now };
    }

    private static GameStatusDto Game(string id, GamePlatformKind platform)
        => new() { PlayniteId = id, Name = SharedName, Platform = platform };

    private static TaskStatusDto Row(string id, string name, TaskState state = TaskState.Failed)
        => new() { GameId = id, GameName = name, TaskId = id + name, TaskType = "Backup", State = state };

    private static DashboardViewModel DashboardForScope(FindingGameTarget target)
    {
        // Exercise the real synchronous query/filter methods without starting the
        // Playnite integration or making any IPC request.
        var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        SetField(dashboard, "taskNavigationGameId", target.IsExact ? target.PlayniteId : string.Empty);
        SetField(dashboard, "taskNavigationGameName", target.GameName);
        SetField(dashboard, "taskHistoryScope", "最近任务");
        SetField(dashboard, "taskHistoryRange", "全部时间");
        SetField(dashboard, "taskStatusFilter", "失败");
        SetField(dashboard, "taskGameFilter", "全部");
        SetField(dashboard, "taskTypeFilter", "存档备份");
        SetField(dashboard, "taskSearchText", string.Empty);
        return dashboard;
    }

    private static T Call<T>(DashboardViewModel dashboard, string name, params object[] args)
        => (T)typeof(DashboardViewModel).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard, args)!;

    private static void SetField(DashboardViewModel dashboard, string name, object value)
        => typeof(DashboardViewModel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, value);
}
