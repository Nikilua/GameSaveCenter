using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V8SettingsSelectedPathFeedbackBehaviorTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    public V8SettingsSelectedPathFeedbackBehaviorTests(ReportedWorkspaceLayoutWpfFixture fixture)
        => this.fixture = fixture;

    [Fact]
    public async Task InitialBoundPathAndOnlyTheSelectedEditorsChangesRefreshActualFeedback()
    {
        var mounted = fixture.Dispatcher.InvokeAsync(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            fixture.RegisterApplicationForShutdown(app);
            if (!app.Resources.Contains("BaseTextBlockStyle"))
                app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));

            var temp = Path.Combine(Path.GetTempPath(), "gsc-settings-v8-path-feedback-" + Guid.NewGuid().ToString("N"));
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
                    EnableUiAnimations = false
                };
                // Match the real plugin ordering: selector initializes during the
                // constructor, then the actual view receives its settings object.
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

                var selector = Assert.IsType<ComboBox>(view.FindName("SettingsPathEditorComboBox"));
                var status = Assert.IsType<TextBlock>(view.FindName("SettingsPathEditorStatus"));
                var workerEditor = Assert.IsType<TextBox>(view.FindName("WorkerExecutableTextBox"));
                var ludusaviEditor = Assert.IsType<TextBox>(view.FindName("LudusaviExecutableTextBox"));
                Assert.True(status.IsLoaded && status.IsVisible);
                Assert.Equal("WorkerExecutable", selector.SelectedValue);
                Assert.Equal(worker, workerEditor.Text);

                void CheckStatus(string expected)
                {
                    Assert.Equal(expected, status.Text);
                    Assert.Equal(expected, AutomationProperties.GetHelpText(status));
                }

                const string passiveWorker = "Worker 可执行文件：可浏览、校验、打开或复制当前字段。";
                CheckStatus(passiveWorker);
                WriteEditor(workerEditor, string.Empty);
                Pump(window);
                Assert.Equal(string.Empty, settings.WorkerExecutable);
                CheckStatus("Worker 可执行文件：当前字段尚未填写。");

                WriteEditor(workerEditor, worker);
                Pump(window);
                Assert.Equal(worker, settings.WorkerExecutable);
                CheckStatus(passiveWorker);

                // Run only the existing read-only Validate action on the owned
                // inert local fixture. No external program, clipboard or browser.
                var card = Assert.IsType<Border>(view.FindName("SettingsPathEditorCard"));
                var validate = FindValidateButton(card);
                Assert.NotNull(validate);
                Assert.True(validate!.IsVisible && validate.IsEnabled);
                validate.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                const string explicitWorker = "Worker 可执行文件：当前可执行文件有效，可打开所在目录或复制完整路径。";
                CheckStatus(explicitWorker);

                var unselected = Path.Combine(temp, "only-unselected-setting.exe");
                WriteEditor(ludusaviEditor, unselected);
                Pump(window);
                Assert.Equal(unselected, settings.LudusaviExecutable);
                Assert.Equal("WorkerExecutable", selector.SelectedValue);
                CheckStatus(explicitWorker);

                selector.SelectedValue = "LudusaviExecutable";
                Pump(window);
                Assert.Equal("LudusaviExecutable", selector.SelectedValue);
                CheckStatus("Ludusavi 可执行文件：可浏览、校验、打开或复制当前字段。");
                WriteEditor(ludusaviEditor, string.Empty);
                Pump(window);
                Assert.Equal(string.Empty, settings.LudusaviExecutable);
                CheckStatus("Ludusavi 可执行文件：当前字段尚未填写。");
                Assert.Equal(worker, settings.WorkerExecutable);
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

    private static void WriteEditor(TextBox editor, string value)
    {
        editor.SetCurrentValue(TextBox.TextProperty, value);
        var binding = editor.GetBindingExpression(TextBox.TextProperty);
        Assert.NotNull(binding);
        binding!.UpdateSource();
    }

    private static ButtonBase? FindValidateButton(DependencyObject current)
    {
        if (current is ButtonBase button && AutomationProperties.GetName(button) == "校验当前路径")
            return button;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
            if (FindValidateButton(VisualTreeHelper.GetChild(current, index)) is { } candidate)
                return candidate;
        return null;
    }

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(window.UpdateLayout));
        window.UpdateLayout();
    }
}
