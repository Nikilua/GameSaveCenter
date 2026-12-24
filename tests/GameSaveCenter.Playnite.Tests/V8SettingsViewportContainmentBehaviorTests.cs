using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V8SettingsViewportContainmentBehaviorTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    public V8SettingsViewportContainmentBehaviorTests(ReportedWorkspaceLayoutWpfFixture fixture)
        => this.fixture = fixture;

    [Fact]
    public async Task ActualPathAndNumericEditorsStayInsideTheFormAcrossClientResizes()
    {
        var mounted = fixture.Dispatcher.InvokeAsync(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            fixture.RegisterApplicationForShutdown(app);
            if (!app.Resources.Contains("BaseTextBlockStyle"))
                app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));

            var temp = Path.Combine(Path.GetTempPath(), "gsc-settings-v8-viewport-" + Guid.NewGuid().ToString("N"));
            Window? window = null;
            try
            {
                var nested = Path.Combine(temp, "fixture-for-long-editable-path-values", "same-real-field-when-the-window-is-resized");
                Directory.CreateDirectory(nested);
                var worker = Path.Combine(nested, "GameSaveCenter.Worker.exe");
                File.WriteAllBytes(worker, new byte[] { 0 });
                var settings = new GameSaveCenterSettings
                {
                    WorkerExecutable = worker,
                    LudusaviBackupDirectory = nested,
                    MediaArchiveDirectory = nested,
                    DefaultBackupIntervalMinutes = 20,
                    EnableUiAnimations = false
                };
                var view = new GameSaveCenterSettingsView { DataContext = settings };
                var host = new Grid { Width = 1040, Height = 529 };
                host.Children.Add(view);
                window = new Window
                {
                    Content = host, SizeToContent = SizeToContent.WidthAndHeight,
                    ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01
                };
                window.Show();
                Pump(window);
                var chooser = Assert.IsType<ListBox>(view.FindName("SettingsSectionTabs"));
                var scroll = Assert.IsType<ScrollViewer>(view.FindName("SettingsScroller"));
                Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
                var workerEditor = Assert.IsType<TextBox>(view.FindName("WorkerExecutableTextBox"));
                var backupEditor = Assert.IsType<TextBox>(view.FindName("LudusaviBackupDirectoryTextBox"));
                var numericEditor = Assert.IsType<TextBox>(view.FindName("DefaultBackupIntervalMinutesTextBox"));
                var searchEditor = Assert.IsType<TextBox>(view.FindName("SettingsSearchTextBox"));
                var searchField = Assert.IsAssignableFrom<Grid>(view.FindName("SettingsSearchField"));
                var header = Assert.IsType<Grid>(view.FindName("SettingsHeaderGrid"));
                var reset = Assert.IsAssignableFrom<FrameworkElement>(view.FindName("SettingsResetDefaultsToggleButton"));
                // Mount wide before shrinking so previously sized path children
                // cannot hide the retained-width bug behind a fresh compact arrange.
                foreach (var width in new[] { 1040d, 698d, 390d, 698d })
                {
                    host.Width = width;
                    chooser.SelectedIndex = 0;
                    Pump(window);
                    Assert.InRange(host.ActualWidth, width - .5, width + .5);
                    Assert.InRange(host.ActualHeight, 528.5, 529.5);
                    AssertContained(searchEditor, searchField, width);
                    Assert.True(Bounds(searchEditor, header).Right <= Bounds(reset, header).Left + 1,
                        $"Search escaped its real header slot at {width:0} DIP.");
                    var pathStack = Assert.IsType<StackPanel>(workerEditor.Parent);
                    var pathHost = Assert.IsType<Grid>(pathStack.Parent);
                    Assert.Equal(width == 390d ? Orientation.Vertical : Orientation.Horizontal, pathStack.Orientation);
                    Assert.Same(workerEditor, view.FindName("WorkerExecutableTextBox"));
                    Assert.Same(backupEditor, view.FindName("LudusaviBackupDirectoryTextBox"));
                    Assert.Equal(worker, workerEditor.Text);
                    Assert.Equal(nested, backupEditor.Text);
                    var viewport = FormViewport(scroll);
                    AssertContained(workerEditor, pathHost, width);
                    AssertContained(workerEditor, viewport, width);
                    AssertContained(backupEditor, viewport, width);

                    chooser.SelectedIndex = 3;
                    Pump(window);
                    Assert.Same(numericEditor, view.FindName("DefaultBackupIntervalMinutesTextBox"));
                    Assert.Equal("20", numericEditor.Text);
                    AssertContained(numericEditor, FormViewport(scroll), width);
                }
            }
            finally
            {
                window?.Close();
                try { Directory.Delete(temp, true); } catch { }
            }
        });
        var completed = await Task.WhenAny(mounted.Task, Task.Delay(TimeSpan.FromSeconds(45)));
        Assert.Same(mounted.Task, completed);
        await mounted.Task;
    }

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(window.UpdateLayout));
        window.UpdateLayout();
    }

    private static ScrollContentPresenter FormViewport(ScrollViewer scroll)
        => Assert.IsType<ScrollContentPresenter>(scroll.Template.FindName("PART_ScrollContentPresenter", scroll));

    private static void AssertContained(TextBox editor, FrameworkElement container, double hostWidth)
    {
        Assert.True(editor.IsLoaded && editor.IsVisible && editor.ActualWidth > 0 && container.ActualWidth > 0);
        var bounds = Bounds(editor, container);
        Assert.True(bounds.Left >= -1 && bounds.Right <= container.ActualWidth + 1,
            $"{editor.Name} escaped the actual {container.GetType().Name} at {hostWidth:0} DIP: {bounds}; viewport width {container.ActualWidth:0.##}.");
    }

    private static Rect Bounds(FrameworkElement child, Visual container)
        => child.TransformToAncestor(container).TransformBounds(new Rect(child.RenderSize));
}
