using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class V5ExactTaskGamePageTests
{
    [Fact]
    public async Task VerifiedIdPagesAndCountsDoNotMixSameNamedOrUnownedRowsAndIncludeRenamedRows()
    {
        var root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Tests", Guid.NewGuid().ToString("N"));
        var options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "Data"),
            LudusaviBackupDirectory = Path.Combine(root, "Saves"),
            MediaArchiveDirectory = Path.Combine(root, "Media")
        };
        Directory.CreateDirectory(options.DataDirectory);
        Directory.CreateDirectory(options.LudusaviBackupDirectory);
        Directory.CreateDirectory(options.MediaArchiveDirectory);
        try
        {
            var store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
            var token = CancellationToken.None;
            await store.InitializeAsync(token);
            var created = DateTime.UtcNow.AddMinutes(-1);
            const string gameA = "37ef4a7b-1e89-48fc-9bf7-c632a0cb6271";
            const string gameB = "d27d5263-3dc2-42de-aa53-1b4700cb2d1f";
            const string sharedName = "合成同名游戏";
            var rows = new[]
            {
                Row("a-current", gameA, sharedName, 1),
                Row("a-historical", gameA, "改名前的历史展示名", 2),
                Row("b-shared", gameB, sharedName, 3),
                Row("legacy-unowned", string.Empty, sharedName, 4)
            };
            foreach (var row in rows) await store.AddOrUpdateTaskAsync(row, token);

            var verified = new TaskQueryDto { GameId = gameA, State = TaskState.Failed, Limit = 1 };
            var first = await store.GetTaskPageAsync(verified, token);
            Assert.True(first.HasMore);
            Assert.Equal(2, first.TotalCount);
            Assert.Equal(2, first.Summary.FailedCount);
            Assert.Equal("a-historical", Assert.Single(first.Items).TaskId);
            verified.Cursor = first.NextCursor;
            var second = await store.GetTaskPageAsync(verified, token);
            Assert.False(second.HasMore);
            Assert.Equal(2, second.TotalCount);
            Assert.Equal("a-current", Assert.Single(second.Items).TaskId);

            var unverified = await store.GetTaskPageAsync(new TaskQueryDto
                { GameName = sharedName, State = TaskState.Failed }, token);
            Assert.Equal(3, unverified.TotalCount);
            Assert.Equal(new[] { "legacy-unowned", "b-shared", "a-current" }, unverified.Items.Select(x => x.TaskId));

            TaskStatusDto Row(string id, string gameId, string name, int order) => new()
            {
                TaskId = id, GameId = gameId, GameName = name, TaskType = "Backup", State = TaskState.Failed,
                CreatedUtc = created.AddSeconds(order), FinishedUtc = created.AddSeconds(order + 1)
            };
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }
}
