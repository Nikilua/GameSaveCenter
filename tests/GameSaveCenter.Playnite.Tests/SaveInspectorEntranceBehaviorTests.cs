using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class SaveInspectorEntranceBehaviorTests
{
    [Fact]
    public void FreshDrawerStartsItsClockOnlyAfterTheStagedLayout()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var motion = true;
                var view = new SaveCenterView { SystemMotionEnabledProviderForBehaviorTest = () => motion };
                AdaptiveThemePaletteFactory.SetMotionEnabledActive(view, true);
                var grid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var frame = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var toggle = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCompactDetailsButton"));
                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;
                window = new Window
                {
                    Width = 900, Height = 640, Content = view, WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false, ShowActivated = false, Opacity = 0.01
                };
                window.Show();
                view.ApplyResponsiveLayout(744, 460);
                view.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                var translate = GscMotion.GetMutableTranslateTransform(frame);

                var stagedDuringLayout = false;
                Assert.Equal(Visibility.Collapsed, frame.Visibility);
                frame.LayoutUpdated += (_, _) =>
                {
                    if (frame.IsVisible && frame.IsArrangeValid && frame.ActualHeight > 0
                        && !DependencyPropertyHelper.GetValueSource(frame, UIElement.OpacityProperty).IsAnimated)
                    {
                        stagedDuringLayout |= frame.Opacity == 0 && translate.Y == 8;
                    }
                };

                toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.True(stagedDuringLayout, "the inspector entrance started before the first arranged layout");
                Assert.True(frame.IsVisible);
                Assert.True(frame.IsArrangeValid);
                Assert.True(DependencyPropertyHelper.GetValueSource(frame, UIElement.OpacityProperty).IsAnimated);
                Assert.True(DependencyPropertyHelper.GetValueSource(translate, TranslateTransform.YProperty).IsAnimated);
                Assert.Same(selected, grid.SelectedItem);

                motion = false;
                view.NormalizeInspectorMotionIfDisabled();
                Assert.True(frame.IsVisible);
                Assert.Equal(1, frame.Opacity, 3);
                Assert.Equal(0, translate.Y, 3);
                Assert.False(DependencyPropertyHelper.GetValueSource(frame, UIElement.OpacityProperty).IsAnimated);
                Assert.False(DependencyPropertyHelper.GetValueSource(translate, TranslateTransform.YProperty).IsAnimated);
            }
            catch (Exception caught) { error = caught; }
            finally
            {
                window?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }
}
