using System.Security.Cryptography;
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

public sealed class SaveCloudScopeTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "gsc-save-" + Guid.NewGuid().ToString("N"));
    private readonly WorkerOptions options;
    private readonly SqliteStateStore store;
    private readonly CloudTransferCoordinator gate = new(NullLogger<CloudTransferCoordinator>.Instance);
    private readonly ExternalProcessRunner runner = new(NullLogger<ExternalProcessRunner>.Instance);
    private readonly List<string[]> calls = new();
    private readonly List<string[]> copyLists = new();
    private bool failNextCopy;
    private const string Id = "game-a";
    private const string Match = "Synthetic A";
    private const string Full = "backup-20261215T000000Z.zip";
    private const string Diff = "backup-20261215T000001Z-diff.zip";
    private readonly CancellationToken ct = CancellationToken.None;

    private readonly Xunit.Abstractions.ITestOutputHelper output;

    public SaveCloudScopeTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        this.output = output;
        options = new WorkerOptions
        {
            DataDirectory = root, EnableCloudUpload = true,
            LudusaviBackupDirectory = Path.Combine(root, "saves"),
            MediaArchiveDirectory = Path.Combine(root, "media"),
            RcloneDestination = Path.Combine(root, "remote"),
            RcloneExecutable = typeof(SaveCloudScopeTests).Assembly.Location
        };
        store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        store.InitializeAsync(ct).GetAwaiter().GetResult();
    }

    private async Task<(BackupOrchestrator Backup, CloudTransferStateService State, RcloneClient Rclone)> CreateAsync(bool actual = false)
    {
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = Id, Name = "Renamed" },
            new GameDescriptorDto { PlayniteId = "game-b", Name = "Renamed" } }, ct);
        await store.SetGameMatchAsync(Id, Match, 1, "key-a", ct);
        await store.SetGameMatchAsync("game-b", "Synthetic B", 1, "key-b", ct);
        await store.SetPolicyAsync(Id, new BackupPolicyDto { UploadAfterBackup = true }, ct);
        var rclone = new RcloneClient(options, (exe, args, stdin, timeout, token) =>
        {
            var argv = args.ToArray();
            calls.Add(argv);
            if (argv[0] == "copy")
            {
                var filesAt = Array.IndexOf(argv, "--files-from-raw");
                if (filesAt >= 0) copyLists.Add(File.ReadAllLines(argv[filesAt + 1]));
                if (failNextCopy)
                {
                    failNextCopy = false;
                    return Task.FromResult(ProcessResult.Failed(1, "", "synthetic network timeout"));
                }
            }
            return actual ? runner.RunAsync(exe, argv, stdin, timeout, token)
                : Task.FromResult(new ProcessResult(0, "", ""));
        });
        var state = new CloudTransferStateService(store, options, rclone, gate, NullLogger<CloudTransferStateService>.Instance);
        var ludusavi = new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance);
        var catalog = new GameCatalogService(store, ludusavi, NullLogger<GameCatalogService>.Instance);
        var tasks = new TaskCoordinator(store, new TaskEventBroadcaster(), NullLogger<TaskCoordinator>.Instance, options);
        var backup = new BackupOrchestrator(catalog, store, ludusavi, rclone, gate, state, tasks, options,
            new GameOperationLock(), NullLogger<BackupOrchestrator>.Instance);
        return (backup, state, rclone);
    }

    private async Task<string> IndexAsync()
    {
        var path = Directory.CreateDirectory(Path.Combine(options.LudusaviBackupDirectory, "opaque-folder")).FullName;
        await File.WriteAllTextAsync(Path.Combine(path, "mapping.yaml"), $$"""
            ---
            name: {{Match}}
            drives:
              drive-C: "C:"
            backups:
              - name: {{Full}}
                when: "2026-12-15T00:00:00Z"
                files:
                  C:/s/test.dat: { hash: a, size: 1 }
                registry:
                  hash: ~
                children:
                  - name: {{Diff}}
                    when: "2026-12-15T00:00:01Z"
                    files:
                      C:/s/test.dat: { hash: b, size: 1 }
                    registry: ~
            """);
        foreach (var name in new[] { Full, Diff })
        {
            var file = Path.Combine(path, name);
            IndexedCloudFixture.WriteZip(file);
            await store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = Id, BackupId = name, LudusaviName = Match,
                ArchivePath = file, CreatedUtc = DateTime.UtcNow
            }, "{}", ct);
        }
        return path;
    }

    [Fact]
    public async Task DisabledDuringGateWaitPausesBothQueueGenerationsWithoutCopying()
    {
        var (backup, state, _) = await CreateAsync();
        await IndexAsync();
        await store.UpsertCloudRetryAsync(new CloudRetryQueueEntry { PlayniteId = Id, NextAttemptUtc = DateTime.UtcNow.AddMinutes(-1) }, ct);
        await state.RecordRetryScheduledAsync(CloudTransferKind.Backup, Id, 1, DateTime.UtcNow.AddMinutes(-1), "NETWORK", "", ct);
        var hold = await gate.PauseForRestoreAsync(ct);
        var retry = backup.RetryCloudUploadAsync(Id, ct);
        try
        {
            for (var n = 0; n < 100 && (await store.GetCloudTransferAsync("Backup:" + Id, ct))?.State != "Transferring"; n++)
                await Task.Delay(15);
            await store.SetPolicyAsync(Id, new BackupPolicyDto { UploadAfterBackup = false }, ct);
        }
        finally { hold.Dispose(); }
        var result = await retry;
        Assert.Empty(calls);
        Assert.True(result.BackupResult?.LocalBackupSucceeded);
        Assert.Equal("Paused", result.BackupResult!.CloudState);
        Assert.Equal("Paused", (await store.GetCloudTransferAsync("Backup:" + Id, ct))!.State);
        Assert.Null(await store.GetCloudRetryAsync(Id, ct));
        Assert.Empty(await store.GetDueCloudTransfersAsync(CloudTransferKind.Backup, DateTime.UtcNow.AddDays(1), 10, ct));
    }

    [Theory]
    [InlineData("unindexed")]
    [InlineData("shared")]
    [InlineData("missing-parent")]
    [InlineData("mapping-mismatch")]
    [InlineData("duplicate-key")]
    [InlineData("escape")]
    [InlineData("safe-mode")]
    [InlineData("global-off")]
    [InlineData("window")]
    public async Task UnsafeOrUnauthorizedScopeNeverFallsBackToVault(string problem)
    {
        var (backup, _, _) = await CreateAsync();
        var folder = problem == "unindexed" ? null : await IndexAsync();
        switch (problem)
        {
            case "shared": await store.SetGameMatchAsync("game-b", Match, 1, "other", ct); break;
            case "missing-parent": File.Delete(Path.Combine(folder!, Full)); break;
            case "mapping-mismatch": await File.WriteAllTextAsync(Path.Combine(folder!, "mapping.yaml"), "name: B"); break;
            case "duplicate-key": await File.AppendAllTextAsync(Path.Combine(folder!, "mapping.yaml"), "\nname: Synthetic A\n"); break;
            case "escape":
                var map = Path.Combine(folder!, "mapping.yaml");
                await File.WriteAllTextAsync(map, (await File.ReadAllTextAsync(map)).Replace(Full, "../" + Full));
                break;
            case "safe-mode": options.SafeModeEnabled = true; break;
            case "global-off": options.EnableCloudUpload = false; break;
            case "window":
                var next = (DateTime.Now.Hour * 60 + DateTime.Now.Minute + 120) % 1440;
                options.CloudUploadAllowedStartMinute = next;
                options.CloudUploadAllowedEndMinute = next + 1;
                break;
        }
        var task = await backup.RetryCloudUploadAsync(Id, ct);
        Assert.Empty(calls);
        Assert.NotEqual(TaskState.Succeeded, task.State);
        var row = await store.GetCloudTransferAsync("Backup:" + Id, ct);
        Assert.Equal(problem == "window" ? "RetryScheduled" : "Paused", row!.State);
    }

    [Theory]
    [InlineData("game")]
    [InlineData("global")]
    [InlineData("safe")]
    public async Task DisabledBeforeBackgroundSweepPausesOldQueueWithoutCopyOrRequeue(string mode)
    {
        var (backup, state, rclone) = await CreateAsync();
        await IndexAsync();
        if (mode == "game") await store.SetPolicyAsync(Id, new BackupPolicyDto(), ct);
        if (mode == "global") options.EnableCloudUpload = false;
        if (mode == "safe") options.SafeModeEnabled = true;
        await store.UpsertCloudRetryAsync(new CloudRetryQueueEntry { PlayniteId = Id, NextAttemptUtc = DateTime.UtcNow.AddMinutes(-1) }, ct);
        await state.RecordRetryScheduledAsync(CloudTransferKind.Backup, Id, 2, DateTime.UtcNow.AddMinutes(-1), "NETWORK", "", ct);
        using var retries = new CloudRetryService(options, store, backup, null!, state, rclone, NullLogger<CloudRetryService>.Instance);
        await retries.StartAsync(ct);
        for (var n = 0; n < 100 && (await store.GetCloudTransferAsync("Backup:" + Id, ct))?.State != "Paused"; n++)
            await Task.Delay(20);
        await retries.StopAsync(ct);
        Assert.Empty(calls);
        Assert.Equal("Paused", (await store.GetCloudTransferAsync("Backup:" + Id, ct))!.State);
        Assert.Null(await store.GetCloudRetryAsync(Id, ct));
        Assert.Empty(await store.GetDueCloudTransfersAsync(CloudTransferKind.Backup, DateTime.UtcNow.AddDays(1), 10, ct));
    }

    [Fact]
    public async Task SharedFolderWithStaleOwnerOrLinkCannotTransfer()
    {
        var (backup, _, _) = await CreateAsync();
        var folder = await IndexAsync();
        if (OperatingSystem.IsLinux())
        {
            File.Delete(Path.Combine(folder, Diff));
            File.CreateSymbolicLink(Path.Combine(folder, Diff), Path.Combine(folder, Full));
            Assert.Equal(BackupCloudScope.Invalid, (await backup.RetryCloudUploadAsync(Id, ct)).ErrorCode);
            File.Delete(Path.Combine(folder, Diff));
            IndexedCloudFixture.WriteZip(Path.Combine(folder, Diff));
        }
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = "game-b", LudusaviName = "Synthetic B", BackupId = Full,
            ArchivePath = Path.Combine(folder, Full), CreatedUtc = DateTime.UtcNow
        }, "{}", ct);
        Assert.Equal(BackupCloudScope.Invalid, (await backup.RetryCloudUploadAsync(Id, ct)).ErrorCode);
        Assert.Empty(calls);
    }

    [Fact]
    public void SimpleMappingEnumeratesOnlyMappedFilesAndLiveDifferentialEntries()
    {
        var scope = BackupCloudScope.Parse("opaque", """
            name: Synthetic
            drives: {drive-C: "C:"}
            backups:
              - name: "."
                files:
                  C:/s/test.dat: {hash: a, size: 2}
                  C:/s/old.dat: {hash: b, size: 2}
                registry: {hash: ~}
                children:
                  - name: backup-20261215T010101Z-diff
                    files:
                      C:/s/test.dat: {hash: c, size: 3}
                      C:/s/old.dat: ~
                    registry: ~
            """);
        Assert.Equal(new[] { "opaque/mapping.yaml", "opaque/drive-C/s/test.dat", "opaque/drive-C/s/old.dat",
            "opaque/backup-20261215T010101Z-diff/drive-C/s/test.dat" }, scope.Files);
    }

    private sealed class RealToolsFactAttribute : FactAttribute
    {
        public RealToolsFactAttribute()
        {
            if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_LUDUSAVI")) ||
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")))
                Skip = "Requires opt-in isolated Linux Ludusavi and Rclone paths.";
        }
    }

    [RealToolsFact]
    public async Task SelectedFilesOnlyAcrossCopyRetryVerifyAndRestore()
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        var rcloneExe = Environment.GetEnvironmentVariable("GSC_SYNTHETIC_RCLONE")!;
        var config = Directory.CreateDirectory(Path.Combine(root, "config")).FullName;
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var target = Directory.CreateDirectory(Path.Combine(root, "restored")).FullName;
        await File.WriteAllTextAsync(Path.Combine(config, "manifest.yaml"), "{}");
        await File.WriteAllTextAsync(Path.Combine(config, "config.yaml"),
            $"customGames:\n  - name: {Match}\n    files:\n      - '{source}/*.dat'\n" +
            $"redirects:\n  - kind: restore\n    source: '{source}'\n    target: '{target}'\n");
        options.LudusaviExecutable = Path.Combine(root, "synthetic-ludusavi");
        await File.WriteAllTextAsync(options.LudusaviExecutable,
            $"#!/bin/sh\nexport HOME='{root}' XDG_CONFIG_HOME='{config}'\nexec \"$GSC_SYNTHETIC_LUDUSAVI\" --config '{config}' --no-manifest-update \"$@\"\n");
        File.SetUnixFileMode(options.LudusaviExecutable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        options.RcloneExecutable = rcloneExe;
        var (backup, state, rclone) = await CreateAsync(actual: true);
        var a = Path.Combine(source, "a.dat");
        var unchanged = Path.Combine(source, "unchanged.dat");
        await File.WriteAllTextAsync(a, "Synthetic A");
        await File.WriteAllTextAsync(unchanged, "parent only");
        var remote = Path.Combine(options.RcloneDestination, options.DeviceStorageKey, "Saves");
        var localB = Directory.CreateDirectory(Path.Combine(options.LudusaviBackupDirectory, "B")).FullName;
        var remoteB = Directory.CreateDirectory(Path.Combine(remote, "B")).FullName;
        await File.WriteAllTextAsync(Path.Combine(localB, "b.dat"), "do not upload");
        await File.WriteAllTextAsync(Path.Combine(remoteB, "b.dat"), "original remote B");
        await File.WriteAllTextAsync(Path.Combine(options.LudusaviBackupDirectory, "unowned.dat"), "unowned");
        var request = new BackupRequestDto { PlayniteIds = new List<string> { Id }, Force = true };
        static string Digest(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        static string[] Manifest(string path) => Directory.GetFiles(path, "*", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(path, x) + "=" + Digest(x)).Order(StringComparer.Ordinal).ToArray();
        var originalB = Manifest(remoteB);
        output.WriteLine("B before: " + string.Join(", ", originalB));
        var first = Assert.Single(await backup.BackupAsync(request, ct));
        Assert.True(first.State == TaskState.Succeeded, first.ErrorCode + ": " + first.ErrorMessage);
        Assert.Equal("original remote B", await File.ReadAllTextAsync(Path.Combine(remoteB, "b.dat")));
        Assert.False(File.Exists(Path.Combine(remote, "unowned.dat")));
        var original = Assert.Single(await store.GetBackupVersionsAsync(Id, ct));
        var gameFolder = Path.GetDirectoryName(original.ArchivePath)!;
        var name = Path.GetFileName(gameFolder);
        await File.WriteAllTextAsync(Path.Combine(gameFolder, "unindexed.dat"), "do not upload");
        await File.WriteAllTextAsync(a, "second version");
        var hash = SHA256.HashData(await File.ReadAllBytesAsync(a));
        var second = Assert.Single(await backup.BackupAsync(request, ct));
        Assert.True(second.State == TaskState.Succeeded, second.ErrorCode + ": " + second.ErrorMessage);
        var latest = (await store.GetBackupVersionsAsync(Id, ct)).First();
        Assert.EndsWith("-diff.zip", latest.BackupId);
        Assert.Equal(TaskState.Succeeded, (await backup.RetryCloudUploadAsync(Id, ct)).State);
        using var retries = new CloudRetryService(options, store, backup, null!, state, rclone, NullLogger<CloudRetryService>.Instance);
        await state.RecordRetryScheduledAsync(CloudTransferKind.Backup, Id, 1, DateTime.UtcNow.AddSeconds(-1), "NETWORK", "", ct);
        await retries.StartAsync(ct);
        for (var n = 0; n < 200 && (await store.GetCloudTransferAsync("Backup:" + Id, ct))?.State != "Uploaded"; n++)
            await Task.Delay(25);
        await retries.StopAsync(ct);
        Assert.Equal(4, calls.Count(x => x[0] == "copy"));
        Assert.Equal(4, copyLists.Count);
        Assert.All(copyLists, files => Assert.All(files, file => Assert.StartsWith(name + "/", file)));
        Assert.All(copyLists.Skip(1), files => Assert.Equal(3, files.Length));
        var expected = new[] { name + "/mapping.yaml", name + "/" + original.BackupId, name + "/" + latest.BackupId };
        for (var i = 0; i < copyLists.Count; ++i)
        {
            Assert.Equal(expected.Take(i == 0 ? 2 : 3).Order(StringComparer.Ordinal), copyLists[i].Order(StringComparer.Ordinal));
            output.WriteLine($"Allow[{i}]: " + string.Join(", ", copyLists[i]));
        }
        var actualFiles = Manifest(remote);
        output.WriteLine("Remote after retries: " + string.Join(", ", actualFiles));
        Assert.Equal(expected.Select(x => x + "=" + Digest(Path.Combine(options.LudusaviBackupDirectory, x)))
            .Concat(originalB.Select(x => "B/" + x)).Order(StringComparer.Ordinal), actualFiles);
        Assert.Equal("RemoteVerified", (await state.VerifyAsync(
            new CloudTransferVerifyRequestDto { PlayniteId = Id, Kind = CloudTransferKind.Backup }, ct)).State);
        Assert.Equal("original remote B", await File.ReadAllTextAsync(Path.Combine(remoteB, "b.dat")));
        Assert.Equal(new[] { original.BackupId, latest.BackupId, "mapping.yaml" }.OrderBy(x => x),
            Directory.EnumerateFiles(Path.Combine(remote, name)).Select(Path.GetFileName).OrderBy(x => x));
        Assert.False(File.Exists(Path.Combine(remote, "unowned.dat")));
        var client = new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance);
        var stageService = new RemoteBackupStagingService(options, rclone, client,
            new GameCatalogService(store, client, NullLogger<GameCatalogService>.Instance), store, gate,
            new TaskCoordinator(store, new TaskEventBroadcaster(), NullLogger<TaskCoordinator>.Instance, options));
        var staged = await stageService.StageAsync(new RemoteBackupStageRequestDto
        {
            PlayniteId = Id, RemoteDevice = "SyntheticDevice",
            RemoteDeviceId = options.DeviceId, BackupId = latest.BackupId
        }, ct);
        var stage = await stageService.RevalidateAsync(staged.StagingId, ct);
        Assert.Equal(new[] { name }, Directory.GetDirectories(stage.VaultPath).Select(Path.GetFileName));
        Assert.False(File.Exists(Path.Combine(stage.VaultPath, "B", "b.dat")));
        var states = new DeviceStateService(options, store, rclone, gate, NullLogger<DeviceStateService>.Instance);
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = "game-b", LudusaviName = "Synthetic B", BackupId = "B-test", CreatedUtc = DateTime.UtcNow
        }, "{}", ct);
        var sidecarResult = await states.SyncAsync(ct);
        Assert.True(sidecarResult.Uploaded);
        var published = await File.ReadAllTextAsync(Path.Combine(options.RcloneDestination, options.DeviceId,
            "DeviceState", options.DeviceId + ".json"));
        Assert.Contains(Id, published);
        Assert.DoesNotContain("game-b", published);
        // A separate restore root keeps both synthetic inputs in place and proves actual recreation.
        var sourceManifest = Manifest(source);
        var preview = await client.RestoreFromPathAsync(stage.VaultPath, Match, latest.BackupId, true, ct);
        Assert.True(preview.Success, preview.ErrorMessage);
        Assert.Contains(Path.Combine(target, "a.dat"), preview.RawOutput);
        Assert.Contains(Path.Combine(target, "unchanged.dat"), preview.RawOutput);
        Assert.Empty(Manifest(target));
        var restore = await client.RestoreFromPathAsync(stage.VaultPath, Match, latest.BackupId, false, ct);
        Assert.True(restore.Success, restore.ErrorMessage);
        Assert.Equal(hash, SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(target, "a.dat"))));
        Assert.Equal("parent only", await File.ReadAllTextAsync(Path.Combine(target, "unchanged.dat")));
        Assert.Equal(sourceManifest, Manifest(source));
        Assert.Equal(sourceManifest, Manifest(target));
        output.WriteLine("A source and restored: " + string.Join(", ", sourceManifest));
        // A provider error must leave a durable local version, and disabling A
        // before the next sweep must retire both retry representations.
        failNextCopy = true;
        var failed = Assert.Single(await backup.BackupAsync(request, ct));
        Assert.Equal("RCLONE_NETWORK_FAILED", failed.ErrorCode);
        Assert.True(failed.BackupResult!.LocalBackupSucceeded);
        Assert.Equal("RetryScheduled", failed.BackupResult.CloudState);
        Assert.NotNull(await store.GetCloudRetryAsync(Id, ct));
        var previousCalls = calls.Count;
        var beforeDisable = Manifest(options.RcloneDestination);
        await store.SetPolicyAsync(Id, new BackupPolicyDto(), ct);
        await store.DeferCloudRetryAsync(Id, DateTime.UtcNow.AddSeconds(-1), "due", ct);
        using var restarted = new CloudRetryService(options, store, backup, null!, state, rclone, NullLogger<CloudRetryService>.Instance);
        await restarted.StartAsync(ct);
        for (var n = 0; n < 100 && (await store.GetCloudTransferAsync("Backup:" + Id, ct))?.State != "Paused"; n++)
            await Task.Delay(20);
        await restarted.StopAsync(ct);
        Assert.Equal(previousCalls, calls.Count);
        Assert.Equal(beforeDisable, Manifest(options.RcloneDestination));
        Assert.Equal(originalB, Manifest(remoteB));
        output.WriteLine("Disabled: 0 new calls; remote unchanged. B after: " + string.Join(", ", Manifest(remoteB)));
        Assert.Null(await store.GetCloudRetryAsync(Id, ct));
        Assert.Equal("Paused", (await store.GetCloudTransferAsync("Backup:" + Id, ct))!.State);
        Assert.Contains(await store.GetBackupVersionsAsync(Id, ct), x => x.BackupId == latest.BackupId);
    }

    [Fact]
    public async Task PublishedStateContainsOnlyEligibleGamesAndTheCurrentDeviceFile()
    {
        var (backup, _, _) = await CreateAsync();
        await IndexAsync();
        Assert.Equal(TaskState.Succeeded, (await backup.RetryCloudUploadAsync(Id, ct)).State);
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = "game-b", LudusaviName = "Synthetic B", BackupId = "B-test", CreatedUtc = DateTime.UtcNow
        }, "{}", ct);
        var directory = Directory.CreateDirectory(Path.Combine(root, "DeviceState"));
        await File.WriteAllTextAsync(Path.Combine(directory.FullName, "old-device.json"), "legacy");
        var uploaded = "";
        var rclone = new RcloneClient(options, (_, arguments, _, _, _) =>
        {
            var args = arguments.ToList();
            if (args[0] == "copy")
            {
                uploaded = File.ReadAllText(Path.Combine(args[1], options.DeviceId + ".json"));
                Assert.False(File.Exists(Path.Combine(args[1], "old-device.json")));
            }
            return Task.FromResult(new ProcessResult(0, "", ""));
        });
        var service = new DeviceStateService(options, store, rclone, gate, NullLogger<DeviceStateService>.Instance);
        Assert.True((await service.SyncAsync(ct)).Uploaded);
        Assert.Contains(Id, uploaded);
        Assert.DoesNotContain("game-b", uploaded);
        Assert.Equal("legacy", await File.ReadAllTextAsync(Path.Combine(directory.FullName, "old-device.json")));
    }


    [Fact]
    public async Task PausedQueueDefersBackgroundWithoutBlockingManualRetry()
    {
        var (backup, _, _) = await CreateAsync();
        await IndexAsync();
        options.CloudUploadQueuePaused = true;
        Assert.Equal(BackupCloudScope.QueuePaused, (await backup.RetryCloudUploadAsync(Id, ct, background: true)).ErrorCode);
        Assert.Empty(calls);
        Assert.Equal("RetryScheduled", (await store.GetCloudTransferAsync("Backup:" + Id, ct))!.State);
        Assert.Equal(TaskState.Succeeded, (await backup.RetryCloudUploadAsync(Id, ct)).State);
        Assert.Single(calls);
    }

    [Theory]
    [InlineData("extra-member")]
    [InlineData("wrong-size")]
    [InlineData("legacy-registry")]
    [InlineData("ambiguous-registry")]
    public async Task UndeclaredOrAmbiguousPayloadCannotTransfer(string reason)
    {
        var (backup, _, _) = await CreateAsync();
        var directory = await IndexAsync();
        if (reason.EndsWith("registry", StringComparison.Ordinal))
        {
            var simple = Full[..^4];
            var mapping = Path.Combine(directory, "mapping.yaml");
            await File.WriteAllTextAsync(mapping, (await File.ReadAllTextAsync(mapping))
                .Replace(Full, simple).Replace("hash: ~", "hash: 00"));
            var folder = Directory.CreateDirectory(Path.Combine(directory, simple)).FullName;
            Directory.CreateDirectory(Path.Combine(folder, "drive-C", "s"));
            await File.WriteAllTextAsync(Path.Combine(folder, "drive-C", "s", "test.dat"), "a");
            await File.WriteAllTextAsync(Path.Combine(folder, "registry.yaml"), "legacy");
            if (reason == "ambiguous-registry") await File.WriteAllTextAsync(Path.Combine(folder, "registry.reg"), "current");
            await store.RemoveMissingBackupVersionsAsync(Id, new[] { Diff }, ct);
            await store.AddBackupVersionAsync(new BackupVersionDto
            {
                PlayniteId = Id, BackupId = simple, LudusaviName = Match,
                ArchivePath = folder, CreatedUtc = DateTime.UtcNow
            }, "{}", ct);
        }
        else
        {
            using var zip = System.IO.Compression.ZipFile.Open(Path.Combine(directory, Full), System.IO.Compression.ZipArchiveMode.Update);
            if (reason == "wrong-size") zip.GetEntry("drive-C/s/test.dat")!.Delete();
            using var stream = zip.CreateEntry(reason == "wrong-size" ? "drive-C/s/test.dat" : "drive-C/private.dat").Open();
            stream.Write(new byte[] { 1, 2, 3 });
        }
        Assert.Equal(BackupCloudScope.Invalid, (await backup.RetryCloudUploadAsync(Id, ct)).ErrorCode);
        Assert.Empty(calls);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
