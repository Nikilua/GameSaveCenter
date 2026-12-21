using System.Text.Json;
using GameSaveCenter.Worker.Services;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class ManagedSaveRuleArchivePathTests
{
    [Fact]
    public void NativeBackupListPathMatchesOnlyTheExactGuardedArchive()
    {
        const string backupId = "backup-20261221T030511Z.zip";
        var root = Path.Combine(Path.GetTempPath(), "SyntheticArchivePathComparison");
        var backupDirectory = Path.Combine(root, "A");
        // Pinned Ludusavi 0.31.0 StrictPath::render emits forward slashes even on Windows.
        var vendorPath = backupDirectory.Replace(Path.DirectorySeparatorChar, '/');
        using var report = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            games = new Dictionary<string, object>
            {
                ["Synthetic"] = new { backupPath = vendorPath, backups = new[] { new { name = backupId, when = "2026-12-21T03:05:11Z", locked = true } } }
            }
        }));
        var listed = Assert.Single(LudusaviResultParser.ParseBackupList(report.RootElement, "game-a-id", "Synthetic"));
        var checkedPath = Path.GetFullPath(Path.Combine(backupDirectory, backupId));

        if (OperatingSystem.IsWindows())
            Assert.NotEqual(checkedPath, listed.ArchivePath); // Reproduce the actual raw mismatch.
        Assert.True(VerifiedExistingRestoreProtection.MatchesArchivePath(checkedPath, listed.ArchivePath));
        Assert.False(VerifiedExistingRestoreProtection.MatchesArchivePath(checkedPath, Path.Combine(root, "B", backupId)));
        Assert.False(VerifiedExistingRestoreProtection.MatchesArchivePath(checkedPath, Path.Combine(root, "a", backupId)));
        Assert.False(VerifiedExistingRestoreProtection.MatchesArchivePath(checkedPath, Path.Combine(backupDirectory, "backup-20261221T030509Z.zip")));
        Assert.False(VerifiedExistingRestoreProtection.MatchesArchivePath(checkedPath, Path.Combine("A", backupId)));
    }
}
