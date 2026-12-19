using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class R9HistoryStackedViewportBehaviorTests
{
    [Fact]
    public void IntermediateHistoryViewportKeepsFiveRowsAndTheReadOnlyInspectorActionsWhenOpened()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            // Hosted 1280 × 800 after sidebar and shell: the history view is still stacked.
            // Test the production SaveCenterView at that working width, not 1280 DIPs in isolation.
            const double width = 964, height = 700;
            var state = new HistoryFixture();
            var view = new SaveCenterView { DataContext = state, Width = width, Height = height };
            view.SystemMotionEnabledProviderForBehaviorTest = () => false;
            var window = new Window
            {
                Content = view, Width = width, Height = height, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, ShowActivated = false
            };
            var probePath = Path.Combine(Path.GetTempPath(), "gsc-r9-history-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                window.Show();
                Settle();
                var grid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var frame = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var inspector = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryActionsScrollViewer"));
                var open = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCompactDetailsButton"));
                var close = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCloseInspectorButton"));
                Assert.True(open.IsVisible);
                Assert.False(frame.IsVisible);
                Assert.Equal(7, grid.Items.Count);
                Assert.Same(state.SelectedBackup, grid.SelectedItem);

                open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle();
                Assert.True(frame.IsVisible && close.IsVisible);
                Assert.Equal(1, Grid.GetRow(frame));
                close.BringIntoView();
                Settle();
                HistoryFirstScreenProbe.Write(view, probePath, "ControlledWpfWindow-ProductionSaveCenterView", 1);
                var geometry = JObject.Parse(File.ReadAllText(probePath));
                var rows = geometry.Value<int>("FullyVisibleDataRows");
                Assert.True(rows >= 5, $"Expected five complete history rows with details open; got {rows}. Geometry={geometry["GridViewDip"]}; inspector={inspector.ActualHeight:0.##}.");
                Assert.InRange(inspector.ActualHeight, 100d, 161d);
                Assert.True(inspector.ScrollableHeight > 0, "Further inspector actions remain available through its inner scrollbar.");
                foreach (var name in new[] { "只读预览恢复映射", "在历史详情中比较 A 与 B 版本" })
                {
                    var action = Assert.Single(Descendants<ButtonBase>(inspector), button => AutomationProperties.GetName(button) == name);
                    var bounds = action.TransformToAncestor(inspector).TransformBounds(new Rect(action.RenderSize));
                    Assert.True(action.IsVisible && bounds.Top >= -0.5 && bounds.Bottom <= inspector.ActualHeight + 0.5,
                        $"Expected full inspector control '{name}' in the first details viewport, got {bounds}.");
                }
                Assert.Same(state.SelectedBackup, grid.SelectedItem);

                close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle();
                Assert.False(frame.IsVisible);
                Assert.True(open.IsVisible);
                Assert.Same(state.SelectedBackup, grid.SelectedItem);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                window.Close();
                if (File.Exists(probePath)) File.Delete(probePath);
            }

            void Settle()
            {
                window.UpdateLayout();
                view.ApplyResponsiveLayout(width, height);
                window.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                window.UpdateLayout();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T candidate) yield return candidate;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private sealed class HistoryFixture
    {
        public HistoryFixture()
        {
            for (var index = 0; index < 7; index++)
                Backups.Add(new BackupVersionDto
                {
                    BackupId = $"row-{index}", PlayniteId = "r9", SourceDevice = "fixture-B7", FileCount = 1,
                    CreatedUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc).AddMinutes(-index),
                    Comment = $"合成可见性样本 B7-{index + 1:D2}"
                });
            SelectedBackup = Backups[0];
        }

        public ObservableCollection<BackupVersionDto> Backups { get; } = new();
        public BackupVersionDto SelectedBackup { get; set; }
        public string BackupHistorySearchText { get; set; } = string.Empty;
        public string BackupHistoryRangeSummary => "全部时间 · 显示 7/7 · 共 7 个版本";
        public string RestoreAvailabilityHint => "恢复预览保持只读；执行前需要检查恢复环境。";
        public int SaveTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new()
        {
            PlayniteId = "r9", Name = "GSC Audit Synthetic 001", CloudState = "Pending",
            LastBackupUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc)
        };
    }
}
