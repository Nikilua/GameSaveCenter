using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

// Real SQLite in a unique synthetic profile; no game, remote or Playnite dependency.
public sealed class BlueprintLibraryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "gsc-blueprint-" + Guid.NewGuid().ToString("N"));
    private readonly WorkerOptions options;
    private readonly CancellationToken token = CancellationToken.None;

    public BlueprintLibraryTests()
    {
        options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "Data"),
            LudusaviBackupDirectory = Path.Combine(root, "Saves"),
            MediaArchiveDirectory = Path.Combine(root, "Media")
        };
    }

    private async Task<SqliteStateStore> OpenAsync()
    {
        var store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        await store.InitializeAsync(token);
        return store;
    }

    [Fact]
    public async Task LibraryTotalsCountIndexedGamesOnceAndDoNotMultiplyVersionsByCandidates()
    {
        var store = await OpenAsync();
        var empty = await store.GetLibraryBackupTotalsAsync(token);
        Assert.Equal((0L, 0L, 0L, 0L), (empty.BackedUpGames, empty.Versions, empty.IndexedBytes, empty.CandidatesToReview));
        Assert.Null(new DashboardSnapshotDto().LibraryBackupTotals);
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "A", Name = "同名" },
            new GameDescriptorDto { PlayniteId = "B", Name = "同名" },
            new GameDescriptorDto { PlayniteId = "C", Name = "未备份" }
        }, token);
        foreach (var (game, id, bytes) in new[] { ("A", "1", 5000000000L), ("A", "2", 7L), ("B", "1", 9L), ("orphan", "1", 100L) })
        {
            await store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = game, BackupId = id, LudusaviName = game, CreatedUtc = DateTime.UtcNow, TotalBytes = bytes
            }, "{}", token);
        }
        foreach (var game in new[] { "A", "C", "orphan" })
        {
            await store.AddSaveCandidateAsync(game, Path.Combine(root, "one"), .7, "[]", token);
            await store.AddSaveCandidateAsync(game, Path.Combine(root, "two"), .6, "[]", token);
        }
        Assert.True(await store.SetSaveCandidateStatusAsync("A", Path.Combine(root, "two"), "Rejected", token));
        var totals = await store.GetLibraryBackupTotalsAsync(token);
        Assert.Equal((2L, 3L, 5000000016L, 3L), (totals.BackedUpGames, totals.Versions, totals.IndexedBytes, totals.CandidatesToReview));
    }

    [Fact]
    public async Task PendingFilterPagesByDecisionAcrossRestartWithoutReactivatingIgnoredPaths()
    {
        var store = await OpenAsync();
        var ignored = Path.Combine(root, "ignore");
        var accepted = Path.Combine(root, "accepted");
        await store.AddSaveCandidateAsync("A", ignored, .99, "[]", token);
        await store.AddSaveCandidateAsync("A", accepted, .9, "[]", token);
        Assert.True(await store.SetSaveCandidateStatusAsync("A", ignored, "Rejected", token));
        Assert.True(await store.SetSaveCandidateStatusAsync("A", accepted, "Accepted", token));
        await store.AddSaveCandidateAsync("B", ignored, .99, "[]", token);
        for (var i = 0; i < 101; i++)
            await store.AddSaveCandidateAsync("A", Path.Combine(root, "candidate" + i), .7, "[]", token);
        store = await OpenAsync();
        await store.AddSaveCandidateAsync("A", ignored, 1, "[]", token);
        var page = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", PendingOnly = true, Offset = 100 }, token);
        Assert.True(page.SupportsPendingOnly && page.PendingOnly);
        Assert.Equal((100, 101, 1, 1), (page.Offset, page.Total, page.Counts.Accepted, page.Counts.Rejected));
        var last = Assert.Single(page.Items);
        Assert.Equal("Pending", last.Status);
        Assert.True(await store.SetSaveCandidateStatusAsync("A", last.Path, "Rejected", token));
        page = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", PendingOnly = true, Offset = 100 }, token);
        Assert.Equal((0, 100, 100), (page.Offset, page.Total, page.Items.Count));
        Assert.All(page.Items, row => Assert.Equal("Pending", row.Status));
        var all = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A" }, token);
        Assert.Equal(103, all.Total);
        Assert.False(all.PendingOnly);
        var rejected = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", IgnoredOnly = true, PendingOnly = true }, token);
        Assert.True(rejected.IgnoredOnly && !rejected.PendingOnly);
        Assert.Equal(2, rejected.Total);
        Assert.All(rejected.Items, row => Assert.Equal("Rejected", row.Status));
        Assert.True(await store.SetSaveCandidateStatusAsync("A", ignored, "Pending", token));
        var restored = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", PendingOnly = true }, token);
        Assert.Equal(101, restored.Total);
        Assert.Equal(ignored, restored.Items[0].Path);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
