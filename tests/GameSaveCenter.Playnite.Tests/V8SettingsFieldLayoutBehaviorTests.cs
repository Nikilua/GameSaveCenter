using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V8SettingsFieldLayoutBehaviorTests
{
    [Fact]
    public void ActualFormReflowsTheSameFieldAndKeepsValidationNextToItsEditor()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var temp = Path.Combine(Path.GetTempPath(), "gsc-settings-v8-layout-" + Guid.NewGuid().ToString("N"));
            Window? window = null;
            try
            {
                var app = Application.Current ?? new Application();
                app.Resources["BaseTextBlockStyle"] = new Style(typeof(TextBlock));
                Directory.CreateDirectory(temp);
                var worker = Path.Combine(temp, "GameSaveCenter.Worker.exe");
                File.WriteAllBytes(worker, new byte[] { 0 });
                var settings = new GameSaveCenterSettings
                {
                    WorkerExecutable = worker,
                    LudusaviBackupDirectory = temp,
                    MediaArchiveDirectory = temp,
                    EnableUiAnimations = false
                };
                var view = new GameSaveCenterSettingsView { DataContext = settings };
                var host = new Grid { Width = 698, Height = 529, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                host.Children.Add(view);
                window = new Window
                {
                    Content = host, Width = 760, Height = 610, ShowActivated = false,
                    ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01
                };
                window.Show();
                Pump(window);
                var toolbarHelp = (Expander)view.FindName("SettingsGeneralDetailsExpander")!;
                Assert.False(toolbarHelp.IsExpanded);
                var workerField = (TextBox)view.FindName("WorkerExecutableTextBox")!;
                var row = Assert.IsType<StackPanel>(workerField.Parent);
                Assert.Equal(Orientation.Horizontal, row.Orientation);
                var caption = Assert.IsType<TextBlock>(row.Children[0]);
                var scroller = (ScrollViewer)view.FindName("SettingsScroller")!;
                var viewport = Descendant<ScrollContentPresenter>(scroller);
                var initialBounds = Bounds(workerField, viewport);
                Assert.True(initialBounds.Top >= -1 && initialBounds.Bottom <= viewport.ActualHeight + 1,
                    $"Worker editor was not fully visible at 698×529: bounds={initialBounds}; viewport={viewport.ActualHeight:0.##}; row={row.ActualWidth:0.##}.");
                Assert.True(Bounds(workerField, row).Left > Bounds(caption, row).Left + 100);
                Assert.Equal(worker, workerField.Text);

                host.Width = 390;
                Pump(window);
                Assert.Same(workerField, view.FindName("WorkerExecutableTextBox"));
                Assert.Equal(Orientation.Vertical, row.Orientation);
                var smallCaption = Bounds(caption, row);
                var smallEditor = Bounds(workerField, row);
                Assert.InRange(Math.Abs(smallEditor.Left - smallCaption.Left), 0, 1);
                Assert.True(smallEditor.Top >= smallCaption.Bottom - 1, $"Stacked editor overlaps its caption: {smallCaption}, {smallEditor}.");
                Assert.Equal(worker, workerField.Text);

                var tabs = (ListBox)view.FindName("SettingsSectionTabs")!;
                Assert.Equal(5, tabs.Items.Count);
                tabs.SelectedIndex = 3;
                Pump(window);
                var interval = (TextBox)view.FindName("DefaultBackupIntervalMinutesTextBox")!;
                var intervalEditor = Assert.IsType<StackPanel>(interval.Parent);
                var inline = Assert.IsType<TextBlock>(intervalEditor.Children[1]);
                var original = settings.DefaultBackupIntervalMinutes;
                interval.SetCurrentValue(TextBox.TextProperty, "0");
                interval.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Pump(window);
                Assert.True(Validation.GetHasError(interval));
                Assert.Equal(original, settings.DefaultBackupIntervalMinutes);
                Assert.Equal(Visibility.Visible, inline.Visibility);
                Assert.Contains("1440", inline.Text);

                interval.SetCurrentValue(TextBox.TextProperty, "47");
                interval.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Pump(window);
                Assert.False(Validation.GetHasError(interval));
                Assert.Equal(Visibility.Collapsed, inline.Visibility);
                Assert.Equal(47, settings.DefaultBackupIntervalMinutes);

                // Search from a genuinely scrolled active form, reveal all five
                // real categories, then use the production clear handler.
                scroller.ScrollToVerticalOffset(180);
                Pump(window);
                var priorOffset = scroller.VerticalOffset;
                Assert.True(priorOffset > 100);
                var search = (TextBox)view.FindName("SettingsSearchTextBox")!;
                var summary = (TextBlock)view.FindName("SettingsSearchSummary")!;
                var terms = new[] { "Ludusavi", "Zstandard", "紧凑", "跨午夜", "导出" };
                for (var index = 0; index < terms.Length; index++)
                {
                    search.SetCurrentValue(TextBox.TextProperty, terms[index]);
                    Pump(window);
                    Assert.Equal(index, tabs.SelectedIndex);
                    Assert.Contains("找到", summary.Text);
                    Assert.InRange(scroller.VerticalOffset, 0, 1);
                }
                search.SetCurrentValue(TextBox.TextProperty, "gsc-settings-v8-does-not-exist");
                Pump(window);
                Assert.Contains("没有找到", summary.Text);
                var clear = (Button)view.FindName("SettingsSearchClearButton")!;
                clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(window);
                Assert.Empty(search.Text);
                Assert.Equal(3, tabs.SelectedIndex);
                Assert.Equal(Visibility.Collapsed, summary.Visibility);
                Assert.InRange(Math.Abs(scroller.VerticalOffset - priorOffset), 0, 1);
                Assert.Equal(47, settings.DefaultBackupIntervalMinutes);
            }
            catch (Exception ex) { error = ex; }
            finally
            {
                window?.Close();
                try { Directory.Delete(temp, true); } catch { }
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
        window.UpdateLayout();
    }

    private static Rect Bounds(FrameworkElement child, Visual ancestor)
        => child.TransformToAncestor(ancestor).TransformBounds(new Rect(child.RenderSize));

    private static T Descendant<T>(DependencyObject root) where T : DependencyObject
    {
        T? Visit(DependencyObject current)
        {
            if (current is T match) return match;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
                if (Visit(VisualTreeHelper.GetChild(current, index)) is { } child) return child;
            return null;
        }

        return Visit(root) ?? throw new InvalidOperationException($"Missing {typeof(T).Name}.");
    }
}
