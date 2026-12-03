using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Ipc;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class IpcReadCancellationRegistryTests
{
    [Fact]
    public void OnlyFilteredHistoryReadsMayBeCancelledByTheirCaller()
    {
        Assert.True(IpcRequestSemantics.CanCancelWhenClientStopsWaiting(
            MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "game-a", SearchText = "slot" }));
        Assert.True(IpcRequestSemantics.CanCancelWhenClientStopsWaiting(
            MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "game-a", ExactBackupId = "backup-a" }));
        Assert.False(IpcRequestSemantics.CanCancelWhenClientStopsWaiting(
            MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = "game-a" }));
        Assert.False(IpcRequestSemantics.CanCancelWhenClientStopsWaiting(
            MessageTypes.BackupGame,
            new BackupHistoryPageQueryDto { PlayniteId = "game-a", SearchText = "slot" }));
    }

    [Fact]
    public void CancellationArrivingBeforeRegistrationCancelsOnlyTheMatchingRead()
    {
        var registry = new IpcReadCancellationRegistry();
        var requestId = Guid.NewGuid().ToString("N");
        using var cancellation = new CancellationTokenSource();

        Assert.True(registry.Cancel(requestId));
        Assert.True(registry.TryRegister(requestId, cancellation));
        Assert.True(cancellation.IsCancellationRequested);
        registry.Remove(requestId, cancellation);
    }

    [Fact]
    public void ActiveCancellationIsRemovedWhenItsReadCompletes()
    {
        var registry = new IpcReadCancellationRegistry();
        var requestId = Guid.NewGuid().ToString("N");
        using var first = new CancellationTokenSource();
        using var next = new CancellationTokenSource();

        Assert.True(registry.TryRegister(requestId, first));
        Assert.True(registry.Cancel(requestId));
        Assert.True(first.IsCancellationRequested);
        registry.Remove(requestId, first);
        Assert.True(registry.TryRegister(requestId, next));
        Assert.False(next.IsCancellationRequested);
        registry.Remove(requestId, next);
    }
}
