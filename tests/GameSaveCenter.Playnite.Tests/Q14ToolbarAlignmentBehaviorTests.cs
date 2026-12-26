using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.Views;
using Xunit;
using Xunit.Abstractions;

namespace GameSaveCenter.Playnite.Tests;

public sealed class Q14ToolbarAlignmentBehaviorTests
{
    private const double ExpectedControlHeight = 36d;
    private const double GeometryTolerance = 0.75d;
    private readonly ITestOutputHelper output;

    public Q14ToolbarAlignmentBehaviorTests(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void ProductionTaskToolbarsKeepMixedControlGeometryAndTextCenters()
    {
        TestRepositoryContext.AssertAssemblyMatchesSource();
        Exception? exception = null;
        var reports = new System.Collections.Generic.List<string>();
        var thread = new Thread(() =>
        {
            try
            {
                foreach (var scenario in new[]
                {
                    (GameSaveCenterThemeMode.Light, Width: 980d, Height: 640d),
                    (GameSaveCenterThemeMode.Dark, Width: 980d, Height: 640d),
                    (GameSaveCenterThemeMode.Light, Width: 1040d, Height: 700d),
                    (GameSaveCenterThemeMode.Dark, Width: 1040d, Height: 700d),
                    (GameSaveCenterThemeMode.Light, Width: 1280d, Height: 720d),
                    (GameSaveCenterThemeMode.Dark, Width: 1280d, Height: 720d),
                    (GameSaveCenterThemeMode.Light, Width: 1499d, Height: 720d),
                    (GameSaveCenterThemeMode.Dark, Width: 1499d, Height: 720d),
                    (GameSaveCenterThemeMode.Light, Width: 1500d, Height: 720d),
                    (GameSaveCenterThemeMode.Dark, Width: 1500d, Height: 720d),
                    (GameSaveCenterThemeMode.Light, Width: 1600d, Height: 900d),
                    (GameSaveCenterThemeMode.Dark, Width: 1600d, Height: 900d),
                    (GameSaveCenterThemeMode.Light, Width: 760d, Height: 640d),
                    (GameSaveCenterThemeMode.Dark, Width: 760d, Height: 640d)
                })
                {
                    reports.Add(CaptureToolbarGeometry(scenario.Item1, scenario.Width, scenario.Height));
                }
                foreach (var scenario in new[]
                {
                    (GameSaveCenterThemeMode.Light, Width: 405d),
                    (GameSaveCenterThemeMode.Dark, Width: 405d),
                    (GameSaveCenterThemeMode.Light, Width: 760d),
                    (GameSaveCenterThemeMode.Dark, Width: 760d),
                    (GameSaveCenterThemeMode.Light, Width: 979d),
                    (GameSaveCenterThemeMode.Dark, Width: 979d),
                    (GameSaveCenterThemeMode.Light, Width: 980d),
                    (GameSaveCenterThemeMode.Dark, Width: 980d),
                    (GameSaveCenterThemeMode.Light, Width: 1040d),
                    (GameSaveCenterThemeMode.Dark, Width: 1040d),
                    (GameSaveCenterThemeMode.Light, Width: 1215d),
                    (GameSaveCenterThemeMode.Dark, Width: 1215d),
                    (GameSaveCenterThemeMode.Light, Width: 1216d),
                    (GameSaveCenterThemeMode.Dark, Width: 1216d),
                    (GameSaveCenterThemeMode.Light, Width: 1499d),
                    (GameSaveCenterThemeMode.Dark, Width: 1499d),
                    (GameSaveCenterThemeMode.Light, Width: 1500d),
                    (GameSaveCenterThemeMode.Dark, Width: 1500d),
                    (GameSaveCenterThemeMode.Light, Width: 1280d),
                    (GameSaveCenterThemeMode.Dark, Width: 1280d)
                })
                {
                    reports.Add(MeasureSearchViewport(scenario.Item1, scenario.Width));
                }
                foreach (var scenario in new[]
                {
                    (GameSaveCenterThemeMode.Light, Width: 520d),
                    (GameSaveCenterThemeMode.Dark, Width: 520d),
                    (GameSaveCenterThemeMode.Light, Width: 560d),
                    (GameSaveCenterThemeMode.Dark, Width: 560d),
                    (GameSaveCenterThemeMode.Light, Width: 620d),
                    (GameSaveCenterThemeMode.Dark, Width: 620d),
                    (GameSaveCenterThemeMode.Light, Width: 640d),
                    (GameSaveCenterThemeMode.Dark, Width: 640d),
                    (GameSaveCenterThemeMode.Light, Width: 650d),
                    (GameSaveCenterThemeMode.Dark, Width: 650d),
                    (GameSaveCenterThemeMode.Light, Width: 654d),
                    (GameSaveCenterThemeMode.Dark, Width: 654d),
                    (GameSaveCenterThemeMode.Light, Width: 656d),
                    (GameSaveCenterThemeMode.Dark, Width: 656d),
                    (GameSaveCenterThemeMode.Light, Width: 657d),
                    (GameSaveCenterThemeMode.Dark, Width: 657d),
                    (GameSaveCenterThemeMode.Light, Width: 658d),
                    (GameSaveCenterThemeMode.Dark, Width: 658d),
                    (GameSaveCenterThemeMode.Light, Width: 659d),
                    (GameSaveCenterThemeMode.Dark, Width: 659d),
                    (GameSaveCenterThemeMode.Light, Width: 660d),
                    (GameSaveCenterThemeMode.Dark, Width: 660d),
                    (GameSaveCenterThemeMode.Light, Width: 680d),
                    (GameSaveCenterThemeMode.Dark, Width: 680d),
                    (GameSaveCenterThemeMode.Light, Width: 720d),
                    (GameSaveCenterThemeMode.Dark, Width: 720d),
                    (GameSaveCenterThemeMode.Light, Width: 740d),
                    (GameSaveCenterThemeMode.Dark, Width: 740d),
                    (GameSaveCenterThemeMode.Light, Width: 760d),
                    (GameSaveCenterThemeMode.Dark, Width: 760d),
                    (GameSaveCenterThemeMode.Light, Width: 780d),
                    (GameSaveCenterThemeMode.Dark, Width: 780d),
                    (GameSaveCenterThemeMode.Light, Width: 800d),
                    (GameSaveCenterThemeMode.Dark, Width: 800d),
                    (GameSaveCenterThemeMode.Light, Width: 820d),
                    (GameSaveCenterThemeMode.Dark, Width: 820d)
                })
                {
                    reports.Add(MeasurePresetWrapRows(scenario.Item1, scenario.Width));
                }
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(70, reports.Count);
        foreach (var report in reports)
            output.WriteLine(report);
    }

    private static string MeasurePresetWrapRows(GameSaveCenterThemeMode theme, double width)
    {
        var fixture = new TaskToolbarFixture();
        fixture.SelectedTaskFilterPreset = fixture.TaskFilterPresets[0];
        var view = new TaskCenterView { DataContext = fixture };
        var palette = AdaptiveThemePaletteFactory.Create(view, glassEnabled: true, strengthPercent: 78, theme);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);
        var presetRow = GetField<WrapPanel>(view, "TaskFilterPresetRow");
        var moreFilters = GetField<Expander>(view, "TaskMoreFiltersExpander");
        var moreFiltersHost = GetField<Grid>(view, "TaskMoreFiltersHost");
        foreach (var textBox in presetRow.Children.OfType<TextBox>())
            textBox.Text = "我的预设";

        var window = new Window
        {
            Content = view,
            Width = width,
            Height = 700,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0.01
        };

        try
        {
            view.ApplyResponsiveLayout(width, 700d);
            if (moreFilters.Visibility == Visibility.Visible)
                moreFilters.IsExpanded = true;
            window.Show();
            FlushLayout(window);
            fixture.SelectedTaskFilterPreset = null;
            fixture.SelectedTaskFilterPreset = fixture.TaskFilterPresets[0];
            FlushLayout(window);
            view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
            FlushLayout(window);

            var bounds = presetRow.Children
                .OfType<FrameworkElement>()
                .Select(element => GetBounds(element, presetRow))
                .Where(rect => rect.Width > 0 && rect.Height > 0)
                .ToArray();
            var rows = GroupRectsByRow(bounds);

            Assert.NotEmpty(bounds);
            Assert.True(presetRow.ActualWidth > 0,
                $"{theme} {width:0} DIP task preset row was not arranged.");
            var rowGap = GetMinimumRowGap(rows);
            if (rows.Count > 1)
            {
                Assert.True(rowGap >= 19.5d,
                    $"{theme} {width:0} DIP wrapped task preset rows need at least 19.5 DIP; actual gap={rowGap:0.###} DIP, rows={string.Join(";", rows.Select(row => string.Join(",", row.Select(rect => $"{rect.Top:0.##}/{rect.Height:0.##}"))))}.");
                Assert.All(presetRow.Children.OfType<FrameworkElement>(), element =>
                    Assert.True(element.Margin.Bottom == 20d,
                        $"{theme} {width:0} DIP wrapped preset child {element.GetType().Name} needs a 20 DIP row margin, got {element.Margin.Bottom:0.###} DIP."));
            }
            else
            {
                Assert.All(presetRow.Children.OfType<FrameworkElement>(), element =>
                    Assert.True(element.Margin.Bottom == 0d,
                        $"{theme} {width:0} DIP single-row preset child {element.GetType().Name} should restore its authored margin, got {element.Margin.Bottom:0.###} DIP."));
            }

            var resizeRoundTrip = string.Empty;
            if (width == 620d)
            {
                window.Width = 760d;
                FlushLayout(window);
                view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
                FlushLayout(window);
                var widenedRows = GroupRectsByRow(presetRow.Children.OfType<FrameworkElement>()
                    .Select(element => GetBounds(element, presetRow)).ToArray());
                Assert.All(presetRow.Children.OfType<FrameworkElement>(), element =>
                    Assert.True(element.Margin.Bottom == 0d,
                        $"After resizing to 760 DIP, row margin remained {element.Margin.Bottom:0.###}; window={window.ActualWidth:0.###}, row={presetRow.ActualWidth:0.###}, disclosure={moreFiltersHost.ActualWidth:0.###}, arranged rows={widenedRows.Count}."));
                Assert.Single(widenedRows);

                window.Width = 620d;
                FlushLayout(window);
                view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
                FlushLayout(window);
                var narrowedRows = GroupRectsByRow(presetRow.Children.OfType<FrameworkElement>()
                    .Select(element => GetBounds(element, presetRow)).ToArray());
                Assert.All(presetRow.Children.OfType<FrameworkElement>(), element =>
                    Assert.True(element.Margin.Bottom == 20d,
                        $"After resizing back to 620 DIP, row margin was {element.Margin.Bottom:0.###}; window={window.ActualWidth:0.###}, row={presetRow.ActualWidth:0.###}, disclosure={moreFiltersHost.ActualWidth:0.###}, arranged rows={narrowedRows.Count}."));
                var returnedGap = GetMinimumRowGap(narrowedRows);
                Assert.True(returnedGap >= 19.5d,
                    $"Resize back to 620 DIP restored only {returnedGap:0.###} DIP between wrapped preset rows.");
                resizeRoundTrip = "; 620→660→620 resize restores row gap and original margins";
            }
            var rowSummary = string.Join(";", rows.Select(row =>
                $"top={row.Min(rect => rect.Top):0.##},bottom={row.Max(rect => rect.Bottom):0.##},items={row.Count}"));
            var childMargins = string.Join(";", presetRow.Children.OfType<FrameworkElement>().Select(element =>
                $"{element.GetType().Name}:{element.Margin.Left:0.##},{element.Margin.Top:0.##},{element.Margin.Right:0.##},{element.Margin.Bottom:0.##}"));
            return $"theme={theme}; width={width:0} DIP; panel={presetRow.ActualWidth:0.##}; rows={rows.Count}; rowGap={rowGap:0.##}; rowBounds=[{rowSummary}]; margins=[{childMargins}]{resizeRoundTrip}";
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
        }
    }

    private static System.Collections.Generic.List<System.Collections.Generic.List<Rect>> GroupRectsByRow(IEnumerable<Rect> bounds)
    {
        var rows = new System.Collections.Generic.List<System.Collections.Generic.List<Rect>>();
        foreach (var rect in bounds.Where(rect => rect.Width > 0 && rect.Height > 0).OrderBy(rect => rect.Top))
        {
            var row = rows.FirstOrDefault(candidate =>
                Math.Abs(candidate[0].Top + candidate[0].Height / 2 - (rect.Top + rect.Height / 2)) <= GeometryTolerance);
            if (row is null)
            {
                row = new System.Collections.Generic.List<Rect>();
                rows.Add(row);
            }
            row.Add(rect);
        }

        return rows;
    }

    private static double GetMinimumRowGap(System.Collections.Generic.List<System.Collections.Generic.List<Rect>> rows)
    {
        if (rows.Count < 2)
            return double.NaN;

        var orderedRows = rows.OrderBy(row => row.Min(rect => rect.Top)).ToArray();
        return orderedRows.Skip(1)
            .Select((row, index) => row.Min(rect => rect.Top) - orderedRows[index].Max(rect => rect.Bottom))
            .Min();
    }

    private static string MeasureSearchViewport(GameSaveCenterThemeMode theme, double width)
    {
        var view = new TaskCenterView { DataContext = new TaskToolbarFixture() };
        var palette = AdaptiveThemePaletteFactory.Create(view, glassEnabled: true, strengthPercent: 78, theme);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);
        var filters = GetField<Grid>(view, "TaskFiltersPanel");
        var searchHost = GetField<Grid>(view, "TaskSearchBoxHost");
        var search = GetField<TextBox>(view, "TaskSearchTextBox");
        var statusGroup = GetField<StackPanel>(view, "TaskStatusFilterGroup");
        var refresh = GetField<GameSaveCenter.Playnite.Controls.Button>(view, "TaskRefreshButton");
        var moreFilters = GetField<Expander>(view, "TaskMoreFiltersExpander");
        search.Text = new string('x', 80);

        var window = new Window
        {
            Content = view,
            Width = width,
            Height = 700,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0.01
        };

        try
        {
            view.ApplyResponsiveLayout(width, 700d);
            window.Show();
            FlushLayout(window);
            var appliedWidth = view.ActualWidth;
            view.ApplyResponsiveLayout(appliedWidth, view.ActualHeight);
            FlushLayout(window);

            var compact = appliedWidth < TaskCenterView.CompactFilterBreakpoint;
            var arrangedWidth = view.ActualWidth;
            var searchCell = GetBounds(searchHost, filters);
            var searchBounds = GetBounds(search, filters);
            var statusBounds = GetBounds(statusGroup, filters);
            var refreshBounds = GetBounds(refresh, filters);
            var contentHost = search.Template.FindName("PART_ContentHost", search) as FrameworkElement;
            var clearButton = FindVisualChildren<ButtonBase>(searchHost)
                .Single(button => AutomationProperties.GetName(button) == "清除任务搜索");
            var clearBounds = GetBounds(clearButton, searchHost);
            var inputBounds = contentHost is null ? Rect.Empty : GetBounds(contentHost, search);

            Assert.True(compact == (moreFilters.Visibility == Visibility.Visible),
                $"{theme} requested width={width:0.###} DIP; responsive width={appliedWidth:0.###} DIP; arranged width={arrangedWidth:0.###} DIP; DPI={VisualTreeHelper.GetDpi(view).DpiScaleX:0.###}x{VisualTreeHelper.GetDpi(view).DpiScaleY:0.###}.");
            Assert.True(searchCell.Width >= 300d,
                $"{theme} {width:0} DIP search cell is only {searchCell.Width:0.###} DIP.");
            Assert.True(searchBounds.Left >= searchCell.Left - GeometryTolerance
                        && searchBounds.Right <= searchCell.Right + GeometryTolerance,
                $"{theme} {width:0} DIP search box {searchBounds} escapes its cell {searchCell}.");
            Assert.True(searchCell.Right <= filters.ActualWidth + GeometryTolerance);
            if (width == 405d)
            {
                Assert.True(searchCell.Bottom + 4 <= statusBounds.Top);
                Assert.True(searchCell.Bottom + 4 <= refreshBounds.Top);
            }
            else
            {
                Assert.True(searchCell.Right <= statusBounds.Left + GeometryTolerance,
                    $"{theme} requested={width:0} DIP, arranged={arrangedWidth:0.###}, filters={filters.ActualWidth:0.###}, DPI={VisualTreeHelper.GetDpi(view).DpiScaleX:0.###}; search cell right={searchCell.Right:0.###} overlaps status group left={statusBounds.Left:0.###}.");
            }
            Assert.True(statusBounds.Right <= refreshBounds.Left + GeometryTolerance,
                $"{theme} {width:0} DIP status filter right={statusBounds.Right:0.###} overlaps refresh left={refreshBounds.Left:0.###}.");
            Assert.True(refreshBounds.Right <= filters.ActualWidth + GeometryTolerance,
                $"{theme} {width:0} DIP refresh right={refreshBounds.Right:0.###} exceeds filter viewport {filters.ActualWidth:0.###}.");
            Assert.NotNull(contentHost);
            Assert.True(inputBounds.Width >= 200d,
                $"{theme} {width:0} DIP editable text viewport is only {inputBounds.Width:0.###} DIP.");
            Assert.True(inputBounds.Left >= -GeometryTolerance
                        && inputBounds.Right <= search.ActualWidth + GeometryTolerance,
                $"{theme} {width:0} DIP editable text viewport {inputBounds} escapes the search box width {search.ActualWidth:0.###}.");
            Assert.True(clearBounds.Left >= searchCell.Left - GeometryTolerance
                        && clearBounds.Right <= searchCell.Right + GeometryTolerance,
                $"{theme} {width:0} DIP clear action {clearBounds} escapes search cell {searchCell}.");

            var safeCellWidth = searchCell.Width;
            var safeSearchWidth = searchBounds.Width;
            var safeInputViewportWidth = inputBounds.Width;
            var safeSearchStatusGap = statusBounds.Left - searchCell.Right;
            var safeStatusRefreshGap = refreshBounds.Left - statusBounds.Right;
            var safeRefreshRight = refreshBounds.Right;
            var safeFiltersWidth = filters.ActualWidth;
            var negativeControlDetected = false;
            var negativeControlSearchStatusGap = double.NaN;
            if (width == 1040d)
            {
                // Recreate the former too-early full-row placement against the same
                // narrow window. The geometry gate must detect its search-cell overlap.
                view.ApplyResponsiveLayout(TaskCenterView.CompactFilterBreakpoint + 100d, 700d);
                FlushLayout(window);
                searchCell = GetBounds(searchHost, filters);
                searchBounds = GetBounds(search, filters);
                statusBounds = GetBounds(statusGroup, filters);
                negativeControlSearchStatusGap = statusBounds.Left - searchCell.Right;
                negativeControlDetected = searchBounds.Right > searchCell.Right + GeometryTolerance
                                          || searchCell.Right > statusBounds.Left + GeometryTolerance;
                Assert.True(negativeControlDetected,
                    "The negative control did not reproduce the full-row search overflow.");
            }

            return $"theme={theme}; requestedWidth={width:0} DIP; appliedWidth={appliedWidth:0.##} DIP; arrangedWidth={arrangedWidth:0.##} DIP; compact={compact}; searchCell={safeCellWidth:0.##}; box={safeSearchWidth:0.##}; inputViewport={safeInputViewportWidth:0.##}; search/status gap={safeSearchStatusGap:0.##}; status/refresh gap={safeStatusRefreshGap:0.##}; refreshRight={safeRefreshRight:0.##}/{safeFiltersWidth:0.##}; negativeControlGap={negativeControlSearchStatusGap:0.##}; negativeControlDetected={negativeControlDetected}; dpi={VisualTreeHelper.GetDpi(view).DpiScaleX:0.##}x{VisualTreeHelper.GetDpi(view).DpiScaleY:0.##}";
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
        }
    }

    private static string CaptureToolbarGeometry(GameSaveCenterThemeMode theme, double width, double height)
    {
        var fixture = new TaskToolbarFixture();
        fixture.SelectedTaskFilterPreset = fixture.TaskFilterPresets[0];
        var view = new TaskCenterView
        {
            DataContext = fixture
        };
        var palette = AdaptiveThemePaletteFactory.Create(view, glassEnabled: true, strengthPercent: 78, theme);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);

        var filters = GetField<Grid>(view, "TaskFiltersPanel");
        var searchHost = GetField<Grid>(view, "TaskSearchBoxHost");
        var search = GetField<TextBox>(view, "TaskSearchTextBox");
        var status = GetField<ComboBox>(view, "TaskStatusFilterComboBox");
        var type = GetField<ComboBox>(view, "TaskTypeFilterComboBox");
        var scope = GetField<ComboBox>(view, "TaskHistoryScopeComboBox");
        var range = GetField<ComboBox>(view, "TaskHistoryRangeComboBox");
        var typeGroup = GetField<StackPanel>(view, "TaskTypeFilterGroup");
        var scopeGroup = GetField<StackPanel>(view, "TaskHistoryScopeFilterGroup");
        var rangeGroup = GetField<StackPanel>(view, "TaskHistoryRangeFilterGroup");
        var refresh = GetField<GameSaveCenter.Playnite.Controls.Button>(view, "TaskRefreshButton");
        var presetRow = GetField<WrapPanel>(view, "TaskFilterPresetRow");
        var moreFilters = GetField<Expander>(view, "TaskMoreFiltersExpander");
        var presetControls = presetRow.Children.OfType<Control>().ToArray();

        search.Text = "Bongo Cat";
        search.Text = "搜索任务";
        status.SelectedIndex = 0;
        type.SelectedIndex = 0;
        scope.SelectedIndex = 0;
        range.SelectedIndex = 0;
        foreach (var textBox in presetControls.OfType<TextBox>())
            textBox.Text = "我的预设";

        var window = new Window
        {
            Content = view,
            Width = width,
            Height = height,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0.01
        };

        try
        {
            view.ApplyResponsiveLayout(width, height);
            // Compact layouts place the secondary preset and view controls in this
            // disclosure. Expand it in the geometry fixture so their actual arranged
            // control bounds are measured instead of the zero-sized collapsed tree.
            if (moreFilters.Visibility == Visibility.Visible)
                moreFilters.IsExpanded = true;
            window.Show();
            FlushLayout(window);
            fixture.SelectedTaskFilterPreset = null;
            fixture.SelectedTaskFilterPreset = fixture.TaskFilterPresets[0];
            FlushLayout(window);
            view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
            FlushLayout(window);
            // The Window's settled client width can round just below the requested
            // breakpoint (notably at 1500 DIP). Re-check after the real layout pass
            // so controls moved into the compact disclosure are measured while that
            // disclosure is open, rather than as zero-sized children of a collapsed
            // tree.
            if (moreFilters.Visibility == Visibility.Visible && !moreFilters.IsExpanded)
            {
                moreFilters.IsExpanded = true;
                FlushLayout(window);
            }

            var mainRow = new System.Collections.Generic.List<Control> { search, status, refresh };
            foreach (var filter in new[]
            {
                (Combo: type, Group: typeGroup),
                (Combo: scope, Group: scopeGroup),
                (Combo: range, Group: rangeGroup)
            })
            {
                if (ReferenceEquals(filter.Group.Parent, filters) && Grid.GetRow(filter.Group) == 0)
                    mainRow.Add(filter.Combo);
            }

            Assert.Contains(searchHost, filters.Children.Cast<UIElement>());
            Assert.Equal(0, Grid.GetRow(searchHost));
            Assert.True(mainRow.Count >= 3, $"{theme} {width}x{height}: the production main filter row lost a control.");
            Assert.All(mainRow, control =>
                AssertGeometryNear(control.ActualHeight, ExpectedControlHeight, GeometryTolerance,
                    $"{theme} {width}x{height}: {control.GetType().Name} height={control.ActualHeight:0.###}"));

            var mainCenters = mainRow
                .Select(control => CenterY(control, filters))
                .Append(CenterY(search, filters))
                .ToArray();
            Assert.True(mainCenters.Max() - mainCenters.Min() <= GeometryTolerance,
                $"{theme} {width}x{height}: main row centers={string.Join(",", mainCenters.Select(x => x.ToString("0.###")))}");

            var presetBounds = presetControls.Select(control => GetBounds(control, presetRow)).ToArray();
            var presetCombo = Assert.Single(presetControls.OfType<ComboBox>());
            Assert.Same(fixture.TaskFilterPresets[0], presetCombo.SelectedItem);
            Assert.Same(fixture.TaskFilterPresets[0], fixture.SelectedTaskFilterPreset);
            var selectedPresenter = Assert.IsType<ContentPresenter>(
                presetCombo.Template.FindName("SelectedItemContent", presetCombo));
            var selectedDisplayText = FindVisualChildren<TextBlock>(selectedPresenter)
                .FirstOrDefault(block => block.IsVisible && !string.IsNullOrWhiteSpace(block.Text))?.Text
                ?? selectedPresenter.Content as string;
            Assert.Equal("默认", selectedDisplayText);
            Assert.NotEmpty(presetBounds);
            Assert.All(presetBounds, bounds =>
                AssertGeometryNear(bounds.Height, ExpectedControlHeight, GeometryTolerance,
                    $"{theme} {width}x{height}: preset control height={bounds.Height:0.###}"));
            Assert.True(presetBounds.Max(bounds => bounds.Top) - presetBounds.Min(bounds => bounds.Top) <= GeometryTolerance,
                $"{theme} {width}x{height}: preset row tops={string.Join(",", presetBounds.Select(x => x.Top.ToString("0.###")))}");

            var presetContentCenters = presetControls
                .Select(control => ContentCenterY(control, presetRow, $"{theme} {width}x{height} preset row"))
                .ToArray();
            Assert.True(presetContentCenters.Max() - presetContentCenters.Min() <= 1.5,
                $"{theme} {width}x{height}: preset text centers={string.Join(",", presetContentCenters.Select(x => x.ToString("0.###")))}");

            var baseSnapshot = Snapshot(mainRow, search, filters, presetControls, presetRow);
            var searchExpression = BindingOperations.GetBindingExpression(search, TextBox.TextProperty);
            Assert.NotNull(searchExpression);
            Validation.MarkInvalid(searchExpression!, new ValidationError(
                new ExceptionValidationRule(), searchExpression, "synthetic toolbar validation error", null));
            FlushLayout(window);
            Assert.True(Validation.GetHasError(search));
            var validationStroke = Assert.IsType<Border>(search.Template.FindName("ValidationStroke", search));
            Assert.Equal(new Thickness(2d), validationStroke.BorderThickness);
            Assert.Equal(1d, validationStroke.Opacity);
            Assert.False(validationStroke.IsHitTestVisible);
            Assert.Equal(((SolidColorBrush)view.FindResource("GscErrorBrush")).Color,
                Assert.IsType<SolidColorBrush>(validationStroke.BorderBrush).Color);
            AssertGeometryNear(validationStroke.ActualHeight, search.ActualHeight, GeometryTolerance, "validation stroke height");
            AssertGeometryNear(validationStroke.ActualWidth, search.ActualWidth, GeometryTolerance, "validation stroke width");
            AssertSnapshotWithin(baseSnapshot, Snapshot(mainRow, search, filters, presetControls, presetRow), GeometryTolerance, "validation error");
            Validation.ClearInvalid(searchExpression!);

            Assert.Same(search, Keyboard.Focus(search));
            FlushLayout(window);
            Assert.True(search.IsKeyboardFocusWithin);
            Assert.Equal(0d, validationStroke.Opacity);
            AssertSnapshotWithin(baseSnapshot, Snapshot(mainRow, search, filters, presetControls, presetRow), GeometryTolerance, "keyboard focus");

            refresh.IsEnabled = false;
            FlushLayout(window);
            Assert.False(refresh.IsEnabled);
            AssertSnapshotWithin(baseSnapshot, Snapshot(mainRow, search, filters, presetControls, presetRow), GeometryTolerance, "disabled refresh");
            refresh.IsEnabled = true;

            refresh.IsBusy = true;
            window.UpdateLayout();
            AssertSnapshotWithin(baseSnapshot, Snapshot(mainRow, search, filters, presetControls, presetRow), GeometryTolerance, "busy refresh");
            refresh.IsBusy = false;

            var mainDescription = string.Join("; ", mainRow.Select(control => Describe(control, filters)));
            var presetDescription = string.Join("; ", presetControls.Select(control => Describe(control, presetRow)));
            return $"theme={theme}; window={width:0}x{height:0} DIP; wpfDpi={VisualTreeHelper.GetDpi(view).DpiScaleX:0.##}x{VisualTreeHelper.GetDpi(view).DpiScaleY:0.##}; main=[{mainDescription}]; presets=[{presetDescription}]; error/focus/disabled/busy geometry stable";
        }
        finally
        {
            refresh.IsBusy = false;
            if (window.IsVisible)
                window.Close();
        }
    }

    private static string Snapshot(
        System.Collections.Generic.IEnumerable<Control> mainRow,
        TextBox search,
        FrameworkElement mainAncestor,
        Control[] presetControls,
        FrameworkElement presetAncestor)
        => string.Join("|", mainRow.Append(search).Select(control => Describe(control, mainAncestor))
            .Concat(presetControls.Select(control => Describe(control, presetAncestor))));

    private static string Describe(FrameworkElement element, FrameworkElement ancestor)
    {
        var bounds = GetBounds(element, ancestor);
        var centerY = ContentCenterY((Control)element, ancestor);
        var measurements = string.Join(",", new[] { bounds.Left, bounds.Top, bounds.Width, bounds.Height, centerY }
            .Select(value => value.ToString("0.##", CultureInfo.InvariantCulture)));
        return $"{element.GetType().Name}:{measurements}";
    }

    private static void AssertSnapshotWithin(string expected, string actual, double tolerance, string state)
    {
        var expectedControls = expected.Split('|');
        var actualControls = actual.Split('|');
        Assert.Equal(expectedControls.Length, actualControls.Length);
        for (var index = 0; index < expectedControls.Length; index++)
        {
            var expectedParts = expectedControls[index].Split(':');
            var actualParts = actualControls[index].Split(':');
            Assert.Equal(expectedParts[0], actualParts[0]);
            var expectedValues = expectedParts[1].Split(',').Select(ParseDip).ToArray();
            var actualValues = actualParts[1].Split(',').Select(ParseDip).ToArray();
            Assert.Equal(expectedValues.Length, actualValues.Length);
            for (var valueIndex = 0; valueIndex < expectedValues.Length; valueIndex++)
            {
                Assert.True(Math.Abs(expectedValues[valueIndex] - actualValues[valueIndex]) <= tolerance,
                    $"{state} changed {expectedParts[0]} geometry component {valueIndex}: " +
                    $"{expectedValues[valueIndex]:0.##} -> {actualValues[valueIndex]:0.##} DIP (limit {tolerance:0.##}).");
            }
        }
    }

    private static double ParseDip(string value) => double.Parse(value, CultureInfo.InvariantCulture);

    private static double CenterY(FrameworkElement element, FrameworkElement ancestor)
    {
        var bounds = GetBounds(element, ancestor);
        return bounds.Top + bounds.Height / 2;
    }

    private static double ContentCenterY(Control control, FrameworkElement ancestor, string diagnosticContext = "")
    {
        Rect localBounds;
        if (control is TextBox textBox)
        {
            localBounds = textBox.GetRectFromCharacterIndex(0);
            Assert.False(localBounds.IsEmpty, $"{control.GetType().Name} did not expose its first rendered character geometry.");
        }
        else if (control is ComboBox comboBox)
        {
            // WPF can defer a ComboBox template in an offscreen/isolated host.
            // Force the normal template and layout lifecycle before measuring its text.
            comboBox.ApplyTemplate();
            comboBox.UpdateLayout();
            var selectedText = FindVisualChildren<TextBlock>(comboBox).FirstOrDefault(block =>
                block.IsVisible
                && block.ActualWidth > 0
                && block.ActualHeight > 0
                && !string.IsNullOrWhiteSpace(comboBox.Text)
                && string.Equals(block.Text, comboBox.Text, StringComparison.Ordinal));
            if (selectedText is not null)
            {
                var selectedTextBounds = GetBounds(selectedText, ancestor);
                return selectedTextBounds.Top + selectedTextBounds.Height / 2;
            }

            var presenter = FindVisualChildren<ContentPresenter>(comboBox).FirstOrDefault(item =>
                item.IsVisible && item.ActualWidth > 0 && item.ActualHeight > 0);
            if (presenter is null)
            {
                var namedPresenter = comboBox.Template?.FindName("SelectedItemContent", comboBox) as ContentPresenter;
                var namedText = comboBox.Template?.FindName("DisplayMemberText", comboBox) as TextBlock;
                var candidates = string.Join(";", FindVisualChildren<FrameworkElement>(comboBox)
                    .Where(element => element is TextBlock || element is ContentPresenter)
                    .Select(element => $"{element.GetType().Name}[{element.Visibility},{element.ActualWidth:0.###}x{element.ActualHeight:0.###},text={(element is TextBlock block ? block.Text : "")}]"));
                throw new Xunit.Sdk.XunitException(
                    $"{diagnosticContext}: the production filter ComboBox did not apply its selected content. " +
                    $"Text='{comboBox.Text}', DisplayMemberPath='{comboBox.DisplayMemberPath}', SelectedIndex={comboBox.SelectedIndex}, " +
                    $"styleTarget={comboBox.Style?.TargetType.Name}, templateTarget={comboBox.Template?.TargetType.Name}, " +
                    $"loaded={comboBox.IsLoaded}, visualChildren={VisualTreeHelper.GetChildrenCount(comboBox)}, " +
                    $"namedPresenter={namedPresenter?.Visibility}/{namedPresenter?.ActualWidth:0.###}x{namedPresenter?.ActualHeight:0.###}, " +
                    $"namedText={namedText?.Visibility}/{namedText?.ActualWidth:0.###}x{namedText?.ActualHeight:0.###}/'{namedText?.Text}', " +
                    $"visuals={candidates}");
            }
            var presenterBounds = GetBounds(presenter!, ancestor);
            return presenterBounds.Top + presenterBounds.Height / 2;
        }
        else
        {
            var text = FindVisualChildren<TextBlock>(control).FirstOrDefault(block => !string.IsNullOrWhiteSpace(block.Text));
            if (text is not null)
            {
                var textBounds = GetBounds(text, ancestor);
                return textBounds.Top + textBounds.Height / 2;
            }

            var icon = FindVisualChildren<ThemeAwareIcon>(control).FirstOrDefault();
            if (icon is not null)
            {
                var iconBounds = GetBounds(icon, ancestor);
                return iconBounds.Top + iconBounds.Height / 2;
            }

            var presenter = FindVisualChildren<ContentPresenter>(control).FirstOrDefault();
            Assert.True(presenter is not null,
                $"{control.GetType().Name} had no rendered text, content presenter, or icon; " +
                $"content={(control is ContentControl contentControl ? Convert.ToString(contentControl.Content) : "<not-content-control>")}; " +
                $"visuals={string.Join(",", FindVisualChildren<DependencyObject>(control).Select(item => item.GetType().Name))}");
            var presenterBounds = GetBounds(presenter!, ancestor);
            return presenterBounds.Top + presenterBounds.Height / 2;
        }

        var transform = control.TransformToAncestor(ancestor);
        var bounds = transform.TransformBounds(localBounds);
        return bounds.Top + bounds.Height / 2;
    }

    private static Rect GetBounds(FrameworkElement element, FrameworkElement ancestor)
        => element.TransformToAncestor(ancestor).TransformBounds(
            new Rect(new Point(0, 0), new Size(element.ActualWidth, element.ActualHeight)));

    private static void AssertGeometryNear(double actual, double expected, double tolerance, string message)
        => Assert.True(Math.Abs(actual - expected) <= tolerance,
            $"{message}; expected {expected:0.###} ± {tolerance:0.###} DIP");

    private static T GetField<T>(TaskCenterView view, string name)
        where T : class
        => (T)(typeof(TaskCenterView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(view)
            ?? throw new InvalidOperationException($"Missing TaskCenterView field {name}."));

    private static T? FindVisualChild<T>(DependencyObject root)
        where T : DependencyObject
        => FindVisualChildren<T>(root).FirstOrDefault();

    private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
                yield return match;
            foreach (var nested in FindVisualChildren<T>(child))
                yield return nested;
        }
    }

    private static void FlushLayout(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        window.UpdateLayout();
    }

    private static ResourceDictionary LoadProductionResources()
        => Assert.IsType<ResourceDictionary>(XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""><ResourceDictionary.MergedDictionaries>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/Redesign.xaml""/>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/AcrylicProductionResources.xaml""/>
</ResourceDictionary.MergedDictionaries></ResourceDictionary>"));

    private sealed class TaskToolbarFixture : INotifyPropertyChanged
    {
        private TaskFilterPreset? selectedTaskFilterPreset;

        public string TaskSearchText { get; set; } = "搜索任务";
        public string TaskStatusFilter { get; set; } = "全部";
        public string TaskTypeFilter { get; set; } = "全部";
        public string TaskHistoryScope { get; set; } = "全部时间";
        public string TaskHistoryRange { get; set; } = "全部时间";
        public string TaskFilterPresetNameDraft { get; set; } = "我的预设";
        public TaskFilterPreset? SelectedTaskFilterPreset
        {
            get => selectedTaskFilterPreset;
            set
            {
                if (ReferenceEquals(selectedTaskFilterPreset, value)) return;
                selectedTaskFilterPreset = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedTaskFilterPreset)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        public ObservableCollection<string> TaskStatusFilterOptions { get; } = new() { "全部", "失败" };
        public ObservableCollection<string> TaskTypeFilterOptions { get; } = new() { "全部", "媒体同步" };
        public ObservableCollection<string> TaskHistoryScopeOptions { get; } = new() { "全部时间", "最近" };
        public ObservableCollection<string> TaskHistoryRangeOptions { get; } = new() { "全部时间", "30 天" };
        public ObservableCollection<TaskFilterPreset> TaskFilterPresets { get; } = new()
        {
            new TaskFilterPreset { Name = "默认" },
            new TaskFilterPreset { Name = "失败任务" }
        };
    }

    private sealed class TaskFilterPreset
    {
        public string Name { get; set; } = string.Empty;
    }
}
