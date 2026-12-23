using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V8SettingsInlineValidationReplacementBehaviorTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    public V8SettingsInlineValidationReplacementBehaviorTests(ReportedWorkspaceLayoutWpfFixture fixture)
        => this.fixture = fixture;

    [Fact]
    public async Task ActualInlineMessageTracksTwoDistinctInvalidValuesThenClearsOnCommit()
    {
        var mounted = fixture.Dispatcher.InvokeAsync(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            fixture.RegisterApplicationForShutdown(app);
            if (!app.Resources.Contains("BaseTextBlockStyle"))
                app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));

            var temp = Path.Combine(Path.GetTempPath(), "gsc-settings-v8-validation-" + Guid.NewGuid().ToString("N"));
            Window? window = null;
            try
            {
                Directory.CreateDirectory(temp);
                var worker = Path.Combine(temp, "GameSaveCenter.Worker.exe");
                File.WriteAllBytes(worker, new byte[] { 0 });
                var settings = new GameSaveCenterSettings
                {
                    WorkerExecutable = worker,
                    LudusaviBackupDirectory = temp,
                    MediaArchiveDirectory = temp,
                    DefaultBackupIntervalMinutes = 20,
                    EnableUiAnimations = false
                };
                var view = new GameSaveCenterSettingsView { DataContext = settings };
                var host = new Grid { Width = 698, Height = 529 };
                host.Children.Add(view);
                window = new Window
                {
                    Content = host, SizeToContent = SizeToContent.WidthAndHeight,
                    ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01
                };
                window.Show();
                Pump(window);
                var tabs = Assert.IsType<ListBox>(view.FindName("SettingsSectionTabs"));
                tabs.SelectedIndex = 3;
                Pump(window);
                var editor = Assert.IsType<TextBox>(view.FindName("DefaultBackupIntervalMinutesTextBox"));
                Assert.True(editor.IsLoaded && editor.IsVisible);
                var wrapper = Assert.IsType<StackPanel>(editor.Parent);
                var inline = Assert.IsType<TextBlock>(wrapper.Children[1]);
                var summaryDetails = Assert.IsType<TextBlock>(view.FindName("SettingsValidationDetailsText"));
                var binding = editor.GetBindingExpression(TextBox.TextProperty);
                Assert.NotNull(binding);
                Assert.False(Validation.GetHasError(editor));
                Assert.Equal(Visibility.Collapsed, inline.Visibility);

                string CheckInvalid(string content, string expectedPart)
                {
                    editor.SetCurrentValue(TextBox.TextProperty, content);
                    binding!.UpdateSource();
                    Pump(window);
                    Assert.True(Validation.GetHasError(editor));
                    Assert.Equal(20, settings.DefaultBackupIntervalMinutes);
                    var currentError = Assert.IsType<string>(Assert.Single(Validation.GetErrors(editor)).ErrorContent);
                    Assert.Contains(expectedPart, currentError);
                    Assert.Contains(currentError, new TextRange(summaryDetails.ContentStart, summaryDetails.ContentEnd).Text);
                    Assert.Equal(Visibility.Visible, inline.Visibility);
                    Assert.Equal(currentError, inline.Text);
                    return currentError;
                }

                var parse = CheckInvalid("abc", "请输入整数");
                var range = CheckInvalid("0", "1440");
                Assert.NotEqual(parse, range);

                editor.SetCurrentValue(TextBox.TextProperty, "47");
                binding!.UpdateSource();
                Pump(window);
                Assert.False(Validation.GetHasError(editor));
                Assert.Empty(Validation.GetErrors(editor));
                Assert.Empty(inline.Text);
                Assert.Equal(Visibility.Collapsed, inline.Visibility);
                Assert.Equal(47, settings.DefaultBackupIntervalMinutes);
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
}
