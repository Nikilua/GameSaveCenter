using System;
using System.IO;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V6TrainerPickerDraftGuardTests
{
    [Theory]
    [InlineData(0, false)] // Cancel, including the native dialog close/default.
    [InlineData(1, true)]  // Discard permits a switch but cannot write.
    public async Task CancelAndDiscardNeverCallTheWorker(int reaction, bool canSwitch)
    {
        var guard = new TrainerDraftSwitchGuard();
        var saveCalls = 0;
        var allowed = await guard.TryAllowAsync(() => true, () => (TrainerDraftSwitchChoice)reaction,
            () => { saveCalls++; return Task.FromResult(true); });

        Assert.Equal(canSwitch, allowed);
        Assert.Equal(0, saveCalls);
        Assert.False(guard.IsPending);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task SaveNeedsWorkerAckAndTheOriginalSelectionAndCannotBeDuplicated(
        bool workerAcknowledges, bool stillOriginalContext, bool canSwitch)
    {
        var guard = new TrainerDraftSwitchGuard();
        var original = Tool("game-a", "tool-a");
        var snapshot = new TrainerToolSwitchDraft(original, new object(), "8", false);
        var gameId = "game-a";
        var targetStillValid = true;
        var saveCalls = 0;
        var choiceCalls = 0;
        var acknowledgment = new TaskCompletionSource<bool>();

        bool IsCurrent() => snapshot.Matches(gameId, original) && targetStillValid;
        var first = guard.TryAllowAsync(IsCurrent,
            () => { choiceCalls++; return TrainerDraftSwitchChoice.Save; },
            () => { saveCalls++; return acknowledgment.Task; });

        Assert.True(guard.IsPending);
        Assert.False(first.IsCompleted);
        Assert.False(await guard.TryAllowAsync(IsCurrent,
            () => { choiceCalls++; return TrainerDraftSwitchChoice.Discard; }, () => Task.FromResult(true)));
        gameId = stillOriginalContext ? "game-a" : "another-game";
        targetStillValid = stillOriginalContext;
        acknowledgment.SetResult(workerAcknowledges);
        Assert.Equal(canSwitch, await first);
        Assert.False(guard.IsPending);
        Assert.Equal(1, choiceCalls);
        Assert.Equal(1, saveCalls);
    }

    [Fact]
    public async Task StaleDraftDuringThePromptDoesNotSaveAndTheSameGateCanRetry()
    {
        var guard = new TrainerDraftSwitchGuard();
        var context = true;
        var saveCalls = 0;
        Assert.False(await guard.TryAllowAsync(() => context,
            () => { context = false; return TrainerDraftSwitchChoice.Save; },
            () => { saveCalls++; return Task.FromResult(true); }));
        Assert.Equal(0, saveCalls);
        Assert.False(guard.IsPending);
        Assert.True(await guard.TryAllowAsync(() => true, () => TrainerDraftSwitchChoice.Discard,
            () => { saveCalls++; return Task.FromResult(true); }));
        Assert.Equal(0, saveCalls);
    }

    [Fact]
    public void SameNamesAndARefreshedToolCannotBorrowTheCapturedDraft()
    {
        var original = Tool("game-a", "tool-a");
        var snapshot = new TrainerToolSwitchDraft(original, new object(), "8", false);
        Assert.True(snapshot.Matches("GAME-A", original));
        Assert.False(snapshot.Matches("same-name-game-b", original));
        Assert.False(snapshot.Matches("game-a", Tool("game-a", "tool-a")));
        original.ToolId = "different-tool";
        Assert.False(snapshot.Matches("game-a", original));
    }

    [Fact]
    public void GuardedSavePinsAnOwnedVersionAndRejectsFallbackOrAnotherToolsVersion()
    {
        var tool = Tool("game-a", "tool-a");
        var owned = new GameToolVersionDto { VersionId = "v-a", ToolId = "tool-a" };
        var foreign = new GameToolVersionDto { VersionId = "v-b", ToolId = "tool-b" };
        tool.Versions.Add(owned);
        tool.Versions.Add(foreign);
        tool.ActiveVersionId = owned.VersionId;
        var draft = new TrainerToolSwitchDraft(tool, new object(), "8", false);

        Assert.True(draft.HasOwnedVersion(owned));
        Assert.False(draft.HasOwnedVersion(foreign));
        Assert.False(draft.HasOwnedVersion(new GameToolVersionDto { VersionId = "v-a", ToolId = "tool-a" }));
        tool.ActiveVersionId = foreign.VersionId;
        Assert.False(draft.HasOwnedVersion(owned));
        Assert.False(new TrainerToolSwitchDraft(tool, new object(), "8", false).HasOwnedVersion(foreign));
        tool.ActiveVersionId = "nonexistent";
        Assert.Same(owned, tool.ActiveVersion);
        Assert.False(new TrainerToolSwitchDraft(tool, new object(), "8", false).HasOwnedVersion(owned));
        tool.ActiveVersionId = owned.VersionId;
        tool.Versions.Remove(owned);
        Assert.False(draft.HasOwnedVersion(owned));
    }

    [Fact]
    public void ProductionTemporarilyStagesOnlyADirtyTrainerPickerAndRetainsOrdinaryBinding()
    {
        var root = TestRepositoryContext.Root;
        var shell = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        var source = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml.cs"));
        var viewModel = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.TrainerDraftSwitch.cs"));
        Assert.Contains("SelectedItem=\"{Binding GamePicker.SelectedItem, Mode=TwoWay}\"", shell);
        Assert.Contains("viewModel.CurrentWorkspace == WorkspaceKind.Trainers", source);
        Assert.Contains("trainer.CapturePendingGameSwitch() is { } draft", source);
        Assert.Contains("Mode = BindingMode.OneWay", source);
        Assert.Contains("RestoreTrainerPickerSelectionBinding();", source);
        Assert.Contains("CommitPickerCandidate(item);", source);
        Assert.Contains("CommitPickerCandidate(candidate);", source);
        Assert.Contains("MessageTypes.UpdateGameTool, request", viewModel);
        Assert.Contains("draft.HasOwnedVersion(SelectedGameToolVersion)", viewModel);
        Assert.Contains("updated?.Type != JTokenType.Boolean || !updated.Value<bool>()", viewModel);
        Assert.Contains("new MessageBoxOption(\"取消\", true, true)", viewModel);
    }

    private static GameToolDto Tool(string gameId, string toolId) =>
        new() { PlayniteId = gameId, ToolId = toolId, DisplayName = "同名工具" };
}
