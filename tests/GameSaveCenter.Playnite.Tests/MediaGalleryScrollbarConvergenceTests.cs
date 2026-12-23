using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.Views;
using Xunit;
using Xunit.Abstractions;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class MediaGalleryScrollbarConvergenceTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    private readonly ITestOutputHelper output;

    public MediaGalleryScrollbarConvergenceTests(ReportedWorkspaceLayoutWpfFixture fixture, ITestOutputHelper output)
    {
        this.fixture = fixture;
        this.output = output;
    }

    [Fact]
    public void GalleryKeepsItsGutterAcrossTheThreeRowFitBoundaryAndListModeStillAutoScrolls()
        => fixture.Dispatcher.Invoke(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            fixture.RegisterApplicationForShutdown(app);
            if (!app.Resources.Contains("BaseTextBlockStyle"))
                app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));
            var view = new MediaCenterView();
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78,
                GameSaveCenterThemeMode.Dark, false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
            var page = new Grid { Width = 1360, Height = 920 };
            page.Children.Add(view);
            var window = new Window
            {
                Content = page, Width = 1360, Height = 920, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, Opacity = 0.01
            };
            try
            {
                var tabs = Assert.IsType<TabControl>(view.FindName("MediaTabControl"));
                var list = Assert.IsType<ListBox>(view.FindName("MediaGrid"));
                var galleryMode = Assert.IsType<RadioButton>(view.FindName("MediaGridMode"));
                var listMode = Assert.IsType<RadioButton>(view.FindName("MediaListMode"));
                var rows = Enumerable.Range(1, 11).Select(i => new MediaItemDto
                {
                    MediaId = "gallery-fit-" + i, OriginalPath = "gallery-" + i + ".png"
                }).ToArray();
                BindingOperations.ClearBinding(list, ItemsControl.ItemsSourceProperty);
                BindingOperations.ClearBinding(list, Selector.SelectedItemProperty);
                list.ItemsSource = rows;
                tabs.SelectedIndex = 1;
                window.Show();
                view.ApplyResponsiveLayout(1360, 920);
                list.SelectedIndex = 0;
                list.Width = 806;
                list.Height = 513;
                Settle(window);

                Assert.True(VirtualizingPanel.GetIsVirtualizing(list));
                Assert.Equal(VirtualizationMode.Recycling, VirtualizingPanel.GetVirtualizationMode(list));
                Assert.InRange(list.ActualWidth, 805.5d, 806.5d);
                Assert.InRange(list.ActualHeight, 512.5d, 513.5d);
                var panel = Assert.IsType<VirtualizingWrapPanel>(Find<VirtualizingWrapPanel>(list));
                var scroller = Assert.IsAssignableFrom<ScrollViewer>(panel.ScrollOwner);
                WriteViewportObservation("initial-513", list, panel, scroller);
                Assert.Equal(ScrollBarVisibility.Visible, scroller.VerticalScrollBarVisibility);
                // The exact DIP gutter is the host/theme's real vertical scrollbar,
                // not an assumed 12 pixels on high DPI or another platform theme.
                Assert.InRange(panel.ViewportWidth, 780d, 805d);
                Assert.InRange(panel.ViewportHeight, 508d, 513.5d);
                Assert.Equal(3d * panel.ItemHeight + 2d * panel.VerticalSpacing, panel.ExtentHeight, 2);
                var geometry = (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth);
                var extent = panel.ExtentHeight;
                var original = Assert.IsType<MediaItemDto>(list.SelectedItem);

                list.Height = 440;
                Settle(window);
                WriteViewportObservation("after-shrink-440", list, panel, scroller);
                Assert.InRange(panel.ViewportHeight, 435d, 440.5d);
                Assert.Equal(extent, panel.ExtentHeight, 2);
                Assert.True(scroller.ScrollableHeight > 30d);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));
                list.ScrollIntoView(rows.Last());
                Settle(window);
                var lastCard = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromItem(rows.Last()));
                var top = lastCard.TranslatePoint(new Point(), panel).Y;
                Assert.True(scroller.VerticalOffset > 0);
                Assert.InRange(top, -0.5d, panel.ViewportHeight - lastCard.ActualHeight + 0.5d);
                Assert.Same(original, list.SelectedItem);
                scroller.ScrollToTop();
                list.Height = 620;
                Settle(window);
                Assert.InRange(scroller.ScrollableHeight, 0d, .5d);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));
                list.Height = 513;
                Settle(window);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));

                listMode.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                Settle(window);
                Assert.Equal(ScrollBarVisibility.Auto, scroller.VerticalScrollBarVisibility);
                Assert.Equal(72d, panel.ItemHeight);
                Assert.True(scroller.ScrollableHeight > 200d);
                list.ScrollIntoView(rows.Last());
                Settle(window);
                Assert.True(scroller.VerticalOffset > 0);
                Assert.Same(original, list.SelectedItem);

                galleryMode.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                Settle(window);
                Assert.Equal(ScrollBarVisibility.Visible, scroller.VerticalScrollBarVisibility);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));
                Assert.Same(original, list.SelectedItem);
                Assert.Equal(rows.Select(row => row.MediaId), list.Items.OfType<MediaItemDto>().Select(row => row.MediaId));
            }
            finally { window.Close(); }
        });

    private void WriteViewportObservation(string phase, ListBox list, VirtualizingWrapPanel panel, ScrollViewer scroller)
    {
        var presenter = Find<ScrollContentPresenter>(scroller);
        var presenterOwned = presenter != null && ReferenceEquals(presenter.TemplatedParent, scroller);
        var presenterHeight = presenterOwned ? presenter!.ActualHeight : (double?)null;
        var presenterWidth = presenterOwned ? presenter!.ActualWidth : (double?)null;
        output.WriteLine(FormattableString.Invariant($@"Gallery viewport {phase}: list height={list.Height} actual={list.ActualWidth:F2}x{list.ActualHeight:F2} desiredH={list.DesiredSize.Height:F2} min/max={list.MinHeight}/{list.MaxHeight} measure/arrange={list.IsMeasureValid}/{list.IsArrangeValid};
presenter same templated owner={presenterOwned} actual={presenterWidth:F2}x{presenterHeight:F2};
panel actualH={panel.ActualHeight:F2} viewport={panel.ViewportWidth:F2}x{panel.ViewportHeight:F2} extentH={panel.ExtentHeight:F2};
owner same scroll owner={ReferenceEquals(panel.ScrollOwner, scroller)} actualH={scroller.ActualHeight:F2} viewportH={scroller.ViewportHeight:F2} extentH={scroller.ExtentHeight:F2} scrollableH={scroller.ScrollableHeight:F2}"));
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(window.UpdateLayout));
        window.UpdateLayout();
    }

    private static T? Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T result) return result;
            if (Find<T>(child) is { } descendant) return descendant;
        }
        return null;
    }
}
