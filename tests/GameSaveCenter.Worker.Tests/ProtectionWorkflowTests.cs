using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class ProtectionWorkflowTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "gsc-protection-" + Guid.NewGuid().ToString("N"));
    private readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    private readonly WorkerOptions options;
    private readonly CancellationToken ct = CancellationToken.None;
    private IHost host = null!;
    private SqliteStateStore store = null!;
    private NamedPipeServerService server = null!;

    public ProtectionWorkflowTests()
    {
        options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "Data"),
            LudusaviBackupDirectory = Path.Combine(root, "Saves"),
            MediaArchiveDirectory = Path.Combine(root, "Media"),
            EnableSessionSavePathDetection = false,
            EnableMediaSync = false
        };
        Reopen();
    }

    private void Reopen()
    {
        server?.Dispose();
        host?.Dispose();
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        Program.ConfigureServices(builder, options);
        builder.Services.AddSingleton(provider => new SavePathDetectionService(options,
            provider.GetRequiredService<GameCatalogService>(), provider.GetRequiredService<SqliteStateStore>(),
            NullLogger<SavePathDetectionService>.Instance) { IncludeProfileRoots = false });
        host = builder.Build();
        store = host.Services.GetRequiredService<SqliteStateStore>();
        store.InitializeAsync(ct).GetAwaiter().GetResult();
        server = ActivatorUtilities.CreateInstance<NamedPipeServerService>(host.Services);
    }

    private async Task<T> Call<T>(string type, object payload, string? requestId = null)
    {
        var response = await server.DispatchClientRequestAsync(new IpcEnvelope { Type = type,
            RequestId = requestId ?? Guid.NewGuid().ToString("N"), PayloadJson = JsonSerializer.Serialize(payload, json) }, ct);
        Assert.True(response.Success, response.ErrorMessage);
        return JsonSerializer.Deserialize<T>(response.PayloadJson, json)!;
    }

    private async Task Seed(params string[] ids)
    {
        await store.UpsertGamesAsync(ids.Select(id => new GameDescriptorDto { PlayniteId = id,
            Name = "Synthetic", LastPlayedUtc = DateTime.UtcNow.AddMinutes(-10) }), ct);
        foreach (var id in ids)
            await store.SetPolicyAsync(id, new BackupPolicyDto { Enabled = false, BackupOnGameStop = false,
                BackupDuringPlay = false, SyncMediaOnGameStop = false, DuringPlayIntervalMinutes = 42 }, ct);
    }

    private async Task<GameSessionStopResultDto> Exit()
    {
        var session = new GameSessionEventDto { PlayniteId = "A", GameName = "Synthetic" };
        await Call<GameSessionEventDto>(MessageTypes.GameSessionStarted, session);
        return await Call<GameSessionStopResultDto>(MessageTypes.GameSessionStopped, session);
    }

    private async Task<RecentProtectionItem> Assessment()
    {
        var dashboard = await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { });
        var summary = new RecentProtectionAssessmentService().Assess(dashboard.Games, 30, DateTime.UtcNow);
        return Assert.Single(summary.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(101)]
    public async Task IpcBatchesReportActualPersistedIdsAndLimit(int count)
    {
        var ids = Enumerable.Range(1, count).Select(i => $"G{i}").ToArray();
        await Seed(ids);
        var id = Guid.NewGuid().ToString("N");
        var payload = new { playniteIds = ids };
        var result = await Call<JsonElement>(MessageTypes.ApplyRecommendedProtection, payload, id);
        Reopen();
        Assert.Equal(result.GetRawText(), (await Call<JsonElement>(MessageTypes.ApplyRecommendedProtection, payload, id)).GetRawText());
        Assert.Equal(Math.Min(count, 100), result.GetProperty("count").GetInt32());
        Assert.Equal(Math.Max(0, count - 100), result.GetProperty("skippedCount").GetInt32());
        Assert.Equal(0, result.GetProperty("failedCount").GetInt32());
        Assert.Equal(ids.Take(100), result.GetProperty("appliedIds").EnumerateArray().Select(x => x.GetString()));
        foreach (var game in ids)
        {
            var policy = await store.GetPolicyAsync(game, ct);
            Assert.Equal(game != "G101", policy.Enabled && policy.BackupDuringPlay && policy.BackupOnGameStop);
            Assert.Equal(42, policy.DuringPlayIntervalMinutes);
            Assert.False(policy.UploadAfterBackup);
        }
        Assert.False(Directory.Exists(options.LudusaviBackupDirectory)
            && Directory.EnumerateFiles(options.LudusaviBackupDirectory, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task FailedPromptStateWriteRollsBackOneGameAndLaterGamesStillRun()
    {
        await Seed("A", "B", "C");
        await using (var db = new SqliteConnection($"Data Source={options.DatabasePath}"))
        {
            await db.OpenAsync(ct);
            using var command = db.CreateCommand();
            command.CommandText = @"CREATE TRIGGER reject_b BEFORE INSERT ON protection_prompt_states
                WHEN NEW.playnite_id='B' BEGIN SELECT RAISE(ABORT,'synthetic failure'); END;";
            await command.ExecuteNonQueryAsync(ct);
        }
        var result = await Call<JsonElement>(MessageTypes.ApplyRecommendedProtection,
            new { playniteIds = new[] { "A", "B", "C", "a", "", "missing" } });
        Reopen();
        Assert.Equal(2, result.GetProperty("count").GetInt32());
        Assert.Equal(3, result.GetProperty("skippedCount").GetInt32());
        Assert.Equal(1, result.GetProperty("failedCount").GetInt32());
        Assert.Equal("B", result.GetProperty("failures")[0].GetProperty("playniteId").GetString());
        Assert.True((await store.GetPolicyAsync("A", ct)).Enabled);
        Assert.False((await store.GetPolicyAsync("B", ct)).Enabled);
        Assert.True((await store.GetPolicyAsync("C", ct)).Enabled);
        Assert.False((await store.GetAllPoliciesAsync(ct)).ContainsKey("missing"));
        Assert.Equal(ProtectionPromptState.NeverShown, (await store.GetProtectionPromptRecordAsync("B", ct)).State);
        Assert.Equal(2, (await store.GetAuditAsync(10, ct)).Count(row => row.Category == "Protection"));
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Accepted")]
    [InlineData("Rejected")]
    [InlineData("stale-match")]
    public async Task DiscoveryOrCachedMatchAloneCannotOfferProtection(string status)
    {
        await Seed("A");
        if (status == "stale-match") await store.SetGameMatchAsync("A", "Synthetic", 1, "test", ct);
        else
        {
            var path = Path.Combine(root, "candidate");
            await store.AddSaveCandidateAsync("A", path, .8, "[]", ct);
            if (status != "Pending") await store.SetSaveCandidateStatusAsync("A", path, status, ct);
        }
        var prompt = (await Exit()).ProtectionPrompt;
        Assert.False(prompt?.ShouldPrompt ?? false);
        Assert.False(prompt?.SaveRecognized ?? false);
        if (status is "Pending" or "Accepted")
        {
            Assert.Contains("确认", prompt!.Message);
            Assert.Contains("确认", (await Assessment()).Detail);
        }
        await Call<JsonElement>(MessageTypes.ApplyRecommendedProtection, new { playniteIds = new[] { "A" } });
        Reopen();
        var item = await Assessment();
        Assert.Equal("待配置", item.StatusDisplay);
        Assert.Contains("策略已开", item.Detail);
        Assert.False(item.IsProtected);
    }

    [Fact]
    public async Task SafeModeDoesNotMutatePolicyOrOfferProtection()
    {
        await Seed("A");
        options.SafeModeEnabled = true;
        var result = await Call<ApplyRecommendedProtectionResultDto>(MessageTypes.ApplyRecommendedProtection,
            new { playniteIds = new[] { "A" } });
        Assert.False(result.Updated);
        Assert.Equal(1, result.FailedCount);
        Assert.False((await store.GetPolicyAsync("A", ct)).Enabled);
        Assert.Null((await Exit()).ProtectionPrompt);
        Assert.False((await Assessment()).IsSelectable);
    }

    [Fact]
    public async Task OlderPreviewCannotResurrectAnInvalidatedRule()
    {
        await Seed("A");
        var first = store.BeginProtectionEvidence("A");
        var newer = store.BeginProtectionEvidence("A");
        Assert.False(store.CompleteProtectionEvidence("A", first, ProtectionRuleState.Ready, "older"));
        store.InvalidateProtectionEvidence("A");
        Assert.False(store.CompleteProtectionEvidence("A", newer, ProtectionRuleState.Ready, "stale"));
    }

    [Fact]
    public async Task InvalidLatestVersionDoesNotEraseOlderSuccess()
    {
        await Seed("A");
        var lastValid = DateTime.UtcNow.AddMinutes(-4);
        foreach (var valid in new[] { true, false })
            await store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = "A", BackupId = valid ? "good" : "bad", FileCount = 1,
                CreatedUtc = valid ? lastValid : lastValid.AddMinutes(2),
                RestoreReadiness = new RestoreReadinessDto { Status = valid ? RestoreReadinessStatus.Ready : RestoreReadinessStatus.Corrupted }
            }, "[]", ct);
        Reopen();
        var game = Assert.Single((await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { })).Games);
        Assert.Equal(lastValid, game.LastVerifiedBackupUtc);
        Assert.Equal(lastValid.AddMinutes(2), game.LastBackupUtc);
        Assert.Equal(RestoreReadinessStatus.Corrupted, game.LatestRestoreReadinessStatus);
        var item = await Assessment();
        Assert.False(item.IsProtected);
        Assert.Contains("最近验证可恢复", item.Detail);
    }

    [Fact]
    public async Task ChangedSessionFilesOfferPathConfirmationOnlyOnceAndNeverAfterIgnore()
    {
        await Seed("A");
        options.EnableSessionSavePathDetection = true;
        var path = Directory.CreateDirectory(Path.Combine(root, "Detected")).FullName;
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = "A",
            Name = "Synthetic", InstallDirectory = path, LastPlayedUtc = DateTime.UtcNow.AddMinutes(-1) } }, ct);
        for (var i = 0; i < 12; i++)
            await File.WriteAllTextAsync(Path.Combine(path, $"{i}.sav"), "synthetic");

        for (var pass = 0; pass < 3; pass++)
        {
            Reopen();
            if (pass == 2) Assert.True(await store.SetSaveCandidateStatusAsync("A", path, "Rejected", ct));
            var session = new GameSessionEventDto { PlayniteId = "A", GameName = "Synthetic" };
            await Call<GameSessionEventDto>(MessageTypes.GameSessionStarted, session);
            var snapshot = Path.Combine(options.DetectionSnapshotDirectory, session.SessionId + ".json");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!File.Exists(snapshot)) await Task.Delay(10, timeout.Token);
            for (var i = 0; i < 12; i++)
                await File.AppendAllTextAsync(Path.Combine(path, $"{i}.sav"), "+change");
            var exit = await Call<GameSessionStopResultDto>(MessageTypes.GameSessionStopped, session);
            Assert.False(exit.ProtectionPrompt?.ShouldPrompt ?? false);
            Assert.False(exit.ProtectionPrompt?.SaveRecognized ?? false);
            Assert.Equal(pass == 0, exit.ProtectionPrompt?.NeedsPathConfirmation ?? false);
            Assert.Equal(pass == 2 ? 0 : 1, (await store.GetSaveCandidateCountsAsync("A", ct)).Pending);
        }
    }

    [IsolatedLudusaviFact]
    public async Task IsolatedLudusaviPreviewDeferralAndLossOfFilesRetainLastCheckedVersion()
    {
        // Only use a test-provided binary, never an installed user configuration or manifest.
        var binary = Environment.GetEnvironmentVariable("GSC_SYNTHETIC_LUDUSAVI");
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        Assert.True(File.Exists(binary));
        var source = Path.Combine(root, "save.dat");
        await File.WriteAllTextAsync(source, "synthetic");
        var config = Directory.CreateDirectory(Path.Combine(root, "config")).FullName;
        await File.WriteAllTextAsync(Path.Combine(config, "manifest.yaml"), JsonSerializer.Serialize(
            new { Synthetic = new { files = new Dictionary<string, object> { [source] = new { } } } }));
        await File.WriteAllTextAsync(Path.Combine(config, "config.yaml"), "{\"release\":{\"check\":false}}");
        var script = Path.Combine(root, "isolated-ludusavi");
        await File.WriteAllTextAsync(script, "#!/bin/sh\nexport HOME=\"$PWD\" XDG_CONFIG_HOME=\"$PWD/config\"\nexec \"$GSC_SYNTHETIC_LUDUSAVI\" --config \"$PWD/config\" --no-manifest-update \"$@\"\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        options.LudusaviExecutable = script;
        await Seed("A");
        await store.SetGameMatchAsync("A", "Synthetic", 1, "test", ct);
        var prompt = (await Exit()).ProtectionPrompt;
        Assert.True(prompt?.ShouldPrompt, prompt?.Message);
        Assert.True(prompt!.SaveRecognized);
        Assert.False(Directory.Exists(options.LudusaviBackupDirectory) && Directory.EnumerateFiles(
            options.LudusaviBackupDirectory, "*", SearchOption.AllDirectories).Any());
        await Call<JsonElement>(MessageTypes.ProtectionPromptDecision,
            new ProtectionPromptDecisionDto { PlayniteId = "A", Choice = ProtectionPromptChoice.Later });
        Reopen();
        await store.RecordProtectionPromptObservationAsync("A", false, false, ct);
        Assert.False((await Exit()).ProtectionPrompt?.ShouldPrompt ?? false);
        await using (var db = new SqliteConnection($"Data Source={options.DatabasePath}"))
        {
            await db.OpenAsync(ct);
            using var command = db.CreateCommand();
            command.CommandText = "UPDATE protection_prompt_states SET last_prompt_utc=$utc WHERE playnite_id='A';";
            command.Parameters.AddWithValue("$utc", DateTime.UtcNow.AddDays(-8).ToString("O"));
            await command.ExecuteNonQueryAsync(ct);
        }
        Assert.True((await Exit()).ProtectionPrompt?.ShouldPrompt);
        await Call<JsonElement>(MessageTypes.ProtectionPromptDecision,
            new ProtectionPromptDecisionDto { PlayniteId = "A", Choice = ProtectionPromptChoice.NeverRemind });
        Reopen();
        Assert.False((await Exit()).ProtectionPrompt?.ShouldPrompt ?? false);
        var request = new BackupRequestDto { PlayniteIds = new() { "A" } };
        Assert.Equal("Ready", (await Call<BackupPreviewDto>(MessageTypes.PreviewBackup, request)).State);
        await Call<JsonElement>(MessageTypes.ApplyRecommendedProtection, new { playniteIds = new[] { "A" } });
        Assert.Equal(RecentProtectionIssueKind.NeverBackedUp, (await Assessment()).IssueKind);
        Assert.Equal(ProtectionPromptState.Dismissed, (await store.GetProtectionPromptRecordAsync("A", ct)).State);
        var time = DateTime.UtcNow.AddMinutes(-1);
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = "A", BackupId = "synthetic-index", CreatedUtc = time, FileCount = 1,
            RestoreReadiness = new RestoreReadinessDto { Status = RestoreReadinessStatus.Ready }
        }, "[]", ct);
        Assert.True((await Assessment()).IsProtected);
        File.Delete(source);
        var lost = await Call<BackupPreviewDto>(MessageTypes.PreviewBackup, request);
        Assert.NotEqual("Ready", lost.State);
        var item = await Assessment();
        Assert.False(item.IsProtected);
        Assert.Equal("待配置", item.StatusDisplay);
        var game = Assert.Single((await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { })).Games);
        Assert.Equal(time, game.LastBackupUtc);
        Assert.Equal(time, game.LastVerifiedBackupUtc);
        Assert.Equal(1, game.BackupVersionCount);
    }

    public void Dispose()
    {
        server.Dispose();
        host.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(root, true);
    }
}

internal sealed class IsolatedLudusaviFactAttribute : FactAttribute
{
    public IsolatedLudusaviFactAttribute()
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_LUDUSAVI")))
            Skip = "Requires an explicitly supplied Linux test binary and an isolated Ludusavi profile.";
    }
}
