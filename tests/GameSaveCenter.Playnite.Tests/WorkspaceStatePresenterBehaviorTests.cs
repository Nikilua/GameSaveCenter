using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.Views;
using Xunit;
using WpfButton = System.Windows.Controls.Button;

namespace GameSaveCenter.Playnite.Tests;

public sealed class WorkspaceStatePresenterBehaviorTests
{
    [Theory]
    [InlineData("Error")]
    [InlineData("Offline")]
    public void FailureRetryButtonIsHitTestableAndBoundToCommand(string state)
    {
        Exception? exception = null;
        var hitButton = false;
        var retryVisible = false;
        var retryCommandPresent = false;

        RunSta(() =>
        {
            Window? window = null;
            try
            {
                var resourceHost = new MediaCenterView();
                var retryCommand = new CountingCommand(() => { });
                var presenter = CreatePresenter(resourceHost, state, retryCommand);
                presenter.Detail = new string('路', 1400) + "诊断结束";
                var root = new Grid();
                root.Children.Add(new WpfButton { Content = "底层操作" });
                root.Children.Add(presenter);
                window = CreateWindow(root);
                window.Show();
                window.UpdateLayout();
                presenter.ApplyTemplate();
                var retryButton = (WpfButton)presenter.Template!.FindName("RetryButton", presenter)!;
                retryCommandPresent = retryButton.Command != null;
                retryVisible = retryButton.Visibility == Visibility.Visible;
                var point = retryButton.TransformToAncestor(window).Transform(
                    new Point(retryButton.ActualWidth / 2, retryButton.ActualHeight / 2));
                var hit = VisualTreeHelper.HitTest(window, point)?.VisualHit;
                hitButton = ReferenceEquals(FindAncestor<WpfButton>(hit), retryButton);
                var scroll = (ScrollViewer)presenter.Template.FindName("StateScroll", presenter)!;
                Assert.True(scroll.ScrollableHeight > 0);
                Assert.True(scroll.Focusable);
                ScrollBar.ScrollToBottomCommand.Execute(null, scroll);
                window.UpdateLayout();
                Assert.Equal(scroll.ScrollableHeight, scroll.VerticalOffset, 1);
                presenter.Visibility = Visibility.Collapsed;
                window.UpdateLayout();
                presenter.Visibility = Visibility.Visible;
                window.UpdateLayout();
                Assert.Equal(0, scroll.VerticalOffset);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        Assert.Null(exception);
        Assert.True(retryVisible, $"state={state}, retryVisible={retryVisible}, hitButton={hitButton}, command={retryCommandPresent}");
        Assert.True(hitButton, $"state={state}, retryVisible={retryVisible}, hitButton={hitButton}, command={retryCommandPresent}");
        Assert.True(retryCommandPresent);
    }

    [Fact]
    public void LoadingPresenterBlocksUnderlyingInputAndHidesRetry()
    {
        Exception? exception = null;
        var retryCollapsed = false;
        var hitUnderlyingButton = false;

        RunSta(() =>
        {
            Window? window = null;
            try
            {
                var resourceHost = new MediaCenterView();
                var presenter = CreatePresenter(resourceHost, "Loading", new CountingCommand(() => { }));
                var underlying = new WpfButton { Content = "底层操作" };
                var root = new Grid();
                root.Children.Add(underlying);
                root.Children.Add(presenter);
                window = CreateWindow(root);
                window.Show();
                window.UpdateLayout();
                presenter.ApplyTemplate();
                var retryButton = (WpfButton)presenter.Template!.FindName("RetryButton", presenter)!;
                retryCollapsed = retryButton.Visibility == Visibility.Collapsed;
                var point = presenter.TransformToAncestor(window).Transform(
                    new Point(presenter.ActualWidth / 2, presenter.ActualHeight / 2));
                hitUnderlyingButton = ReferenceEquals(FindAncestor<WpfButton>(VisualTreeHelper.HitTest(window, point)?.VisualHit), underlying);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        Assert.Null(exception);
        Assert.True(retryCollapsed);
        Assert.False(hitUnderlyingButton);
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void FailureRetryButtonKeyboardActivationExecutesOnce(Key key)
    {
        Exception? exception = null;
        var executeCount = 0;

        RunSta(() =>
        {
            Window? window = null;
            try
            {
                var resourceHost = new MediaCenterView();
                var presenter = CreatePresenter(resourceHost, "Error", new CountingCommand(() => executeCount++));
                window = CreateWindow(presenter);
                window.Show();
                window.UpdateLayout();
                presenter.ApplyTemplate();
                var retryButton = (WpfButton)presenter.Template!.FindName("RetryButton", presenter)!;
                retryButton.Focus();
                var source = PresentationSource.FromVisual(retryButton)
                    ?? throw new InvalidOperationException("重试按钮尚未连接到 WPF PresentationSource。");
                retryButton.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
                {
                    RoutedEvent = Keyboard.KeyDownEvent
                });
                if (key == Key.Space)
                    Assert.True(retryButton.IsPressed, "Space key-down should enter the shared pressed state immediately.");
                retryButton.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
                {
                    RoutedEvent = Keyboard.KeyUpEvent
                });
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        Assert.Null(exception);
        Assert.Equal(1, executeCount);
    }

    [Fact]
    public void FailureRetryButtonFrameworkClickDispatchExecutesOnce()
    {
        Exception? exception = null;
        var executeCount = 0;

        RunSta(() =>
        {
            Window? window = null;
            try
            {
                var resourceHost = new MediaCenterView();
                var presenter = CreatePresenter(resourceHost, "Error", new CountingCommand(() => executeCount++));
                window = CreateWindow(presenter);
                window.Show();
                window.UpdateLayout();
                presenter.ApplyTemplate();
                var retryButton = (WpfButton)presenter.Template!.FindName("RetryButton", presenter)!;

                // The pointer release path ends in ButtonBase.OnClick. Calling that protected
                // framework dispatch directly avoids RaiseEvent(ClickEvent), which does not
                // run command routing or CanExecute checks.
                typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(retryButton, Array.Empty<object>());
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        Assert.Null(exception);
        Assert.Equal(1, executeCount);
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void RetryCommandThatCannotExecuteIgnoresKeyboardAndClickDispatch(Key key)
    {
        Exception? exception = null;
        var executeCount = 0;

        RunSta(() =>
        {
            Window? window = null;
            try
            {
                var resourceHost = new MediaCenterView();
                var command = new CountingCommand(() => executeCount++, canExecute: false);
                var presenter = CreatePresenter(resourceHost, "Error", command);
                window = CreateWindow(presenter);
                window.Show();
                window.UpdateLayout();
                presenter.ApplyTemplate();
                var retryButton = (WpfButton)presenter.Template!.FindName("RetryButton", presenter)!;
                Assert.False(retryButton.IsEnabled);

                var source = PresentationSource.FromVisual(retryButton)
                    ?? throw new InvalidOperationException("重试按钮尚未连接到 WPF PresentationSource。");
                retryButton.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
                {
                    RoutedEvent = Keyboard.KeyDownEvent
                });
                retryButton.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
                {
                    RoutedEvent = Keyboard.KeyUpEvent
                });
                typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(retryButton, Array.Empty<object>());
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        Assert.Null(exception);
        Assert.Equal(0, executeCount);
    }

    private static WorkspaceStatePresenter CreatePresenter(MediaCenterView resourceHost, string state, ICommand command)
    {
        var presenter = new WorkspaceStatePresenter
        {
            State = state,
            Title = "状态标题",
            Message = "状态说明",
            RetryText = "重试",
            RetryCommand = command,
            Style = (Style)resourceHost.Resources["GscWorkspaceStatePresenter"]
        };
        presenter.Width = 360;
        presenter.Height = 220;
        return presenter;
    }

    private static Window CreateWindow(UIElement content)
        => new()
        {
            Content = content,
            Width = 420,
            Height = 280,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            Opacity = 0.01
        };

    private static T? FindAncestor<T>(DependencyObject? child) where T : DependencyObject
    {
        var current = child;
        while (current != null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Dark, false)]
    [InlineData(GameSaveCenterThemeMode.Light, false)]
    [InlineData(GameSaveCenterThemeMode.FollowPlaynite, false)]
    [InlineData(GameSaveCenterThemeMode.FollowPlaynite, true)]
    public void StateChangesDistinguishPartialAvailabilityFromOfflineAndEmptyResults(GameSaveCenterThemeMode theme, bool contrast)
    {
        RunSta(() =>
        {
            var host = new MediaCenterView();
            var presenter = CreatePresenter(host, "Offline", new CountingCommand(() => { }));
            presenter.Resources.MergedDictionaries.Add(host.Resources);
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(presenter,
                glassEnabled: true, strengthPercent: 78, themeMode: theme, highContrastOverride: contrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(presenter.Resources, palette, glassEnabled: true, motionEnabled: false);
            var window = CreateWindow(presenter);
            try
            {
                window.Show();
                window.UpdateLayout();
                var label = Assert.IsType<TextBlock>(presenter.Template!.FindName("StateDisplayText", presenter));
                var retry = (WpfButton)presenter.Template.FindName("RetryButton", presenter)!;
                foreach (var pair in new[] { ("Offline", "离线"), ("Degraded", "部分可用"),
                    ("FilterEmpty", "无结果"), ("Empty", "暂无内容"), ("Error", "错误") })
                {
                    presenter.State = pair.Item1;
                    window.UpdateLayout();
                    Assert.Equal(pair.Item2, label.Text);
                    Assert.Equal(label.Text, presenter.StateDisplay);
                    Assert.True(label.FontSize >= 12);
                    Assert.True(label.IsVisible);
                }
                presenter.RetryCommand = null;
                presenter.State = "Degraded";
                window.UpdateLayout();
                Assert.False(retry.IsVisible);
                Assert.Equal("部分可用", label.Text);
            }
            finally { window.Close(); }
        });
    }

    private static void RunSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (exception != null)
            throw new Xunit.Sdk.XunitException(exception.ToString());
    }

    private sealed class CountingCommand : ICommand
    {
        private readonly Action execute;
        private readonly bool canExecute;

        public CountingCommand(Action execute, bool canExecute = true)
        {
            this.execute = execute;
            this.canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => canExecute;

        public void Execute(object? parameter) => execute();
    }
}
