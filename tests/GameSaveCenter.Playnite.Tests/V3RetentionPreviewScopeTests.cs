using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class V3RetentionPreviewScopeTests
{
    [Fact]
    public void TheSharedPreviewAndItsSummaryFollowStableIdNotNameOrDtoInstance()
    {
        RunSta(() =>
        {
            using var picker = new GamePickerViewModel();
            var a = Game("11111111-1111-1111-1111-111111111111");
            var b = Game("22222222-2222-2222-2222-222222222222");
            picker.SetItems(new[] { a, b }, a.PlayniteId);
            var viewModel = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
            Set(viewModel, "gamePicker", picker);
            var preview = new RetentionPreviewDto
            {
                KeepBackupIds = new List<string> { "archive-A-keep" },
                DeleteCandidateIds = new List<string> { "archive-A-review" },
                Summary = "游戏 A 的已读预览"
            };
            Set(viewModel, "lastRetentionPreview", preview);
            Set(viewModel, "retentionSummary", preview.Summary);
            Set(viewModel, "retentionPreviewGameId", a.PlayniteId);
            Assert.Same(preview, viewModel.LastRetentionPreview);
            Assert.Equal(preview.Summary, viewModel.RetentionSummary);

            // Polling replaces the DTO, not the identity or the matching preview.
            var refreshed = Game(a.PlayniteId);
            refreshed.BackupVersionCount = 10;
            Assert.True(picker.SetItems(new[] { refreshed, b }, a.PlayniteId));
            Assert.Same(refreshed, picker.SelectedGame);
            Assert.Same(preview, viewModel.LastRetentionPreview);
            Assert.Equal(preview.Summary, viewModel.RetentionSummary);

            picker.SelectGame(b);
            Assert.Equal(a.Name, picker.SelectedGame!.Name);
            Assert.Equal(b.PlayniteId, picker.SelectedGame.PlayniteId);
            Assert.Null(viewModel.LastRetentionPreview);
            Assert.Equal("尚未预览此游戏的保留策略。", viewModel.RetentionSummary);

            var checkedEmpty = new RetentionPreviewDto { Summary = "已检查：确实没有候选" };
            Set(viewModel, "lastRetentionPreview", checkedEmpty);
            Set(viewModel, "retentionSummary", checkedEmpty.Summary);
            Set(viewModel, "retentionPreviewGameId", b.PlayniteId);
            Assert.Empty(viewModel.LastRetentionPreview!.DeleteCandidateIds);
            Assert.Equal(checkedEmpty.Summary, viewModel.RetentionSummary);
            picker.SelectGame(refreshed);
            Assert.Null(viewModel.LastRetentionPreview);
            Assert.DoesNotContain("已检查", viewModel.RetentionSummary);
        });
    }

    [Fact]
    public void MissingLibraryPreviewIsNotTheSameAsAnActualZeroByteEstimate()
    {
        var viewModel = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        Set(viewModel, "retentionSimulation", new RetentionSimulationPreviewDto());
        Assert.Equal("—", viewModel.SavePolicyLibraryReleaseDisplay);
        Set(viewModel, "retentionSimulation", new RetentionSimulationPreviewDto
        {
            PreviewId = "fixture-worker-preview",
            EstimatedReleaseBytes = 0
        });
        Assert.Equal("0 B", viewModel.SavePolicyLibraryReleaseDisplay);
    }

    private static GameStatusDto Game(string id) => new() { PlayniteId = id, Name = "同名游戏" };

    private static void Set(DashboardViewModel model, string name, object value)
        => typeof(DashboardViewModel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, value);

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
