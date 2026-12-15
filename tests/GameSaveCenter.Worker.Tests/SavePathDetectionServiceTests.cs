using System;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using GameSaveCenter.Worker.Ipc;
using System.Linq;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class SavePathDetectionServiceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "gsc-save-path-" + Guid.NewGuid().ToString("N"));
    private readonly WorkerOptions options;
    private readonly SqliteStateStore store;

    public SavePathDetectionServiceTests()
    {
        options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "Data"),
            LudusaviBackupDirectory = Path.Combine(root, "Saves"),
            MediaArchiveDirectory = Path.Combine(root, "Media")
        };
        store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        store.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task MissingAdditionalRootFailsInsteadOfReturningAnEmptyCandidateList()
    {
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "save-path-game", Name = "Save Path Game" }
        }, CancellationToken.None);
        var missingRoot = Path.Combine(root, "消失的存档目录", "Unicode-路径");
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<WorkerOperationException>(() => service.DetectAsync(
            new DetectionRequestDto
            {
                PlayniteId = "save-path-game",
                AdditionalRoots = new List<string> { missingRoot }
            }, CancellationToken.None));

        Assert.Equal("SAVE_PATH_ROOT_UNAVAILABLE", exception.Code);
        Assert.Contains(missingRoot, exception.DiagnosticDetail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectedPathStaysRejectedAcrossRescansAndWorkerRestart()
    {
        var path = Path.Combine(root, "存档", "SävE");
        var token = CancellationToken.None;
        await store.AddSaveCandidateAsync("A", path, 0.6, "[]", token);
        await store.SetSaveCandidateStatusAsync("A", path, "Rejected", token);
        await store.AddSaveCandidateAsync("A", path, 0.7, "[]", token);
        await store.AddSaveCandidateAsync("A", path.ToUpperInvariant() + Path.DirectorySeparatorChar, 0.8, "[\"更新\"]", token);
        var restarted = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        await restarted.InitializeAsync(token);
        var item = Assert.Single(await restarted.GetSaveCandidatesAsync("A", token));
        Assert.Equal("Rejected", item.Status);
        Assert.Equal(0.8, item.Score);
        Assert.Equal("更新", Assert.Single(item.Reasons));
        await restarted.AddSaveCandidateAsync("B", path, 0.8, "[]", token);
        Assert.Equal("Pending", Assert.Single(await restarted.GetSaveCandidatesAsync("B", token)).Status);
    }

    [Fact]
    public async Task RejectedPathStaysQuietDuringManualAndSessionScansAndCanBeRestoredExplicitly()
    {
        var path = Path.Combine(root, "GameSaves");
        Directory.CreateDirectory(path);
        // Keep the synthetic score high even in Windows' Temp directory.
        for (var i = 0; i < 12; i++)
            await File.WriteAllTextAsync(Path.Combine(path, $"{i}.sav"), "before");
        var token = CancellationToken.None;
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = "A", Name = "A", InstallDirectory = path } }, token);
        var service = CreateService();
        var request = new DetectionRequestDto { PlayniteId = "A", AdditionalRoots = new() { path, path + Path.DirectorySeparatorChar } };
        var first = await service.ScanAsync(request, token);
        Assert.Equal((1, 1, 1), (first.HitCount, first.NewCount, first.PendingCount));
        var candidate = Assert.Single(first.Candidates);
        var action = new AcceptSavePathRequestDto { PlayniteId = "A", Path = candidate.Path };
        await service.RejectAsync(action, token);
        for (var i = 0; i < 2; i++)
        {
            var scan = await service.ScanAsync(request, token);
            Assert.Equal((1, 0, 0), (scan.HitCount, scan.NewCount, scan.PendingCount));
            Assert.Empty(scan.Candidates);
        }

        // Real before/after snapshots with no system profile roots or real game.
        var session = new GameSessionEventDto { PlayniteId = "A", GameName = "A", SessionId = Guid.NewGuid().ToString("N") };
        service.BeginSessionCapture(session);
        var snapshot = Path.Combine(options.DetectionSnapshotDirectory, session.SessionId + ".json");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!File.Exists(snapshot)) await Task.Delay(10, deadline.Token);
        for (var i = 0; i < 12; i++)
            await File.AppendAllTextAsync(Path.Combine(path, $"{i}.sav"), "+after");
        Assert.Equal(0, await service.AnalyzeSessionStopAsync(session, token));
        var ignored = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", IgnoredOnly = true }, token);
        Assert.Contains("修改 12", Assert.Single(ignored.Items).Reasons[0]);
        Assert.Equal(1, ignored.Counts.Rejected);
        Assert.Equal(0, ignored.Counts.Pending);
        await service.RestoreIgnoredAsync(action, token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RestoreIgnoredAsync(action, token));
        var restored = await service.ScanAsync(request, token);
        Assert.Equal((1, 0, 1), (restored.HitCount, restored.NewCount, restored.PendingCount));
        Assert.Single(restored.Candidates);
        Assert.True(IpcRequestSemantics.RequiresReplayProtection(MessageTypes.RestoreIgnoredSavePath));
    }

    [Fact]
    public async Task ParallelWritersInsertOnceAndPreserveDecisionsBeyondTheFirstPage()
    {
        var token = CancellationToken.None;
        var other = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        var path = Path.Combine(root, "Decision");
        var inserts = await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() =>
            (i % 2 == 0 ? store : other).AddSaveCandidateAsync("A", i % 2 == 0 ? path : path.ToUpperInvariant(), .5, "[]", token))));
        Assert.Single(inserts, x => x.IsNew);
        Assert.True(await store.SetSaveCandidateStatusAsync("A", path, "Rejected", token));
        var hits = await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() =>
            (i % 2 == 0 ? store : other).AddSaveCandidateAsync("A", path, .6, "[]", token))));
        Assert.All(hits, hit => { Assert.False(hit.IsNew); Assert.Equal("Rejected", hit.Status); });
        for (var i = 0; i < 100; i++)
            await store.AddSaveCandidateAsync("A", Path.Combine(root, $"candidate{i}"), .7, "[]", token);
        var page = await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", Offset = 100 }, token);
        Assert.Equal(101, page.Total);
        Assert.Equal(100, page.Counts.Pending);
        Assert.Equal("Rejected", Assert.Single(page.Items).Status);
        Assert.Single((await store.GetSaveCandidatePageAsync(new() { PlayniteId = "A", IgnoredOnly = true }, token)).Items);
        Assert.Equal("Rejected", (await other.AddSaveCandidateAsync("A", path, .7, "[]", token)).Status);
        Assert.True(await store.SetSaveCandidateStatusAsync("A", path, "Pending", token));
        Assert.True(await store.SetSaveCandidateStatusAsync("A", path, "Accepted", token));
        Assert.Equal("Accepted", (await other.AddSaveCandidateAsync("A", path, .7, "[]", token)).Status);
        Assert.False(await store.SetSaveCandidateStatusAsync("A", path, "Pending", token));
        Assert.Equal(1, (await store.GetSaveCandidateCountsAsync("A", token)).Accepted);
    }

    [Fact]
    public async Task UpgradeNormalizesAndPreservesLegacyDecisionsWithoutGuessingConflicts()
    {
        var token = CancellationToken.None;
        var key = "GSC_TEMP_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(key, root);
        try
        {
            await using (var connection = new SqliteConnection("Data Source=" + options.DatabasePath))
            {
                await connection.OpenAsync(token);
                using var command = connection.CreateCommand();
                command.CommandText = @"
DROP TABLE save_candidates;
CREATE TABLE save_candidates(candidate_id TEXT PRIMARY KEY,playnite_id TEXT NOT NULL,path TEXT NOT NULL,
    score REAL NOT NULL,reasons_json TEXT,status TEXT NOT NULL,created_utc TEXT NOT NULL);
INSERT INTO save_candidates VALUES
 ('1','A',$raw,0.5,'[]','Rejected','1'),('2','A',$expanded,0.7,'[]','Pending','2'),
 ('3','B',$raw,0.5,'[]','Accepted','1'),('4','B',$expanded,0.7,'[]','Rejected','2'),
 ('5','C',$raw,0.5,'[]','Accepted','1'),('6','C',$expanded,0.7,'[]','Pending','2'),
 ('7','D',$raw,0.5,'[]','Pending','1');";
                command.Parameters.AddWithValue("$raw", Path.Combine("%" + key + "%", "data") + Path.DirectorySeparatorChar);
                command.Parameters.AddWithValue("$expanded", Path.Combine(root, "DATA"));
                await command.ExecuteNonQueryAsync(token);
            }
            for (var i = 0; i < 2; i++)
            {
                await store.InitializeAsync(token);
                Assert.Equal("Rejected", Assert.Single(await store.GetSaveCandidatesAsync("A", token)).Status);
                Assert.Equal("待核对", Assert.Single(await store.GetSaveCandidatesAsync("B", token)).StatusDisplay);
                Assert.Equal("Accepted", Assert.Single(await store.GetSaveCandidatesAsync("C", token)).Status);
                Assert.Equal("Pending", Assert.Single(await store.GetSaveCandidatesAsync("D", token)).Status);
            }
            var rootPath = Path.GetPathRoot(root)!;
            Assert.Equal(rootPath, SqliteStateStore.NormalizeCandidatePath(rootPath));
            Assert.True(await store.SetSaveCandidateStatusAsync("A", Path.Combine(root, "data"), "Pending", token));
            Assert.Equal("Review", (await store.AddSaveCandidateAsync("B", Path.Combine(root, "data"), .9, "[]", token)).Status);
        }
        finally { Environment.SetEnvironmentVariable(key, null); }
    }

    [Fact]
    public async Task RemapMaintainsTheDecisionKeyAndConflictingMovesFailClosed()
    {
        var token = CancellationToken.None;
        var old = Path.Combine(root, "Old");
        var next = Path.Combine(root, "Next");
        var occupied = Path.Combine(root, "Other");
        await store.AddSaveCandidateAsync("A", Path.Combine(old, "Save"), .8, "[]", token);
        await store.SetSaveCandidateStatusAsync("A", Path.Combine(old, "Save"), "Rejected", token);
        Assert.Equal(1, await store.RemapStoredPathsAsync(old, next, token));
        Assert.Equal("Rejected", (await store.AddSaveCandidateAsync("A", Path.Combine(next, "Save"), .9, "[]", token)).Status);
        await store.AddSaveCandidateAsync("A", Path.Combine(occupied, "Save"), .7, "[]", token);
        await Assert.ThrowsAsync<SqliteException>(() => store.RemapStoredPathsAsync(next, occupied, token));
        Assert.Equal(2, (await store.GetSaveCandidatesAsync("A", token)).Count);
        Assert.Equal("Rejected", (await store.AddSaveCandidateAsync("A", Path.Combine(next, "Save"), .9, "[]", token)).Status);
    }

    [Fact]
    public async Task StaleAcceptanceCannotOverwriteDraftAndPublishFailureRollsBackDecision()
    {
        var path = Directory.CreateDirectory(Path.Combine(root, "Detected")).FullName;
        var drafts = Directory.CreateDirectory(Path.Combine(options.DataDirectory, "CustomRuleDrafts")).FullName;
        var oldDraft = Path.Combine(drafts, "Synthetic-A.json");
        await File.WriteAllTextAsync(oldDraft, "original");
        var token = CancellationToken.None;
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = "A", Name = "Synthetic" } }, token);
        await store.AddSaveCandidateAsync("A", path, .6, "[]", token);
        await Assert.ThrowsAsync<IOException>(() => store.ChangeCandidateDecisionAsync("A", path,
            "Accepted", token, () => throw new IOException("synthetic publish failure")));
        Assert.Equal("Pending", Assert.Single(await store.GetSaveCandidatesAsync("A", token)).Status);
        await store.SetSaveCandidateStatusAsync("A", path, "Rejected", token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().AcceptAsync(
            new AcceptSavePathRequestDto { PlayniteId = "A", Path = path }, token));
        Assert.Equal("original", await File.ReadAllTextAsync(oldDraft));
        Assert.Single(Directory.GetFiles(drafts));
        Assert.Equal("Rejected", Assert.Single(await store.GetSaveCandidatesAsync("A", token)).Status);
    }

    [Fact]
    public async Task IpcDecisionsAndReplayPersistAcrossRebuiltWorkerServices()
    {
        var path = Directory.CreateDirectory(Path.Combine(root, "Detected")).FullName;
        for (var i = 0; i < 12; i++)
            await File.WriteAllTextAsync(Path.Combine(path, $"{i}.sav"), "synthetic");
        var token = CancellationToken.None;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = "A", Name = "A", InstallDirectory = path } }, token);
        var decision = new AcceptSavePathRequestDto { PlayniteId = "A", Path = path };
        var scan = new DetectionRequestDto { PlayniteId = "A", AdditionalRoots = new() { path } };
        var query = new SaveCandidateQueryDto { PlayniteId = "A", IgnoredOnly = true };
        var restoreId = Guid.NewGuid().ToString("N");
        for (var startup = 0; startup < 3; startup++)
        {
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
            Program.ConfigureServices(builder, options);
            // Do not access any actual system profile roots or start hosted services.
            builder.Services.AddSingleton(provider => new SavePathDetectionService(options,
                provider.GetRequiredService<GameCatalogService>(), provider.GetRequiredService<SqliteStateStore>(),
                NullLogger<SavePathDetectionService>.Instance) { IncludeProfileRoots = false });
            using var host = builder.Build();
            await host.Services.GetRequiredService<SqliteStateStore>().InitializeAsync(token);
            using var server = ActivatorUtilities.CreateInstance<NamedPipeServerService>(host.Services);
            Task<IpcEnvelope> Call(string type, object payload, string? id = null) =>
                server.DispatchClientRequestAsync(new IpcEnvelope { Type = type, RequestId = id ?? Guid.NewGuid().ToString("N"),
                    PayloadJson = JsonSerializer.Serialize(payload, json) }, token);
            var result = await Call(MessageTypes.ScanSaveCandidates, scan);
            Assert.True(result.Success, result.ErrorMessage);
            var summary = JsonSerializer.Deserialize<SaveCandidateScanDto>(result.PayloadJson, json)!;
            Assert.Equal(1, summary.HitCount);
            Assert.Equal(startup == 0 ? 1 : 0, summary.NewCount);
            Assert.Equal(startup == 1 ? 0 : 1, summary.PendingCount);
            if (startup == 0)
                Assert.True((await Call(MessageTypes.RejectSavePath, decision)).Success);
            query.IgnoredOnly = startup != 2;
            var listed = await Call(MessageTypes.ListSaveCandidatePage, query);
            Assert.True(listed.Success, listed.ErrorMessage);
            var page = JsonSerializer.Deserialize<SaveCandidatePageDto>(listed.PayloadJson, json)!;
            Assert.Equal(startup == 2 ? "Pending" : "Rejected", Assert.Single(page.Items).Status);
            if (startup == 1)
            {
                await store.SetPolicyAsync("A", new BackupPolicyDto { Enabled = false }, token);
                var session = new GameSessionEventDto { PlayniteId = "A", GameName = "A", SessionId = Guid.NewGuid().ToString("N") };
                Assert.True((await Call(MessageTypes.GameSessionStarted, session)).Success);
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var snapshot = Path.Combine(options.DetectionSnapshotDirectory, session.SessionId + ".json");
                while (!File.Exists(snapshot)) await Task.Delay(10, deadline.Token);
                for (var i = 0; i < 12; i++)
                    await File.AppendAllTextAsync(Path.Combine(path, $"{i}.sav"), "+new");
                var stopped = await Call(MessageTypes.GameSessionStopped, session);
                Assert.True(stopped.Success, stopped.ErrorMessage);
                var stop = JsonSerializer.Deserialize<GameSessionStopResultDto>(stopped.PayloadJson, json)!;
                Assert.True(stop.Stopped);
                Assert.Equal(0, stop.ExpectedTaskCount);
                Assert.False(stop.ProtectionPrompt?.ShouldPrompt ?? false);
                Assert.False(stop.ProtectionPrompt?.SaveRecognized ?? false);
                Assert.Contains("修改 12", Assert.Single(await store.GetSaveCandidatesAsync("A", token)).Reasons[0]);
            }
            if (startup > 0)
            {
                Assert.True((await Call(MessageTypes.RestoreIgnoredSavePath, decision, restoreId)).Success);
                Assert.False((await Call(MessageTypes.RestoreIgnoredSavePath, decision)).Success);
            }
        }
    }

    private SavePathDetectionService CreateService()
    {
        var runner = new ExternalProcessRunner(NullLogger<ExternalProcessRunner>.Instance);
        var ludusavi = new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance);
        var catalog = new GameCatalogService(store, ludusavi, NullLogger<GameCatalogService>.Instance);
        return new SavePathDetectionService(options, catalog, store, NullLogger<SavePathDetectionService>.Instance) { IncludeProfileRoots = false };
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
    }
}
