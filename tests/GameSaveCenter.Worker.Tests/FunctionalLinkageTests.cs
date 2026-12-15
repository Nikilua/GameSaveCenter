using GameSaveCenter.Core.Services;
using System.Security.Cryptography;
using GameSaveCenter.Worker.Services;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

/// <summary>Real dispatcher, persistence and services; no hosted tasks, external providers or named pipes.</summary>
public sealed class FunctionalLinkageTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Tests", Guid.NewGuid().ToString("N"));
    private readonly string oldRoot, newRoot;
    private readonly WorkerOptions options;
    private IHost host = null!;
    private SqliteStateStore Store => host.Services.GetRequiredService<SqliteStateStore>();

    public FunctionalLinkageTests()
    {
        oldRoot = Path.Combine(root, "old");
        newRoot = Path.Combine(root, "new");
        options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "data"), LudusaviBackupDirectory = oldRoot,
            MediaArchiveDirectory = Path.Combine(root, "media"), EnableCloudUpload = false
        };
        Directory.CreateDirectory(options.DataDirectory);
        Directory.CreateDirectory(oldRoot);
        Directory.CreateDirectory(options.MediaArchiveDirectory);
        Start();
    }

    private void Start()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Logging.ClearProviders();
        Program.ConfigureServices(builder, options);
        builder.Services.AddSingleton<ILogger<GameSessionCoordinator>>(new ScheduleObserver(scheduleChanged));
        host = builder.Build();
        Store.InitializeAsync(default).GetAwaiter().GetResult();
    }

    private async Task<IpcEnvelope> Dispatch(string type, object payload)
    {
        var envelope = new IpcEnvelope { Type = type, PayloadJson = JsonSerializer.Serialize(payload, Json) };
        using var server = ActivatorUtilities.CreateInstance<NamedPipeServerService>(host.Services);
        var response = await server.DispatchClientRequestAsync(envelope, default);
        Assert.True(response.IsResponse);
        Assert.Equal(envelope.RequestId, response.RequestId);
        return response;
    }

    private async Task<T> Request<T>(string type, object payload)
    {
        var response = await Dispatch(type, payload);
        Assert.True(response.Success, response.ErrorCode + ": " + response.ErrorMessage);
        return JsonSerializer.Deserialize<T>(response.PayloadJson, Json)!;
    }

    private PathRemapRequestDto Move() => new() { OldRoot = oldRoot, NewRoot = newRoot, Confirmed = true };

    private async Task Seed(int count)
    {
        await using var db = new SqliteConnection("Data Source=" + options.DatabasePath);
        await db.OpenAsync();
        await using var command = db.CreateCommand();
        command.CommandText = """
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<$count)
            INSERT INTO backup_versions(backup_id,playnite_id,ludusavi_name,created_utc,total_bytes,file_count,archive_path)
            SELECT 'v'||i,'A','Synthetic','2026-12-01T00:00:00Z',1,1,
                CASE WHEN i=501 THEN $missing ELSE $exists END FROM n;
            """;
        command.Parameters.AddWithValue("$count", count);
        command.Parameters.AddWithValue("$exists", Path.Combine(oldRoot, "exists.zip"));
        command.Parameters.AddWithValue("$missing", Path.Combine(oldRoot, "missing.zip"));
        await command.ExecuteNonQueryAsync();
        Directory.CreateDirectory(newRoot);
        await File.WriteAllTextAsync(Path.Combine(newRoot, "exists.zip"), "unchanged");
    }

    [Fact]
    public async Task MissingTargetBeyondPreviewSampleIsCountedAndCannotSlipIntoApply()
    {
        await Seed(501);
        var preview = await Request<PathRemapPreviewDto>(MessageTypes.PreviewPathRemap, Move());
        var result = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(result.Success, result.PayloadJson);
        Assert.Equal("PATH_REMAP_TARGET_MISSING", result.ErrorCode);
        Assert.Equal(1, preview.MissingTargetCount);
        Assert.Contains(preview.Items, x => !x.TargetExists && x.NewPath == Path.Combine(newRoot, "missing.zip"));
        Assert.All(await Store.GetBackupVersionsAsync("A", default), v => Assert.StartsWith(oldRoot, v.ArchivePath));
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
    }

    [Fact]
    public async Task SettingsWriteFailureRollsBackIndexAndRuntime()
    {
        await Seed(1);
        Directory.CreateDirectory(options.RuntimeSettingsPath); // a file cannot replace this directory
        var response = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(response.Success);
        var row = Assert.Single(await Store.GetBackupVersionsAsync("A", default));
        Assert.Equal(Path.Combine(oldRoot, "exists.zip"), row.ArchivePath);
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(Path.Combine(newRoot, "exists.zip")));
    }

    [Fact]
    public async Task SettingsOnlyMissingDestinationNeedsExplicitConfirmation()
    {
        var preview = await Request<PathRemapPreviewDto>(MessageTypes.PreviewPathRemap, Move());
        var response = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(response.Success, response.PayloadJson);
        Assert.Equal("PATH_REMAP_TARGET_MISSING", response.ErrorCode);
        Assert.Equal(1, preview.MissingTargetCount);
        Assert.Contains(preview.Items, x => x.OldPath == oldRoot && x.NewPath == newRoot);
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
    }

    [Fact]
    public async Task RelativePathsNeverResolveAgainstWorkerDirectory()
    {
        var request = Move();
        request.NewRoot = "relative";
        var response = await Dispatch(MessageTypes.PreviewPathRemap, request);
        Assert.False(response.Success);
        Assert.Equal("PATH_REMAP_NOT_ABSOLUTE", response.ErrorCode);
    }

    [Fact]
    public async Task FingerprintBindsConfirmationToPreviewEvenWhenMissingTargetsWereAllowed()
    {
        await Seed(1);
        var move = Move();
        var preview = await Request<PathRemapPreviewDto>(MessageTypes.PreviewPathRemap, move);
        move.PreviewFingerprint = preview.PreviewFingerprint;
        move.ApplyMissingTargets = true;
        await File.WriteAllTextAsync(Path.Combine(newRoot, "other.zip"), "other");
        File.Move(Path.Combine(newRoot, "exists.zip"), Path.Combine(newRoot, "moved.zip"));
        var result = await Dispatch(MessageTypes.PathRemap, move);
        Assert.False(result.Success);
        Assert.Equal("PATH_REMAP_STALE", result.ErrorCode);
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
    }

    [Fact]
    public async Task SuccessfulMigrationReopensWithMatchingHistoryAndChecksNewArchive()
    {
        await Seed(1);
        var destination = Path.Combine(newRoot, "exists.zip");
        await using (var file = File.Create(destination))
        using (var archive = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create))
        using (var entry = archive.CreateEntry("save.dat").Open())
            entry.WriteByte(42);
        var original = await File.ReadAllBytesAsync(destination);
        var move = Move();
        var preview = await Request<PathRemapPreviewDto>(MessageTypes.PreviewPathRemap, move);
        move.PreviewFingerprint = preview.PreviewFingerprint;
        var result = await Request<PathRemapResultDto>(MessageTypes.PathRemap, move);
        Assert.Equal(1, result.AffectedRows);
        Assert.Single(result.UpdatedSettings);
        host.Dispose();
        options.LudusaviBackupDirectory = oldRoot;
        options.ReloadPersistedSettings();
        Start();
        Assert.Equal(newRoot, options.LudusaviBackupDirectory);
        var row = Assert.Single(await Store.GetBackupVersionsAsync("A", default));
        Assert.Equal(Path.Combine(newRoot, "exists.zip"), row.ArchivePath);
        var check = await Request<RestoreReadinessDto>(MessageTypes.ValidateRestoreReadiness,
            new RestoreReadinessRequestDto { PlayniteId = "A", BackupId = "v1" });
        Assert.True(check.ExtractSucceeded, check.Summary);
        Assert.Equal(1, check.ActualFileCount);
        Assert.Equal(RestoreReadinessStatus.Warning, check.Status); // no hash manifest, no false "ready"
        Assert.Equal(original, await File.ReadAllBytesAsync(row.ArchivePath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RuleSourcesRequireIndependentReview(bool managed)
    {
        await Seed(1);
        if (managed)
        {
            await using var db = new SqliteConnection("Data Source=" + options.DatabasePath);
            await db.OpenAsync();
            await using var command = db.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS managed_save_rules(playnite_id TEXT, path TEXT, path_key TEXT NOT NULL, recursive INTEGER, enabled INTEGER);
                INSERT INTO managed_save_rules(playnite_id,path,path_key,recursive,enabled) VALUES('A',$path,$key,1,0);
                """;
            command.Parameters.AddWithValue("$path", oldRoot);
            command.Parameters.AddWithValue("$key", oldRoot.ToUpperInvariant());
            await command.ExecuteNonQueryAsync();
        }
        else
        {
            var drafts = Directory.CreateDirectory(Path.Combine(options.DataDirectory, "CustomRuleDrafts"));
            await File.WriteAllTextAsync(Path.Combine(drafts.FullName, "old.json"), JsonSerializer.Serialize(new { path = oldRoot }));
        }
        var response = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(response.Success);
        Assert.Equal("PATH_REMAP_RULE_CONFLICT", response.ErrorCode);
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
        Assert.Equal(Path.Combine(oldRoot, "exists.zip"), Assert.Single(await Store.GetBackupVersionsAsync("A", default)).ArchivePath);
    }

    [Fact]
    public async Task SafeModeKeepsPreviewReadOnly()
    {
        await Seed(1);
        options.SafeModeEnabled = true;
        Assert.NotEmpty((await Request<PathRemapPreviewDto>(MessageTypes.PreviewPathRemap, Move())).Items);
        var result = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(result.Success);
        Assert.Equal("PATH_REMAP_SAFE_MODE", result.ErrorCode);
        Assert.False(Directory.Exists(Path.Combine(options.DataDirectory, "MetadataBackups")));
    }

    [Fact]
    public async Task MigrationCannotOrphanAnInterruptedRetentionMove()
    {
        var entry = await InterruptedMove();
        Directory.CreateDirectory(newRoot);
        var remap = await Dispatch(MessageTypes.PathRemap, Move());
        Assert.False(remap.Success, remap.PayloadJson);
        Assert.Equal("PATH_REMAP_QUARANTINE_CONFLICT", remap.ErrorCode);
        Assert.Equal(oldRoot, options.LudusaviBackupDirectory);
        Assert.Equal("recover me", await File.ReadAllTextAsync(entry.QuarantinePath));
    }

    private async Task<RetentionQuarantineEntryDto> InterruptedMove()
    {
        var batch = Guid.NewGuid().ToString("N");
        await Store.CreateRetentionQuarantineBatchAsync(batch, "synthetic-preview", default);
        var quarantine = Path.Combine(oldRoot, ".gsc-retention-quarantine", batch, "v1.pending");
        Directory.CreateDirectory(Path.GetDirectoryName(quarantine)!);
        await File.WriteAllTextAsync(quarantine, "recover me");
        var entry = new RetentionQuarantineEntryDto
        {
            EntryId = Guid.NewGuid().ToString("N"), BatchId = batch, PlayniteId = "A", BackupId = "v1",
            OriginalPath = Path.Combine(oldRoot, "v1.zip"), QuarantinePath = quarantine,
            FileBytes = new FileInfo(quarantine).Length, State = RetentionQuarantineState.Moved,
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        };
        await Store.CreateRetentionQuarantineEntryAsync(entry, default);
        return entry;
    }

    private void Restart()
    {
        host.Dispose();
        Start();
    }

    private Task AddGames() => Store.UpsertGamesAsync(new[]
    {
        new GameDescriptorDto { PlayniteId = "A", Name = "Synthetic", IsInstalled = true, KnownProcessNames = new() { "Fixture" } },
        new GameDescriptorDto { PlayniteId = "B", Name = "Synthetic", IsInstalled = true }
    }, default);

    [Fact]
    public async Task TemplateAppliedDuringSessionUpdatesNextPollAndExitWithoutChangingException()
    {
        options.EnableSessionSavePathDetection = false;
        await AddGames();
        var session = await Request<GameSessionEventDto>(MessageTypes.GameSessionStarted,
            new GameSessionEventDto { PlayniteId = "A", GameName = "Synthetic" });
        var template = await Request<BackupPolicyTemplateDto>(MessageTypes.SavePolicyTemplate, new PolicyTemplateSaveDto
        {
            Template = new() { Name = "paused", Policy = new() { Enabled = false, DuringPlayIntervalMinutes = 71 } }
        });
        await Request<JsonElement>(MessageTypes.UpdateGamePolicy,
            new GamePolicyUpdateDto { PlayniteId = "B", Policy = new() { Enabled = true, DuringPlayIntervalMinutes = 43 } });
        var request = new ApplyPolicyTemplateBatchDto { TemplateId = template.TemplateId, PlayniteIds = new() { "A", "A", "gone" } };
        var batch = await Request<ApplyPolicyTemplateBatchResultDto>(MessageTypes.ApplyPolicyTemplateBatch, request);
        Assert.Equal(2, batch.RequestedCount);
        Assert.Equal(1, batch.AppliedCount);
        Assert.Equal(1, batch.FailedCount);
        Assert.Equal("gone", Assert.Single(batch.Items, x => !x.Applied).PlayniteId);
        request.PlayniteIds = Enumerable.Range(1, 101).Select(n => n.ToString()).ToList();
        Assert.False((await Dispatch(MessageTypes.ApplyPolicyTemplateBatch, request)).Success);

        // Start only the coordinator's polling loop; no profile scan, pipes, or external processes.
        var sessions = host.Services.GetRequiredService<GameSessionCoordinator>();
        await sessions.StartAsync(CancellationToken.None);
        try { await scheduleChanged.Task.WaitAsync(TimeSpan.FromSeconds(8)); }
        finally { await sessions.StopAsync(CancellationToken.None); }
        var stop = await Request<GameSessionStopResultDto>(MessageTypes.GameSessionStopped, session);
        Assert.True(stop.Stopped);
        Assert.Equal(0, stop.ExpectedTaskCount);
        Restart();
        var a = await Request<BackupPolicyDto>(MessageTypes.GetGamePolicy, new GameQueryDto { PlayniteId = "A" });
        var b = await Request<BackupPolicyDto>(MessageTypes.GetGamePolicy, new GameQueryDto { PlayniteId = "B" });
        Assert.False(a.Enabled);
        Assert.Equal(71, a.DuringPlayIntervalMinutes);
        Assert.True(b.Enabled);
        Assert.Equal(43, b.DuringPlayIntervalMinutes);
    }

    private readonly TaskCompletionSource scheduleChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private sealed class ScheduleObserver(TaskCompletionSource changed) : ILogger<GameSessionCoordinator>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter)
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> fields &&
                fields.Any(pair => pair.Key == "State" && Equals(pair.Value, "disabled")))
                changed.TrySetResult();
        }
    }

    [Fact]
    public async Task CaseVariantExecutableReplacesThePreviousGameAcrossRestart()
    {
        await AddGames();
        foreach (var (game, exe) in new[] { ("A", "Fixture.exe"), ("B", "fixture.EXE") })
            await Request<ProcessMappingDto>(MessageTypes.SaveProcessMapping,
                new ProcessMappingDto { ExecutableName = exe, PlayniteId = game });
        Restart();
        var mapping = Assert.Single(await Request<List<ProcessMappingDto>>(MessageTypes.ListProcessMappings, new { }));
        Assert.Equal("B", mapping.PlayniteId);
        await Request<JsonElement>(MessageTypes.DeleteProcessMapping, new ProcessMappingDto { ExecutableName = "FIXTURE" });
        Assert.Empty(await Request<List<ProcessMappingDto>>(MessageTypes.ListProcessMappings, new { }));
    }

    [Fact]
    public async Task SavedMappingToUnavailableTargetDoesNotFallBackToSameNamedGame()
    {
        await AddGames();
        await Request<ProcessMappingDto>(MessageTypes.SaveProcessMapping,
            new ProcessMappingDto { ExecutableName = "Fixture.exe", PlayniteId = "B" });
        await using (var db = new SqliteConnection("Data Source=" + options.DatabasePath))
        {
            await db.OpenAsync();
            await using var command = db.CreateCommand();
            command.CommandText = "DELETE FROM games WHERE playnite_id='B';";
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }
        Restart();
        var all = await Request<List<ProcessMappingDto>>(MessageTypes.ListProcessMappings, new { });
        Assert.Equal("B", Assert.Single(all).PlayniteId);
        Assert.Contains("目标已移除", all[0].GameName);
        var map = ExternalGameProcessDetector.BuildEffectiveMap(await Store.GetGamesAsync(default), all);
        Assert.False(map.ContainsKey("Fixture"));
    }

    [Fact]
    public async Task RelocatedToolAndDeletedReferenceRemainBoundToExactGame()
    {
        await AddGames();
        var old = Path.Combine(oldRoot, "tool.exe");
        var next = Path.Combine(Directory.CreateDirectory(newRoot).FullName, "tool.exe");
        await File.WriteAllTextAsync(old, "old synthetic data");
        await File.WriteAllTextAsync(next, "new synthetic data");
        var tool = await Request<GameToolDto>(MessageTypes.ImportGameTool, new ImportGameToolRequestDto
        {
            PlayniteId = "A", ToolType = GameToolType.CustomExecutable, SourcePath = old,
            EntryFileName = "tool.exe", CopyIntoLibrary = false
        });
        await Request<GameToolDto>(MessageTypes.RelocateGameTool,
            new RelocateGameToolRequestDto { ToolId = tool.ToolId, SourcePath = next });
        Restart();
        var gameA = new GameQueryDto { PlayniteId = "A" };
        var reopened = Assert.Single(await Request<List<GameToolDto>>(MessageTypes.ListGameTools, gameA));
        Assert.Equal(next, reopened.ActiveVersion.EntryPath);
        Assert.Equal(newRoot, reopened.ActiveVersion.WorkingDirectory);
        Assert.True(reopened.ActiveVersion.IsAvailable);
        File.Delete(next);
        Restart();
        Assert.False(Assert.Single(await Request<List<GameToolDto>>(MessageTypes.ListGameTools, gameA)).ActiveVersion.IsAvailable);
        Assert.Empty(await Request<List<GameToolDto>>(MessageTypes.ListGameTools, new GameQueryDto { PlayniteId = "B" }));
        Assert.Equal("old synthetic data", await File.ReadAllTextAsync(old));
    }

    [Fact]
    public async Task RetentionRechecksExpiryThenAlignsCalendarHistoryAndExactReferences()
    {
        await AddGames();
        var first = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var id in new[] { "A", "B" })
        {
            var path = Path.Combine(oldRoot, id + ".zip");
            await File.WriteAllTextAsync(path, id);
            await Store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = id, LudusaviName = "Synthetic", BackupId = "v1", CreatedUtc = first.AddDays(7),
                FileCount = 1, TotalBytes = 1, ArchivePath = path, IsLocked = id == "B"
            }, "{}", default);
        }
        await Store.SetPolicyAsync("A", new BackupPolicyDto
            { KeepRecentAllHours = 0, KeepDailyDays = 0, KeepWeeklyWeeks = 0, KeepMonthlyMonths = 0 }, default);
        var query = new BackupCalendarQueryDto { PlayniteId = "A", UtcDayBoundaries = Enumerable.Range(0, 32).Select(x => first.AddDays(x)).ToList() };
        Assert.Equal(8, Assert.Single(await Request<List<BackupCalendarDayDto>>(MessageTypes.GetBackupCalendar, query)).Day);
        var expired = await Request<RetentionSimulationPreviewDto>(MessageTypes.PreviewRetentionSimulation, new { });
        Assert.Equal(1, expired.DeleteCandidateCount);
        Restart();
        static RetentionSimulationApplyRequestDto Apply(RetentionSimulationPreviewDto p) =>
            new() { Confirmed = true, PreviewId = p.PreviewId, PreviewGeneratedUtc = p.GeneratedUtc };
        Assert.Equal("RETENTION_PREVIEW_STALE", (await Dispatch(MessageTypes.ApplyRetentionSimulation, Apply(expired))).ErrorCode);
        Assert.Equal("A", await File.ReadAllTextAsync(Path.Combine(oldRoot, "A.zip")));
        var valid = await Request<RetentionSimulationPreviewDto>(MessageTypes.PreviewRetentionSimulation, new { });
        var result = await Request<RetentionSimulationResultDto>(MessageTypes.ApplyRetentionSimulation, Apply(valid));
        Assert.Equal(1, result.DeletedCount);
        Restart();
        Assert.False(File.Exists(Path.Combine(oldRoot, "A.zip")));
        Assert.Equal("B", await File.ReadAllTextAsync(Path.Combine(oldRoot, "B.zip")));
        Assert.Empty(await Request<List<BackupCalendarDayDto>>(MessageTypes.GetBackupCalendar, query));
        Assert.Empty((await Request<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "A", ExactBackupId = "v1" })).Items);
        var refs = await Request<WorklistReferenceQueryResultDto>(MessageTypes.ResolveWorklistReferences,
            new WorklistReferenceQueryDto { References = new()
            {
                new() { Kind = 1, StableObjectId = "v1|1:A|2:v1" },
                new() { Kind = 1, StableObjectId = "v1|1:B|2:v1" }
            } });
        Assert.Equal(WorklistReferenceState.NotFound, refs.References[0].State);
        Assert.Equal(WorklistReferenceState.Indexed, refs.References[1].State);
        Assert.Equal("B", refs.References[1].PlayniteId);
    }

    [Fact]
    public async Task QuarantineRecoveryRequiresExplicitConsentAndRestoresOriginalBytesOnly()
    {
        var entry = await InterruptedMove();
        var expected = SHA256.HashData(await File.ReadAllBytesAsync(entry.QuarantinePath));
        Restart();
        var request = new RetentionQuarantineRecoveryRequestDto { EntryId = entry.EntryId };
        var refused = await Dispatch(MessageTypes.RecoverRetentionQuarantine, request);
        Assert.Equal("RETENTION_RECOVERY_CONFIRMATION_REQUIRED", refused.ErrorCode);
        Assert.False(File.Exists(entry.OriginalPath));
        request.Confirmed = true;
        var result = await Request<RetentionQuarantineRecoverySummaryDto>(MessageTypes.RecoverRetentionQuarantine, request);
        Assert.Equal(1, result.RestoredCount);
        Assert.Equal(expected, SHA256.HashData(await File.ReadAllBytesAsync(entry.OriginalPath)));
        Assert.False(File.Exists(entry.QuarantinePath));
        Assert.Equal(RetentionQuarantineState.RecoveryRequired, Assert.Single(await Store.GetRetentionQuarantineEntriesAsync(default)).State);
    }

    [Fact]
    public async Task IgnoredMediaStaysIgnoredAcrossRescanThenFollowsTheFinalOwnerAndCover()
    {
        await AddGames();
        await Seed(1);
        options.EnableSteamMedia = options.EnableXboxGameBarMedia = options.EnableWindowsScreenshotMedia = options.EnablePlatformAdjacentMedia = false;
        var source = Directory.CreateDirectory(Path.Combine(root, "captures")).FullName;
        var original = Path.Combine(source, "capture.png");
        var archive = Path.Combine(Directory.CreateDirectory(Path.Combine(options.MediaArchiveDirectory, "_Inbox", "Pending")).FullName, "capture.png");
        var bytes = new byte[] { 1, 2, 4, 8, 16 };
        await File.WriteAllBytesAsync(original, bytes);
        await File.WriteAllBytesAsync(archive, bytes);
        await Store.AddMediaAsync(new MediaItemDto
        {
            MediaId = "m", Kind = MediaKind.Screenshot, Source = MediaSourceKind.Custom, ArchivePath = archive,
            OriginalPath = original, CapturedUtc = DateTime.UtcNow.AddMinutes(-2), SizeBytes = bytes.Length,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), ClassificationState = "Inbox",
            CloudState = "NotApplicable"
        }, default);
        await Request<MediaSourceRuleDto>(MessageTypes.AddMediaSource,
            new MediaSourceRuleDto { RootPath = source, PlayniteId = "A", SourceKind = MediaSourceKind.Custom, IncludePattern = "*.png" });
        var request = new MediaInboxBatchRequestDto { MediaIds = new() { "m" } };
        var ignored = await Request<MediaInboxBatchResultDto>(MessageTypes.IgnoreMediaBatch, request);
        Assert.Equal("Ignored", Assert.Single(ignored.UpdatedItems).ClassificationState);
        Restart();
        var scan = await Request<List<TaskStatusDto>>(MessageTypes.SyncMedia,
            new MediaSyncRequestDto { PlayniteIds = new() { "A" }, LocalOnly = true, IncludeUnassignedInbox = false });
        Assert.Equal(TaskState.Succeeded, Assert.Single(scan).State);
        Assert.Equal("m", Assert.Single((await Request<MediaPageDto>(MessageTypes.ListIgnoredMediaPage, new MediaQueryDto())).Items).MediaId);
        Assert.Empty(await Store.GetMediaGamesNeedingCloudUploadAsync(default));
        Assert.Single((await Request<MediaInboxBatchResultDto>(MessageTypes.RestoreIgnoredMediaBatch, request)).UpdatedItems);

        var preview = await Request<MediaClassificationPreviewDto>(MessageTypes.PreviewMediaClassification,
            new MediaClassificationPreviewRequestDto { MediaIds = request.MediaIds });
        var applied = await Request<MediaClassificationBatchResultDto>(MessageTypes.ApplyMediaClassification,
            new MediaClassificationApplyRequestDto { BatchId = preview.BatchId, HighConfidenceOnly = true });
        Assert.Equal(1, applied.AppliedCount);
        var cover = await Request<BackupCoverDto>(MessageTypes.SetBackupCover,
            new BackupCoverUpdateDto { PlayniteId = "A", BackupId = "v1", MediaId = "m" });
        Assert.Equal(BackupCoverState.Available, cover.State);
        Restart();
        var undo = await Request<MediaClassificationBatchResultDto>(MessageTypes.UndoMediaClassification,
            new MediaClassificationUndoRequestDto { BatchId = preview.BatchId });
        Assert.Equal(1, undo.UndoneCount);
        Assert.Empty(await Store.GetMediaGamesNeedingCloudUploadAsync(default));
        request.TargetPlayniteId = "B";
        var assigned = Assert.Single((await Request<MediaInboxBatchResultDto>(MessageTypes.ReassignMediaBatch, request)).UpdatedItems);
        Assert.Equal("B", assigned.PlayniteId);
        Restart();
        Assert.Equal(0, (await Request<MediaStorageSummaryDto>(MessageTypes.GetMediaSummary, new GameQueryDto { PlayniteId = "A" })).TotalCount);
        Assert.Equal(1, (await Request<MediaStorageSummaryDto>(MessageTypes.GetMediaSummary, new GameQueryDto { PlayniteId = "B" })).TotalCount);
        Assert.Equal("B", Assert.Single(await Store.GetMediaGamesNeedingCloudUploadAsync(default)));
        var stale = await Request<BackupCoverDto>(MessageTypes.GetBackupCover, new BackupCoverQueryDto { PlayniteId = "A", BackupId = "v1" });
        Assert.Equal(BackupCoverState.Reclassified, stale.State);
        Assert.Empty(stale.ArchivePath);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(original));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(assigned.ArchivePath));
    }

    private sealed class LocalRcloneFactAttribute : FactAttribute
    {
        public LocalRcloneFactAttribute()
        {
            if (!OperatingSystem.IsLinux() || !File.Exists(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")))
                Skip = "Requires opt-in isolated Linux Rclone executable.";
        }
    }

    [LocalRcloneFact]
    public async Task DeviceDecisionSurvivesRestartButNotAChangedVersionPair()
    {
        await AddGames();
        await Seed(1);
        options.RcloneExecutable = Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")!;
        options.RcloneDestination = Path.Combine(root, "mock-cloud");
        options.EnableCloudUpload = true;
        var remoteId = Guid.NewGuid().ToString("N");
        var directory = Directory.CreateDirectory(Path.Combine(options.RcloneDestination, remoteId, "DeviceState"));
        var remote = new DeviceStateSidecarDto
        {
            DeviceId = remoteId, DeviceName = "Synthetic remote",
            Backups = new() { new() { PlayniteId = "A", GameName = "Synthetic", BackupId = "remote-1", CreatedUtc = DateTime.UtcNow } }
        };
        var sidecar = Path.Combine(directory.FullName, remoteId + ".json");
        await File.WriteAllTextAsync(sidecar, JsonSerializer.Serialize(remote, Json));
        var sync = await Request<DeviceStateSyncResultDto>(MessageTypes.SyncDeviceStates, new { });
        var pair = Assert.Single(sync.Comparisons);
        Assert.Equal("v1", pair.LocalBackupId);
        Assert.Equal("remote-1", pair.RemoteBackupId);
        await Request<DeviceConflictDecisionDto>(MessageTypes.SaveDeviceConflictDecision, new DeviceConflictDecisionDto
        {
            PlayniteId = "A", RemoteDevice = remoteId, LocalBackupId = pair.LocalBackupId,
            RemoteBackupId = pair.RemoteBackupId, Decision = "KeepBoth"
        });
        Restart();
        var reopened = Assert.Single((await Request<DeviceStateSyncResultDto>(MessageTypes.SyncDeviceStates, new { })).Comparisons);
        Assert.Equal("KeepBoth", reopened.Decision);
        remote.Backups[0].BackupId = "remote-2";
        await File.WriteAllTextAsync(sidecar, JsonSerializer.Serialize(remote, Json));
        var changed = Assert.Single((await Request<DeviceStateSyncResultDto>(MessageTypes.SyncDeviceStates, new { })).Comparisons);
        Assert.Empty(changed.Decision);
        Assert.Equal("remote-1", changed.PreviousDecision!.RemoteBackupId);
        Assert.Empty(Directory.GetFiles(oldRoot));
        Assert.Equal("v1", Assert.Single(await Store.GetBackupVersionsAsync("A", default)).BackupId);
    }

    [Fact]
    public async Task MetadataRestoreAndRollbackReopenTheCorrespondingCandidateAndHistory()
    {
        await AddGames();
        await Seed(1);
        await Store.AddSaveCandidateAsync("A", oldRoot, 0.9, "[]", default);
        await Store.SetSaveCandidateStatusAsync("A", oldRoot, "Rejected", default);
        options.PersistNow();
        var backup = await Request<MetadataBackupResultDto>(MessageTypes.CreateMetadataBackup, new MetadataBackupCreateRequestDto());
        var move = Move();
        await Request<PathRemapResultDto>(MessageTypes.PathRemap, move);
        var restoreRequest = new MetadataRestoreRequestDto { PackagePath = backup.PackagePath, Confirmed = true };
        Assert.True((await Request<MetadataRestorePreviewDto>(MessageTypes.PreviewMetadataRestore, restoreRequest)).Valid);
        var restore = await Request<MetadataRestoreResultDto>(MessageTypes.ExecuteMetadataRestore, restoreRequest);
        Assert.True(restore.Restored);
        async Task AssertRoot(string path)
        {
            Restart();
            Assert.Equal(path, options.LudusaviBackupDirectory);
            var candidate = Assert.Single(await Store.GetSaveCandidatesAsync("A", default));
            Assert.Equal("Rejected", candidate.Status);
            Assert.Equal(path, candidate.Path);
            var row = Assert.Single(await Store.GetBackupVersionsAsync("A", default));
            Assert.Equal(Path.Combine(path, "exists.zip"), row.ArchivePath);
        }
        await AssertRoot(oldRoot);
        var result = await Request<MetadataRestoreRollbackResultDto>(MessageTypes.RollbackMetadataRestore,
            new MetadataRestoreRollbackRequestDto { Confirmed = true, PreRestorePath = restore.PreRestorePath });
        Assert.True(result.RolledBack);
        await AssertRoot(newRoot);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(Path.Combine(newRoot, "exists.zip")));
    }

    private sealed class LocalProviderFactAttribute : TheoryAttribute
    {
        public LocalProviderFactAttribute()
        {
            if (!OperatingSystem.IsLinux() || !File.Exists(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_LUDUSAVI")) ||
                !File.Exists(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")))
                Skip = "Requires opt-in isolated Linux Ludusavi and Rclone executables.";
        }
    }

    private async Task<string> ConfigureProviders()
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        const string match = "Synthetic A";
        await AddGames();
        options.EnableCloudUpload = true;
        options.RcloneExecutable = Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")!;
        options.RcloneDestination = Path.Combine(root, "mock-cloud");
        var config = Directory.CreateDirectory(Path.Combine(root, "config")).FullName;
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        await File.WriteAllTextAsync(Path.Combine(config, "manifest.yaml"), "{}");
        await File.WriteAllTextAsync(Path.Combine(config, "config.yaml"),
            $"customGames:\n  - name: {match}\n    files:\n      - '{source}/*.dat'\n");
        options.LudusaviExecutable = Path.Combine(root, "synthetic-ludusavi");
        await File.WriteAllTextAsync(options.LudusaviExecutable,
            $"#!/bin/sh\nexport HOME='{root}' XDG_CONFIG_HOME='{config}'\nexec \"$GSC_SYNTHETIC_LUDUSAVI\" --config '{config}' --no-manifest-update \"$@\"\n");
        File.SetUnixFileMode(options.LudusaviExecutable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        await Store.SetGameMatchAsync("A", match, 1, "key-a", default);
        await Store.SetPolicyAsync("A", new BackupPolicyDto { UploadAfterBackup = true }, default);
        return source;
    }

    [LocalProviderFact]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StagedVersionRequiresConsentThenRestoresAndUndoesUsingLockedSnapshot(bool mixedHistory)
    {
        const string match = "Synthetic A";
        var source = await ConfigureProviders();
        var file = Path.Combine(source, "save.dat");
        var outsider = Path.Combine(source, "unrelated.bin");
        await File.WriteAllTextAsync(outsider, "do not touch");
        await File.WriteAllTextAsync(file, "remote version");
        var first = Assert.Single(await Request<List<TaskStatusDto>>(MessageTypes.BackupGame,
            new BackupRequestDto { PlayniteIds = new() { "A" }, Force = true }));
        Assert.True(first.State == TaskState.Succeeded, first.ErrorCode + ": " + first.ErrorMessage);
        var version = Assert.Single(await Store.GetBackupVersionsAsync("A", default));
        var provider = host.Services.GetRequiredService<GameSaveCenter.Worker.Infrastructure.IRestoreClient>();
        if (mixedHistory)
        {
            foreach (var name in new[] { "locked differential", "unlocked differential" })
            {
                await Task.Delay(1100);
                await File.WriteAllTextAsync(file, name);
                var backup = Assert.Single(await Request<List<TaskStatusDto>>(MessageTypes.BackupGame,
                    new BackupRequestDto { PlayniteIds = new() { "A" }, Force = true }));
                Assert.True(backup.State == TaskState.Succeeded, backup.ErrorCode + ": " + backup.ErrorMessage);
                if (name == "locked differential")
                {
                    var diff = Assert.Single(await Store.GetBackupVersionsAsync("A", default), v => v.BackupId != version.BackupId);
                    Assert.True((await provider.EditBackupAsync(match, diff.BackupId, "keep", true, default)).Success);
                }
            }
        }
        async Task<Dictionary<string, (bool Locked, string Hash)>> Inventory()
        {
            var response = await provider.ListBackupsAsync(new[] { match }, default);
            Assert.True(response.Success && response.Json.HasValue, response.ErrorMessage);
            return LudusaviResultParser.ParseBackupList(response.Json!.Value, "A", match).ToDictionary(
                v => v.BackupId, v => (v.IsLocked, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(v.ArchivePath)))));
        }
        var originalHistory = await Inventory();
        Assert.Equal(mixedHistory ? 3 : 1, originalHistory.Count);
        if (mixedHistory)
        {
            var diffs = originalHistory.Where(x => x.Key.EndsWith("-diff.zip", StringComparison.Ordinal)).ToList();
            Assert.Equal(2, diffs.Count);
            Assert.Single(diffs, d => d.Value.Locked);
        }
        var staged = await Request<RemoteBackupStageResultDto>(MessageTypes.StageRemoteBackup,
            new RemoteBackupStageRequestDto { PlayniteId = "A", RemoteDevice = "Synthetic", RemoteDeviceId = options.DeviceId, BackupId = version.BackupId });
        await File.WriteAllTextAsync(file, "current version");
        var request = new RemoteRestoreRequestDto { StagingId = staged.StagingId, ConfirmedGameClosed = true };
        var declined = await Dispatch(MessageTypes.RestoreRemoteBackup, request);
        Assert.False(declined.Success);
        Assert.Equal("current version", await File.ReadAllTextAsync(file));
        Assert.Equal(originalHistory.Count, (await Store.GetBackupVersionsAsync("A", default)).Count);
        request.ConfirmedCurrentSnapshot = true;
        var restored = await Request<TaskStatusDto>(MessageTypes.RestoreRemoteBackup, request);
        Assert.True(restored.State == TaskState.Succeeded, restored.ErrorCode + ": " + restored.ErrorMessage);
        Assert.Equal("remote version", await File.ReadAllTextAsync(file));
        var before = Assert.Single(await Store.GetBackupVersionsAsync("A", default), x => x.IsPreRestore);
        Assert.True(before.IsLocked);
        Assert.True(File.Exists(before.ArchivePath), before.ArchivePath);
        var preRestoreHash = SHA256.HashData(await File.ReadAllBytesAsync(before.ArchivePath));
        Assert.DoesNotContain("-diff.zip", before.BackupId);
        Restart();
        provider = host.Services.GetRequiredService<GameSaveCenter.Worker.Infrastructure.IRestoreClient>();
        var postRestore = await Inventory();
        Assert.True(postRestore[before.BackupId].Locked);
        Assert.All(originalHistory, row => Assert.Equal(row.Value, postRestore[row.Key]));
        var undone = await Request<TaskStatusDto>(MessageTypes.UndoRestore, new GameQueryDto { PlayniteId = "A" });
        Assert.True(undone.State == TaskState.Succeeded, undone.ErrorCode + ": " + undone.ErrorMessage);
        Assert.Equal("current version", await File.ReadAllTextAsync(file));
        Assert.Equal("do not touch", await File.ReadAllTextAsync(outsider));
        Assert.Equal(preRestoreHash, SHA256.HashData(await File.ReadAllBytesAsync(before.ArchivePath)));
        var locked = (await Store.GetBackupVersionsAsync("A", default)).Where(v => v.IsPreRestore && v.IsLocked).ToList();
        Assert.Equal(2, locked.Count);
        Assert.All(locked, v => Assert.True(File.Exists(v.ArchivePath), v.ArchivePath));
        var afterUndo = await Inventory();
        Assert.All(postRestore, row => Assert.Equal(row.Value, afterUndo[row.Key]));
        Assert.All(locked, row => Assert.True(afterUndo[row.BackupId].Locked));
    }

    [LocalProviderFact]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FirstOrdinaryHistoryIsEmptyButAMissingTitleCannotPurgeAnIndexedVersion(bool indexed)
    {
        await ConfigureProviders();
        if (indexed)
            await Store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = "A", LudusaviName = "Synthetic A", BackupId = "prior", CreatedUtc = DateTime.UtcNow
            }, "[]", default);

        var page = await Request<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "A", ForceRefresh = true });
        if (indexed) Assert.Equal("prior", Assert.Single(page.Items).BackupId);
        else Assert.Empty(page.Items);
    }

    [LocalProviderFact]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task OrdinaryBackupNeverReplacesLockedHistoryWithTheLiveScan(bool returnToBase, bool missingIndex)
    {
        const string match = "Synthetic A";
        var source = await ConfigureProviders();
        options.EnableCloudUpload = false;
        options.DifferentialBackupLimit = 5;
        var file = Path.Combine(source, "save.dat");
        async Task<TaskStatusDto> Run() => Assert.Single(await Request<List<TaskStatusDto>>(MessageTypes.BackupGame,
            new BackupRequestDto { PlayniteIds = new() { "A" }, Force = true, Reason = "Manual" }));

        await File.WriteAllTextAsync(file, "base");
        var first = await Run();
        Assert.True(first.State == TaskState.Succeeded, first.ErrorCode + ": " + first.ErrorMessage);
        var full = Assert.Single(await Store.GetBackupVersionsAsync("A", default));
        Assert.Equal(4, full.TotalBytes);
        await File.WriteAllTextAsync(file, "locked differential");
        var second = await Run();
        Assert.True(second.State == TaskState.Succeeded, second.ErrorCode + ": " + second.ErrorMessage);
        var diff = Assert.Single(await Store.GetBackupVersionsAsync("A", default), v => v.BackupId != full.BackupId);
        Assert.EndsWith("-diff.zip", diff.BackupId);
        Assert.Equal(19, diff.TotalBytes);
        Assert.Equal(full.BackupId, diff.ParentBackupId);
        Assert.Equal(diff.BackupId, Assert.Single(second.SourceReferences, r => r.Kind == TaskSourceReferenceKind.BackupVersion).StableId);
        var provider = host.Services.GetRequiredService<GameSaveCenter.Worker.Infrastructure.IRestoreClient>();
        Assert.True((await provider.EditBackupAsync(match, diff.BackupId, "keep", true, default)).Success);
        var manifest = await Store.GetBackupManifestAsync("A", diff.BackupId, default);
        var hash = SHA256.HashData(await File.ReadAllBytesAsync(diff.ArchivePath));
        if (missingIndex)
        {
            // Simulate a crash after the provider saved the ZIP but before SQLite indexed it.
            await Store.DeleteBackupVersionAsync("A", diff.BackupId, default);
            await Task.Delay(1100);
        }
        if (returnToBase)
        {
            await File.WriteAllTextAsync(file, "base");
            options.EnableCloudUpload = true;
        }

        var task = await Run();
        Restart();
        var page = await Request<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "A", ForceRefresh = true });
        Assert.Equal(2, page.Items.Count);
        var reloaded = page.Items.Single(v => v.BackupId == diff.BackupId);
        Assert.True(reloaded.IsLocked);
        Assert.Equal("keep", reloaded.Comment);
        Assert.Equal(hash, SHA256.HashData(await File.ReadAllBytesAsync(reloaded.ArchivePath)));
        Assert.Equal(missingIndex ? 0 : diff.TotalBytes, reloaded.TotalBytes);
        Assert.Equal(missingIndex ? 0 : diff.FileCount, reloaded.FileCount);
        Assert.Equal(missingIndex ? "{}" : manifest, await Store.GetBackupManifestAsync("A", diff.BackupId, default));
        Assert.DoesNotContain(task.SourceReferences, r => r.Kind == TaskSourceReferenceKind.BackupVersion);
        Assert.False(Directory.Exists(options.RcloneDestination));
        if (returnToBase)
        {
            Assert.Equal(TaskState.Failed, task.State);
            Assert.Equal("BACKUP_VERSION_UNCONFIRMED", task.ErrorCode);
            Assert.Contains("未触发上传", task.ErrorMessage);
            Assert.Equal("Failed", task.BackupResult?.LocalState);
            Assert.Null(await Store.GetCloudTransferAsync("Backup:A", default));
            Assert.Null(await Store.GetCloudRetryAsync("A", default));
        }
        else
        {
            Assert.True(task.State == TaskState.Succeeded, task.ErrorCode + ": " + task.ErrorMessage);
            Assert.Contains("无变化", task.Message);
        }
    }

    [LocalProviderFact]
    [InlineData(0)]
    [InlineData(5)]
    public async Task RapidOrdinaryBackupsDoNotOverwriteEarlierVersionBytes(int differentialLimit)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        var source = await ConfigureProviders();
        options.EnableCloudUpload = false;
        options.DifferentialBackupLimit = differentialLimit;
        var file = Path.Combine(source, "save.dat");
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        // Keep writes back to back. Ludusavi ZIP names have only second precision.
        await Task.Delay(1050 - DateTime.UtcNow.Millisecond);
        foreach (var value in new[] { "first", "second", "third" })
        {
            await File.WriteAllTextAsync(file, value);
            var task = Assert.Single(await Request<List<TaskStatusDto>>(MessageTypes.BackupGame,
                new BackupRequestDto { PlayniteIds = new() { "A" }, Force = true }));
            Assert.True(task.State == TaskState.Succeeded, task.ErrorCode + ": " + task.ErrorMessage);
            var rows = await Store.GetBackupVersionsAsync("A", default);
            Assert.Equal(expected.Count + 1, rows.Count);
            foreach (var row in rows)
            {
                var hash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(row.ArchivePath)));
                if (expected.TryGetValue(row.BackupId, out var previous)) Assert.Equal(previous, hash);
                else expected.Add(row.BackupId, hash);
            }
        }
        Assert.Equal(3, expected.Count);
    }

    [Fact]
    public async Task ResendingPluginSettingsAfterRemapDoesNotUndoCommittedDirectory()
    {
        await Seed(1);
        var plugin = options.ToDto();
        var result = await Request<PathRemapResultDto>(MessageTypes.PathRemap, Move());
        Assert.Equal(newRoot, options.LudusaviBackupDirectory);
        var persisted = 0;
        Assert.True(PathRemapSettingsSync.Apply(result, plugin, path => plugin.LudusaviBackupDirectory = path,
            path => plugin.MediaArchiveDirectory = path, () => persisted++));
        Assert.Equal(1, persisted);
        // Same update issued by the next quick backup or synchronization.
        await Request<WorkerSettingsSnapshotDto>(MessageTypes.UpdateSettings, plugin);
        options.ReloadPersistedSettings();
        Restart();
        Assert.Equal(newRoot, options.LudusaviBackupDirectory);
        Assert.Equal(Path.Combine(newRoot, "exists.zip"), Assert.Single(await Store.GetBackupVersionsAsync("A", default)).ArchivePath);
    }

    [Fact]
    public async Task DirectorySyncPreservesConcurrentEditsAndKeepsUpdatedRuntimeOnSaveFailure()
    {
        await Seed(1);
        options.MediaArchiveDirectory = Path.Combine(oldRoot, "media");
        Directory.CreateDirectory(Path.Combine(newRoot, "media"));
        var client = options.ToDto();
        var result = await Request<PathRemapResultDto>(MessageTypes.PathRemap, Move());
        var overridePath = Path.Combine(root, "independent-edit");
        client.MediaArchiveDirectory = overridePath;
        var persisted = 0;
        Assert.False(PathRemapSettingsSync.Apply(result, client, path => client.LudusaviBackupDirectory = path,
            path => client.MediaArchiveDirectory = path, () => persisted++));
        Assert.Equal(1, persisted);
        Assert.Equal(overridePath, client.MediaArchiveDirectory);
        Assert.Equal(newRoot, client.LudusaviBackupDirectory);
        client.MediaArchiveDirectory = Path.Combine(oldRoot, "media");
        Assert.Throws<IOException>(() => PathRemapSettingsSync.Apply(result, client,
            path => client.LudusaviBackupDirectory = path, path => client.MediaArchiveDirectory = path,
            () => throw new IOException("synthetic persistence failure")));
        Assert.Equal(Path.Combine(newRoot, "media"), client.MediaArchiveDirectory);
        await Request<WorkerSettingsSnapshotDto>(MessageTypes.UpdateSettings, client);
        Assert.Equal(newRoot, options.LudusaviBackupDirectory);
        Assert.Equal(Path.Combine(newRoot, "media"), options.MediaArchiveDirectory);
    }

    public void Dispose()
    {
        host.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(root, true); } catch { }
    }
}
