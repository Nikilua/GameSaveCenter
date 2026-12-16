using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Views;

namespace GameSaveCenter.RenderHarness;

public static partial class Program
{
    private static int RunHistoryFirstScreen(string outputRoot)
    {
        Directory.CreateDirectory(outputRoot);
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GSC_RENDER_SAMPLE_UTC")))
            Environment.SetEnvironmentVariable("GSC_RENDER_SAMPLE_UTC", "2026-12-16T08:00:00Z");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources["BaseTextBlockStyle"] = new Style(typeof(TextBlock));
        var commit = ResolveBuildCommit();
        var sizes = new[] { (1600, 900), (1280, 800), (980, 640), (620, 500) };
        var scenarios = new[]
        {
            (Name: "a1", Count: 1, State: WorkspaceFixtureState.Ready, Selected: true),
            (Name: "b7", Count: 7, State: WorkspaceFixtureState.Ready, Selected: true),
            (Name: "b7-no-selection", Count: 7, State: WorkspaceFixtureState.Ready, Selected: false),
            (Name: "empty", Count: 0, State: WorkspaceFixtureState.Empty, Selected: false),
            (Name: "error", Count: 0, State: WorkspaceFixtureState.Error, Selected: false)
        };

        foreach (var (themeName, themeMode) in ThemeModes)
        foreach (var (width, height) in sizes)
        foreach (var scenario in scenarios)
        {
            var data = new FakeDashboardData(8, scenario.State);
            if (!scenario.Selected)
                data.SelectedBackup = null!;
            while (data.Backups.Count > scenario.Count)
                data.Backups.RemoveAt(data.Backups.Count - 1);

            var view = new SaveCenterView { DataContext = data };
            var shell = new AcrylicProductionShellView { DataContext = data, MotionEnabledProvider = () => false };
            var pageHost = (ContentControl)shell.PageHostForAudit;
            pageHost.Content = view;

            // FakeDashboardData is intentionally not a production VM. Reproduce the
            // Saves chrome, but exercise the actual layout and styles at each viewport.
            ((TextBlock)shell.FindName("PageTitleText")).Text = "存档中心";
            ((TextBlock)shell.FindName("PageSubtitleText")).Text =
                "历史版本 · 路径与恢复";
            ((RadioButton)shell.FindName("NavSaves")).IsChecked = true;
            ((FrameworkElement)shell.FindName("HeaderBackupSelectedButton")).Visibility = Visibility.Visible;
            ((FrameworkElement)shell.FindName("HeaderMediaButton")).Visibility = Visibility.Collapsed;

            ApplyThemePalette(shell, themeMode, glassEnabled: true, motionEnabled: false);
            ApplyThemePalette(view, themeMode, glassEnabled: true, motionEnabled: false);
            var host = new Grid { Width = width, Height = height, Background = CreateHarnessBackground(shell), ClipToBounds = true };
            host.Children.Add(shell);
            // A presentation source is required for WPF IsVisible and virtualization.
            // Fixed host DIP preserves the fixture size when the runner viewport clamps HWNDs.
            var window = new Window
            {
                Width = width, Height = height, Content = host, WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
                Left = -32000, Top = -32000, Opacity = 0.01
            };
            try
            {
                window.Show();
                host.UpdateLayout();
                SelectTab(view, 0);
                shell.ApplyResponsiveLayout(width, height);
                host.UpdateLayout();
                view.ApplyResponsiveLayout(pageHost.ActualWidth, pageHost.ActualHeight);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                host.UpdateLayout();

                var grid = FindVisualChildren<DataGrid>(view).Single(visual => visual.Name == "SaveHistoryGrid");
                if (grid.Items.Count != scenario.Count)
                    throw new InvalidOperationException($"{scenario.Name}: expected {scenario.Count} history items; bound {grid.Items.Count}.");
                var stem = Path.Combine(outputRoot, $"history-{themeName}-{width}x{height}-{scenario.Name}");
                SavePngCore(host, stem + ".png");
                HistoryFirstScreenProbe.Write(host, stem + ".history.json", "OffscreenWpfFixture", 1, scenario.Name, commit);
            }
            finally
            {
                window.Close();
            }
        }

        app.Shutdown();
        return 0;
    }
}
