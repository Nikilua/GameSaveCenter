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
    public void FreshDrawerWaitsForLayoutAndDiscardsStaleOrDisabledEntrance()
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
                DrainLayout();
                var translate = GscMotion.GetMutableTranslateTransform(frame);

                void Toggle() => toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                void DrainLayout() => view.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                void CheckPose(double opacity, double offset)
                {
                    Assert.True(frame.IsVisible);
                    Assert.Same(selected, grid.SelectedItem);
                    Assert.Equal(opacity, frame.Opacity, 3);
                    Assert.Equal(offset, translate.Y, 3);
                    Assert.False(DependencyPropertyHelper.GetValueSource(frame, UIElement.OpacityProperty).IsAnimated);
                    Assert.False(DependencyPropertyHelper.GetValueSource(translate, TranslateTransform.YProperty).IsAnimated);
                }

                // No sleeps or FPS assumptions: invalidate the entrance before Loaded can run.
                Toggle();
                CheckPose(0, 8);
                view.ApplyResponsiveLayout(1116, 640);
                DrainLayout();
                CheckPose(1, 0);

                // Wide-to-compact preserves the open inspector. Close without motion,
                // reopen and change the system preference while the entrance is queued.
                view.ApplyResponsiveLayout(744, 460);
                motion = false;
                Toggle();
                Assert.Equal(Visibility.Collapsed, frame.Visibility);
                motion = true;
                Toggle();
                CheckPose(0, 8);
                motion = false;
                DrainLayout();
                CheckPose(1, 0);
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
