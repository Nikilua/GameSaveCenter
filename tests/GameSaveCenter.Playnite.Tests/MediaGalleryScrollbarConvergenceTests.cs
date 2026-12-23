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
                ResizeFiniteGalleryHost(window, page, view, list, 513d);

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

                ResizeFiniteGalleryHost(window, page, view, list, 440d);
                Assert.Same(panel, Find<VirtualizingWrapPanel>(list));
                Assert.Same(scroller, panel.ScrollOwner);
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
                ResizeFiniteGalleryHost(window, page, view, list, 620d);
                Assert.InRange(scroller.ScrollableHeight, 0d, .5d);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));
                ResizeFiniteGalleryHost(window, page, view, list, 513d);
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

    private void ResizeFiniteGalleryHost(Window window, Grid page, MediaCenterView view, ListBox list, double height)
    {
        const double width = 806d;
        const double targetTolerance = .5d;
        // A fixed ListBox Height can have the requested value while WPF still exposes
        // the old arranged rectangle. Drive the real mounted parent by the difference
        // from the actual gallery size; never set the ListBox/panel viewport properties.
        for (var pass = 0; pass < 8; pass++)
        {
            Settle(window);
            view.ApplyResponsiveLayout(page.ActualWidth, page.ActualHeight);
            Settle(window);

            var panel = Find<VirtualizingWrapPanel>(list);
            var owner = panel?.ScrollOwner;
            var presenter = owner == null ? null : Find<ScrollContentPresenter>(owner);
            var widthMatched = Math.Abs(list.ActualWidth - width) <= targetTolerance;
            var heightMatched = Math.Abs(list.ActualHeight - height) <= targetTolerance;
            if (widthMatched && heightMatched && list.IsLoaded && list.IsVisible && IsArranged(list)
                && panel != null && IsArranged(panel) && owner != null && IsArranged(owner)
                && presenter != null && ReferenceEquals(presenter.TemplatedParent, owner) && IsArranged(presenter))
            {
                output.WriteLine(FormattableString.Invariant(
                    $"Finite parent rectangle {page.ActualWidth:F2}x{page.ActualHeight:F2}; arranged target gallery {width:F2}x{height:F2}."));
                WriteViewportObservation($"finite-parent-{height:F0}", list, panel, owner);
                // A stale logical viewport must still fail, not cause further host calibration.
                Assert.InRange(presenter.ActualHeight, height - 5d, height + targetTolerance);
                Assert.InRange(panel.ViewportHeight, presenter.ActualHeight - targetTolerance,
                    presenter.ActualHeight + targetTolerance);
                return;
            }

            // Do not chase an unarranged child: its Actual* can still belong to the old size.
            // One idle pass and a fresh parent layout on the next iteration can settle it.
            if (!IsArranged(list) || list.ActualWidth <= 0 || list.ActualHeight <= 0)
                continue;
            if (!widthMatched) page.Width = Math.Max(1d, page.Width + width - list.ActualWidth);
            if (!heightMatched) page.Height = Math.Max(1d, page.Height + height - list.ActualHeight);
        }

        var lastPanel = Find<VirtualizingWrapPanel>(list);
        if (lastPanel?.ScrollOwner is ScrollViewer lastOwner)
            WriteViewportObservation($"finite-parent-unsettled-{height:F0}", list, lastPanel, lastOwner);
        throw new Xunit.Sdk.XunitException(FormattableString.Invariant(
            $"Finite gallery host {page.ActualWidth:F2}x{page.ActualHeight:F2} did not arrange an actual {width:F2}x{height:F2} gallery; observed {list.ActualWidth:F2}x{list.ActualHeight:F2}, list measure/arrange {list.IsMeasureValid}/{list.IsArrangeValid}."));
    }

    private static bool IsArranged(FrameworkElement element)
        => element.IsMeasureValid && element.IsArrangeValid;

    private static void Settle(Window window)
    {
        var page = (Grid)window.Content;
        void ArrangeFiniteParent()
        {
            var size = new Size(page.Width, page.Height);
            page.Measure(size);
            page.Arrange(new Rect(new Point(), size));
        }

        // Real WPF layout on the same loaded, finite Window.Content as the production
        // page. Commit the parent rectangle after queued WPF work, without a sleep or
        // calling Measure/Arrange on (or replacing) the scrolling child.
        ArrangeFiniteParent();
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            window.UpdateLayout();
            ArrangeFiniteParent();
        }));
        ArrangeFiniteParent();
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
