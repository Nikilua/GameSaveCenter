using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class V7StorageAnalysisPresentationTests
{
    [Fact]
    public void PendingAnalysisDoesNotPresentUnknownQuantitiesAsZero()
    {
        var pending = new StorageAnalysisDto { CheckedUtc = default };

        Assert.Equal("未知", pending.IndexedBackupBytesDisplay);
        Assert.Equal("未知", pending.RepositoryBytesDisplay);
        Assert.Equal("未知", pending.VolumeFreeDisplay);
        Assert.Equal("未知", pending.VolumeTotalDisplay);
        Assert.Equal("未知", pending.VolumeUsedDisplay);
        Assert.Contains("尚未分析", pending.HistoricalGrowthRangeDisplay);
        Assert.Contains("尚未检查", pending.MissingIndexedPathSummary);
    }

    [Fact]
    public void ActualZeroFreeSpaceOnMeasuredFullVolumeStillDisplaysZeroBytes()
    {
        var snapshot = new StorageAnalysisDto
        {
            CheckedUtc = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc),
            BackupDirectoryAvailable = true,
            RepositoryMeasurementComplete = true,
            VolumeTotalBytes = 1_024,
            VolumeFreeBytes = 0
        };

        Assert.Equal("0 B", snapshot.VolumeFreeDisplay);
        Assert.Equal("1 KiB", snapshot.VolumeTotalDisplay);
        Assert.Equal("1 KiB", snapshot.VolumeUsedDisplay);
        Assert.Equal("0 B", snapshot.RepositoryBytesDisplay);
        Assert.Equal("0 B", snapshot.IndexedBackupBytesDisplay);
    }

    [Fact]
    public async Task MissingDirectoryStillReportsAnActuallyEmptySqliteIndexButNoVolumeUsage()
    {
        var root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Tests", Guid.NewGuid().ToString("N"));
        var options = new WorkerOptions
        {
            DataDirectory = Path.Combine(root, "Data"),
            LudusaviBackupDirectory = Path.Combine(root, "NotCreated"),
            MediaArchiveDirectory = Path.Combine(root, "Media"),
            EnableCloudUpload = false
        };

        try
        {
            Directory.CreateDirectory(options.DataDirectory);
            var store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
            await store.InitializeAsync(CancellationToken.None);
            // Initialization creates the configured storage directory. Point the subsequent
            // read-only analyses at a different, genuinely absent location.
            options.LudusaviBackupDirectory = Path.Combine(root, "MissingAfterIndexInitialization");
            Assert.False(Directory.Exists(options.LudusaviBackupDirectory));
            var storageAnalysis = new StorageAnalysisService(options, store, NullLogger<StorageAnalysisService>.Instance);
            var result = await storageAnalysis.AnalyzeAsync(CancellationToken.None);

            Assert.NotEqual(default, result.CheckedUtc);
            Assert.False(result.BackupDirectoryAvailable);
            Assert.False(result.RepositoryMeasurementComplete);
            Assert.Equal(0, result.BackupVersionCount);
            Assert.Equal(0, result.IndexedBackupBytes);
            Assert.Equal("0 B", result.IndexedBackupBytesDisplay);
            Assert.Equal("未知", result.RepositoryBytesDisplay);
            Assert.Contains("路径状态未知", result.MissingIndexedPathSummary);
            Assert.Collection(result.Trends,
                week => Assert.Equal(0, week.AddedVersionCount),
                month => Assert.Equal(0, month.AddedVersionCount),
                quarter => Assert.Equal(0, quarter.AddedVersionCount));

            var mirror = new LocalMirrorService(options, NullLogger<LocalMirrorService>.Instance);
            var integrity = new IntegrityCheckService(options, store, NullLogger<IntegrityCheckService>.Instance);
            var retention = new RetentionSimulationService(options, store, NullLogger<RetentionSimulationService>.Instance);
            var report = await new MaintenanceReportService(options, store, storageAnalysis, mirror, integrity, retention,
                NullLogger<MaintenanceReportService>.Instance).GetAsync(CancellationToken.None);
            var unknownStart = report.ReportText.IndexOf("## 未知（", StringComparison.Ordinal);

            Assert.True(unknownStart > 0);
            Assert.DoesNotContain("存储卷：", report.ReportText[..unknownStart]);
            Assert.Contains("存储卷：容量或剩余空间未知，无法计算使用比例。", report.ReportText[unknownStart..]);
            Assert.DoesNotContain("0% used", report.ReportText);
            Assert.Equal("未知", result.VolumeFreeDisplay);
            Assert.Equal("未知", result.VolumeTotalDisplay);
            Assert.Equal("未知", result.VolumeUsedDisplay);
            Assert.False(Directory.Exists(options.LudusaviBackupDirectory));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
