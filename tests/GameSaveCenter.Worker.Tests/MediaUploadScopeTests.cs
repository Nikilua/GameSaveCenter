using System.Security.Cryptography;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class MediaUploadScopeTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("gsc-media-test-").FullName;
    private readonly WorkerOptions options;
    private readonly SqliteStateStore store;
    private readonly CloudTransferCoordinator gate = new(NullLogger<CloudTransferCoordinator>.Instance);
    private readonly CloudTransferStateService state;
    private readonly MediaSyncService media;
    private readonly List<string[]> calls = new();
    private readonly CancellationToken ct = CancellationToken.None;

    public MediaUploadScopeTests()
    {
        options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "data"), MediaArchiveDirectory = Path.Combine(root, "archive"),
            LudusaviBackupDirectory = Path.Combine(root, "saves"), EnableCloudUpload = true,
            EnableXboxGameBarMedia = false, EnableWindowsScreenshotMedia = false, EnableSteamMedia = false,
            EnablePlatformAdjacentMedia = false, EnableCustomMedia = true,
            RcloneExecutable = Environment.GetEnvironmentVariable("GSC_TEST_RCLONE") ?? Environment.ProcessPath!,
            RcloneDestination = Path.Combine(root, "remote")
        };
        store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        store.InitializeAsync(ct).GetAwaiter().GetResult();
        var runner = new ExternalProcessRunner(NullLogger<ExternalProcessRunner>.Instance);
        var client = new RcloneClient(options, async (executable, args, stdin, timeout, token) =>
        {
            var argv = args.ToArray();
            calls.Add(argv);
            Assert.StartsWith(root, argv[1]);
            Assert.StartsWith(options.RcloneDestination, argv[2]);
            // Opt in to the real binary with only synthetic local roots and an empty configuration.
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_TEST_RCLONE")))
                return await runner.RunAsync(executable, argv.Concat(new[] { "--config", Path.Combine(root, "empty.conf") }),
                    stdin, timeout, token);

            // Exercise the file effects of the actual argument vector on hosts without rclone.
            var index = Array.IndexOf(argv, "--files-from-raw");
            var paths = index < 0
                ? Directory.GetFiles(argv[1], "*", SearchOption.AllDirectories).Select(x => Path.GetRelativePath(argv[1], x))
                : File.ReadAllLines(argv[index + 1]);
            foreach (var path in paths)
            {
                var source = Path.Combine(argv[1], path);
                var target = Path.Combine(argv[2], path);
                if (argv[0] == "copy")
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(source, target, true);
                }
                else if (argv[0] != "check" || !File.Exists(target)
                    || !File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(target)))
                    return ProcessResult.Failed(1, "", "check failed");
            }
            return new ProcessResult(0, "", "");
        });
        state = new CloudTransferStateService(store, options, client, gate, NullLogger<CloudTransferStateService>.Instance);
        var catalog = new GameCatalogService(store,
            new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance), NullLogger<GameCatalogService>.Instance);
        media = new MediaSyncService(options, catalog, store, client, gate, state,
            new TaskCoordinator(store, new TaskEventBroadcaster(), NullLogger<TaskCoordinator>.Instance),
            new GameOperationLock(), NullLogger<MediaSyncService>.Instance);
    }

    private async Task Game(string id, string name, bool enabled)
    {
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = id, Name = name } }, ct);
        await store.SetPolicyAsync(id, new BackupPolicyDto { UploadAfterBackup = enabled }, ct);
    }

    private async Task Seed(string game, string label, string folder = "Twin")
    {
        var path = Path.Combine(options.MediaArchiveDirectory, folder, label + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, label);
        var bytes = await File.ReadAllBytesAsync(path);
        await store.AddMediaAsync(new MediaItemDto
        {
            PlayniteId = game, MediaId = label, ArchivePath = path, OriginalPath = path, CapturedUtc = DateTime.UtcNow,
            Kind = MediaKind.Screenshot, SizeBytes = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes))
        }, ct);
    }

    private string[] Remote() => Directory.Exists(options.RcloneDestination)
        ? Directory.GetFiles(options.RcloneDestination, "*", SearchOption.AllDirectories).Select(File.ReadAllText).Order().ToArray()
        : Array.Empty<string>();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestCannotOverrideDisabledOwnerInSharedOrGameSync(bool shared)
    {
        await Game("a", "Alpha", true);
        await Game("b", "Beta", false);
        await Seed("a", "allowed", "Alpha");
        await Seed("b", "private", "Beta");
        var result = await media.SyncAsync(new MediaSyncRequestDto
        {
            UploadAfterSync = true, SharedOnly = shared, IncludeUnassignedInbox = shared
        }, ct);
        Assert.All(result, x => Assert.Equal(TaskState.Succeeded, x.State));
        Assert.Single(calls);
        Assert.Equal(new[] { "allowed" }, Remote());
        Assert.Equal("Synced", (await store.GetMediaByIdAsync("allowed", ct))!.CloudState);
        Assert.Equal("Paused", (await store.GetMediaByIdAsync("private", ct))!.CloudState);
        Assert.Equal("Paused", (await state.GetOneAsync(CloudTransferKind.Media, "b", ct))!.State);
        Assert.Equal("private", File.ReadAllText((await store.GetMediaByIdAsync("private", ct))!.ArchivePath));
    }

    [Fact]
    public async Task RetryAndVerificationUseOnlyAssignedFilesEvenInMixedLegacyFolderAfterRename()
    {
        await Game("a", "Twin", true);
        await Game("b", "Twin", false);
        await Seed("a", "allowed");
        await Seed("b", "private");
        File.WriteAllText(Path.Combine(options.MediaArchiveDirectory, "Twin", "unindexed.png"), "unindexed");
        var task = await media.RetryCloudUploadAsync("a", ct);
        Assert.Equal(TaskState.Succeeded, task.State);
        Assert.Equal(new[] { "allowed" }, Remote());
        var firstTarget = calls.Single()[2];
        await Game("a", "Renamed", true);
        var check = await state.VerifyAsync(new CloudTransferVerifyRequestDto { PlayniteId = "a", Kind = CloudTransferKind.Media }, ct);
        Assert.Equal("RemoteVerified", check.State);
        Assert.Equal(firstTarget, calls.Last()[2]);
        Assert.Equal("check", calls.Last()[0]);
        Assert.Equal(TaskState.Succeeded, (await media.RetryCloudUploadAsync("a", ct)).State);
        Assert.Equal(firstTarget, calls.Last()[2]);
        Assert.Equal(new[] { "allowed" }, Remote());
        Assert.Equal("Pending", (await store.GetMediaByIdAsync("private", ct))!.CloudState);
    }

    [Theory]
    [InlineData("Twin", "Twin")]
    [InlineData("A/B", "A_B")]
    public async Task NewlyArchivedCapturesUseSeparateStableDirectoriesAndOnlyAuthorizedBytes(string first, string second)
    {
        await Game("a", first, true);
        await Game("b", second, false);
        foreach (var id in new[] { "a", "b" })
        {
            var source = Directory.CreateDirectory(Path.Combine(root, "source-" + id)).FullName;
            await File.WriteAllTextAsync(Path.Combine(source, "capture.png"), id);
            await store.AddMediaSourceAsync(new MediaSourceRuleDto
            {
                SourceId = id, PlayniteId = id, RootPath = source, SourceKind = MediaSourceKind.Custom,
                Enabled = true, IncludePattern = "*.png"
            }, ct);
        }
        var result = await media.SyncAsync(new MediaSyncRequestDto { IncludeUnassignedInbox = false, UploadAfterSync = true }, ct);
        Assert.All(result, x => Assert.Equal(TaskState.Succeeded, x.State));
        var a = Assert.Single(await store.GetMediaAsync("a", 10, ct));
        var b = Assert.Single(await store.GetMediaAsync("b", 10, ct));
        Assert.NotEqual(Path.GetDirectoryName(a.ArchivePath), Path.GetDirectoryName(b.ArchivePath));
        Assert.Equal("a", File.ReadAllText(a.ArchivePath));
        Assert.Equal("b", File.ReadAllText(b.ArchivePath));
        Assert.Single(calls);
        Assert.Equal(new[] { "a" }, Remote());
        await Game("a", "Renamed", true);
        Assert.Equal(TaskState.Succeeded, (await media.RetryCloudUploadAsync("a", ct)).State);
        Assert.Equal(calls[0][2], calls[1][2]);
        var preview = await store.GetSessionMediaAsync(new GameMediaIdentityDto { PlayniteId = "a", MediaId = a.MediaId }, ct);
        Assert.Equal(a.ArchivePath, preview.ArchivePath);
        Assert.Empty((await store.GetSessionMediaAsync(new GameMediaIdentityDto { PlayniteId = "b", MediaId = a.MediaId }, ct)).MediaId);
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = "a", BackupId = "v1", CreatedUtc = DateTime.UtcNow, LudusaviName = "Demo"
        }, "[]", ct);
        var cover = await store.SetBackupCoverAsync(new BackupCoverUpdateDto { PlayniteId = "a", BackupId = "v1", MediaId = a.MediaId }, ct);
        Assert.Equal(a.ArchivePath, cover.ArchivePath);
    }

    [Fact]
    public async Task RescanTracksChangedContentEvenWhenFileLengthAndTimestampAreIdentical()
    {
        await Game("a", "Synthetic", true);
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var path = Path.Combine(source, "capture.png");
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "synthetic", PlayniteId = "a", RootPath = source, SourceKind = MediaSourceKind.Custom,
            Enabled = true, IncludePattern = "*.png"
        }, ct);
        var first = new string('a', 32768);
        var second = first[..8192] + "b" + first[8193..];
        var request = new MediaSyncRequestDto { IncludeUnassignedInbox = false, UploadAfterSync = true };
        await File.WriteAllTextAsync(path, first);
        var timestamp = File.GetLastWriteTimeUtc(path);
        await media.SyncAsync(request, ct);
        Assert.Equal(first, Assert.Single(Remote()));
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var task = Assert.Single(await media.SyncAsync(request, ct));
            Assert.Equal(TaskState.Failed, task.State);
            Assert.Equal("MEDIA_FILE_UNAVAILABLE", task.ErrorCode);
            Assert.Single(calls);
            Assert.Equal(first, Assert.Single(Remote()));
        }

        await File.WriteAllTextAsync(path, second);
        File.SetLastWriteTimeUtc(path, timestamp);
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(path));
        await media.SyncAsync(request, ct);
        Assert.Equal(2, (await store.GetMediaAsync("a", 10, ct)).Count);
        Assert.Equal(new[] { first, second }, Remote());
        Assert.Equal(second, await File.ReadAllTextAsync(path));
        var afterChange = calls.Count;
        await media.SyncAsync(request, ct);
        Assert.Equal(afterChange, calls.Count);
        Assert.Equal(2, (await store.GetMediaAsync("a", 10, ct)).Count);
    }

    [Fact]
    public async Task MixedInboxReassignmentUploadsOnlyCurrentOwnersAndKeepsUnassignedLocal()
    {
        await Game("a", "Synthetic Twin", true);
        await Game("b", "Synthetic Twin", false);
        var shared = Directory.CreateDirectory(Path.Combine(root, "inbox")).FullName;
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "shared", RootPath = shared, SourceKind = MediaSourceKind.Custom,
            Enabled = true, SharedDirectory = true, IncludePattern = "*.png"
        }, ct);
        foreach (var label in new[] { "public", "private", "unassigned" })
            await File.WriteAllTextAsync(Path.Combine(shared, label + ".png"), label);
        await media.SyncAsync(new MediaSyncRequestDto { SharedOnly = true, IncludeUnassignedInbox = true, UploadAfterSync = true }, ct);
        Assert.Empty(calls);
        var pending = (await store.GetUnassignedMediaAsync(10, ct)).ToDictionary(x => File.ReadAllText(x.ArchivePath));
        Assert.Equal(3, pending.Count);
        await media.ReassignAsync(new ReassignMediaRequestDto { MediaId = pending["public"].MediaId, TargetPlayniteId = "a" }, ct);
        await media.ReassignAsync(new ReassignMediaRequestDto { MediaId = pending["private"].MediaId, TargetPlayniteId = "b" }, ct);
        Assert.Empty(calls);
        await media.SyncAsync(new MediaSyncRequestDto { IncludeUnassignedInbox = true, UploadAfterSync = true }, ct);
        Assert.Single(calls);
        Assert.Equal("public", Assert.Single(Remote()));
        Assert.Equal(pending["unassigned"].MediaId, Assert.Single(await store.GetUnassignedMediaAsync(10, ct)).MediaId);
        Assert.Equal("Synced", Assert.Single(await store.GetMediaAsync("a", 10, ct)).CloudState);
        Assert.Equal("Paused", Assert.Single(await store.GetMediaAsync("b", 10, ct)).CloudState);
        foreach (var pair in pending)
            Assert.Equal(pair.Key, File.ReadAllText(pair.Value.OriginalPath));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("global")]
    [InlineData("safe")]
    public async Task SwitchChangedWhileWaitingForTransferGatePreventsRetry(string mode)
    {
        await Game("a", "Twin", true);
        await Seed("a", "allowed");
        var held = await gate.PauseForRestoreAsync(ct);
        var retry = media.RetryCloudUploadAsync("a", ct);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while ((await state.GetOneAsync(CloudTransferKind.Media, "a", ct))?.State != "Transferring")
                await Task.Delay(20, timeout.Token);
            if (mode == "owner") await store.SetPolicyAsync("a", new BackupPolicyDto { UploadAfterBackup = false }, ct);
            if (mode == "global") options.EnableCloudUpload = false;
            if (mode == "safe") options.SafeModeEnabled = true;
        }
        finally { held.Dispose(); }
        var result = await retry;
        Assert.Equal(TaskState.Cancelled, result.State);
        Assert.Empty(calls);
        Assert.Equal("Paused", (await state.GetOneAsync(CloudTransferKind.Media, "a", ct))!.State);
    }

    [Theory]
    [InlineData("global")]
    [InlineData("safe")]
    [InlineData("local")]
    public async Task DisabledOrLocalOnlyOperationLeavesExistingPendingFilesLocal(string mode)
    {
        await Game("a", "Alpha", true);
        await Seed("a", "allowed", "Alpha");
        options.SafeModeEnabled = mode == "safe";
        options.EnableCloudUpload = mode != "global";
        var result = await media.SyncAsync(new MediaSyncRequestDto { UploadAfterSync = true, LocalOnly = mode == "local" }, ct);
        Assert.All(result, x => Assert.Equal(TaskState.Succeeded, x.State));
        Assert.Empty(calls);
        Assert.Equal("Pending", (await store.GetMediaByIdAsync("allowed", ct))!.CloudState);
        Assert.Empty(Remote());
    }

    [Fact]
    public async Task LegacyFalseInheritsOwnerAndExplicitRetryWorksWhileAutomaticQueueIsPaused()
    {
        await Game("a", "Alpha", true);
        await Seed("a", "allowed", "Alpha");
        options.CloudUploadQueuePaused = true;
        await media.SyncAsync(new MediaSyncRequestDto { UploadAfterSync = false, IncludeUnassignedInbox = false }, ct);
        Assert.Equal(new[] { "allowed" }, Remote());
        Assert.Equal(MediaCloudRetryOutcome.Submitted, (await media.RetryCloudUploadForUserAsync("a", ct)).Outcome);
        Assert.Equal(2, calls.Count);
    }

    [Fact]
    public async Task SharedFolderAuthorizesActualOwnerRatherThanTriggeringSession()
    {
        await Game("a", "Alpha Game", true);
        await Game("b", "Beta Game", false);
        var shared = Directory.CreateDirectory(Path.Combine(root, "shared")).FullName;
        await store.AddMediaSourceAsync(new MediaSourceRuleDto
        {
            SourceId = "shared", RootPath = shared, SourceKind = MediaSourceKind.Custom,
            Enabled = true, SharedDirectory = true, IncludePattern = "*.png"
        }, ct);
        await File.WriteAllTextAsync(Path.Combine(shared, "Alpha Game 01.png"), "allowed");
        await File.WriteAllTextAsync(Path.Combine(shared, "Beta Game 02.png"), "private");
        var result = Assert.Single(await media.SyncAsync(new MediaSyncRequestDto
        {
            SharedOnly = true, PlayniteIds = new() { "a" }, UploadAfterSync = true,
            SessionId = "session-a", NotificationSessionId = "session-a"
        }, ct));
        Assert.Equal(TaskState.Succeeded, result.State);
        Assert.Equal(new[] { "allowed" }, Remote());
        Assert.Single(calls);
        Assert.Equal("Paused", Assert.Single(await store.GetMediaAsync("b", 10, ct)).CloudState);
        Assert.Equal("Paused", (await store.GetDashboardGameRecordsAsync(ct)).Single(g => g.Descriptor.PlayniteId == "b").CloudState);
        Assert.Equal("Paused", (await store.GetCloudMediaStatesAsync(ct)).Single(g => g.PlayniteId == "b").State);
        Assert.Contains("暂停", result.Message);
        Assert.Equal("session-a", result.SessionId);
        Assert.Equal("session-a", (await store.GetRecentTasksAsync(1, ct)).Single().SessionId);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("changed")]
    [InlineData("conflict")]
    [InlineData("outside")]
    [InlineData("wrong-id")]
    [InlineData("empty")]
    public async Task UnsafeScopePausesWithoutCopyOrDeletion(string cause)
    {
        await Game("a", "Twin", true);
        var folder = cause switch
        {
            "outside" => Path.Combine(root, "outside"),
            "wrong-id" => Path.Combine("_ById", "not-a", "Screenshots"),
            _ => "Twin"
        };
        if (cause != "empty") await Seed("a", "allowed", folder);
        var path = Path.Combine(options.MediaArchiveDirectory, folder, "allowed.png");
        if (cause == "missing") File.Delete(path);
        if (cause == "changed") File.WriteAllText(path, "altered");
        if (cause == "conflict")
            await store.AddMediaAsync(new MediaItemDto
            {
                PlayniteId = "b", MediaId = "second-owner", ArchivePath = path, OriginalPath = path, CapturedUtc = DateTime.UtcNow,
                Kind = MediaKind.Screenshot, SizeBytes = 7, Sha256 = new string('0', 64)
            }, ct);
        var result = await media.RetryCloudUploadAsync("a", ct);
        Assert.Equal(TaskState.Failed, result.State);
        Assert.Equal("MEDIA_SCOPE_UNCERTAIN", result.ErrorCode);
        Assert.Empty(calls);
        Assert.Empty(Remote());
        Assert.Equal("Paused", (await state.GetOneAsync(CloudTransferKind.Media, "a", ct))!.State);
        if (cause is not ("missing" or "empty")) Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task PauseSurvivesReopenAndRemovesDueRetryWhenOwnerDisablesUpload()
    {
        await Game("a", "Twin", false);
        await Seed("a", "allowed");
        await state.RecordRetryScheduledAsync(CloudTransferKind.Media, "a", 1, DateTime.UtcNow.AddSeconds(-1),
            "RCLONE_NETWORK_FAILED", "offline", ct);
        Assert.Equal(MediaCloudRetryOutcome.PausedByPolicy, (await media.RetryCloudUploadForUserAsync("a", ct)).Outcome);
        var reopened = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        await reopened.InitializeAsync(ct);
        Assert.Equal("Paused", (await reopened.GetCloudTransferAsync("Media:a", ct))!.State);
        Assert.Empty(await reopened.GetDueCloudTransfersAsync(CloudTransferKind.Media, DateTime.UtcNow.AddDays(1), 10, ct));
        Assert.Equal("Paused", (await reopened.GetMediaByIdAsync("allowed", ct))!.CloudState);
        Assert.Empty(calls);
    }

    [Fact]
    public async Task SharedTransferAdapterRejectsRootAncestorLinkAndManifestInjection()
    {
        var client = new RcloneClient(options, (_, _, _, _, _) => throw new InvalidOperationException("must not start"));
        var actual = Directory.CreateDirectory(Path.Combine(root, "actual", "child")).FullName;
        await File.WriteAllTextAsync(Path.Combine(actual, "a.png"), "a");
        foreach (var list in new[] { Array.Empty<string>(), new[] { "../a.png" }, new[] { "a.png\nb.png" }, new[] { "a.png", "a.png" } })
            await Assert.ThrowsAsync<InvalidDataException>(() => client.TransferFilesAsync(actual, "media", list, false, ct));
        var alias = Path.Combine(root, "alias");
        try { Directory.CreateSymbolicLink(alias, Path.Combine(root, "actual")); }
        catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows()) { return; }
        catch (IOException) when (OperatingSystem.IsWindows()) { return; }
        await Assert.ThrowsAsync<InvalidDataException>(() => client.TransferFilesAsync(
            Path.Combine(alias, "child"), "media", new[] { "a.png" }, false, ct));
    }

    [Fact]
    public async Task LegacyAndCurrentRecordsUseDistinctScopedListsAndFailedCheckCannotPromoteStatus()
    {
        await Game("a", "Twin", true);
        await Game("b", "Twin", false);
        await Seed("a", "first");
        await Seed("b", "private");
        var current = Path.Combine(MediaTransferScope.LocalRoot(options.MediaArchiveDirectory, "a"), "Screenshots", "2026", "12");
        await Seed("a", "second", current);
        var foreign = Path.Combine(options.RcloneDestination, Environment.MachineName, "Media", "Twin", "existing.png");
        Directory.CreateDirectory(Path.GetDirectoryName(foreign)!);
        await File.WriteAllTextAsync(foreign, "preserve");
        var task = await media.RetryCloudUploadAsync("a", ct);
        Assert.Equal(TaskState.Succeeded, task.State);
        Assert.Equal(new[] { "first", "preserve", "second" }, Remote());
        Assert.Equal(2, calls.Count);
        Assert.All(calls, argv =>
        {
            var index = Array.IndexOf(argv, "--files-from-raw");
            Assert.True(index > 0);
            Assert.False(File.Exists(argv[index + 1]));
        });
        var request = new CloudTransferVerifyRequestDto { PlayniteId = "a", Kind = CloudTransferKind.Media };
        var verified = await state.VerifyAsync(request, ct);
        Assert.Equal("RemoteVerified", verified.State);
        Assert.Equal(4, calls.Count);
        var changed = Directory.GetFiles(options.RcloneDestination, "second.png", SearchOption.AllDirectories).Single();
        await File.WriteAllTextAsync(changed, "broken");
        Assert.Equal("RCLONE_CHECK_FAILED", (await Assert.ThrowsAsync<WorkerOperationException>(() => state.VerifyAsync(request, ct))).Code);
        Assert.Equal("CheckFailed", (await state.GetOneAsync(CloudTransferKind.Media, "a", ct))!.State);
        Assert.Equal("preserve", File.ReadAllText(foreign));
        Assert.Equal("private", File.ReadAllText((await store.GetMediaByIdAsync("private", ct))!.ArchivePath));
    }

    [Fact]
    public async Task DeferredAutomaticRetryResumesWithoutLosingItsDurableQueueEntry()
    {
        await Game("a", "Twin", true);
        await Seed("a", "allowed");
        await state.RecordRetryScheduledAsync(CloudTransferKind.Media, "a", 2, DateTime.UtcNow.AddSeconds(-1),
            "RCLONE_NETWORK_FAILED", "offline", ct);
        options.CloudUploadQueuePaused = true;
        Assert.Equal(TaskState.Cancelled, (await media.RetryCloudUploadAsync("a", ct)).State);
        Assert.Empty(calls);
        var entry = await store.GetCloudTransferAsync("Media:a", ct);
        Assert.Equal("RetryScheduled", entry!.State);
        Assert.Equal(2, entry.AttemptCount);
        options.CloudUploadQueuePaused = false;
        Assert.Equal(TaskState.Succeeded, (await media.RetryCloudUploadAsync("a", ct)).State);
        Assert.Equal(new[] { "allowed" }, Remote());
    }

    [Fact]
    public async Task OutsideAutomaticWindowDefersWithoutCallingProcess()
    {
        await Game("a", "Twin", true);
        await Seed("a", "allowed");
        var minute = (int)DateTime.Now.TimeOfDay.TotalMinutes;
        options.CloudUploadAllowedStartMinute = (minute + 600) % 1440;
        options.CloudUploadAllowedEndMinute = options.CloudUploadAllowedStartMinute + 1;
        await media.SyncAsync(new MediaSyncRequestDto { IncludeUnassignedInbox = false }, ct);
        Assert.Empty(calls);
        var entry = await store.GetCloudTransferAsync("Media:a", ct);
        Assert.Equal("RetryScheduled", entry!.State);
        Assert.True(entry.NextAttemptUtc > DateTime.UtcNow);
        Assert.Equal(0, entry.AttemptCount);
    }

    [Fact]
    public async Task RescanDoesNotBypassTheDueTimeOfAnExistingRetry()
    {
        await Game("a", "Twin", true);
        await Seed("a", "allowed");
        await store.UpdateMediaCloudStateAsync("a", "RetryScheduled", ct);
        var due = DateTime.UtcNow.AddMinutes(50);
        await state.RecordRetryScheduledAsync(CloudTransferKind.Media, "a", 3, due, "RCLONE_NETWORK_FAILED", "offline", ct);
        await media.SyncAsync(new MediaSyncRequestDto { UploadAfterSync = true }, ct);
        Assert.Empty(calls);
        var entry = await store.GetCloudTransferAsync("Media:a", ct);
        Assert.Equal("RetryScheduled", entry!.State);
        Assert.Equal(due, entry.NextAttemptUtc);
        Assert.Equal(3, entry.AttemptCount);
    }

    [Fact]
    public async Task IpcReturnsOwnerBoundScanRetryAndRemoteCheckResults()
    {
        await Game("a", "Twin", true);
        await Game("b", "Twin", false);
        await Seed("a", "allowed");
        await Seed("b", "private");
        // Exercise the real transport envelopes and dispatcher without starting any hosted service.
        var dispatcher = new IpcRequestDispatcher(catalog: null!, sessions: null!, backup: null!, restore: null!,
            media: media, detection: null!, dashboard: null!, store: store, tasks: null!, ludusavi: null!,
            options: options, gameTools: null!, trainerCatalog: null!, deviceStates: null!, remoteBackups: null!,
            restoreReadiness: null!, environment: null!, diagnostics: null!, integrityCheck: null!, metadataBackup: null!,
            repositoryRebuild: null!, pathRemap: null!, taskReconcile: null!, storageAnalysis: null!,
            retentionSimulation: null!, localMirror: null!, maintenanceReport: null!, healthInspection: null!,
            cloudState: state, gameLock: new GameOperationLock(), logger: NullLogger<IpcRequestDispatcher>.Instance);
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        async Task<T> Send<T>(string type, object payload)
        {
            var envelope = new IpcEnvelope { Type = type, PayloadJson = JsonSerializer.Serialize(payload, json) };
            var response = await dispatcher.DispatchAsync(envelope, ct);
            Assert.True(response.Success, response.ErrorMessage);
            Assert.Equal(envelope.RequestId, response.RequestId);
            Assert.True(response.IsResponse);
            return JsonSerializer.Deserialize<T>(response.PayloadJson, json)!;
        }

        await Send<List<TaskStatusDto>>(MessageTypes.SyncMedia, new { uploadAfterSync = true, localOnly = true });
        Assert.Empty(calls);
        var tasks = await Send<List<TaskStatusDto>>(MessageTypes.SyncMedia,
            new { uploadAfterSync = true, includeUnassignedInbox = false });
        Assert.Equal(2, tasks.Count);
        Assert.Contains("暂停", tasks.Single(t => t.GameId == "b").Message);
        var paused = await Send<MediaCloudRetryResultDto>(MessageTypes.RetryMediaCloudUpload, new { playniteId = "b" });
        Assert.Equal(MediaCloudRetryOutcome.PausedByPolicy, paused.Outcome);
        Assert.Null(paused.Task);
        Assert.Single(calls);
        var retry = await Send<MediaCloudRetryResultDto>(MessageTypes.RetryMediaCloudUpload,
            new { playniteId = "a", notificationIssueId = "same-issue" });
        Assert.Equal(MediaCloudRetryOutcome.Submitted, retry.Outcome);
        Assert.Equal(TaskState.Succeeded, retry.Task!.State);
        Assert.Equal("same-issue", retry.Task.NotificationIssueId);
        Assert.Contains(retry.Task.SourceReferences, r => r.Kind == TaskSourceReferenceKind.CloudTransfer && r.StableId == "Media:a");
        var verified = await Send<CloudTransferStatusDto>(MessageTypes.VerifyCloudTransfer,
            new CloudTransferVerifyRequestDto { PlayniteId = "a", Kind = CloudTransferKind.Media });
        Assert.Equal("RemoteVerified", verified.State);
        Assert.Equal(new[] { "copy", "copy", "check" }, calls.Select(args => args[0]));
        Assert.Equal(new[] { "allowed" }, Remote());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(root, true);
    }
}
