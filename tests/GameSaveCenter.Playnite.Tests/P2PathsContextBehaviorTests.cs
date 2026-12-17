using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class P2PathsContextBehaviorTests
{
    [Fact]
    public void PathsUsesOneContextRowWithLiveValuesOnlyWhilePathsIsSelected()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            var game = new GameStatusDto
            {
                Name = "同名路径验收对象 " + new string('A', 180),
                PlayniteId = "22222222-2222-2222-2222-222222222222",
                LastBackupUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc),
                CloudState = "Failed"
            };
            var view = new SaveCenterView();
            var window = new Window
            {
                Width = 990, Height = 560, WindowStyle = WindowStyle.None,
                Content = view, ShowActivated = false, ShowInTaskbar = false
            };
            try
            {
                view.DataContext = new Fixture { SelectedGame = game };
                window.Show();
                Settle(window);
                var tabs = Assert.IsType<TabControl>(view.FindName("SaveWorkspaceTabs"));
                var banner = Assert.IsType<Border>(view.FindName("SaveScopeBanner"));
                var name = Assert.IsType<TextBlock>(view.FindName("SavePathsContextGame"));
                var backup = Assert.IsType<TextBlock>(view.FindName("SavePathsContextBackup"));
                var cloud = Assert.IsType<TextBlock>(view.FindName("SavePathsContextCloud"));
                var stale = Assert.IsType<TextBlock>(view.FindName("SavePathsContextStale"));

                Assert.False(banner.IsVisible);
                Assert.Equal(6, tabs.Items.Count);
                tabs.SelectedIndex = 1;
                Settle(window);
                Assert.True(banner.IsVisible && name.IsVisible && backup.IsVisible && cloud.IsVisible);
                Assert.False(stale.IsVisible);
                Assert.InRange(banner.ActualHeight, 1, 44);
                Assert.Equal(game.Name, name.Text);
                Assert.Equal(game.IdentityDisplay, AutomationProperties.GetHelpText(name));
                Assert.StartsWith("上次本地备份", backup.Text);
                Assert.Equal(game.LastBackupFullDisplay, AutomationProperties.GetHelpText(backup));
                Assert.Equal("云端 · 上传失败", cloud.Text);

                window.Width = 500;
                Settle(window);
                Assert.InRange(banner.ActualHeight, 1, 44);
                Assert.True(name.ActualWidth > 40 && backup.ActualWidth > 40 && cloud.ActualWidth > 40);
                Assert.Equal(game.Name, name.Text);

                view.DataContext = new Fixture
                {
                    SelectedGame = new GameStatusDto { Name = game.Name, PlayniteId = "33333333-3333-3333-3333-333333333333", CloudState = "RetryScheduled" },
                    SaveTabIndex = 1, IsLibrarySnapshotStale = true
                };
                Settle(window);
                Assert.True(banner.IsVisible && stale.IsVisible);
                Assert.Contains("缓存时间", stale.Text);
                Assert.NotEqual(game.IdentityDisplay, AutomationProperties.GetHelpText(name));
                Assert.Equal("尚无本地备份记录", backup.Text);
                Assert.Equal("云端 · 等待重试", cloud.Text);

                tabs.SelectedIndex = 2;
                Settle(window);
                Assert.False(banner.IsVisible);
                view.DataContext = new Fixture { SaveTabIndex = 1 };
                Settle(window);
                Assert.False(banner.IsVisible);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                window.Close();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        window.UpdateLayout();
    }

    private sealed class Fixture
    {
        public GameStatusDto? SelectedGame { get; set; }
        public int SaveTabIndex { get; set; }
        public bool IsLibrarySnapshotStale { get; set; }
        public string LibrarySnapshotTime => "缓存时间 08:00";
    }
}
