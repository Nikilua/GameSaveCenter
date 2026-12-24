using System.Text.Json;
using System.Threading.Channels;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class V3SavePolicyLinkageTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string root = Path.Combine(Path.GetTempPath(), "gsc-v3-policy-" + Guid.NewGuid().ToString("N"));
    private readonly ScheduleObserver observer = new();
    private WorkerOptions options;
    private IHost host = null!;
    private SqliteStateStore Store => host.Services.GetRequiredService<SqliteStateStore>();

    public V3SavePolicyLinkageTests()
    {
        options = CreateOptions();
        StartHost();
    }

    [Fact]
    public async Task UnsavedGameFollowsLiveDefaultButSameNameExplicitGameDoesNot()
    {
        await Seed("A", "B");
        await SaveExplicitPolicy("B");
        await ChangeDefault(47);
        await VerifyEffective("A", 47, false);
        await VerifyEffective("B", 30, true);
        Assert.Equal("B", Assert.Single(await Store.GetAllPoliciesAsync(default)).Key);

        await Call<GameSessionEventDto>(MessageTypes.GameSessionStarted, new GameSessionEventDto { PlayniteId = "A", GameName = "Same game" });
        Assert.Equal(47, await observer.Started.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8)));
        await Call<GameSessionEventDto>(MessageTypes.GameSessionStarted, new GameSessionEventDto { PlayniteId = "B", GameName = "Same game" });
        Assert.Equal(30, await observer.Started.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8)));

        // Start only the real session polling loop. The configured intervals
        // exceed the test lifetime, so no backup or media process is started.
        await ChangeDefault(53);
        var coordinator = host.Services.GetRequiredService<GameSessionCoordinator>();
        await coordinator.StartAsync(default);
        try { Assert.Equal(53, await observer.Changed.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8))); }
        finally { await coordinator.StopAsync(default); }

        RestartFromDisk();
        await VerifyEffective("A", 53, false);
        await VerifyEffective("B", 30, true);
        var explicitRow = Assert.Single(await Store.GetAllPoliciesAsync(default));
        Assert.Equal("B", explicitRow.Key);
        Assert.False(explicitRow.Value.BackupDuringPlay);
        Assert.True(explicitRow.Value.SyncMediaDuringPlay);
        Assert.True(explicitRow.Value.UploadAfterBackup); // per-game preference is not global authorization
        Assert.False(options.EnableCloudUpload);
        Assert.Empty(await Store.GetRecentTasksAsync(10, default));
    }

    [Fact]
    public async Task RecommendedProtectionMaterializesOnlyItsTargetsAtTheirEffectiveIntervals()
    {
        await Seed("A", "B", "C", "D");
        await SaveExplicitPolicy("B");
        await ChangeDefault(47);
        var batch = await Call<ApplyRecommendedProtectionResultDto>(MessageTypes.ApplyRecommendedProtection, new { playniteIds = new[] { "A", "B" } });
        Assert.Equal(new[] { "A", "B" }, batch.AppliedIds);
        Assert.Equal(0, batch.FailedCount);
        var first = await Call<JsonElement>(MessageTypes.ProtectionPromptDecision, new ProtectionPromptDecisionDto
        {
            PlayniteId = "C",
            Choice = ProtectionPromptChoice.EnableRecommended
        });
        Assert.True(first.GetProperty("updated").GetBoolean());
        await ChangeDefault(53);
        RestartFromDisk();

        await VerifyEffective("A", 47, true);
        await VerifyEffective("B", 30, true);
        await VerifyEffective("C", 47, true);
        await VerifyEffective("D", 53, false);
        var rows = await Store.GetAllPoliciesAsync(default);
        Assert.Equal(new[] { "A", "B", "C" }, rows.Keys.OrderBy(x => x));
        Assert.False(rows["A"].UploadAfterBackup);
        Assert.True(rows["B"].UploadAfterBackup);
        Assert.False(rows["C"].UploadAfterBackup);
        Assert.Equal(BackupAnomalyProtectionLevel.Strict, rows["B"].AnomalyProtectionLevel);
    }

    [Fact]
    public async Task LatestStartedBackupAndEnabledDirectoryCountIgnoreOtherGamesQueuedAndUnconfirmed()
    {
        await Seed("A", "B");
        var first = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
        await AddTask("A", "Backup", TaskState.Succeeded, first, first.AddMinutes(1));
        await AddTask("A", "Backup", TaskState.Failed, first.AddMinutes(2), first.AddMinutes(3));
        await AddTask("A", "Backup", TaskState.Queued, first.AddMinutes(4), null);
        await AddTask("A", "MediaSync", TaskState.Succeeded, first.AddMinutes(5), first.AddMinutes(6));
        await AddTask("B", "Backup", TaskState.Succeeded, first.AddMinutes(7), first.AddMinutes(8));

        var rules = new ManagedRuleSet("A", "Synthetic", true, 0, new());
        var path = Path.Combine(root, "first");
        await Store.CommitManagedRuleAsync(rules, new ManagedSaveRuleRequestDto { Path = path, Action = "Enable" }, default);
        rules = (await Store.GetManagedRulesAsync("A", default))!;
        var secondPath = Path.Combine(root, "second");
        await Store.CommitManagedRuleAsync(rules, new ManagedSaveRuleRequestDto { Path = secondPath, Action = "Enable" }, default);
        rules = (await Store.GetManagedRulesAsync("A", default))!;
        await Store.CommitManagedRuleAsync(rules, new ManagedSaveRuleRequestDto { Path = secondPath, Action = "Disable" }, default);
        var candidate = Path.Combine(root, "draft");
        await Store.AddSaveCandidateAsync("A", candidate, .75, "[]", default);
        await Store.SetSaveCandidateStatusAsync("A", candidate, "Accepted", default);

        var snapshot = await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { });
        var a = Assert.Single(snapshot.Games, x => x.PlayniteId == "A");
        var b = Assert.Single(snapshot.Games, x => x.PlayniteId == "B");
        Assert.Equal(first.AddMinutes(3), a.LastStartedBackupUtc);
        Assert.Equal(TaskState.Failed, a.LastStartedBackupState);
        Assert.Null(a.LastBackupUtc);
        Assert.Equal(1, a.EnabledManagedSaveRuleCount);
        Assert.Equal(first.AddMinutes(8), b.LastStartedBackupUtc);
        Assert.Equal(TaskState.Succeeded, b.LastStartedBackupState);
        Assert.Equal(0, b.EnabledManagedSaveRuleCount);
    }

    private WorkerOptions CreateOptions() => new()
    {
        DataDirectory = Path.Combine(root, "data"),
        LudusaviBackupDirectory = Path.Combine(root, "backups"),
        LudusaviExecutable = Path.Combine(root, "not-installed-ludusavi"),
        MediaArchiveDirectory = Path.Combine(root, "media"),
        EnableSessionSavePathDetection = false,
        EnableMediaSync = false,
        EnableCloudUpload = false
    };

    private void StartHost()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Logging.ClearProviders();
        Program.ConfigureServices(builder, options);
        builder.Services.AddSingleton<ILogger<GameSessionCoordinator>>(observer);
        host = builder.Build();
        Store.InitializeAsync(default).GetAwaiter().GetResult();
    }

    private void RestartFromDisk()
    {
        host.Dispose();
        options = CreateOptions();
        options.ReloadPersistedSettings();
        StartHost();
    }

    private Task Seed(params string[] ids) => Store.UpsertGamesAsync(ids.Select(id =>
        new GameDescriptorDto { PlayniteId = id, Name = "Same game" }).ToList(), default);

    private Task AddTask(string game, string kind, TaskState state, DateTime created, DateTime? started)
        => Store.AddOrUpdateTaskAsync(new TaskStatusDto
        {
            TaskId = Guid.NewGuid().ToString("N"), GameId = game, TaskType = kind, State = state,
            CreatedUtc = created, StartedUtc = started
        }, default);

    private Task<JsonElement> SaveExplicitPolicy(string id) => Call<JsonElement>(MessageTypes.UpdateGamePolicy,
        new GamePolicyUpdateDto
        {
            PlayniteId = id,
            Policy = new BackupPolicyDto
            {
                Enabled = true, BackupDuringPlay = false, SyncMediaDuringPlay = true,
                DuringPlayIntervalMinutes = 30, UploadAfterBackup = true,
                AnomalyProtectionLevel = BackupAnomalyProtectionLevel.Strict
            }
        });

    private async Task ChangeDefault(int interval)
    {
        var settings = options.ToDto();
        settings.DefaultBackupIntervalMinutes = interval;
        var written = await Call<WorkerSettingsSnapshotDto>(MessageTypes.UpdateSettings, settings);
        Assert.Equal(interval, written.DefaultBackupIntervalMinutes);
    }

    private async Task VerifyEffective(string id, int interval, bool explicitPolicy)
    {
        var read = await Call<BackupPolicyDto>(MessageTypes.GetGamePolicy, new GameQueryDto { PlayniteId = id });
        Assert.Equal(interval, read.DuringPlayIntervalMinutes);
        var snapshot = await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { });
        var projected = Assert.Single(snapshot.Games, x => x.PlayniteId == id);
        Assert.Equal(interval, projected.Policy.DuringPlayIntervalMinutes);
        Assert.Equal(explicitPolicy, projected.HasExplicitBackupPolicy);
    }

    private async Task<T> Call<T>(string type, object payload)
    {
        using var server = ActivatorUtilities.CreateInstance<NamedPipeServerService>(host.Services);
        var response = await server.DispatchClientRequestAsync(new IpcEnvelope { Type = type, PayloadJson = JsonSerializer.Serialize(payload, Json) }, default);
        Assert.True(response.Success, response.ErrorCode + ": " + response.ErrorMessage);
        return JsonSerializer.Deserialize<T>(response.PayloadJson, Json)!;
    }

    public void Dispose()
    {
        host.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(root, true); } catch { }
    }

    private sealed class ScheduleObserver : ILogger<GameSessionCoordinator>
    {
        public Channel<int> Started { get; } = Channel.CreateUnbounded<int>();
        public Channel<int> Changed { get; } = Channel.CreateUnbounded<int>();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? error, Func<TState, Exception?, string> formatter)
        {
            if (state is not IEnumerable<KeyValuePair<string, object?>> fields) return;
            var interval = fields.FirstOrDefault(x => x.Key == "IntervalMinutes").Value;
            if (interval is not int minutes) return;
            var template = fields.FirstOrDefault(x => x.Key == "{OriginalFormat}").Value as string;
            if (template?.StartsWith("Session started", StringComparison.Ordinal) == true) Started.Writer.TryWrite(minutes);
            if (template?.StartsWith("Timed backup schedule changed", StringComparison.Ordinal) == true) Changed.Writer.TryWrite(minutes);
        }
    }
}
