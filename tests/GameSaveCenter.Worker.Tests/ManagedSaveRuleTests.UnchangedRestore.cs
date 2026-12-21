using GameSaveCenter.Contracts;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed partial class ManagedSaveRuleTests
{
    [RealCli]
    public async Task UnchangedLatestSaveRefusesOlderRestoreWhenVerificationDiskIsFull()
    {
        options.RestoreReuseFreeSpace = _ => 0;
        await StartAsync(true);
        var y = Save("Y", "slot.sav", "old Y");
        var z = Save("Z", "slot.sav", "old Z different");
        var outside = Save("other", "slot.sav", "synthetic unprotected sentinel");
        await Enable(y);
        await Enable(z);
        await Backup();
        var first = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(TimeSpan.FromMilliseconds(1150), token);
        await File.WriteAllTextAsync(y, "latest Y content", token);
        await File.WriteAllTextAsync(z, "latest Z distinct content", token);
        await Backup();
        var before = (await store.GetBackupVersionsAsync(Id, token)).ToDictionary(x => x.BackupId);
        Assert.Equal(2, before.Count);
        var archiveDigests = before.ToDictionary(pair => pair.Key, pair => Digest(pair.Value.ArchivePath));
        var sources = new[] { y, z, outside };
        var liveDigests = sources.Select(Digest).ToArray();

        var attempt = await Call<TaskStatusDto>(MessageTypes.RestoreExecute,
            new RestoreRequestDto { PlayniteId = Id, BackupId = first.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });

        Assert.Equal(TaskState.Failed, attempt.State);
        Assert.Equal("RESTORE_PRERESTORE_FAILED", attempt.ErrorCode);
        Assert.Contains("判定当前存档未变化，没有生成独立保护快照", attempt.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("空间不足", attempt.ErrorMessage, StringComparison.Ordinal);
        Assert.Equal(liveDigests, sources.Select(Digest));
        Assert.False(attempt.RestoreReport?.PreRestoreCreated == true);
        Assert.DoesNotContain(attempt.RestoreReport?.WriteState, new TaskState?[] { TaskState.Running, TaskState.Succeeded });
        var after = (await store.GetBackupVersionsAsync(Id, token)).ToDictionary(x => x.BackupId);
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        foreach (var (id, version) in after)
        {
            Assert.Equal(archiveDigests[id], Digest(version.ArchivePath));
            Assert.Equal(before[id].IsLocked, version.IsLocked);
            Assert.Equal(before[id].Comment, version.Comment);
            Assert.False(version.IsPreRestore);
        }
    }
}
