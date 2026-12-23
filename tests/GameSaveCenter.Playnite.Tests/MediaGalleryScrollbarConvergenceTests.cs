using System;
using System.ComponentModel;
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
            var rows = Enumerable.Range(1, 11).Select(i => new MediaItemDto
            {
                MediaId = "gallery-fit-" + i, OriginalPath = "gallery-" + i + ".png"
            }).ToArray();
            var data = new GalleryData(rows);
            var view = new MediaCenterView { DataContext = data };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78,
                GameSaveCenterThemeMode.Dark, false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
            var page = new Grid { Width = 1360, Height = 920,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            page.Children.Add(view);
            var windowRoot = new Grid();
            windowRoot.Children.Add(page);
            var window = new Window
            {
                Content = windowRoot, Width = 1360, Height = 920, WindowStyle = WindowStyle.None,
                SizeToContent = SizeToContent.Manual,
                ShowInTaskbar = false, Opacity = 0.01
            };
            try
            {
                var tabs = Assert.IsType<TabControl>(view.FindName("MediaTabControl"));
                var list = Assert.IsType<ListBox>(view.FindName("MediaGrid"));
                var galleryMode = Assert.IsType<RadioButton>(view.FindName("MediaGridMode"));
                var listMode = Assert.IsType<RadioButton>(view.FindName("MediaListMode"));
                window.Show();
                window.Activate();
                Settle(window);
                WriteGalleryRouteObservation("initial-loaded-route", window, tabs, view, list);
                Assert.Equal(1, tabs.SelectedIndex);
                Assert.Equal("当前游戏媒体", Assert.IsType<TabItem>(tabs.SelectedItem).Header);
                var selectedSurface = Assert.IsType<ScrollViewer>(tabs.SelectedContent);
                Assert.Same(view.FindName("MediaCurrentPageScrollViewer"), selectedSurface);
                Assert.True(selectedSurface.IsAncestorOf(list));
                Assert.True(view.IsLoaded && view.IsVisible && list.IsLoaded && list.IsVisible);
                Assert.Same(window, Window.GetWindow(list));
                Assert.Same(data.MediaView, list.ItemsSource);
                Assert.NotNull(BindingOperations.GetBindingExpression(list, Selector.SelectedItemProperty));
                list.SetCurrentValue(Selector.SelectedItemProperty, rows[0]);
                Settle(window);
                Assert.Same(rows[0], list.SelectedItem);
                Assert.Same(rows[0], data.SelectedMedia);
                var appliedParentSize = Size.Empty;
                ResizeFiniteGalleryHost(window, page, view, list, 513d, ref appliedParentSize);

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

                ResizeFiniteGalleryHost(window, page, view, list, 440d, ref appliedParentSize);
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
                ResizeFiniteGalleryHost(window, page, view, list, 620d, ref appliedParentSize);
                Assert.InRange(scroller.ScrollableHeight, 0d, .5d);
                Assert.Equal(geometry, (panel.ItemWidth, panel.ItemHeight, panel.ViewportWidth));
                ResizeFiniteGalleryHost(window, page, view, list, 513d, ref appliedParentSize);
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

    private void WriteGalleryRouteObservation(string phase, Window window, TabControl tabs, MediaCenterView view, ListBox list)
    {
        output.WriteLine(FormattableString.Invariant(
            $"Gallery route {phase}: tab index={tabs.SelectedIndex}, header={(tabs.SelectedItem as TabItem)?.Header}; window loaded/visible={window.IsLoaded}/{window.IsVisible}; tabs loaded/visible={tabs.IsLoaded}/{tabs.IsVisible}; page loaded/visible={view.IsLoaded}/{view.IsVisible}; list loaded/visible={list.IsLoaded}/{list.IsVisible}; list same Window={ReferenceEquals(Window.GetWindow(list), window)}; items={list.Items.Count}; selected index={list.SelectedIndex}."));
    }

    private sealed class GalleryData
    {
        public GalleryData(MediaItemDto[] rows) => MediaView = CollectionViewSource.GetDefaultView(rows);

        public int MediaTabIndex { get; set; } = 1;
        public ICollectionView MediaView { get; }
        public MediaItemDto? SelectedMedia { get; set; }
    }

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

    private void ResizeFiniteGalleryHost(
        Window window, Grid page, MediaCenterView view, ListBox list, double height, ref Size appliedParentSize)
    {
        const double width = 806d;
        const double targetTolerance = .5d;
        double? widthBeforeResize = null, heightBeforeResize = null;
        (double ListWidth, double ListHeight, double ClipWidth, double ClipHeight)? previousMatch = null;
        // A requested ListBox Height is not the arranged viewport. Drive only
        // the mounted finite parent using the measured dimensions of its child.
        for (var pass = 0; pass < 8; pass++)
        {
            Settle(window);
            var parentSize = new Size(page.ActualWidth, page.ActualHeight);
            if (parentSize.Width <= 0 || parentSize.Height <= 0)
                continue;
            if (appliedParentSize != parentSize)
            {
                view.ApplyResponsiveLayout(parentSize.Width, parentSize.Height);
                appliedParentSize = parentSize;
                Settle(window);
            }

            var panel = Find<VirtualizingWrapPanel>(list);
            var owner = panel?.ScrollOwner;
            var presenter = owner == null ? null : Find<ScrollContentPresenter>(owner);
            var actualWidth = list.ActualWidth;
            var actualHeight = list.ActualHeight;
            var widthMatched = Math.Abs(actualWidth - width) <= targetTolerance;
            var heightMatched = Math.Abs(actualHeight - height) <= targetTolerance;
            if (widthMatched && heightMatched
                && Math.Abs(page.Width - page.ActualWidth) <= targetTolerance
                && Math.Abs(page.Height - page.ActualHeight) <= targetTolerance
                && list.IsLoaded && list.IsVisible && ReferenceEquals(Window.GetWindow(list), window)
                && panel?.IsLoaded == true
                && owner?.IsLoaded == true && presenter?.IsVisible == true
                && ReferenceEquals(presenter.TemplatedParent, owner))
            {
                var physical = (actualWidth, actualHeight, presenter.ActualWidth, presenter.ActualHeight);
                if (previousMatch.HasValue && previousMatch.Value.Equals(physical))
                {
                    output.WriteLine(FormattableString.Invariant(
                        $"Finite parent rectangle {page.ActualWidth:F2}x{page.ActualHeight:F2}; arranged target gallery {width:F2}x{height:F2}, two stable physical samples."));
                    WriteViewportObservation($"finite-parent-{height:F0}", list, panel, owner);
                    // Pending layout flags are diagnostic only. The physical clip
                    // and both living scroll measurements must agree without widening.
                    Assert.InRange(presenter.ActualHeight, height - 5d, height + targetTolerance);
                    Assert.InRange(panel.ViewportHeight, presenter.ActualHeight - targetTolerance,
                        presenter.ActualHeight + targetTolerance);
                    Assert.InRange(owner.ViewportHeight, presenter.ActualHeight - targetTolerance,
                        presenter.ActualHeight + targetTolerance);
                    return;
                }
                previousMatch = physical;
                continue;
            }

            previousMatch = null;
            // Only the intermediate calibration can use a previous measured
            // result. Do not accumulate the same delta while a resize is pending.
            if (!list.IsLoaded || !list.IsVisible || actualWidth <= 0 || actualHeight <= 0)
                continue;
            var adjusted = false;
            if (!widthMatched && Math.Abs(page.Width - page.ActualWidth) <= targetTolerance
                && (!widthBeforeResize.HasValue || Math.Abs(actualWidth - widthBeforeResize.Value) > targetTolerance))
            {
                widthBeforeResize = actualWidth;
                page.Width = Math.Max(1d, page.Width + width - actualWidth);
                adjusted = true;
            }
            if (!heightMatched && Math.Abs(page.Height - page.ActualHeight) <= targetTolerance
                && (!heightBeforeResize.HasValue || Math.Abs(actualHeight - heightBeforeResize.Value) > targetTolerance))
            {
                heightBeforeResize = actualHeight;
                page.Height = Math.Max(1d, page.Height + height - actualHeight);
                adjusted = true;
            }
            if (adjusted)
            {
                output.WriteLine(FormattableString.Invariant(
                    $"Requested finite parent {page.Width:F2}x{page.Height:F2} from measured gallery {actualWidth:F2}x{actualHeight:F2} for target {width:F2}x{height:F2}."));
                page.InvalidateMeasure();
                page.InvalidateArrange();
            }
        }

        if (view.FindName("MediaTabControl") is TabControl tabs)
            WriteGalleryRouteObservation($"finite-parent-unsettled-{height:F0}", window, tabs, view, list);
        var lastPanel = Find<VirtualizingWrapPanel>(list);
        if (lastPanel?.ScrollOwner is ScrollViewer lastOwner)
            WriteViewportObservation($"finite-parent-unsettled-{height:F0}", list, lastPanel, lastOwner);
        throw new Xunit.Sdk.XunitException(FormattableString.Invariant(
            $"Finite gallery host requested {page.Width:F2}x{page.Height:F2}, actual {page.ActualWidth:F2}x{page.ActualHeight:F2}, did not arrange an actual {width:F2}x{height:F2} gallery; observed {list.ActualWidth:F2}x{list.ActualHeight:F2}, list measure/arrange {list.IsMeasureValid}/{list.IsArrangeValid}."));
    }

    private static void Settle(Window window)
    {
        // WPF's actual window owns both the outer and finite content Grid layout.
        // Drain higher-priority layout/render work without manually arranging an
        // already mounted child and invalidating it again after the idle barrier.
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(window.UpdateLayout));
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(window.UpdateLayout));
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
