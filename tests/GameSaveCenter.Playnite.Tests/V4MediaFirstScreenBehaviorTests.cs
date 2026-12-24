using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V4MediaFirstScreenBehaviorTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    public V4MediaFirstScreenBehaviorTests(ReportedWorkspaceLayoutWpfFixture fixture) => this.fixture = fixture;

    [Fact]
    public void ShortInboxDisclosesActualTargetAndFocusesFailedOnlyRetryWithoutInvokingIt()
        => fixture.Dispatcher.Invoke(() =>
        {
            var data = new InboxData();
            var view = new MediaCenterView { DataContext = data };
            Open(view, 620, 500, window =>
            {
                view.ApplyResponsiveLayout(620, 500);
                Settle(window);
                var tabs = Assert.IsType<TabControl>(view.FindName("MediaTabControl"));
                Assert.Equal(0, tabs.SelectedIndex);
                Assert.Equal("待归类", Assert.IsType<TabItem>(tabs.SelectedItem).Header);
                Assert.True(Assert.IsType<DataGrid>(view.FindName("MediaInboxGrid")).IsVisible);
                var target = Assert.IsType<Border>(view.FindName("MediaInboxGlobalTargetSummary"));
                var identity = Children<TextBlock>(target).Single(text => AutomationProperties.GetName(text) == "当前全局目标游戏");
                var platform = Children<TextBlock>(target).Single(text => AutomationProperties.GetName(text) == "目标游戏平台");
                Assert.Equal(data.SelectedGame.Name, identity.Text);
                Assert.Equal(data.SelectedGame.IdentityDisplay, AutomationProperties.GetHelpText(identity));
                Assert.Equal(data.SelectedGame.PlatformDisplay, platform.Text);
                Assert.True(platform.IsVisible);
                var link = Assert.IsAssignableFrom<Button>(view.FindName("MediaInboxFooterAccessLink"));
                Assert.Equal("失败项 ›", Assert.IsType<string>(link.Content));
                var group = Assert.IsType<StackPanel>(view.FindName("MediaInboxBatchIntroduction"));
                Assert.Contains(Children<TextBlock>(group), text => text.IsVisible && text.Text == "批量处理");
                var retry = Assert.IsAssignableFrom<System.Windows.Controls.Primitives.ButtonBase>(view.FindName("MediaInboxRetryFailedButton"));
                Assert.Same(data.RetryFailedMediaInboxBatchCommand, retry.Command);
                Assert.Same(data.MediaInboxItems[0], data.SelectedInboxMedia);
                Assert.True(link.Focus());
                Assert.Same(link, Keyboard.FocusedElement);
                var peer = Assert.IsAssignableFrom<ButtonAutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(link));
                var invoke = Assert.IsAssignableFrom<IInvokeProvider>(peer.GetPattern(PatternInterface.Invoke));
                invoke.Invoke();
                Settle(window);
                Assert.Same(retry, Keyboard.FocusedElement);
                var scroller = Assert.IsType<ScrollViewer>(view.FindName("MediaInboxPageScrollViewer"));
                var top = retry.TranslatePoint(new Point(), scroller).Y;
                Assert.InRange(top, -1, scroller.ViewportHeight - retry.ActualHeight + 1);
                Assert.Equal(0, data.RetryInvocations);
                Assert.Same(data.MediaInboxItems[0], data.SelectedInboxMedia);
                Assert.Equal(2, data.MediaInboxItems.Count);
            });
        });

    [Fact]
    public void ExplicitPageLayoutKeepsTheFourRowFloorWithoutAReservedEmptyWideViewport()
        => fixture.Dispatcher.Invoke(() =>
        {
            var data = new InboxData();
            var view = new MediaCenterView { DataContext = data };
            Open(view, 1280, 900, window =>
            {
                var grid = Assert.IsType<DataGrid>(view.FindName("MediaInboxGrid"));
                view.ApplyResponsiveLayout(1280, 900);
                Settle(window);
                var sparseHeight = grid.Height;
                Assert.Equal(grid.MinHeight, sparseHeight, 2);
                for (var i = 0; i < 12; i++)
                    data.MediaInboxItems.Add(InboxData.Row(i + 2));
                Settle(window);
                view.ApplyResponsiveLayout(1280, 900);
                Settle(window);
                Assert.True(grid.Height > sparseHeight, $"{grid.Height} <= {sparseHeight}");
                Assert.Equal(grid.Height, grid.MaxHeight, 2);
                Assert.True(VirtualizingPanel.GetIsVirtualizing(grid));
                while (data.MediaInboxItems.Count > 2)
                    data.MediaInboxItems.RemoveAt(data.MediaInboxItems.Count - 1);
                Settle(window);
                view.ApplyResponsiveLayout(1280, 900);
                Settle(window);
                Assert.Equal(sparseHeight, grid.Height, 2);
            });
        });

    private void Open(MediaCenterView view, double width, double height, Action<Window> run)
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        fixture.RegisterApplicationForShutdown(app);
        if (!app.Resources.Contains("BaseTextBlockStyle"))
            app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));
        var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78,
            GameSaveCenterThemeMode.Dark, false);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
        var host = new Grid { Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        host.Children.Add(view);
        var window = new Window
        {
            Content = host, Width = width, Height = height, WindowStyle = WindowStyle.None,
            Title = "媒体收件箱受控布局验证", ShowInTaskbar = false, Opacity = 0.01
        };
        try
        {
            window.Show();
            window.Activate();
            Settle(window);
            // The test fixes the requested logical client surface even on a runner
            // that clamps native desktop windows. This is measured WPF DIP, not OS pixels.
            Assert.InRange(view.ActualWidth, width - .1d, width + .1d);
            Assert.InRange(view.ActualHeight, height - .1d, height + .1d);
            run(window);
        }
        finally { window.Close(); }
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(window.UpdateLayout));
        window.UpdateLayout();
    }

    private static System.Collections.Generic.IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T value) yield return value;
            foreach (var nested in Children<T>(child)) yield return nested;
        }
    }

    private sealed class InboxData
    {
        public ObservableCollection<MediaItemDto> MediaInboxItems { get; } = new() { Row(0), Row(1) };
        public MediaItemDto SelectedInboxMedia { get; set; }
        public int MediaTabIndex { get; set; }
        public string[] MediaInboxModeOptions { get; } = new[] { "待归类", "已忽略" };
        public string MediaInboxMode { get; set; } = "待归类";
        public string MediaInboxTitle => "待归类媒体";
        public GameStatusDto SelectedGame { get; } = new()
        {
            Name = "受控同名游戏", PlayniteId = "70ed7961-c039-4701-902b-0c2485ee5042", Platform = GamePlatformKind.Steam
        };
        public bool HasMediaInboxBatchFailures => true;
        public string MediaInboxBatchFailureSummary => "上次批量归类有 1 项失败；成功项不会再次执行。";
        public int RetryInvocations { get; private set; }
        public ICommand RetryFailedMediaInboxBatchCommand { get; }

        public InboxData()
        {
            SelectedInboxMedia = MediaInboxItems[0];
            RetryFailedMediaInboxBatchCommand = new RelayCommand(_ => RetryInvocations++);
        }

        public static MediaItemDto Row(int index) => new()
        {
            MediaId = "controlled-media-" + index, Kind = default,
            ArchivePath = @"C:\synthetic-not-read\controlled-" + index + ".png"
        };
    }
}
