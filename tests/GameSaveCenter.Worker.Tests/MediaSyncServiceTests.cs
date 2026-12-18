using System.Security.Cryptography;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class MediaSyncServiceTests : IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"GameSaveCenter.Tests",Guid.NewGuid().ToString("N"));
    private readonly WorkerOptions options;
    private readonly SqliteStateStore store;

    public MediaSyncServiceTests()
    {
        options=new WorkerOptions
        {
            DataDirectory=root,
            LudusaviBackupDirectory=Path.Combine(root,"Saves"),
            MediaArchiveDirectory=Path.Combine(root,"Media")
        };
        store=new SqliteStateStore(options,NullLogger<SqliteStateStore>.Instance);
        store.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task MediaSourcePreviewIsBoundedReadOnlyAndExplainsMatchesAndExclusions()
    {
        var sourceRoot = Path.Combine(root, "PreviewSource");
        Directory.CreateDirectory(Path.Combine(sourceRoot, "nested"));
        var matchedPath = Path.Combine(sourceRoot, "match.png");
        var patternExcludedPath = Path.Combine(sourceRoot, "other.jpg");
        var typeExcludedPath = Path.Combine(sourceRoot, "notes.txt");
        await File.WriteAllTextAsync(matchedPath, "png sample");
        await File.WriteAllTextAsync(patternExcludedPath, "jpg sample");
        await File.WriteAllTextAsync(typeExcludedPath, "not media");

        var service = CreateService();
        var result = await service.PreviewMediaSourceRuleAsync(new MediaSourcePreviewRequestDto
        {
            RootPath = sourceRoot,
            IncludePattern = "*.png",
            MaxItems = 10,
            MaxScannedEntries = 20,
            TimeoutMs = 1000
        }, CancellationToken.None);

        Assert.Equal("Completed", result.State);
        Assert.Equal(3, result.ScannedCount);
        Assert.Equal(1, result.MatchedCount);
        Assert.Equal(2, result.ExcludedCount);
        Assert.Contains(result.Items, item => item.Included && item.FileName == "match.png" && item.Reason.Contains("命中文件模式", StringComparison.Ordinal));
        Assert.Contains(result.Items, item => !item.Included && item.Reason.Contains("未命中文件模式", StringComparison.Ordinal));
        Assert.Contains(result.Items, item => !item.Included && item.Reason.Contains("不是支持的截图或录像格式", StringComparison.Ordinal));
        Assert.Empty(await store.GetMediaSourcesAsync(string.Empty, CancellationToken.None));
        Assert.True(File.Exists(matchedPath));
        Assert.True(File.Exists(patternExcludedPath));
        Assert.True(File.Exists(typeExcludedPath));

        var budgeted = await service.PreviewMediaSourceRuleAsync(new MediaSourcePreviewRequestDto
        {
            RootPath = sourceRoot,
            IncludePattern = "*",
            MaxItems = 10,
            MaxScannedEntries = 1,
            TimeoutMs = 1000
        }, CancellationToken.None);

        Assert.Equal("Partial", budgeted.State);
        Assert.True(budgeted.ScanTruncated);
        Assert.Equal(1, budgeted.ScannedCount);
        Assert.Single(budgeted.Items);
    }

    [Fact]
    public async Task RestoreIgnoredBatchMovesArchiveCopyBackToPendingWithoutDeletingOriginal()
    {
        var originalPath=Path.Combine(root,"Captures","capture.png");
        var ignoredPath=Path.Combine(options.MediaArchiveDirectory,"_Inbox","Ignored","Screenshots","2026","08","capture.png");
        var content=new byte[] { 1, 2, 3, 4, 5 };
        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(ignoredPath)!);
        await File.WriteAllBytesAsync(originalPath,content);
        await File.WriteAllBytesAsync(ignoredPath,content);

        var hash=Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        await store.AddMediaAsync(new MediaItemDto
        {
            MediaId="ignored-media",
            Kind=MediaKind.Screenshot,
            Source=MediaSourceKind.Custom,
            ArchivePath=ignoredPath,
            OriginalPath=originalPath,
            CapturedUtc=new DateTime(2026,8,23,10,20,30,DateTimeKind.Utc),
            SizeBytes=content.Length,
            Sha256=hash,
            ClassificationState="Ignored",
            ClassificationReason="用户已忽略",
            CloudState="NotApplicable"
        },CancellationToken.None);

        var service=CreateService();
        var result=await service.RestoreIgnoredBatchAsync(new MediaInboxBatchRequestDto
        {
            MediaIds=new List<string>{"ignored-media"}
        },CancellationToken.None);

        Assert.Single(result.UpdatedItems);
        Assert.Empty(result.Failures);
        var restoredPath=result.UpdatedItems[0].ArchivePath;
        Assert.True(File.Exists(restoredPath));
        Assert.False(File.Exists(ignoredPath));
        Assert.True(File.Exists(originalPath));
        Assert.Equal(content,await File.ReadAllBytesAsync(restoredPath));
        var restored=await store.GetMediaByIdAsync("ignored-media",CancellationToken.None);
        Assert.Equal("Inbox",restored!.ClassificationState);
        Assert.Equal("用户撤销忽略，待重新归类",restored.ClassificationReason);
    }

    [Fact]
    public async Task InboxBatchKeepsPerItemFailureAndDoesNotRepeatSuccessfulItem()
    {
        var media = await AddInboxMediaAsync("partial-ignore-media", Path.Combine(root, "Captures", "partial.png"), DateTime.UtcNow);

        var result = await CreateService().IgnoreBatchAsync(new MediaInboxBatchRequestDto
        {
            MediaIds = new List<string> { media.MediaId, "missing-ignore-media" }
        }, CancellationToken.None);

        Assert.Single(result.UpdatedItems);
        Assert.Equal(media.MediaId, result.UpdatedItems[0].MediaId);
        var failure = Assert.Single(result.Failures);
        Assert.Equal("missing-ignore-media", failure.MediaId);
        Assert.NotEqual(string.Empty, failure.ErrorMessage);
        Assert.Equal("Ignored", (await store.GetMediaByIdAsync(media.MediaId, CancellationToken.None))!.ClassificationState);
    }

    [Fact]
    public async Task InboxReassignDiskFailureKeepsTheFailedItemForRetryWithoutRepeatingSuccess()
    {
        var success = await PrepareClassificationAsync("manual-batch-success");
        var blocked = await PrepareClassificationAsync("manual-batch-blocked-target");
        Assert.NotEqual(success.Media.Sha256, blocked.Media.Sha256);
        await store.UpsertGamesAsync(new GameDescriptorDto[]
        {
            new() { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam },
            new() { PlayniteId = "game-2", Name = "Alpha Quest", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        // A directory occupying the exact target file path produces a real write failure on both platforms.
        Directory.CreateDirectory(blocked.AppliedPath);
        var service = CreateService();

        var partial = await service.ReassignBatchAsync(new MediaInboxBatchRequestDto
        {
            TargetPlayniteId = "game-1",
            MediaIds = new() { success.Media.MediaId, blocked.Media.MediaId }
        }, CancellationToken.None);

        Assert.Equal(success.Media.MediaId, Assert.Single(partial.UpdatedItems).MediaId);
        Assert.Equal(blocked.Media.MediaId, Assert.Single(partial.Failures).MediaId);
        Assert.Equal(blocked.Media.MediaId, Assert.Single(await store.GetUnassignedMediaAsync(10, CancellationToken.None)).MediaId);
        Assert.Equal(blocked.Media.Sha256, await ReadHashAsync(blocked.InboxPath));
        Assert.Equal(success.Media.Sha256, await ReadHashAsync(success.AppliedPath));
        Assert.Empty(Directory.GetFiles(options.MediaArchiveDirectory, "*.partial", SearchOption.AllDirectories));
        Assert.Empty(await store.GetMediaAsync("game-2", 10, CancellationToken.None));

        Directory.Delete(blocked.AppliedPath);
        var retry = await service.ReassignBatchAsync(new MediaInboxBatchRequestDto
        {
            TargetPlayniteId = "game-1",
            MediaIds = partial.Failures.Select(x => x.MediaId).ToList()
        }, CancellationToken.None);

        Assert.Equal(blocked.Media.MediaId, Assert.Single(retry.UpdatedItems).MediaId);
        Assert.Empty(retry.Failures);
        Assert.Empty(await store.GetUnassignedMediaAsync(10, CancellationToken.None));
        Assert.Equal(2, (await store.GetMediaAsync("game-1", 10, CancellationToken.None)).Count);
        Assert.Empty(await store.GetMediaAsync("game-2", 10, CancellationToken.None));
        foreach (var item in new[] { success, blocked })
        {
            Assert.Equal(item.Media.Sha256, await ReadHashAsync(item.AppliedPath));
            Assert.Equal(item.Media.Sha256, await ReadHashAsync(item.Media.OriginalPath));
        }
    }

    [Fact]
    public async Task InboxReassignAuditFailureDoesNotMarkCommittedItemAsRetryable()
    {
        var item = await PrepareClassificationAsync("manual-batch-audit");
        await ExecuteSqlAsync(@"CREATE TRIGGER fail_manual_media_audit
BEFORE INSERT ON audit_log
BEGIN SELECT RAISE(ABORT, 'injected audit failure'); END;");
        var auditLog = new ReassignErrorLogger();
        var result = await CreateService(logger: auditLog).ReassignBatchAsync(new MediaInboxBatchRequestDto
        {
            TargetPlayniteId = "game-1",
            MediaIds = new() { item.Media.MediaId }
        }, CancellationToken.None);

        var stored = await store.GetMediaByIdAsync(item.Media.MediaId, CancellationToken.None);
        Assert.Equal("Assigned", stored!.ClassificationState);
        Assert.Equal("game-1", stored.PlayniteId);
        Assert.Equal(item.Media.Sha256, await ReadHashAsync(item.AppliedPath));
        Assert.Equal(item.Media.MediaId, Assert.Single(result.UpdatedItems).MediaId);
        Assert.Empty(result.Failures);
        Assert.Equal(item.Media.Sha256, await ReadHashAsync(item.Media.OriginalPath));
        Assert.False(File.Exists(item.InboxPath));
        Assert.Contains(auditLog.Errors, x => x is SqliteException && x.Message.Contains("injected audit failure"));
    }

    private sealed class ReassignErrorLogger : ILogger<MediaSyncService>
    {
        public List<Exception> Errors { get; } = new();
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel) && exception is not null) Errors.Add(exception);
        }
    }

    private static async Task<string> ReadHashAsync(string path)
        => Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).ToLowerInvariant();

    [Fact]
    public async Task UserMediaRetryReportsPolicyPauseWithoutStartingMediaSync()
    {
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "policy-game", Name = "Policy Game", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);

        var result = await CreateService().RetryCloudUploadForUserAsync("policy-game", CancellationToken.None);

        Assert.Equal(MediaCloudRetryOutcome.PausedByPolicy, result.Outcome);
        Assert.Null(result.Task);
        Assert.Contains("策略", result.Message);
    }

    [Fact]
    public async Task UserMediaRetryReportsUnavailableCloudWithoutSubmittingTask()
    {
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "cloud-disabled-game", Name = "Cloud Disabled Game", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        await store.SetPolicyAsync("cloud-disabled-game", new BackupPolicyDto { UploadAfterBackup = true }, CancellationToken.None);
        options.EnableCloudUpload = false;

        var result = await CreateService().RetryCloudUploadForUserAsync("cloud-disabled-game", CancellationToken.None);

        Assert.Equal(MediaCloudRetryOutcome.CannotSubmit, result.Outcome);
        Assert.Equal("RCLONE_NOT_CONFIGURED", result.ErrorCode);
        Assert.Null(result.Task);
        Assert.Contains("云端", result.Message);
    }

    [Fact]
    public async Task MissingConfiguredMediaSourceFailsTaskInsteadOfLookingLikeAnEmptyScan()
    {
        var game = new GameDescriptorDto
        {
            PlayniteId = "missing-media-source-game",
            Name = "Missing Media Source Game",
            Platform = GamePlatformKind.Unknown
        };
        await store.UpsertGamesAsync(new[] { game }, CancellationToken.None);
        options.EnableSteamMedia = false;
        options.EnablePlatformAdjacentMedia = false;
        options.EnableCustomMedia = true;
        var missingSource = Path.Combine(root, "消失的媒体来源", "Captures");
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "missing-media-source-rule",
            PlayniteId = game.PlayniteId,
            RootPath = missingSource,
            IncludePattern = "*.png",
            SourceKind = MediaSourceKind.Custom,
            Enabled = true,
            SharedDirectory = false
        }, CancellationToken.None);

        var tasks = await CreateService().SyncAsync(new MediaSyncRequestDto
        {
            PlayniteIds = new List<string> { game.PlayniteId },
            IncludeUnassignedInbox = false
        }, CancellationToken.None);

        var task = Assert.Single(tasks);
        Assert.Equal(TaskState.Failed, task.State);
        Assert.Equal("MEDIA_SOURCE_UNAVAILABLE", task.ErrorCode);
        Assert.Contains(missingSource, task.ErrorMessage, StringComparison.Ordinal);
        Assert.Empty(await store.GetMediaAsync(game.PlayniteId, 50, CancellationToken.None));
    }

    [Fact]
    public async Task UnicodeAndLongMediaFileNameIsArchivedWithoutTreatingItAsMissing()
    {
        var game = new GameDescriptorDto
        {
            PlayniteId = "unicode-media-game",
            Name = "Unicode Media Game",
            Platform = GamePlatformKind.Unknown
        };
        await store.UpsertGamesAsync(new[] { game }, CancellationToken.None);
        options.EnableSteamMedia = false;
        options.EnablePlatformAdjacentMedia = false;
        options.EnableCustomMedia = true;
        var sourceRoot = Path.Combine(root, "媒体来源-中文");
        var sourceFile = Path.Combine(sourceRoot, new string('长', 80) + "-截图.png");
        Directory.CreateDirectory(sourceRoot);
        await File.WriteAllBytesAsync(sourceFile, new byte[] { 1, 2, 3, 5, 8, 13 });
        await AddCustomSourceAsync(game.PlayniteId, sourceRoot, "*.png");

        var tasks = await CreateService().SyncAsync(new MediaSyncRequestDto
        {
            PlayniteIds = new List<string> { game.PlayniteId },
            IncludeUnassignedInbox = false
        }, CancellationToken.None);

        var task = Assert.Single(tasks);
        Assert.Equal(TaskState.Succeeded, task.State);
        var media = Assert.Single(await store.GetMediaAsync(game.PlayniteId, 50, CancellationToken.None));
        Assert.Equal(sourceFile, media.OriginalPath);
        Assert.True(File.Exists(media.ArchivePath));
    }

    [Fact]
    public async Task LockedMediaFileFailsWithoutDeletingTheSource()
    {
        var game = new GameDescriptorDto
        {
            PlayniteId = "locked-media-game",
            Name = "Locked Media Game",
            Platform = GamePlatformKind.Unknown
        };
        await store.UpsertGamesAsync(new[] { game }, CancellationToken.None);
        options.EnableSteamMedia = false;
        options.EnablePlatformAdjacentMedia = false;
        options.EnableCustomMedia = true;
        var sourceRoot = Path.Combine(root, "locked-media-source");
        var sourceFile = Path.Combine(sourceRoot, "locked-capture.png");
        Directory.CreateDirectory(sourceRoot);
        await File.WriteAllBytesAsync(sourceFile, new byte[] { 21, 34, 55, 89 });
        await AddCustomSourceAsync(game.PlayniteId, sourceRoot, "*.png");
        using var fileLock = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.None);

        var tasks = await CreateService().SyncAsync(new MediaSyncRequestDto
        {
            PlayniteIds = new List<string> { game.PlayniteId },
            IncludeUnassignedInbox = false
        }, CancellationToken.None);

        var task = Assert.Single(tasks);
        Assert.Equal(TaskState.Failed, task.State);
        Assert.Equal("MEDIA_FILE_UNAVAILABLE", task.ErrorCode);
        Assert.True(File.Exists(sourceFile));
        Assert.Empty(await store.GetMediaAsync(game.PlayniteId, 50, CancellationToken.None));
    }

    [Fact]
    public async Task ClassificationPreviewUsesSourceRuleAndLeavesOverlappingSessionsAmbiguous()
    {
        var captured = DateTime.UtcNow.AddMinutes(-4);
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam },
            new GameDescriptorDto { PlayniteId = "game-2", Name = "Beta Quest", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        var sourceRoot = Path.Combine(root, "Captures");
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "alpha-source", PlayniteId = "game-1", RootPath = sourceRoot,
            IncludePattern = "*.png", SourceKind = MediaSourceKind.Custom
        }, CancellationToken.None);
        var sourceMedia = await AddInboxMediaAsync("source-media", Path.Combine(sourceRoot, "alpha.png"), captured.AddMinutes(-20));
        var sharedMedia = await AddInboxMediaAsync("shared-media", Path.Combine(root, "Shared", "unknown.png"), captured);
        var mappedCapture = captured.AddHours(1);
        var mappedMedia = await AddInboxMediaAsync("mapped-media", Path.Combine(root, "Shared", "mapped.png"), mappedCapture);
        var unknownMedia = await AddInboxMediaAsync("unknown-media", Path.Combine(root, "Shared", "no-time.png"), default);
        await store.AddSessionAsync(new GameSessionEventDto
        {
            SessionId = "alpha-session", PlayniteId = "game-1", StartedUtc = captured.AddMinutes(-2),
            StoppedUtc = captured.AddMinutes(2), Source = SessionSourceKind.Playnite
        }, CancellationToken.None);
        await store.AddSessionAsync(new GameSessionEventDto
        {
            SessionId = "beta-session", PlayniteId = "game-2", StartedUtc = captured.AddMinutes(-2),
            StoppedUtc = captured.AddMinutes(2), Source = SessionSourceKind.Playnite
        }, CancellationToken.None);
        await store.AddSessionAsync(new GameSessionEventDto
        {
            SessionId = "mapped-session", PlayniteId = "game-2", StartedUtc = mappedCapture.AddMinutes(-2),
            StoppedUtc = mappedCapture.AddMinutes(2), ProcessName = "beta-game.exe", Source = SessionSourceKind.ProcessDetection
        }, CancellationToken.None);
        await store.UpsertProcessMappingAsync(new ProcessMappingDto
        {
            ExecutableName = "beta-game.exe", PlayniteId = "game-2", GameName = "Beta Quest"
        }, CancellationToken.None);

        var preview = await CreateService().CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { sourceMedia.MediaId, sharedMedia.MediaId, mappedMedia.MediaId, unknownMedia.MediaId }
        }, CancellationToken.None);

        var sourceSuggestion = Assert.Single(preview.Items, x => x.MediaId == sourceMedia.MediaId);
        Assert.Equal("game-1", sourceSuggestion.SuggestedPlayniteId);
        Assert.Equal("High", sourceSuggestion.Confidence);
        Assert.Contains("媒体来源规则", sourceSuggestion.Reason);
        var sourceEvidence = Assert.Single(sourceSuggestion.Evidence, x => x.Kind == "SourceRule");
        Assert.Contains(sourceRoot, sourceEvidence.Detail, StringComparison.Ordinal);
        Assert.Contains("Alpha Quest · 来源规则", sourceEvidence.SummaryDisplay, StringComparison.Ordinal);
        var sharedSuggestion = Assert.Single(preview.Items, x => x.MediaId == sharedMedia.MediaId);
        Assert.Equal("Low", sharedSuggestion.Confidence);
        Assert.Empty(sharedSuggestion.SuggestedPlayniteId);
        Assert.Contains("多个候选", sharedSuggestion.Reason);
        Assert.True(sharedSuggestion.Evidence.Count >= 2);
        Assert.Contains(sharedSuggestion.Evidence, x => x.Kind == "GameSession" && x.CandidateGameName == "Alpha Quest");
        Assert.Contains(sharedSuggestion.Evidence, x => x.Kind == "GameSession" && x.CandidateGameName == "Beta Quest");
        var mappedSuggestion = Assert.Single(preview.Items, x => x.MediaId == mappedMedia.MediaId);
        Assert.Equal("game-2", mappedSuggestion.SuggestedPlayniteId);
        Assert.Equal("High", mappedSuggestion.Confidence);
        Assert.Contains("进程映射", mappedSuggestion.Reason);
        Assert.Contains(mappedSuggestion.Evidence, x => x.Kind == "ProcessMapping" && x.CandidateGameName == "Beta Quest");
        var unknownSuggestion = Assert.Single(preview.Items, x => x.MediaId == unknownMedia.MediaId);
        Assert.Equal("Low", unknownSuggestion.Confidence);
        Assert.Contains("时间未知", unknownSuggestion.Reason);
        Assert.False(unknownSuggestion.HasEvidence);
        Assert.Equal("待判断 · 尚无可核实依据", unknownSuggestion.EvidenceSummaryDisplay);
    }

    [Fact]
    public async Task ClassificationPreviewRevalidatesHandedOffIdsAgainstCurrentInboxState()
    {
        var stillPending = await AddInboxMediaAsync("handoff-pending", Path.Combine(root, "Captures", "pending.png"), DateTime.UtcNow);
        var nowIgnored = await AddInboxMediaAsync("handoff-ignored", Path.Combine(root, "Captures", "ignored.png"), DateTime.UtcNow);
        var service = CreateService();

        var ignored = await service.IgnoreBatchAsync(new MediaInboxBatchRequestDto
        {
            MediaIds = new List<string> { nowIgnored.MediaId }
        }, CancellationToken.None);
        Assert.Single(ignored.UpdatedItems);

        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { stillPending.MediaId, nowIgnored.MediaId, "handoff-missing" },
            Limit = 3
        }, CancellationToken.None);

        var included = Assert.Single(preview.Items);
        Assert.Equal(stillPending.MediaId, included.MediaId);
        Assert.Equal("Inbox", (await store.GetMediaByIdAsync(stillPending.MediaId, CancellationToken.None))!.ClassificationState);
        Assert.Equal("Ignored", (await store.GetMediaByIdAsync(nowIgnored.MediaId, CancellationToken.None))!.ClassificationState);
    }

    [Fact]
    public async Task ClassificationApplyAndUndoMovesOnlyArchiveCopyAndRestoresInboxState()
    {
        var captured = new DateTime(2026, 9, 5, 10, 20, 30, DateTimeKind.Utc);
        var game = new GameDescriptorDto { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam };
        await store.UpsertGamesAsync(new[] { game }, CancellationToken.None);
        var sourceRoot = Path.Combine(root, "Captures");
        var originalPath = Path.Combine(sourceRoot, "capture.png");
        var inboxPath = Path.Combine(options.MediaArchiveDirectory, "_Inbox", "Pending", "capture.png");
        var content = new byte[] { 8, 5, 3, 2, 1 };
        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(inboxPath)!);
        await File.WriteAllBytesAsync(originalPath, content);
        await File.WriteAllBytesAsync(inboxPath, content);
        var hash = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        var media = new MediaItemDto
        {
            MediaId = "apply-media", Kind = MediaKind.Screenshot, Source = MediaSourceKind.Custom,
            ArchivePath = inboxPath, OriginalPath = originalPath, CapturedUtc = captured, SizeBytes = content.Length,
            Sha256 = hash, ClassificationState = "Inbox", ClassificationReason = "待归类", CloudState = "NotApplicable"
        };
        await store.AddMediaAsync(media, CancellationToken.None);
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "alpha-source", PlayniteId = game.PlayniteId, RootPath = sourceRoot,
            IncludePattern = "*.png", SourceKind = MediaSourceKind.Custom
        }, CancellationToken.None);
        var service = CreateService();
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { media.MediaId }
        }, CancellationToken.None);
        Assert.True(preview.Items[0].CanApply);

        var applied = await service.ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId, HighConfidenceOnly = true
        }, CancellationToken.None);

        Assert.Equal("Applied", applied.State);
        Assert.Equal(1, applied.AppliedCount);
        var assigned = await store.GetMediaByIdAsync(media.MediaId, CancellationToken.None);
        Assert.Equal("Assigned", assigned!.ClassificationState);
        Assert.Equal(game.PlayniteId, assigned.PlayniteId);
        Assert.True(File.Exists(assigned.ArchivePath));
        Assert.True(File.Exists(originalPath));
        Assert.False(File.Exists(inboxPath));

        var restartedStore = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        await restartedStore.InitializeAsync(CancellationToken.None);
        var undone = await CreateService(restartedStore).UndoClassificationBatchAsync(new MediaClassificationUndoRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("Undone", undone.State);
        Assert.Equal(1, undone.UndoneCount);
        var restored = await store.GetMediaByIdAsync(media.MediaId, CancellationToken.None);
        Assert.Equal("Inbox", restored!.ClassificationState);
        Assert.Equal(string.Empty, restored.PlayniteId);
        Assert.Equal(inboxPath, restored.ArchivePath);
        Assert.True(File.Exists(inboxPath));
        Assert.False(File.Exists(assigned.ArchivePath));
        Assert.True(File.Exists(originalPath));
    }

    [Fact]
    public async Task ClassificationUndoLeavesLaterManualDecisionAndArchiveUntouched()
    {
        var prepared = await PrepareClassificationAsync("undo-conflict-media");
        var service = CreateService();
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { prepared.Media.MediaId }
        }, CancellationToken.None);
        var applied = await service.ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("Applied", applied.State);
        await store.UpdateMediaMetadataAsync(new MediaMetadataUpdateDto
        {
            MediaId = prepared.Media.MediaId,
            IsFavorite = true,
            Comment = "用户后来补充的决定"
        }, CancellationToken.None);

        var undone = await service.UndoClassificationBatchAsync(new MediaClassificationUndoRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("UndoneWithConflicts", undone.State);
        Assert.Equal(1, undone.ConflictCount);
        var current = await store.GetMediaByIdAsync(prepared.Media.MediaId, CancellationToken.None);
        Assert.Equal("Assigned", current!.ClassificationState);
        Assert.True(current.IsFavorite);
        Assert.Equal("用户后来补充的决定", current.Comment);
        Assert.Equal(prepared.AppliedPath, current.ArchivePath);
        Assert.True(File.Exists(prepared.AppliedPath));
        Assert.False(File.Exists(prepared.InboxPath));
    }

    [Fact]
    public async Task DuplicateInspectionSeparatesMetadataSuspectsFromHashEvidence()
    {
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "duplicate-game", Name = "Duplicate Quest", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        var captured = new DateTime(2026, 9, 20, 12, 0, 0, DateTimeKind.Utc);
        foreach (var item in new[]
        {
            new MediaItemDto
            {
                MediaId = "suspected-1", PlayniteId = "duplicate-game", Kind = MediaKind.Screenshot,
                Source = MediaSourceKind.Custom, ArchivePath = Path.Combine(root, "archive", "one.png"),
                OriginalPath = Path.Combine(root, "captures", "shot.png"), CapturedUtc = captured,
                SizeBytes = 2048, Sha256 = "unique-suspected-hash-1", ClassificationState = "Assigned"
            },
            new MediaItemDto
            {
                MediaId = "suspected-2", PlayniteId = "duplicate-game", Kind = MediaKind.Screenshot,
                Source = MediaSourceKind.Custom, ArchivePath = Path.Combine(root, "archive", "two.png"),
                OriginalPath = Path.Combine(root, "captures", "shot.png"), CapturedUtc = captured.AddMinutes(-1),
                SizeBytes = 2048, Sha256 = "unique-suspected-hash-2", ClassificationState = "Assigned"
            }
        })
            await store.AddMediaAsync(item, CancellationToken.None);

        var inspection = await CreateService().GetDuplicateGroupsAsync(new MediaDuplicateQueryDto
        {
            PlayniteId = "duplicate-game",
            MaxGroups = 10,
            ScanLimit = 100
        }, CancellationToken.None);

        var group = Assert.Single(inspection.Groups);
        Assert.Equal("Suspected", group.Confidence);
        Assert.Equal(2, group.ItemCount);
        Assert.Equal(0, inspection.CertainGroupCount);
        Assert.Equal(1, inspection.SuspectedGroupCount);
        Assert.Contains("文件名和大小一致", group.Reason, StringComparison.Ordinal);
        Assert.All(group.Items, item => Assert.Equal("Assigned", item.ClassificationState));
    }

    [Fact]
    public async Task ClassificationApplyLeavesChangedItemAndArchiveUntouched()
    {
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        var sourceRoot = Path.Combine(root, "Captures");
        var media = await AddInboxMediaAsync("changed-media", Path.Combine(sourceRoot, "capture.png"), DateTime.UtcNow.AddMinutes(-1));
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "alpha-source", PlayniteId = "game-1", RootPath = sourceRoot,
            IncludePattern = "*.png", SourceKind = MediaSourceKind.Custom
        }, CancellationToken.None);
        var preview = await CreateService().CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { media.MediaId }
        }, CancellationToken.None);
        await store.UpdateMediaMetadataAsync(new MediaMetadataUpdateDto
        {
            MediaId = media.MediaId, IsFavorite = true, Comment = "用户刚刚补充的备注"
        }, CancellationToken.None);

        var result = await CreateService().ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("Conflict", result.State);
        Assert.Equal(1, result.ConflictCount);
        var current = await store.GetMediaByIdAsync(media.MediaId, CancellationToken.None);
        Assert.Equal("Inbox", current!.ClassificationState);
        Assert.True(current.IsFavorite);
        Assert.Equal("用户刚刚补充的备注", current.Comment);
        Assert.True(File.Exists(media.ArchivePath));
    }

    [Fact]
    public async Task ClassificationApplyUsesSelectedStableIdsAndValidatedTargetOverride()
    {
        var captured = new DateTime(2026, 9, 5, 10, 20, 30, DateTimeKind.Utc);
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam },
            new GameDescriptorDto { PlayniteId = "game-2", Name = "Beta Quest", Platform = GamePlatformKind.Steam }
        }, CancellationToken.None);
        var sourceRoot = Path.Combine(root, "Captures");
        var first = await AddInboxMediaAsync("selection-media-1", Path.Combine(sourceRoot, "one.png"), captured);
        var second = await AddInboxMediaAsync("selection-media-2", Path.Combine(sourceRoot, "two.png"), captured.AddMinutes(1));
        await AddCustomSourceAsync("game-1", sourceRoot, "*.png");

        var service = CreateService();
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { first.MediaId, second.MediaId }
        }, CancellationToken.None);
        Assert.All(preview.Items, item => Assert.Equal("game-1", item.SuggestedPlayniteId));

        var result = await service.ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId,
            MediaIds = new List<string> { first.MediaId },
            TargetOverrides = new List<MediaClassificationTargetOverrideDto>
            {
                new MediaClassificationTargetOverrideDto { MediaId = first.MediaId, TargetPlayniteId = "game-2" }
            }
        }, CancellationToken.None);

        Assert.Equal(1, result.AppliedCount);
        var applied = await store.GetMediaByIdAsync(first.MediaId, CancellationToken.None);
        Assert.Equal("game-2", applied!.PlayniteId);
        Assert.Contains("用户在预览中调整目标", applied.ClassificationReason, StringComparison.Ordinal);
        Assert.Equal("Inbox", (await store.GetMediaByIdAsync(second.MediaId, CancellationToken.None))!.ClassificationState);
    }

    [Fact]
    public async Task ClassificationCommitFailureLeavesRecoveryLedgerAndStartupRestoresArchiveCopy()
    {
        var prepared = await PrepareClassificationAsync("commit-failure-media");
        var service = CreateService();
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { prepared.Media.MediaId }
        }, CancellationToken.None);
        await ExecuteSqlAsync(@"CREATE TRIGGER fail_classification_batch_item_update
BEFORE UPDATE OF item_state ON media_classification_batch_items
BEGIN SELECT RAISE(ABORT, 'injected batch item failure'); END;");

        var result = await service.ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("Conflict", result.State);
        Assert.Equal(1, result.ConflictCount);
        Assert.True(File.Exists(prepared.AppliedPath));
        Assert.False(File.Exists(prepared.InboxPath));
        var beforeRecovery = await store.GetMediaByIdAsync(prepared.Media.MediaId, CancellationToken.None);
        Assert.Equal("Inbox", beforeRecovery!.ClassificationState);
        Assert.Equal(prepared.InboxPath, beforeRecovery.ArchivePath);
        Assert.NotEmpty(await store.GetPendingMediaClassificationOperationsAsync(CancellationToken.None));

        await ExecuteSqlAsync("DROP TRIGGER fail_classification_batch_item_update;");
        var recovery = await CreateService().RecoverPendingClassificationOperationsAsync(CancellationToken.None);

        Assert.Equal(1, recovery.RecoveredCount);
        Assert.Equal(0, recovery.RecoveryRequiredCount);
        Assert.True(File.Exists(prepared.InboxPath));
        Assert.False(File.Exists(prepared.AppliedPath));
        Assert.Empty(await store.GetPendingMediaClassificationOperationsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ClassificationHistoryIsDurablePagedAndKeepsConflictCounts()
    {
        var now = DateTime.UtcNow;
        for (var index = 1; index <= 3; index++)
        {
            var batchId = $"history-batch-{index}";
            await store.CreateMediaClassificationBatchAsync(batchId, now.AddMinutes(index), now.AddHours(1),
                new[]
                {
                    new MediaClassificationBatchItemRecord
                    {
                        BatchId = batchId, MediaId = $"history-media-{index}", OriginalClassificationState = "Inbox",
                        OriginalClassificationReason = "待归类", OriginalArchivePath = $"archive-{index}",
                        OriginalPath = $"original-{index}", OriginalCapturedUtc = now, OriginalSha256 = $"hash-{index}",
                        TargetPlayniteId = "game-1", TargetReason = "来源规则", Confidence = "High"
                    }
                }, CancellationToken.None);
        }

        await store.UpdateMediaClassificationBatchItemAsync("history-batch-1", "history-media-1", "Applied", "applied-1", CancellationToken.None);
        await store.UpdateMediaClassificationBatchStateAsync("history-batch-1", "Applied", string.Empty, CancellationToken.None);
        await store.UpdateMediaClassificationBatchItemAsync("history-batch-2", "history-media-2", "Conflict", string.Empty, CancellationToken.None);
        await store.UpdateMediaClassificationBatchStateAsync("history-batch-2", "Conflict", "媒体状态已变化", CancellationToken.None);

        var restartedStore = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        await restartedStore.InitializeAsync(CancellationToken.None);
        var service = CreateService(restartedStore);
        var first = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 0, PageSize = 2
        }, CancellationToken.None);
        var second = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 1, PageSize = 2
        }, CancellationToken.None);
        var conflicts = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            State = "Conflict", PageSize = 10
        }, CancellationToken.None);
        var appliedOnly = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            State = "Applied", PageSize = 10
        }, CancellationToken.None);

        Assert.Equal(3, first.TotalCount);
        Assert.Equal(2, first.Items.Count);
        Assert.True(first.HasMore);
        Assert.Single(second.Items);
        Assert.False(second.HasMore);
        var applied = Assert.Single(appliedOnly.Items);
        Assert.Equal("history-batch-1", applied.BatchId);
        Assert.Equal(1, applied.AppliedCount);
        Assert.True(applied.IsUndoable);
        var conflict = Assert.Single(conflicts.Items);
        Assert.Equal(1, conflict.ConflictCount);
        Assert.Equal("媒体状态已变化", conflict.LastError);
    }

    [Fact]
    public async Task ClassificationHistoryRejectsStaleConsistencyTokenAfterNewBatch()
    {
        var now = DateTime.UtcNow;
        await store.CreateMediaClassificationBatchAsync("history-page-1", now, now.AddHours(1),
            new[]
            {
                new MediaClassificationBatchItemRecord
                {
                    BatchId = "history-page-1", MediaId = "history-page-media-1", OriginalClassificationState = "Inbox",
                    OriginalClassificationReason = "待归类", OriginalArchivePath = "archive-1",
                    OriginalPath = "original-1", OriginalCapturedUtc = now, OriginalSha256 = "hash-page-1",
                    TargetPlayniteId = "game-1", TargetReason = "来源规则", Confidence = "High"
                }
            }, CancellationToken.None);

        var service = CreateService();
        var firstPage = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 0,
            PageSize = 1
        }, CancellationToken.None);

        await store.CreateMediaClassificationBatchAsync("history-page-2", now.AddMinutes(1), now.AddHours(1),
            new[]
            {
                new MediaClassificationBatchItemRecord
                {
                    BatchId = "history-page-2", MediaId = "history-page-media-2", OriginalClassificationState = "Inbox",
                    OriginalClassificationReason = "待归类", OriginalArchivePath = "archive-2",
                    OriginalPath = "original-2", OriginalCapturedUtc = now, OriginalSha256 = "hash-page-2",
                    TargetPlayniteId = "game-1", TargetReason = "来源规则", Confidence = "High"
                }
            }, CancellationToken.None);

        var stalePage = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 1,
            PageSize = 1,
            ConsistencyToken = firstPage.ConsistencyToken
        }, CancellationToken.None);

        Assert.True(stalePage.PageResetRequired);
        Assert.Empty(stalePage.Items);
        Assert.False(stalePage.HasMore);
        Assert.NotEqual(firstPage.ConsistencyToken, stalePage.ConsistencyToken);
        Assert.Contains("刷新", stalePage.PageResetReason);
    }

    [Fact]
    public async Task ClassificationHistoryRejectsStaleConsistencyTokenAfterBatchStateChanges()
    {
        var now = DateTime.UtcNow;
        await store.CreateMediaClassificationBatchAsync("history-state-change", now, now.AddHours(1),
            new[]
            {
                new MediaClassificationBatchItemRecord
                {
                    BatchId = "history-state-change", MediaId = "history-state-media", OriginalClassificationState = "Inbox",
                    OriginalClassificationReason = "待归类", OriginalArchivePath = "archive-state",
                    OriginalPath = "original-state", OriginalCapturedUtc = now, OriginalSha256 = "hash-state",
                    TargetPlayniteId = "game-state", TargetReason = "来源规则", Confidence = "High"
                }
            }, CancellationToken.None);

        var service = CreateService();
        var firstPage = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 0,
            PageSize = 1
        }, CancellationToken.None);

        await store.UpdateMediaClassificationBatchStateAsync(
            "history-state-change", "Conflict", "状态已变化", CancellationToken.None);

        var stalePage = await service.GetClassificationHistoryAsync(new MediaClassificationHistoryRequestDto
        {
            Page = 1,
            PageSize = 1,
            ConsistencyToken = firstPage.ConsistencyToken
        }, CancellationToken.None);

        Assert.True(stalePage.PageResetRequired);
        Assert.Empty(stalePage.Items);
        Assert.NotEqual(firstPage.ConsistencyToken, stalePage.ConsistencyToken);
    }

    [Fact]
    public async Task ClassificationAuditFailureDoesNotRollbackCommittedBusinessState()
    {
        var prepared = await PrepareClassificationAsync("audit-failure-media");
        var service = CreateService();
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { prepared.Media.MediaId }
        }, CancellationToken.None);
        await ExecuteSqlAsync(@"CREATE TRIGGER fail_classification_audit_insert
BEFORE INSERT ON audit_log
BEGIN SELECT RAISE(ABORT, 'injected audit failure'); END;");

        var result = await service.ApplyClassificationPreviewAsync(new MediaClassificationApplyRequestDto
        {
            BatchId = preview.BatchId
        }, CancellationToken.None);

        Assert.Equal("Applied", result.State);
        Assert.Equal(1, result.AppliedCount);
        Assert.Contains("审计记录写入失败", result.Items.Single().Message);
        var applied = await store.GetMediaByIdAsync(prepared.Media.MediaId, CancellationToken.None);
        Assert.Equal("Assigned", applied!.ClassificationState);
        Assert.True(File.Exists(prepared.AppliedPath));
        Assert.False(File.Exists(prepared.InboxPath));
        Assert.Empty(await store.GetPendingMediaClassificationOperationsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ClassificationCancellationRestoresArchiveCopyWithIndependentRecoveryToken()
    {
        var prepared = await PrepareClassificationAsync("cancelled-media");
        var canceled = new CancellationTokenSource();
        var service = CreateService();
        service.ClassificationOperationStageHook = stage =>
        {
            if (stage == MediaClassificationOperationStage.AfterMove) canceled.Cancel();
            return Task.CompletedTask;
        };
        var preview = await service.CreateClassificationPreviewAsync(new MediaClassificationPreviewRequestDto
        {
            MediaIds = new List<string> { prepared.Media.MediaId }
        }, CancellationToken.None);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ApplyClassificationPreviewAsync(
            new MediaClassificationApplyRequestDto { BatchId = preview.BatchId }, canceled.Token));

        var current = await store.GetMediaByIdAsync(prepared.Media.MediaId, CancellationToken.None);
        Assert.Equal("Inbox", current!.ClassificationState);
        Assert.Equal(prepared.InboxPath, current.ArchivePath);
        Assert.True(File.Exists(prepared.InboxPath));
        Assert.False(File.Exists(prepared.AppliedPath));
        Assert.Empty(await store.GetPendingMediaClassificationOperationsAsync(CancellationToken.None));
    }

    private async Task<PreparedClassification> PrepareClassificationAsync(string mediaId)
    {
        var captured = new DateTime(2026, 9, 5, 10, 20, 30, DateTimeKind.Utc);
        var game = new GameDescriptorDto { PlayniteId = "game-1", Name = "Alpha Quest", Platform = GamePlatformKind.Steam };
        await store.UpsertGamesAsync(new[] { game }, CancellationToken.None);
        var sourceRoot = Path.Combine(root, "Captures", mediaId);
        var originalPath = Path.Combine(sourceRoot, "capture.png");
        var inboxPath = Path.Combine(options.MediaArchiveDirectory, "_Inbox", "Pending", mediaId + ".png");
        var appliedPath = Path.Combine(MediaTransferScope.LocalRoot(options.MediaArchiveDirectory, game.PlayniteId), "Screenshots", "2026", "09",
            $"2026-09-05_10-20-30_Custom_{mediaId[..8]}.png");
        var content = new byte[] { 8, 5, 3, 2, 1, (byte)mediaId.Length };
        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(inboxPath)!);
        await File.WriteAllBytesAsync(originalPath, content);
        await File.WriteAllBytesAsync(inboxPath, content);
        var hash = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        var media = new MediaItemDto
        {
            MediaId = mediaId, Kind = MediaKind.Screenshot, Source = MediaSourceKind.Custom,
            ArchivePath = inboxPath, OriginalPath = originalPath, CapturedUtc = captured, SizeBytes = content.Length,
            Sha256 = hash, ClassificationState = "Inbox", ClassificationReason = "待归类", CloudState = "NotApplicable"
        };
        await store.AddMediaAsync(media, CancellationToken.None);
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = mediaId + "-source", PlayniteId = game.PlayniteId, RootPath = sourceRoot,
            IncludePattern = "*.png", SourceKind = MediaSourceKind.Custom
        }, CancellationToken.None);
        // BuildArchivePath uses the first eight characters of the content hash, not the media ID.
        appliedPath = Path.Combine(MediaTransferScope.LocalRoot(options.MediaArchiveDirectory, game.PlayniteId), "Screenshots", "2026", "09",
            $"2026-09-05_10-20-30_Custom_{hash[..8]}.png");
        return new PreparedClassification(media, inboxPath, appliedPath);
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={options.DatabasePath};Cache=Shared;Foreign Keys=True");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private sealed record PreparedClassification(MediaItemDto Media, string InboxPath, string AppliedPath);

    private async Task<MediaItemDto> AddInboxMediaAsync(string mediaId, string originalPath, DateTime capturedUtc)
    {
        var content = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(mediaId)).Take(6).ToArray();
        var archivePath = Path.Combine(options.MediaArchiveDirectory, "_Inbox", "Pending", mediaId + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
        await File.WriteAllBytesAsync(originalPath, content);
        await File.WriteAllBytesAsync(archivePath, content);
        var item = new MediaItemDto
        {
            MediaId = mediaId, Kind = MediaKind.Screenshot, Source = MediaSourceKind.Custom,
            ArchivePath = archivePath, OriginalPath = originalPath, CapturedUtc = capturedUtc,
            SizeBytes = content.Length, Sha256 = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
            ClassificationState = "Inbox", ClassificationReason = "待归类", CloudState = "NotApplicable"
        };
        await store.AddMediaAsync(item, CancellationToken.None);
        return item;
    }

    private MediaSyncService CreateService(SqliteStateStore? stateStore = null, ILogger<MediaSyncService>? logger = null)
    {
        stateStore ??= store;
        var runner=new ExternalProcessRunner(NullLogger<ExternalProcessRunner>.Instance);
        var ludusavi=new LudusaviClient(options,runner,NullLogger<LudusaviClient>.Instance);
        var catalog=new GameCatalogService(stateStore,ludusavi,NullLogger<GameCatalogService>.Instance);
        var tasks=new TaskCoordinator(stateStore,new TaskEventBroadcaster(),NullLogger<TaskCoordinator>.Instance);
        return new MediaSyncService(options,catalog,stateStore,new RcloneClient(options,runner),
            new CloudTransferCoordinator(NullLogger<CloudTransferCoordinator>.Instance),tasks,new GameOperationLock(),
            logger ?? NullLogger<MediaSyncService>.Instance);
    }

    private Task AddCustomSourceAsync(string playniteId, string rootPath, string includePattern)
        => store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = Guid.NewGuid().ToString("N"),
            PlayniteId = playniteId,
            RootPath = rootPath,
            IncludePattern = includePattern,
            SourceKind = MediaSourceKind.Custom,
            Enabled = true,
            SharedDirectory = false
        }, CancellationToken.None);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if(Directory.Exists(root))Directory.Delete(root,true);
    }
}
