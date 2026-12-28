using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("NotificationInboxWpf")]
public sealed class Round5ToastBehaviorTests
{
    [Theory]
    [InlineData(980, 720, 100, 88, 106, 870, 120, 234, 12)]
    [InlineData(620, 600, 240, 82, 132, 520, 154, 294, 12)]
    [InlineData(1600, 900, 110, 228, 106, 940, 120, 78, 22)]
    [InlineData(980, 720, 88, 88, 180, 870, 120, 308, 12)]
    [InlineData(713, 538, 106, 97, 202, 579, 221, 431, 12)]
    [InlineData(980, 520, 410, 88, 106, 870, 120, 110, 12)]
    [InlineData(1280, 520, 410, 400, 106, 850, 120, 66, 888)]
    public void VisibleToastStackAvoidsHistoryActionsWhenSpaceAllows(
        double width, double height, double stackHeight, double x, double y, double w, double h,
        double top, double right)
    {
        var layout = new ResponsiveLayoutState(width, height);
        var margin = new Thickness(0, layout.ToastTopMargin, layout.ToastRightMargin, 0);
        var result = DashboardView.AvoidToastOverlap(margin, new Size(width, height),
            new Size(360, stackHeight), new Rect(x, y, w, h), x);
        Assert.Equal(new Thickness(0, top, right, 0), result);
        Assert.True(result.Top + stackHeight <= height);
    }

    [Fact]
    public void ShortWindowLeavesDetailsClickableBesideFourNotifications()
    {
        var result = DashboardView.AvoidToastOverlap(new Thickness(0, 66, 12, 0), new Size(620, 520),
            new Size(360, 410), new Rect(82, 106, 520, 120), 450);
        Assert.Equal(442, 620 - result.Right);
        Assert.Equal(66, result.Top);
    }

    [Fact]
    public void ToastBurstReflowsTheVisibleStackWithoutTakingKeyboardFocus()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            DashboardView? dashboard = null;
            RuntimeMotionEvidence? motionEvidence = null;
            var samples = new List<double>();
            try
            {
                var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
                dashboard = new DashboardView(plugin, () => true, useMinimalDialogBehaviorFixture: true);
                var root = (Grid)dashboard.Content;
                var toastHost = new StackPanel { Width = 360, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Right };
                root.Children.Insert(0, toastHost);
                typeof(DashboardView).GetField("ToastHost", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, toastHost);
                var production = new NotificationInboxView();
                foreach (var key in new[] { "GscRedesignFeedbackToastCard", "GscRedesignFeedbackToastTitle", "GscRedesignFeedbackToastMessage", "GscButtonBase", "GscLineIcon", "GscIconActionRemove" })
                    dashboard.Resources[key] = production.FindResource(key);

                var focusProbe = new Button { Content = "保留焦点" };
                root.Children.Add(focusProbe);
                window = new Window { Content = dashboard, Width = 800, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
                window.Show();

                var showToast = typeof(DashboardView).GetMethod("ShowToast", BindingFlags.Instance | BindingFlags.NonPublic)!;
                showToast.Invoke(dashboard, new object[] { "旧通知", "内容", UiNotificationKind.Information, "详情", false });
                PumpDispatcherFor(TimeSpan.FromMilliseconds(300));
                window.UpdateLayout();
                Assert.True(focusProbe.Focus());
                Assert.Same(focusProbe, Keyboard.FocusedElement);

                var oldCard = Assert.IsAssignableFrom<Border>(Assert.Single(toastHost.Children.OfType<Border>()));
                motionEvidence = new RuntimeMotionEvidence("toast-stack");
                motionEvidence.Track("insert-reflow", oldCard);
                EventHandler onRendering = (_, _) =>
                {
                    if (oldCard.RenderTransform is TranslateTransform translate)
                        samples.Add(translate.Y);
                };
                CompositionTarget.Rendering += onRendering;
                try
                {
                    showToast.Invoke(dashboard, new object[] { "新通知", "内容", UiNotificationKind.Information, "详情", false });
                    Assert.Same(focusProbe, Keyboard.FocusedElement);
                    // WPF starts the animation clock on a render pass, which may arrive
                    // late on a busy runner. Observe both displacement and settlement.
                    var timeout = System.Diagnostics.Stopwatch.StartNew();
                    while (timeout.Elapsed < TimeSpan.FromSeconds(2))
                    {
                        PumpDispatcherFor(TimeSpan.FromMilliseconds(25));
                        if (samples.Any(y => y < -2) && Math.Abs(samples.Last()) <= 0.5)
                            break;
                    }
                }
                finally
                {
                    CompositionTarget.Rendering -= onRendering;
                }

                motionEvidence.Track("settled", oldCard);
                window.UpdateLayout();
                Assert.Equal(new[] { "新通知", "旧通知" }, toastHost.Children.OfType<Border>().Select(GetToastTitle));
                Assert.NotEmpty(samples);
                Assert.Contains(samples, y => y < -2);
                var finalTransform = Assert.IsType<TranslateTransform>(oldCard.RenderTransform);
                Assert.InRange(finalTransform.Y, -0.5, 0.5);
                Assert.Same(focusProbe, Keyboard.FocusedElement);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                motionEvidence?.Dispose();
                if (dashboard != null)
                    typeof(DashboardView).GetMethod("ClearToasts", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard, null);
                window?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void ToastStackKeepsNewestFirstAndRetainsOrderWhileOneToastExits()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var window = default(Window);
            DashboardView? dashboard = null;
            try
            {
                var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
                dashboard = new DashboardView(plugin, () => true, useMinimalDialogBehaviorFixture: true);
                var root = (Grid)dashboard.Content;
                var toastHost = new StackPanel
                {
                    Width = 360,
                    MaxWidth = 360,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 78, 22, 0)
                };
                root.Children.Insert(0, toastHost);
                typeof(DashboardView).GetField("ToastHost", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, toastHost);
                var production = new NotificationInboxView();
                foreach (var key in new[] { "GscRedesignFeedbackToastCard", "GscRedesignFeedbackToastTitle", "GscRedesignFeedbackToastMessage", "GscButtonBase", "GscLineIcon", "GscIconActionRemove" })
                    dashboard.Resources[key] = production.FindResource(key);
                window = new Window { Content = dashboard, Width = 800, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
                window.Show();

                var showToast = typeof(DashboardView).GetMethod("ShowToast", BindingFlags.Instance | BindingFlags.NonPublic)!;
                for (var index = 1; index <= 5; index++)
                    showToast.Invoke(dashboard, new object[] { $"通知 {index}", $"内容 {index}", UiNotificationKind.Information, $"详情 {index}", false });

                PumpDispatcherFor(TimeSpan.FromMilliseconds(400));
                window.UpdateLayout();
                var cards = toastHost.Children.OfType<Border>().ToArray();
                Assert.Equal(4, cards.Length);
                Assert.Equal(new[] { "通知 5", "通知 4", "通知 3", "通知 2" }, cards.Select(GetToastTitle));
                var timers = (Dictionary<Border, DispatcherTimer>)typeof(DashboardView).GetField("toastTimers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dashboard)!;
                Assert.Equal(4, timers.Count);
                Assert.DoesNotContain(cards, card => !timers.ContainsKey(card));

                var exiting = cards[1];
                var unaffectedTopSamples = new List<double>();
                var shiftedBelowSamples = new List<double>();
                EventHandler onRendering = (_, _) =>
                {
                    unaffectedTopSamples.Add((cards[0].RenderTransform as TranslateTransform)?.Y ?? 0);
                    shiftedBelowSamples.Add((cards[2].RenderTransform as TranslateTransform)?.Y ?? 0);
                };
                CompositionTarget.Rendering += onRendering;
                var close = Assert.Single(((Grid)exiting.Child).Children.OfType<Button>());
                try
                {
                    close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));

                    Assert.Equal(cards, toastHost.Children.OfType<Border>());
                    Assert.False(timers.ContainsKey(exiting));
                    PumpDispatcherFor(TimeSpan.FromMilliseconds(450));
                }
                finally
                {
                    CompositionTarget.Rendering -= onRendering;
                }

                var remaining = toastHost.Children.OfType<Border>().ToArray();
                Assert.Equal(new[] { "通知 5", "通知 3", "通知 2" }, remaining.Select(GetToastTitle));
                Assert.Equal(3, timers.Count);
                Assert.Contains(shiftedBelowSamples, y => y > 2);
                Assert.All(unaffectedTopSamples, y => Assert.InRange(y, -0.5, 0.5));
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                if (dashboard != null)
                    typeof(DashboardView).GetMethod("ClearToasts", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard, null);
                window?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void LongMessageHasFullDetailAndKeyboardFocusPausesItsTimer()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
                var dashboard = new DashboardView(plugin, () => false, useMinimalDialogBehaviorFixture: true);
                var root = (Grid)dashboard.Content;
                var toastHost = new StackPanel();
                root.Children.Insert(0, toastHost);
                typeof(DashboardView).GetField("ToastHost", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, toastHost);
                var production = new NotificationInboxView();
                foreach (var key in new[] { "GscRedesignFeedbackToastCard", "GscRedesignFeedbackToastTitle", "GscRedesignFeedbackToastMessage", "GscButtonBase", "GscLineIcon", "GscIconActionRemove" })
                    dashboard.Resources[key] = production.FindResource(key);
                var window = new Window { Content = dashboard, Width = 800, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
                try
                {
                    window.Show();
                    var message = string.Concat(Enumerable.Repeat("合成的长通知内容", 40));
                    var title = string.Concat(Enumerable.Repeat("较长通知标题", 12));
                    typeof(DashboardView).GetMethod("ShowToast", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard, new object[] { title, message, UiNotificationKind.Information, message, false });
                    window.UpdateLayout();
                    var card = Assert.IsAssignableFrom<Border>(Assert.Single(toastHost.Children.OfType<Border>()));
                    var grid = Assert.IsType<Grid>(card.Child);
                    var text = Assert.IsType<StackPanel>(grid.Children.OfType<StackPanel>().Single());
                    var titleText = Assert.IsType<TextBlock>(text.Children.OfType<TextBlock>().First());
                    var details = Assert.Single(text.Children.OfType<Button>());
                    var close = Assert.Single(grid.Children.OfType<Button>());
                    Assert.Equal(TextWrapping.NoWrap, titleText.TextWrapping);
                    Assert.Equal(TextTrimming.CharacterEllipsis, titleText.TextTrimming);
                    Assert.Equal(title, titleText.ToolTip);
                    Assert.Contains(title, AutomationProperties.GetName(card));
                    Assert.Equal("查看通知完整详情", AutomationProperties.GetName(details));
                    Assert.Equal("关闭通知提示", AutomationProperties.GetName(close));
                    var timers = (Dictionary<Border, DispatcherTimer>)typeof(DashboardView).GetField("toastTimers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dashboard)!;
                    var timer = timers[card];
                    Assert.True(timer.IsEnabled);
                    Assert.True(details.Focus());
                    Assert.Same(details, Keyboard.Focus(details));
                    Assert.True(card.IsKeyboardFocusWithin);
                    Assert.False(timer.IsEnabled);
                    details.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, details));
                    Assert.Equal(title, Assert.IsType<TextBlock>(dashboard.FindName("DialogTitleText")).Text);
                    var dialogText = Assert.IsType<TextBlock>(dashboard.FindName("DialogMessageText"));
                    Assert.Equal(message, dialogText.Text);
                    close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
                    Assert.Empty(toastHost.Children.OfType<Border>());
                    Assert.False(timer.IsEnabled);
                }
                finally { window.Close(); }
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void DismissingFocusedToastRestoresTheCoveredAction(bool animate, bool viaEscape)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
                var dashboard = new DashboardView(plugin, () => animate, useMinimalDialogBehaviorFixture: true);
                var root = (Grid)dashboard.Content;
                var action = new Button { Content = "历史操作" };
                root.Children.Add(action);
                var host = new StackPanel { Width = 360, VerticalAlignment = VerticalAlignment.Top };
                root.Children.Add(host);
                typeof(DashboardView).GetField("ToastHost", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, host);
                var resources = new NotificationInboxView();
                dashboard.Resources["GscButtonGlassBrush"] = resources.FindResource("GscButtonGlassBrush");
                foreach (var key in new[] { "GscRedesignFeedbackToastCard", "GscRedesignFeedbackToastTitle", "GscRedesignFeedbackToastMessage", "GscButtonBase", "GscLineIcon", "GscIconActionRemove" })
                    dashboard.Resources[key] = resources.FindResource(key);
                window = new Window { Content = dashboard, Width = 800, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
                window.Show();
                Assert.True(action.Focus());
                typeof(DashboardView).GetMethod("ShowToast", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(dashboard, new object[] { "通知", "测试", UiNotificationKind.Information, "详情", false });
                PumpDispatcherFor(TimeSpan.FromMilliseconds(400));
                var card = Assert.Single(host.Children.OfType<Border>());
                var close = Assert.Single(((Grid)card.Child).Children.OfType<Button>());
                var icon = Assert.IsType<Controls.ThemeAwareIcon>(close.Content);
                Assert.NotNull(icon.IconData);
                Assert.NotNull(icon.Template);
                Assert.False(icon.IsHitTestVisible);
                Assert.Same(close.Foreground, icon.Foreground);
                var center = close.TranslatePoint(new Point(close.ActualWidth / 2, close.ActualHeight / 2), root);
                bool Hits(UIElement target, Point point) => root.InputHitTest(point) is DependencyObject hit &&
                    (hit == target || target.IsAncestorOf(hit));
                foreach (var offset in new[] { new Vector(), new Vector(11, 0), new Vector(-11, 0), new Vector(0, 11), new Vector(0, -11) })
                    Assert.True(Hits(close, center + offset), $"Close button missed offset {offset}.");
                Assert.True(close.Focus());
                var details = Assert.Single(((Grid)card.Child).Children.OfType<StackPanel>().Single().Children.OfType<Button>());
                Assert.True(details.Focus());
                Assert.True(close.Focus());
                if (viaEscape)
                {
                    var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(close), 0, Key.Escape)
                        { RoutedEvent = Keyboard.KeyDownEvent };
                    close.RaiseEvent(escape);
                    Assert.True(escape.Handled);
                }
                else close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
                Assert.Same(action, Keyboard.FocusedElement);
                Assert.True(Hits(action, center));
                Assert.False(close.IsEnabled);
                PumpDispatcherFor(TimeSpan.FromMilliseconds(450));
                Assert.True(Hits(action, center));
                Assert.Empty(host.Children);
                Assert.Same(action, Keyboard.FocusedElement);

                var show = typeof(DashboardView).GetMethod("ShowToast", BindingFlags.Instance | BindingFlags.NonPublic)!;
                void Notify(int i) => show.Invoke(dashboard, new object[] { $"通知 {i}", "测试", UiNotificationKind.Information, "", false });
                Notify(1);
                host.UpdateLayout();
                var first = Assert.Single(host.Children.OfType<Border>());
                var firstClose = Assert.Single(((Grid)first.Child).Children.OfType<Button>());
                Assert.True(firstClose.Focus());
                for (int i = 2; i <= 5; i++) Notify(i);
                Assert.Equal(new[] { "通知 5", "通知 4", "通知 3", "通知 1" }, host.Children.OfType<Border>().Select(GetToastTitle));
                Assert.Same(firstClose, Keyboard.FocusedElement);
            }
            catch (Exception ex) { failure = ex; }
            finally { window?.Close(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        Assert.Null(failure);
    }

    private static string GetToastTitle(Border card)
        => Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(Assert.IsType<Grid>(card.Child)
            .Children.OfType<StackPanel>().Single()).Children.OfType<TextBlock>().First()).Text;

    private static void PumpDispatcherFor(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = duration
        };
        timer.Tick += (_, __) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
