using System.IO.Compression;
using System.Text.Json;
using GameSaveCenter.Contracts;
using Microsoft.Data.Sqlite;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed partial class ManagedSaveRuleTests
{
    [RealCli]
    public async Task CurrentExactlyEqualsVersionTwoThenConfirmedRestoreAndRestartedUndoReturnExactBytes()
    {
        const string otherId = "same-name-other-id";
        options.Compression = "zstd"; // Exercise the product default, not just deflate.
        await StartAsync(true);
        var y = Save("Y", "slot.sav", "A first Y");
        var z = Save("Z", "slot.sav", "A first Z distinct");
        var b = Save("B", "slot.sav", "same-name B sentinel");
        var files = new[] { y, z, b };
        var firstBytes = files.Select(Digest).ToArray();
        await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = otherId, Name = "Synthetic" } }, token);
        await Enable(y); await Enable(z); await Backup();
        var v1 = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(TimeSpan.FromMilliseconds(1150), token);
        File.WriteAllText(y, "A second Y different");
        File.WriteAllText(z, "A second Z materially different");
        var secondBytes = files.Select(Digest).ToArray();
        await Backup();
        var v2 = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.BackupId != v1.BackupId);
        await Call<object>(MessageTypes.UpdateBackupMetadata, new BackupMetadataUpdateDto
            { PlayniteId = Id, BackupId = v2.BackupId, Comment = "User's v2 note", Locked = false });
        var archives = new[] { Digest(v1.ArchivePath), Digest(v2.ArchivePath) };
        var cancelled = await SendRestoreReuseTestRequest(MessageTypes.RestoreExecute, new RestoreRequestDto
            { PlayniteId = Id, BackupId = v1.BackupId, ConfirmedCurrentSnapshot = false, ConfirmedGameClosed = true });
        Assert.False(cancelled.Success);
        Assert.Equal(secondBytes, files.Select(Digest));
        Assert.False((await store.GetBackupVersionsAsync(Id, token)).Single(row => row.BackupId == v2.BackupId).IsLocked);
        Assert.Null(await store.GetLatestRestoreReuseAsync(Id, null, token));
        var restored = await Call<TaskStatusDto>(MessageTypes.RestoreExecute,
            new RestoreRequestDto { PlayniteId = Id, BackupId = v1.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.True(restored.State == TaskState.Succeeded, restored.ErrorCode + restored.ErrorMessage);
        Assert.Equal(firstBytes, files.Select(Digest));
        Assert.False(restored.RestoreReport!.PreRestoreCreated);
        Assert.True(restored.RestoreReport.PreRestoreReused);
        Assert.Equal(v2.BackupId, restored.RestoreReport.PreRestoreBackupId);
        var history = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        Assert.Equal(2, history.TotalCount);
        var pinned = Assert.Single(history.Items, row => row.BackupId == v2.BackupId);
        Assert.True(pinned.IsLocked);
        Assert.False(pinned.IsPreRestore);
        Assert.True(pinned.IsReusedRestoreProtection);
        Assert.True(pinned.IsRetentionProtected);
        Assert.Equal("复用保护版本", pinned.BackupTypeDisplay);
        Assert.Equal("User's v2 note", pinned.Comment);
        Assert.Equal(v2.CreatedUtc, pinned.CreatedUtc);
        Assert.Equal(archives, new[] { Digest(v1.ArchivePath), Digest(v2.ArchivePath) });

        await StartAsync(true);
        var unlock = await SendRestoreReuseTestRequest(MessageTypes.UpdateBackupMetadata, new BackupMetadataUpdateDto
            { PlayniteId = Id, BackupId = v2.BackupId, Comment = "User's v2 note", Locked = false });
        Assert.False(unlock.Success);
        Assert.Equal("RESTORE_PROTECTION_PINNED", unlock.ErrorCode);
        await Call<RepositoryRebuildPreviewDto>(MessageTypes.PreviewRepositoryRebuild, new { });
        var rebuilt = await Call<RepositoryRebuildResultDto>(MessageTypes.RebuildRepository, new RepositoryRebuildRequestDto { Confirmed = true });
        Assert.Equal(0, rebuilt.FailedGameCount);
        Assert.Equal(1, rebuilt.RebuiltGameCount);
        Assert.Equal(2, rebuilt.IndexedVersionCount);
        var afterRebuild = await store.GetBackupVersionsAsync(Id, token);
        Assert.Equal(2, afterRebuild.Count);
        Assert.Contains(afterRebuild, row => row.BackupId == v2.BackupId && row.IsLocked && row.IsReusedRestoreProtection && row.Comment == "User's v2 note");
        var retention = await store.GetRetentionScenarioSnapshotAsync(token);
        Assert.Contains(retention.Versions, row => row.BackupId == v2.BackupId && row.IsReusedRestoreProtection);
        var undo = await Call<TaskStatusDto>(MessageTypes.UndoRestore, new GameQueryDto { PlayniteId = Id });
        Assert.True(undo.State == TaskState.Succeeded, undo.ErrorCode + undo.ErrorMessage);
        Assert.Equal(v2.BackupId, undo.RestoreReport!.BackupId);
        Assert.Equal(secondBytes, files.Select(Digest));
        Assert.Empty(await store.GetBackupVersionsAsync(otherId, token));
        output.WriteLine($"Canonical v1={v1.BackupId}, unchanged exact-current v2={v2.BackupId}, promoted locked v2 (no third version); restored v1 file SHA-256={firstBytes[0]}/{firstBytes[1]}, restarted undo v2 SHA-256={secondBytes[0]}/{secondBytes[1]}, B={secondBytes[2]} unchanged, v2 ZIP SHA-256={archives[1]} preserved with metadata/rebuild after restart.");
    }

    private static async Task<FileStream> OpenFixtureForCorruptionAsync(string path, CancellationToken token)
    {
        // A newly created ZIP can still have a reader. Retry only the exclusive
        // open on ERROR_SHARING_VIOLATION, never a mutation or a verification.
        for (var attempt = 0; ; attempt++)
        {
            try { return File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException ex) when (ex.HResult == unchecked((int)0x80070020) && attempt < 20)
            {
                await Task.Delay(50, token);
            }
        }
    }

    [RealCli]
    public async Task CorruptCanonicalMemberWithSameLengthCannotBecomeAProtectionPoint()
    {
        await StartAsync(true);
        var file = Save("Y", "slot.sav", "A v1 bytes");
        var outside = Save("Other", "slot.sav", "B untouched");
        var b = Digest(outside);
        await Enable(file); await Backup();
        var v1 = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(TimeSpan.FromMilliseconds(1150), token);
        File.WriteAllText(file, "A v2 correct bytes");
        var current = Digest(file);
        await Backup();
        var v2 = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.BackupId != v1.BackupId);
        string originalMember;
        long originalLength;
        using (var archive = await OpenFixtureForCorruptionAsync(v2.ArchivePath, token))
        using (var zip = new ZipArchive(archive, ZipArchiveMode.Update))
        {
            var entry = Assert.Single(zip.Entries);
            originalMember = entry.FullName;
            originalLength = entry.Length;
            using var stream = entry.Open();
            var firstByte = stream.ReadByte();
            Assert.True(firstByte >= 0);
            stream.Position = 0;
            stream.WriteByte((byte)(firstByte ^ 1)); // Same member name and decompressed size.
        }
        using (var zip = ZipFile.OpenRead(v2.ArchivePath))
        {
            var entry = Assert.Single(zip.Entries);
            Assert.Equal(originalMember, entry.FullName);
            Assert.Equal(originalLength, entry.Length);
            using var stream = entry.Open();
            Assert.NotEqual(current, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)));
        }
        var corruptDigest = Digest(v2.ArchivePath);
        var result = await Call<TaskStatusDto>(MessageTypes.RestoreExecute,
            new RestoreRequestDto { PlayniteId = Id, BackupId = v1.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.Equal(TaskState.Failed, result.State);
        Assert.Equal("RESTORE_PRERESTORE_FAILED", result.ErrorCode);
        Assert.Contains("已有保护档内容与当前文件字节不一致", result.ErrorMessage);
        Assert.False(result.RestoreReport!.PreRestoreCreated);
        Assert.False(result.RestoreReport.PreRestoreReused);
        Assert.Equal(current, Digest(file)); Assert.Equal(b, Digest(outside));
        Assert.Equal(corruptDigest, Digest(v2.ArchivePath));
        Assert.Null(await store.GetLatestRestoreReuseAsync(Id, null, token));
        var unchanged = await store.GetBackupVersionsAsync(Id, token);
        Assert.Equal(2, unchanged.Count);
        Assert.False(Assert.Single(unchanged, row => row.BackupId == v2.BackupId).IsLocked);
        output.WriteLine("Same-size corrupt canonical v2 ZIP, protected inventory unchanged: no pin, no recovery record, no live writes.");
    }

    [RealCli]
    public async Task ReusedProtectionRollsBackActualBytesWhenPostWriteAuditFails()
    {
        await StartAsync(true);
        var y = Save("Y", "slot.sav", "A v1 first bytes");
        var z = Save("Z", "slot.sav", "A v1 second bytes");
        var other = Save("B", "slot.sav", "B untouched");
        var files = new[] { y, z, other };
        await Enable(y); await Enable(z); await Backup();
        var v1 = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(TimeSpan.FromMilliseconds(1150), token);
        File.WriteAllText(y, "A v2 first without further changes");
        File.WriteAllText(z, "A v2 second without further changes");
        var current = files.Select(Digest).ToArray();
        await Backup();
        var v2 = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.BackupId != v1.BackupId);
        var archives = new[] { Digest(v1.ArchivePath), Digest(v2.ArchivePath) };

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = options.DatabasePath, Mode = SqliteOpenMode.ReadWrite }.ToString());
        await connection.OpenAsync(token);
        using var command = connection.CreateCommand();
        command.CommandText = @"CREATE TRIGGER reject_post_restore_audit BEFORE INSERT ON audit_log
WHEN NEW.category='Restore' AND NEW.message IN ('PostRestoreValidated','RollbackAttempted')
BEGIN SELECT RAISE(ABORT, 'isolated post-write audit fault'); END;";
        await command.ExecuteNonQueryAsync(token);
        var result = await Call<TaskStatusDto>(MessageTypes.RestoreExecute,
            new RestoreRequestDto { PlayniteId = Id, BackupId = v1.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.Equal(TaskState.Failed, result.State);
        Assert.Equal("RESTORE_FAILED_ROLLED_BACK", result.ErrorCode);
        Assert.True(result.RestoreReport!.PreRestoreReused);
        Assert.True(result.RestoreReport.WasRolledBack);
        Assert.Equal(TaskState.Succeeded, result.RestoreReport.WriteState);
        Assert.Equal(v2.BackupId, result.RestoreReport.PreRestoreBackupId);
        Assert.Equal(current, files.Select(Digest));
        Assert.Equal(archives, new[] { Digest(v1.ArchivePath), Digest(v2.ArchivePath) });
        Assert.Null(await store.GetLatestRestoreReuseAsync(Id, null, token));
        Assert.Equal(2, (await store.GetBackupVersionsAsync(Id, token)).Count);
        command.CommandText = "SELECT state FROM restore_reuse_events;";
        Assert.Equal("RolledBack", await command.ExecuteScalarAsync(token));
        command.CommandText = "SELECT COUNT(*) FROM audit_log WHERE category='Restore' AND message='RestoreExecuted';";
        Assert.Equal(1L, await command.ExecuteScalarAsync(token));
        output.WriteLine($"Actual restore executed before injected SQLite error; v2 rollback restored both file digests {current[0]}/{current[1]}, B unchanged, durable event RolledBack.");
    }

    private Task<IpcEnvelope> SendRestoreReuseTestRequest(string type, object payload)
        => server.DispatchClientRequestAsync(new IpcEnvelope
        {
            Type = type, RequestId = Guid.NewGuid().ToString("N"), PayloadJson = JsonSerializer.Serialize(payload, json)
        }, token);
}
