using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class LibraryStartupTests
{
    [Fact]
    public async Task EmptyStartupReturnsWithoutWaitingOrPublishingAnEmptyCatalog()
    {
        var result = await GameSaveCenterPlugin.CaptureLibraryAsync(0,
            () => throw new System.InvalidOperationException("Unexpected startup delay"),
            () => throw new System.InvalidOperationException("Unexpected capture"), CancellationToken.None);
        Assert.Null(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CaptureUsesSettledLibraryUnlessHostClosed(bool closing)
    {
        using var lifetime = new CancellationTokenSource();
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var library = new List<GameDescriptorDto> { new GameDescriptorDto() };
        var captures = 0;
        var pending = GameSaveCenterPlugin.CaptureLibraryAsync(library.Count, () => ready.Task,
            () => { captures++; return new List<GameDescriptorDto>(library); }, lifetime.Token);
        Assert.False(pending.IsCompleted);
        Assert.Equal(0, captures);
        library.Add(new GameDescriptorDto());
        if (closing) lifetime.Cancel();
        ready.SetResult(true);
        var snapshot = await pending;
        Assert.Equal(closing ? 0 : 1, captures);
        if (closing) Assert.Null(snapshot);
        else Assert.Equal(library, snapshot);
    }

    [Fact]
    public async Task AfterStartupCaptureRunsWithoutDelay()
    {
        var library = new List<GameDescriptorDto>();
        Assert.Same(library, await GameSaveCenterPlugin.CaptureLibraryAsync(null,
            () => throw new System.InvalidOperationException("Unexpected delay"), () => library, CancellationToken.None));
    }
}
