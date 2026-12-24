using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("ReportedWorkspaceLayoutWpf")]
public sealed class V8SettingsPathFeedbackThemeBehaviorTests
{
    private readonly ReportedWorkspaceLayoutWpfFixture fixture;
    public V8SettingsPathFeedbackThemeBehaviorTests(ReportedWorkspaceLayoutWpfFixture fixture)
        => this.fixture = fixture;

    [Fact]
    public async Task CurrentPathFeedbackUsesTheCurrentSemanticThemeWithoutASecondAction()
    {
        var mounted = fixture.Dispatcher.InvokeAsync(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            fixture.RegisterApplicationForShutdown(app);
            if (!app.Resources.Contains("BaseTextBlockStyle"))
                app.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));

            var view = new GameSaveCenterSettingsView
            {
                DataContext = new GameSaveCenterSettings { EnableUiAnimations = false }
            };
            var host = new Grid { Width = 698, Height = 529 };
            host.Children.Add(view);
            var window = new Window
            {
                Content = host, SizeToContent = SizeToContent.WidthAndHeight,
                ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01
            };
            try
            {
                window.Show();
                Pump(window);
                var selector = Assert.IsType<ComboBox>(view.FindName("SettingsPathEditorComboBox"));
                var status = Assert.IsType<TextBlock>(view.FindName("SettingsPathEditorStatus"));
                Assert.True(status.IsLoaded && status.IsVisible);
                Assert.Equal("WorkerExecutable", selector.SelectedValue);
                var option = Assert.IsType<SettingsPathEditorOption>(selector.SelectedItem);
                var projectFeedback = typeof(GameSaveCenterSettingsView)
                    .GetMethod("SetSettingsPathEditorStatus", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(projectFeedback);

                foreach (var isError in new[] { false, true })
                {
                    view.ApplyThemeForAudit(GameSaveCenterThemeMode.Dark);
                    Pump(window);
                    // Exercise the real feedback projection without launching any
                    // command, checking an external path or using the clipboard.
                    var message = isError ? "可执行文件不存在。" : "可浏览、校验、打开或复制当前字段。";
                    projectFeedback!.Invoke(view, new object[] { option, message, isError });
                    var expectedText = "Worker 可执行文件：" + message;
                    var resourceKey = isError ? "GscErrorBrush" : "GscSecondaryTextBrush";

                    foreach (var theme in new[] { GameSaveCenterThemeMode.Dark, GameSaveCenterThemeMode.Light, GameSaveCenterThemeMode.Dark })
                    {
                        view.ApplyThemeForAudit(theme);
                        Pump(window);
                        Assert.Equal(expectedText, status.Text);
                        Assert.Equal(expectedText, AutomationProperties.GetHelpText(status));
                        Assert.Equal("当前路径编辑反馈：Worker 可执行文件", AutomationProperties.GetName(status));
                        Assert.True(DependencyPropertyHelper.GetValueSource(status, TextBlock.ForegroundProperty).IsExpression);
                        var expectedBrush = Assert.IsType<SolidColorBrush>(status.FindResource(resourceKey));
                        var actualBrush = Assert.IsType<SolidColorBrush>(status.Foreground);
                        Assert.Equal(expectedBrush.Color, actualBrush.Color);
                    }
                }
            }
            finally
            {
                window.Close();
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
