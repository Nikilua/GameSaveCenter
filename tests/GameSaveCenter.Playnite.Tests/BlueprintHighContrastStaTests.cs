using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

internal sealed class BlueprintHighContrastTheoryAttribute : TheoryAttribute
{
    public BlueprintHighContrastTheoryAttribute()
    {
        var mode = Environment.GetEnvironmentVariable("GSC_RUN_HIGH_CONTRAST_WPF");
        if (mode != "1" && mode != "system")
            Skip = "Opt-in synthetic STA evidence; use the corresponding isolated Windows workflow job.";
    }
}

// Deliberately isolated: a production view in a standalone WPF Window, not Playnite
// or a desktop capture. The system mode only observes the runner setting; these
// tests never change it, start Worker, invoke a command, or send a keystroke.
[Collection("R23ProductionResourcesWpf")]
public sealed class BlueprintHighContrastStaTests
{
    [BlueprintHighContrastTheory]
    [InlineData("history")]
    [InlineData("media-inbox")]
    [InlineData("tasks")]
    public void ProductionPageKeepsTextContrastAndKeyboardFocusUnderHighContrast(string name)
    {
        var useWindowsSystemTheme = Environment.GetEnvironmentVariable("GSC_RUN_HIGH_CONTRAST_WPF") == "system";
        RunSta(() =>
        {
            var actualSystemHighContrast = SystemParameters.HighContrast;
            if (useWindowsSystemTheme)
                Assert.True(actualSystemHighContrast, "Windows must report active system high contrast in the WPF test process; an override is not evidence.");

            var fixture = CreatePage(name);
            var view = fixture.Page;
            view.DataContext = new LocalContext();
            var grid = Find<DataGrid>(view, fixture.Grid);
            var button = Find<ButtonBase>(view, fixture.Button);
            var field = Find<Control>(view, fixture.Field);
            var tabs = fixture.Tabs == null ? null : Find<TabControl>(view, fixture.Tabs);

            // Explicit test-only rows; never start Playnite/Worker or bind executable commands.
            BindingOperations.ClearBinding(grid, ItemsControl.ItemsSourceProperty);
            BindingOperations.ClearBinding(grid, Selector.SelectedItemProperty);
            grid.ItemsSource = fixture.Rows;
            var palette = useWindowsSystemTheme
                ? AdaptiveThemePaletteFactory.Create(view, glassEnabled: true, strengthPercent: 78)
                : AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(
                    view, glassEnabled: true, strengthPercent: 78,
                    themeMode: GameSaveCenterThemeMode.Dark, highContrastOverride: true);
            Assert.True(palette.IsHighContrast);
            Assert.False(palette.GlassEnabled);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);
            AdaptiveThemePaletteFactory.SetHighContrastActive(view, palette.IsHighContrast);
            Assert.True(AdaptiveThemePaletteFactory.GetHighContrastActive(view));
            Assert.Equal(TimeSpan.Zero, Assert.IsType<Duration>(view.Resources["GscMotionNormal"]).TimeSpan);
            Assert.Null(view.Resources["GscSurfaceEffect"]);
            Assert.Equal(actualSystemHighContrast, SystemParameters.HighContrast);

            // The borderless OS window still lost 14 DIP to the hosted desktop.
            // Use the same explicit client layout host as the production workspace
            // geometry tests so on-load responsive transitions use the intended size.
            var layoutHost = new Grid { Width = 980, Height = 640, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            layoutHost.Children.Add(view);
            var window = new Window
            {
                Content = layoutHost,
                Background = SystemColors.WindowBrush,
                Width = 980,
                Height = 640,
                Left = 0,
                Top = 0,
                ShowInTaskbar = false,
                ShowActivated = true,
                WindowStyle = WindowStyle.None,
                Opacity = 0.01
            };
            AutomationProperties.SetName(window, "GameSaveCenter high-contrast workspace test");
            try
            {
                fixture.Layout(layoutHost.Width, layoutHost.Height);
                window.Show();
                window.Activate();
                Pump(window);
                // Both tabbed views bind a real workspace index; settle the BAML
                // content presenter after the item's visuals are actually attached.
                if (tabs != null)
                {
                    tabs.SetCurrentValue(Selector.SelectedIndexProperty, 0);
                    Pump(window);
                    Assert.Equal(0, tabs.SelectedIndex);
                }
                fixture.Layout(view.ActualWidth, view.ActualHeight);
                Pump(window);

                if (!IsUsableTabStop(field) || !IsUsableTabStop(button))
                    Capture(view, name, "preflight-failed");
                Assert.True(IsUsableTabStop(button), Describe(button));
                Assert.True(IsUsableTabStop(field), Describe(field));
                Assert.NotNull(PresentationSource.FromVisual(field));
                Assert.Same(field, Keyboard.Focus(field));
                Pump(window);
                Assert.NotNull(button.FocusVisualStyle);
                Assert.NotNull(field.FocusVisualStyle);
                var peer = UIElementAutomationPeer.CreatePeerForElement(button);
                Assert.NotNull(peer);
                Assert.Equal(fixture.AccessibleName, peer!.GetName());

                var text = Solid(field.Foreground, "field foreground");
                var fill = Solid(field.Background, "field background");
                var textContrast = Ratio(text, Composite(fill, SystemColors.WindowColor));
                Assert.True(textContrast >= 4.5, $"{name}: actual input text contrast was {textContrast:0.00}:1");

                Assert.Same(button, Keyboard.Focus(button));
                Pump(window);
                Assert.True(button.IsKeyboardFocused);
                Capture(view, name, "button-focused");
                var inboxContrastBefore = name == "media-inbox" ? MeasureInboxLabels(view) : ((double Heading, double Target)?)null;

                grid.SelectedItem = fixture.Rows[0];
                grid.ScrollIntoView(fixture.Rows[0]);
                Pump(window);
                var row = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(fixture.Rows[0]));
                var cell = Children<DataGridCell>(row).First(c => c.IsVisible && c.ActualWidth > 0);
                Assert.Same(cell, Keyboard.Focus(cell));
                Pump(window);
                Assert.True(row.IsSelected && row.IsKeyboardFocusWithin);
                var chrome = Assert.IsType<Border>(row.Template.FindName("RowChrome", row));
                Assert.Equal(new Thickness(2), chrome.BorderThickness);
                var focus = Solid(chrome.BorderBrush, "actual focused-row border");
                Assert.Equal(Solid((Brush)view.Resources["GscAccentBrush"], "resolved production accent"), focus);
                var focusContrast = Ratio(focus, SystemColors.WindowColor);
                Assert.True(focusContrast >= 3, $"{name}: focused row accent/background was {focusContrast:0.00}:1");
                Capture(view, name, "selection-focused");
                string? additionalEvidence = null;
                if (name == "history")
                {
                    var timestamp = Children<TextBlock>(grid.Columns[0].GetCellContent(row)!).Single(text => text.Name == "VersionClock");
                    var selectedText = Solid(timestamp.Foreground, "selected history timestamp");
                    Assert.Equal(Solid((Brush)view.Resources["GscSelectionTextBrush"], "selection text"), selectedText);
                    var background = Assert.IsType<Border>(row.Template.FindName("RowBackground", row));
                    var contrast = Ratio(selectedText, Solid(background.Background, "selected history row"));
                    additionalEvidence = FormattableString.Invariant($"selectedTimeContrast={contrast:0.00}");
                    grid.SelectedItem = fixture.Rows[1];
                    Pump(window);
                    Assert.False(row.IsSelected);
                    Assert.Equal(Solid((Brush)view.Resources["GscPrimaryTextBrush"], "normal text"),
                        Solid(timestamp.Foreground, "unselected history timestamp"));
                    grid.SelectedItem = fixture.Rows[0];
                    Assert.Same(cell, Keyboard.Focus(cell));
                    Pump(window);
                    Assert.Equal(selectedText, Solid(timestamp.Foreground, "reselected history timestamp"));
                }
                if (inboxContrastBefore is { } before)
                {
                    var item = Assert.IsType<MediaItemDto>(row.Item);
                    var file = Children<TextBlock>(row).Single(t => t.Text == item.FileName);
                    Assert.Equal(item.OriginalPath, file.ToolTip);
                    Assert.Equal(Solid((Brush)view.Resources["GscSelectionTextBrush"], "selection text"),
                        Solid(file.Foreground, "selected inbox filename"));
                    var other = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(fixture.Rows[1]));
                    Assert.False(other.IsSelected);
                    var otherFile = Children<TextBlock>(other).Single(t => t.Text == ((MediaItemDto)other.Item).FileName);
                    Assert.Equal(Solid((Brush)view.Resources["GscSecondaryTextBrush"], "path text"),
                        Solid(otherFile.Foreground, "unselected inbox filename"));
                    var selected = MeasureInboxLabels(view);
                    var heading = Math.Min(before.Heading, selected.Heading);
                    var target = Math.Min(before.Target, selected.Target);
                    Assert.True(heading >= 4.5, $"Actual media batch heading contrast was {heading:0.00}:1");
                    Assert.True(target >= 4.5, $"Actual media classification target contrast was {target:0.00}:1");
                    additionalEvidence = FormattableString.Invariant($"batchHeadingContrastMin={heading:0.00}; classificationTargetContrastMin={target:0.00}");
                }
                if (name == "tasks")
                {
                    var failureBadge = Children<Border>(row).Single(item => item.Name == "TaskStatusPill");
                    var label = Assert.IsType<TextBlock>(failureBadge.Child);
                    Assert.Contains("失败", label.Text);
                    var viewport = Children<ScrollContentPresenter>(grid)
                        .First(p => p.Name == "PART_ScrollContentPresenter");
                    var badgeLeft = failureBadge.TranslatePoint(new Point(), viewport).X;
                    Assert.InRange(badgeLeft, 0, viewport.ActualWidth - failureBadge.ActualWidth);
                    Assert.True(label.ActualWidth > 0 && label.ActualWidth >= label.DesiredSize.Width);
                    var badgeContrast = Ratio(Solid(label.Foreground, "failure badge text"), Solid(failureBadge.Background, "failure badge fill"));
                    Assert.True(badgeContrast >= 4.5, $"Actual task failure status contrast was {badgeContrast:0.00}:1");
                    additionalEvidence = FormattableString.Invariant($"taskFailureBadgeContrast={badgeContrast:0.00}");
                }

                // Test keyboard reachability of the production control when disabled,
                // without invoking a destructive command or emulating physical key input.
                button.IsEnabled = false;
                Assert.False(peer.IsEnabled());
                Assert.NotSame(button, Keyboard.Focus(button));
                Pump(window);
                Assert.True(row.IsKeyboardFocusWithin);
                Assert.Same(fixture.Rows[0], grid.SelectedItem);
                if (name == "history")
                {
                    grid.ItemsSource = Array.Empty<object>();
                    view.DataContext = new LocalContext { SaveHistoryHasNoRecords = true };
                    Pump(window);
                    var empty = Find<Border>(view, "SaveHistoryEmptyStateSurface");
                    Assert.True(empty.IsVisible && empty.ActualHeight > 0);
                    var headerBottom = Children<DataGridColumnHeader>(grid)
                        .Where(h => h.IsVisible && h.ActualHeight > 0)
                        .Max(h => h.TranslatePoint(new Point(0, h.ActualHeight), view).Y);
                    var gap = empty.TranslatePoint(new Point(), view).Y - headerBottom;
                    Assert.True(gap >= 0, $"Empty history overlaps headers by {-gap:0.##} DIP");
                    additionalEvidence += Environment.NewLine + FormattableString.Invariant($"emptyHeaderGapDip={gap:0.##}");
                    Capture(view, name, "empty");
                }
                Assert.Equal(actualSystemHighContrast, SystemParameters.HighContrast);
                Record(view, name, fixture.AccessibleName, textContrast, focusContrast, actualSystemHighContrast, useWindowsSystemTheme, additionalEvidence);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static (UserControl Page, Action<double, double> Layout, string? Tabs, string Grid,
        string Field, string Button, string AccessibleName, object[] Rows) CreatePage(string name)
    {
        var time = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
        switch (name)
        {
            case "history":
                var save = new SaveCenterView();
                return (save, save.ApplyResponsiveLayout, "SaveWorkspaceTabs", "SaveHistoryGrid",
                    "SaveHistorySearchTextBox", "BackupCalendarToggleButton", "按日历查看存档历史",
                    Enumerable.Range(1, 3).Select(i => (object)new BackupVersionDto
                    {
                        BackupId = $"controlled-backup-{i}", SourceDevice = "WPF 夹具", Comment = $"版本 {i}",
                        CreatedUtc = time.AddHours(-i), FileCount = i, TotalBytes = i * 1024
                    }).ToArray());
            case "media-inbox":
                var media = new MediaCenterView();
                return (media, media.ApplyResponsiveLayout, "MediaTabControl", "MediaInboxGrid",
                    "MediaInboxModeCombo", "MediaInboxAssignSelectedButton", "归类所选媒体",
                    Enumerable.Range(1, 3).Select(i => (object)new MediaItemDto
                    {
                        MediaId = $"controlled-media-{i}", OriginalPath = $"synthetic-{i}.png",
                        Kind = MediaKind.Screenshot, Source = MediaSourceKind.WindowsScreenshot,
                        ClassificationState = "Inbox", ClassificationReason = "未匹配", CapturedUtc = time.AddHours(-i)
                    }).ToArray());
            case "tasks":
                var tasks = new TaskCenterView();
                return (tasks, tasks.ApplyResponsiveLayout, null, "TaskGrid",
                    "TaskSearchTextBox", "TaskClearFiltersButton", "清除任务筛选",
                    Enumerable.Range(1, 3).Select(i => (object)new TaskStatusDto
                    {
                        TaskId = $"controlled-task-{i}", TaskType = "Backup", GameName = "合成游戏",
                        State = TaskState.Failed, CreatedUtc = time.AddHours(-i), ErrorMessage = "受控错误状态"
                    }).ToArray());
            default:
                throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    private sealed class LocalContext
    {
        public int SaveTabIndex { get; set; }
        public bool SaveHistoryHasNoRecords { get; set; }
        public int MediaTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new GameStatusDto
        {
            PlayniteId = "controlled-hc-game", Name = "合成游戏"
        };
        public bool TaskHasActiveFilters => true;
        public string TaskSearchText { get; set; } = "合成游戏";
        public string BackupHistorySearchText { get; set; } = string.Empty;
        public string[] MediaInboxModeOptions { get; } = new[] { "待归类", "已忽略" };
        public string MediaInboxMode { get; set; } = "待归类";
    }

    private static bool IsUsableTabStop(Control control)
        => control.IsVisible && control.IsEnabled && control.IsTabStop;

    private static string Describe(Control control)
    {
        string Source(DependencyProperty property) => DependencyPropertyHelper.GetValueSource(control, property).BaseValueSource.ToString();
        return $"{control.Name}: localVisibility={control.Visibility}, visible={control.IsVisible}, enabled={control.IsEnabled}, "
            + $"tabStop={control.IsTabStop}, focusable={control.Focusable}, live={PresentationSource.FromVisual(control) != null}, "
            + $"enabledSource={Source(UIElement.IsEnabledProperty)}, tabSource={Source(Control.IsTabStopProperty)}";
    }

    private static T Find<T>(FrameworkElement view, string name) where T : FrameworkElement
        => Assert.IsAssignableFrom<T>(view.FindName(name));

    private static System.Collections.Generic.IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T result) yield return result;
            foreach (var nested in Children<T>(child)) yield return nested;
        }
    }

    private static (double Heading, double Target) MeasureInboxLabels(FrameworkElement view)
    {
        var tableSurface = Find<Border>(view, "MediaInboxTableFrame");
        var heading = Children<TextBlock>(tableSurface).Single(text => text.IsVisible && text.Text == "批量处理");
        var targetSurface = Find<Border>(view, "MediaInboxGlobalTargetSummary");
        var target = Children<TextBlock>(targetSurface).Single(text =>
            text.IsVisible && AutomationProperties.GetName(text) == "当前全局目标游戏");
        Assert.Equal(((LocalContext)view.DataContext).SelectedGame.Name, target.Text);
        Assert.True(heading.ActualWidth > 0 && target.ActualWidth > 0);

        double Measure(TextBlock text, Border surface, string role)
        {
            // High contrast disables textured surfaces. A reading-card gradient
            // may still exist as a Brush with two equal, opaque system-color stops.
            Color fill;
            if (surface.Background is GradientBrush gradient)
            {
                Assert.Equal(1d, gradient.Opacity);
                fill = Assert.Single(gradient.GradientStops.Select(stop => Composite(stop.Color, SystemColors.WindowColor)).Distinct());
            }
            else
            {
                fill = Composite(Solid(surface.Background, role + " fill"), SystemColors.WindowColor);
            }
            return Ratio(Solid(text.Foreground, role), fill);
        }

        return (Measure(heading, tableSurface, "batch heading"), Measure(target, targetSurface, "classification target"));
    }

    private static Color Solid(Brush brush, string role)
    {
        Assert.True(brush is SolidColorBrush, $"{role} did not resolve to a solid brush under high contrast");
        var solid = (SolidColorBrush)brush;
        var color = solid.Color;
        color.A = (byte)Math.Round(color.A * solid.Opacity);
        return color;
    }

    private static Color Composite(Color foreground, Color background)
    {
        var alpha = foreground.A / 255.0;
        byte Byte(byte a, byte b) => (byte)Math.Round(a * alpha + b * (1 - alpha));
        return Color.FromRgb(Byte(foreground.R, background.R), Byte(foreground.G, background.G), Byte(foreground.B, background.B));
    }

    private static double Ratio(Color foreground, Color background)
    {
        double Linear(byte value)
        {
            var s = value / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        double Luminance(Color color) => 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        var a = Luminance(Composite(foreground, background));
        var b = Luminance(background);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static string? EvidenceRoot()
    {
        var path = Environment.GetEnvironmentVariable("GSC_HIGH_CONTRAST_WPF_EVIDENCE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(path)) return null;
        Assert.True(Path.IsPathRooted(path), "Use an absolute, isolated evidence directory.");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Capture(FrameworkElement view, string name, string state)
    {
        var directory = EvidenceRoot();
        if (directory == null) return;
        var image = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth), (int)Math.Ceiling(view.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        var frame = new DrawingVisual();
        using (var context = frame.RenderOpen())
        {
            var rect = new Rect(view.RenderSize);
            context.DrawRectangle(SystemColors.WindowBrush, null, rect);
            context.DrawRectangle(new VisualBrush(view) { Stretch = Stretch.None }, null, rect);
        }
        image.Render(frame);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(directory, name + "-" + state + ".png"));
        png.Save(stream);
    }

    private static void Record(FrameworkElement view, string name, string button, double text, double focus, bool system, bool useWindowsSystemTheme, string? additionalEvidence)
    {
        var directory = EvidenceRoot();
        if (directory == null) return;
        var dpi = VisualTreeHelper.GetDpi(view);
        var commit = Environment.GetEnvironmentVariable("GSC_BUILD_COMMIT") ?? "unspecified";
        File.WriteAllText(Path.Combine(directory, name + "-evidence.txt"), string.Join(Environment.NewLine,
            useWindowsSystemTheme
                ? "source=SystemHighContrastWpfWindow-ProductionWorkspace-SyntheticRows"
                : "source=ControlledWpfWindow-ProductionWorkspace-SyntheticRows",
            "commit=" + commit,
            "overrideHighContrast=" + (useWindowsSystemTheme ? "false" : "true"),
            "systemHighContrast=" + system,
            FormattableString.Invariant($"systemWindow={SystemColors.WindowColor}; systemWindowText={SystemColors.WindowTextColor}; systemHighlight={SystemColors.HighlightColor}; systemHighlightText={SystemColors.HighlightTextColor}"),
            "physicalInput=false; actual Playnite=false; png=96-DPI visual-tree rendering",
            FormattableString.Invariant($"viewportDip={view.ActualWidth:0.##}x{view.ActualHeight:0.##}; actualWpfScale={dpi.DpiScaleX:0.###}x{dpi.DpiScaleY:0.###}"),
            FormattableString.Invariant($"fieldContrast={text:0.00}; focusBorderAgainstWindow={focus:0.00}"),
            "buttonUiaName=" + button, "focused=row/button; disabledButtonRejectedFocus=true")
            + (additionalEvidence == null ? string.Empty : Environment.NewLine + additionalEvidence));
    }

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
        window.UpdateLayout();
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(45)), "The controlled WPF probe did not shut down.");
        failure?.Throw();
    }
}
