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

public sealed class ManualCloudRetryUsesExistingBackupTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Tests", Guid.NewGuid().ToString("N"));
    private readonly WorkerOptions options;
    private readonly SqliteStateStore store;

    public ManualCloudRetryUsesExistingBackupTests()
    {
        options = new WorkerOptions
        {
            DataDirectory = root,
            LudusaviExecutable = Path.Combine(root, "missing-ludusavi.exe"),
            LudusaviBackupDirectory = Path.Combine(root, "Saves"),
            RcloneExecutable = typeof(ManualCloudRetryUsesExistingBackupTests).Assembly.Location,
            RcloneDestination = "synthetic-remote:",
            EnableCloudUpload = true
        };
        store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
        store.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task RetryUploadsExistingLocalBackupWithoutRequiringAnotherLudusaviBackup()
    {
        Assert.True(File.Exists(options.RcloneExecutable));
        await store.UpsertGamesAsync(new[]
        {
            new GameDescriptorDto
            {
                PlayniteId = "retry-existing-backup",
                Name = "Retry Existing Backup",
                Platform = GamePlatformKind.Steam
            }
        }, CancellationToken.None);

        var runner = new ExternalProcessRunner(NullLogger<ExternalProcessRunner>.Instance);
        var retainedBackup = await IndexedCloudFixture.CreateAsync(store, options, "retry-existing-backup");
        var originalBytes = await File.ReadAllBytesAsync(retainedBackup);
        var rclone = new RcloneClient(options, (_, arguments, _, _, _) =>
        {
            var argv = arguments.ToList();
            Assert.Equal("copy", argv[0]);
            var manifest = File.ReadAllLines(argv[argv.IndexOf("--files-from-raw") + 1]);
            Assert.Contains("opaque/" + Path.GetFileName(retainedBackup), manifest);
            Assert.Contains("opaque/mapping.yaml", manifest);
            return Task.FromResult(ProcessResult.Failed(1, "", "network timeout"));
        });
        var cloudCoordinator = new CloudTransferCoordinator(NullLogger<CloudTransferCoordinator>.Instance);
        var cloudState = new CloudTransferStateService(
            store,
            options,
            rclone,
            cloudCoordinator,
            NullLogger<CloudTransferStateService>.Instance);
        var tasks = new TaskCoordinator(store, new TaskEventBroadcaster(), NullLogger<TaskCoordinator>.Instance, options);
        var catalog = new GameCatalogService(
            store,
            new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance),
            NullLogger<GameCatalogService>.Instance);
        var orchestrator = new BackupOrchestrator(
            catalog,
            store,
            new LudusaviClient(options, runner, NullLogger<LudusaviClient>.Instance),
            rclone,
            cloudCoordinator,
            cloudState,
            tasks,
            options,
            new GameOperationLock(),
            NullLogger<BackupOrchestrator>.Instance);

        var result = await orchestrator.RetryCloudUploadAsync("retry-existing-backup", CancellationToken.None);

        Assert.Equal(TaskState.Failed, result.State);
        Assert.StartsWith("RCLONE_", result.ErrorCode, StringComparison.Ordinal);
        Assert.True(result.BackupResult?.LocalBackupSucceeded);
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(retainedBackup));
        Assert.False(File.Exists(options.LudusaviExecutable));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
