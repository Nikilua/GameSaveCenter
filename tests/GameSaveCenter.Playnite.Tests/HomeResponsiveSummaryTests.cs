using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R23ProductionResourcesWpf")]
public sealed class HomeResponsiveSummaryTests
{
    [Fact]
    public void PlainHomeMovesTheSameGameActionBesideTheSummaryAndReflowsAllFourTotals()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Window? window = null;
            try
            {
                app.Resources["BaseTextBlockStyle"] = new Style(typeof(TextBlock));
                var state = new HomeFixture();
                var view = new OverviewView { DataContext = state };
                var library = Assert.IsType<OverviewLibraryPanel>(view.FindName("Library"));
                var totals = Assert.IsType<UniformGrid>(library.FindName("Totals"));
                var banner = Assert.IsType<BlueprintGameBanner>(library.FindName("GameBanner"));
                var actions = Assert.IsType<WrapPanel>(banner.FindName("Actions"));
                var title = Assert.IsType<TextBlock>(banner.FindName("Title"));
                var surface = Assert.IsType<Border>(banner.FindName("Surface"));
                window = new Window
                {
                    Content = view,
                    Width = 950,
                    Height = 750,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    Opacity = 0.01
                };
                window.Show();

                foreach (var theme in new[] { GameSaveCenterThemeMode.Dark, GameSaveCenterThemeMode.Light })
                {
                    var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view,
                        glassEnabled: true, strengthPercent: 78, themeMode: theme, highContrastOverride: false);
                    AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);

                    Layout(950);
                    var art = Assert.IsType<BlueprintGameArtwork>(banner.FindName("Art"));
                    var fallback = Assert.IsType<Grid>(banner.FindName("ArtworkFallback"));
                    Assert.False(fallback.IsVisible);
                    banner.CompactWithoutArtwork = false;
                    Assert.Equal(Visibility.Visible, art.Visibility);
                    Assert.Equal(1, Grid.GetRow(actions));
                    Layout(950);
                    var originalHeight = banner.ActualHeight;
                    var unavailable = (DependencyPropertyKey)typeof(BlueprintGameArtwork)
                        .GetField("ArtworkUnavailablePropertyKey", System.Reflection.BindingFlags.NonPublic |
                            System.Reflection.BindingFlags.Static)!.GetValue(null)!;
                    art.SetValue(unavailable, true);
                    Layout(950);
                    Assert.True(fallback.IsVisible);
                    Assert.False(fallback.IsHitTestVisible);
                    Assert.Equal(originalHeight, banner.ActualHeight);
                    var icon = Assert.Single(Descendants<Controls.ThemeAwareIcon>(fallback));
                    Assert.NotNull(icon.IconData);
                    Assert.NotNull(icon.Template);
                    Assert.True(icon.TranslatePoint(new Point(32, 32), banner).X > banner.ActualWidth * .7);
                    var frame = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        (int)fallback.ActualWidth, (int)fallback.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    frame.Render(fallback);
                    var center = icon.TranslatePoint(new Point(32, 32), fallback);
                    var sample = new byte[64 * 64 * 4];
                    frame.CopyPixels(new Int32Rect((int)center.X - 32, (int)center.Y - 32, 64, 64), sample, 256, 0);
                    Assert.InRange(Enumerable.Range(0, 4096).Count(i => sample[4 * i + 3] > 180), 100, 1800);
                    art.SetValue(unavailable, false);
                    banner.CompactWithoutArtwork = true;
                    Assert.Equal(Visibility.Collapsed, art.Visibility);
                    Assert.Equal(0, Grid.GetRow(actions));
                    Layout(950);
                    Assert.False(fallback.IsVisible);
                    Assert.InRange(library.ActualWidth, 900, 959);
                    Assert.Equal(4, totals.Columns);
                    Assert.Equal(4, totals.Children.Count);
                    Assert.Equal(0, Grid.GetRow(actions));
                    Assert.Equal(1, Grid.GetColumn(actions));
                    Assert.Equal(state.SelectedGame.Name, title.Text);
                    var backupButton = Descendants<ButtonBase>(actions).Single(button => button.IsVisible);
                    Assert.Same(state.BackupSelectedCommand, backupButton.Command);
                    Assert.Equal("备份当前游戏", AutomationProperties.GetName(backupButton));
                    Assert.True(backupButton.TranslatePoint(new Point(), surface).X > title.TranslatePoint(new Point(), surface).X);
                    Assert.InRange(backupButton.TranslatePoint(new Point(backupButton.ActualWidth, 0), surface).X,
                        0, surface.ActualWidth + 0.5);

                    foreach (var name in new[] { "BackedUpGames", "Versions", "IndexedBytes", "Candidates" })
                    {
                        var value = Assert.IsType<TextBlock>(library.FindName(name));
                        Assert.Equal(value.Text, ToolTipService.GetToolTip(value));
                        Assert.Equal(value.Text, AutomationProperties.GetName(value));
                    }
                    Assert.Equal(37.ToString("N0", CultureInfo.CurrentCulture),
                        Assert.IsType<TextBlock>(library.FindName("BackedUpGames")).Text);

                    Layout(620);
                    Assert.Equal(2, totals.Columns);
                    Assert.Equal(1, Grid.GetRow(actions));
                    Assert.Equal(0, Grid.GetColumn(actions));
                    Assert.Same(backupButton, Descendants<ButtonBase>(actions).Single(button => button.IsVisible));
                    Assert.Equal(state.SelectedGame.Name, title.Text);

                    Layout(950);
                    Assert.Equal(4, totals.Columns);
                    Assert.Equal(0, Grid.GetRow(actions));
                    Assert.Same(backupButton, Descendants<ButtonBase>(actions).Single(button => button.IsVisible));

                    var missing = new HomeFixture();
                    missing.Snapshot.LudusaviAvailable = false;
                    banner.DataContext = missing;
                    Layout(620);
                    var check = Descendants<ButtonBase>(actions).Single(button => button.IsVisible);
                    Assert.Same(missing.OpenEnvironmentCheckCommand, check.Command);
                    Assert.Contains("Ludusavi", AutomationProperties.GetHelpText(check));

                    banner.ClearValue(FrameworkElement.DataContextProperty);
                    Layout(950);
                    Assert.Same(backupButton, Descendants<ButtonBase>(actions).Single(button => button.IsVisible));
                }

                void Layout(double width)
                {
                    window.Width = width;
                    view.ApplyResponsiveColumns(stack: true);
                    view.ApplyResponsiveWidth(width);
                    view.ApplyResponsiveHeight(750, stack: true);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    window.UpdateLayout();
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                window?.Close();
                app.Shutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    private static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject node) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); ++index)
        {
            var child = VisualTreeHelper.GetChild(node, index);
            if (child is T result) yield return result;
            foreach (var item in Descendants<T>(child)) yield return item;
        }
    }

    private sealed class HomeFixture
    {
        public DashboardSnapshotDto Snapshot { get; } = new()
        {
            WorkerHealthy = true,
            LudusaviAvailable = true,
            LibraryBackupTotals = new LibraryBackupTotalsDto
            {
                BackedUpGames = 37,
                Versions = 165,
                IndexedBytes = 504832,
                CandidatesToReview = 3
            }
        };
        public GameStatusDto SelectedGame { get; } = new()
        {
            PlayniteId = "synthetic-plain-home",
            Name = "合成无封面游戏",
            LudusaviMatched = true,
            LastBackupUtc = new DateTime(2026, 12, 16, 2, 0, 0, DateTimeKind.Utc),
            CloudState = "RetryScheduled"
        };
        public bool IsDashboardSnapshotLoaded => true;
        public bool IsLibrarySnapshotStale => false;
        public ICommand OpenEnvironmentCheckCommand { get; } = new RelayCommand(_ => { });
        public ICommand BackupSelectedCommand { get; } = new RelayCommand(_ => { });
    }
}
