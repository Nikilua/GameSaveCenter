using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using GameSaveCenter.Contracts;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed partial class ManagedSaveRuleTests
{
    [Fact]
    public async Task Round3MissedPageDecisionPersistsAfterGenuineOlderResponseIsDeliveredLate()
    {
        const string otherGame = "same-name-other-id";
        await StartAsync();
        var owned = Directory.CreateDirectory(Path.Combine(root, "scan-owned")).FullName;
        for (var directory = 0; directory < 101; directory++)
            for (var probe = 0; probe < 10; probe++)
                Save(Path.Combine("scan-owned", $"Path-{directory:D3}"), $"probe-{probe:D2}.sav", "synthetic");
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = otherGame, Name = "Synthetic" } }, token);

        Task<SaveCandidateScanDto> Scan(string gameId, string folder) => Call<SaveCandidateScanDto>(MessageTypes.ScanSaveCandidates,
            new DetectionRequestDto { PlayniteId = gameId, AdditionalRoots = new() { folder, folder + Path.DirectorySeparatorChar } });
        Task<SaveCandidatePageDto> Page(string gameId, int offset = 0, bool ignored = false)
            => Call<SaveCandidatePageDto>(MessageTypes.ListSaveCandidatePage, new SaveCandidateQueryDto
                { PlayniteId = gameId, Limit = 100, Offset = offset, PendingOnly = !ignored, IgnoredOnly = ignored });

        var scan = await Scan(Id, owned);
        Assert.Equal((101, 101, 101), (scan.HitCount, scan.NewCount, scan.PendingCount));
        var firstPage = await Page(Id);
        Assert.Equal(101, firstPage.Total);
        Assert.Equal(100, firstPage.Items.Count);
        Assert.True(firstPage.PendingOnly);

        var captured = new TaskCompletionSource<SaveCandidatePageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deliver = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<SaveCandidatePageDto> HoldResponse()
        {
            // The real dispatcher already produced this old snapshot. Only its
            // delivery to this test client is held; do not mock rows or the detector.
            var snapshot = await Page(Id, offset: 100);
            captured.SetResult(snapshot);
            await deliver.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
            return snapshot;
        }
        var delayed = HoldResponse();
        try
        {
            var oldPage = await captured.Task.WaitAsync(TimeSpan.FromSeconds(8), token);
            var expected = Assert.Single(oldPage.Items);
            Assert.Equal(100, oldPage.Offset);
            Assert.Equal("Pending", expected.Status);
            var decision = new AcceptSavePathRequestDto
                { PlayniteId = Id, Path = expected.Path.ToUpperInvariant() + Path.DirectorySeparatorChar };
            await Call<JsonElement>(MessageTypes.RejectSavePath, decision);
            var laterScan = await Scan(Id, owned);
            Assert.Equal((101, 0, 100), (laterScan.HitCount, laterScan.NewCount, laterScan.PendingCount));
            var now = await Page(Id);
            Assert.Equal(100, now.Counts.Pending);
            Assert.Equal(1, now.Counts.Rejected);
            Assert.DoesNotContain(now.Items, row => row.Path.Equals(expected.Path, StringComparison.OrdinalIgnoreCase));
            Assert.Equal("Rejected", Assert.Single((await Page(Id, ignored: true)).Items).Status);
            Assert.Equal((1, 1, 1), TupleFor(await Scan(otherGame, expected.Path)));
            var other = Assert.Single((await Page(otherGame)).Items);
            Assert.Equal(otherGame, other.PlayniteId);
            Assert.Equal("Pending", other.Status);
            Assert.Equal(expected.Path, other.Path);
            Assert.False(delayed.IsCompleted);
            deliver.TrySetResult(true);
            Assert.Equal("Pending", Assert.Single((await delayed).Items).Status); // It really was stale.

            await StartAsync();
            var persisted = Assert.Single((await Page(Id, ignored: true)).Items);
            Assert.Equal(Id, persisted.PlayniteId);
            Assert.Equal(expected.Path, persisted.Path);
            Assert.Equal("Rejected", persisted.Status);
            Assert.Equal(otherGame, Assert.Single((await Page(otherGame)).Items).PlayniteId);
            output.WriteLine($"Real Worker dispatcher: {scan.HitCount} physical candidates, initial 100+1 pages; C after reject/rescan 100 pending/1 ignored, A same directory pending, old C page delivered late; both persisted after service restart.");
        }
        finally { deliver.TrySetResult(true); }

        static (int, int, int) TupleFor(SaveCandidateScanDto dto) => (dto.HitCount, dto.NewCount, dto.PendingCount);
    }

    [RealCli]
    public async Task Round3TwoDistinctSameNamedPayloadsRestoreWhenLiveIsNewerThanLastBackup()
    {
        const string otherGame = "same-name-other-id";
        await StartAsync(true);
        var y = Save("Y", "slot.sav", "synthetic Y v1");
        var z = Save("Z", "slot.sav", "synthetic Z v1 different");
        var other = Save("B", "slot.sav", "synthetic outside sentinel");
        var sources = new[] { y, z, other };
        var targets = new[] { Path.GetDirectoryName(y)!, Path.GetDirectoryName(z)! };
        var original = sources.Select(Digest).ToArray();
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = otherGame, Name = "Synthetic" } }, token);

        Assert.True((await Rules("Preview", targets[0])).Success);
        Assert.Null(await store.GetManagedRulesAsync(Id, token)); // Preview declined; no enable/write.
        await Enable(y); // Approved rule, but no backup request yet.
        await StartAsync(true);
        Assert.Equal("Ready", Assert.Single((await Rules("List")).Rules).State);
        Assert.Empty(await store.GetBackupVersionsAsync(Id, token));
        var stale = await Rules("Preview", targets[1]);
        Assert.True(stale.Success);
        await File.AppendAllTextAsync(z, " changed before consent", token);
        var declined = await Rules("Enable", targets[1], confirmation: stale.Confirmation);
        Assert.False(declined.Success);
        Assert.Single((await Rules("List")).Rules);
        await File.WriteAllTextAsync(z, "synthetic Z v1 different", token);
        await Enable(z);
        Assert.Equal(2, (await Rules("List")).Rules.Count(rule => rule.Enabled));
        Assert.Empty(await store.GetBackupVersionsAsync(Id, token));
        Assert.Equal(original, sources.Select(Digest));

        await Backup();
        var first = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        var firstArchiveDigest = Digest(first.ArchivePath);
        AssertZip(first.ArchivePath, original);
        var firstTask = Assert.Single(await store.GetRecentTasksAsync(10, token));
        Assert.Equal(Id, firstTask.GameId);
        Assert.Contains(firstTask.SourceReferences, link => link.Kind == TaskSourceReferenceKind.BackupVersion && link.StableId == first.BackupId);
        var home = await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { });
        Assert.Equal(1, Assert.Single(home.Games, game => game.PlayniteId == Id).BackupVersionCount);
        Assert.Equal(0, Assert.Single(home.Games, game => game.PlayniteId == otherGame).BackupVersionCount);
        Assert.Contains(home.RecentTasks, task => task.TaskId == firstTask.TaskId && task.GameId == Id);

        await Backup(); // Normal dedup must still use the existing version.
        Assert.Equal(first.BackupId, Assert.Single(await store.GetBackupVersionsAsync(Id, token)).BackupId);
        await Task.Delay(TimeSpan.FromMilliseconds(1150), token);
        await File.WriteAllTextAsync(y, "synthetic Y version two", token);
        await File.WriteAllTextAsync(z, "synthetic Z distinct version two", token);
        var versionTwo = sources.Select(Digest).ToArray();
        await Backup();
        var second = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.BackupId != first.BackupId);
        var secondArchiveDigest = Digest(second.ArchivePath);
        AssertZip(second.ArchivePath, versionTwo);

        // Independent, positively executable variant. Exact-current=v2 refusal has
        // its own regression; never mistake this new live state for that case.
        await File.WriteAllTextAsync(y, "post-v2 unbacked-up Y protect me", token);
        await File.WriteAllTextAsync(z, "post-v2 unbacked-up Z distinct bytes protect me", token);
        var live = sources.Select(Digest).ToArray();
        var protectedBytes = new FileInfo(y).Length + new FileInfo(z).Length;
        var target = await Call<RestoreConfirmationPreviewDto>(MessageTypes.RestoreConfirmationPreview,
            new RestoreConfirmationPreviewQueryDto { PlayniteId = Id, BackupId = first.BackupId });
        Assert.True(target.HasFileList);
        Assert.Equal(2, target.FileCount);
        Assert.Equal(targets.OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            target.TargetDirectories.Select(Path.GetFullPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        var refused = await server.DispatchClientRequestAsync(new IpcEnvelope
        {
            Type = MessageTypes.RestoreExecute,
            RequestId = Guid.NewGuid().ToString("N"),
            PayloadJson = JsonSerializer.Serialize(new RestoreRequestDto
                { PlayniteId = Id, BackupId = first.BackupId, ConfirmedCurrentSnapshot = false, ConfirmedGameClosed = true }, json),
        }, token);
        Assert.False(refused.Success);
        Assert.Equal(live, sources.Select(Digest));
        Assert.Equal(2, (await store.GetBackupVersionsAsync(Id, token)).Count);

        var restored = await Call<TaskStatusDto>(MessageTypes.RestoreExecute,
            new RestoreRequestDto { PlayniteId = Id, BackupId = first.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.True(restored.State == TaskState.Succeeded, restored.ErrorCode + restored.ErrorMessage);
        Assert.Equal(original, sources.Select(Digest));
        var history = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        Assert.Equal(3, history.TotalCount);
        var safety = Assert.Single(history.Items, row => row.IsPreRestore && row.IsLocked);
        Assert.NotEqual(first.BackupId, safety.BackupId);
        Assert.NotEqual(second.BackupId, safety.BackupId);
        Assert.Equal(2, safety.FileCount);
        Assert.Equal(protectedBytes, safety.TotalBytes);
        Assert.Equal(firstArchiveDigest, Digest(first.ArchivePath));
        Assert.Equal(secondArchiveDigest, Digest(second.ArchivePath));
        AssertZip(safety.ArchivePath, live);
        Assert.Empty(await store.GetBackupVersionsAsync(otherGame, token));
        output.WriteLine($"Actual Ludusavi + Worker: C={Id}; same-name B={otherGame}; v1={first.BackupId}; v2={second.BackupId}; confirmed restore={restored.TaskId}; newly locked={safety.BackupId}; member count={safety.FileCount}, reported bytes={safety.TotalBytes}.");
        output.WriteLine($"Y/slot.sav v1/restored={original[0]}, safety={live[0]}; Z/slot.sav v1/restored={original[1]}, safety={live[1]}; B/slot.sav unchanged={original[2]}.");

        static void AssertZip(string path, string[] expected)
        {
            using var zip = ZipFile.OpenRead(path);
            var entries = zip.Entries.Where(entry => entry.Name.Length != 0).ToArray();
            Assert.Equal(2, entries.Length);
            for (var index = 0; index < 2; index++)
            {
                var suffix = index == 0 ? "/Y/slot.sav" : "/Z/slot.sav";
                var entry = Assert.Single(entries, candidate => candidate.FullName.Replace('\\', '/').EndsWith(suffix, StringComparison.Ordinal));
                using var stream = entry.Open();
                Assert.Equal(expected[index], Convert.ToHexString(SHA256.HashData(stream)));
            }
        }
    }
}
