using System;
using System.Collections.ObjectModel;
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
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class V1HistorySharedHeaderBehaviorTests
{
    [Fact]
    public void OnePreviewActionSurvivesResizeAndSharedHeaderDoesNotMoveTheCalendar()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var state = new HistoryState();
            var view = new SaveCenterView { DataContext = state };
            var window = new Window
            {
                Width = 1400, Height = 880, WindowStyle = WindowStyle.None,
                Content = view, ShowInTaskbar = false
            };
            try
            {
                window.Show();
                window.Activate();
                Fit(1400, 880);

                var content = Assert.IsType<Grid>(view.FindName("SaveHistoryPageContent"));
                var header = Assert.IsType<Border>(view.FindName("SaveHistoryGameIdentity"));
                var layout = Assert.IsType<Grid>(view.FindName("SaveHistoryLayout"));
                var table = Assert.IsType<Border>(view.FindName("SaveHistoryTableFrame"));
                var inspector = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var history = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var calendar = Assert.IsAssignableFrom<ButtonBase>(view.FindName("BackupCalendarToggleButton"));
                var overlay = Assert.IsType<Canvas>(view.FindName("SaveHistoryFloatingOverlay"));
                var preview = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryPreviewBackupButton"));
                var facts = Assert.IsType<WrapPanel>(view.FindName("SaveHistoryIdentityFacts"));

                Assert.Same(content, header.Parent);
                Assert.Same(content, layout.Parent);
                Assert.Same(layout, table.Parent);
                Assert.Same(layout, inspector.Parent);
                Assert.True(inspector.IsVisible && Grid.GetColumn(inspector) > Grid.GetColumn(table));
                var headerBounds = Bounds(header);
                Assert.True(headerBounds.Bottom <= Bounds(table).Top && headerBounds.Bottom <= Bounds(inspector).Top);
                Assert.True(headerBounds.Right >= Bounds(inspector).Right - 1);
                Assert.Equal(0, Grid.GetRow(facts));
                Assert.True(table.IsAncestorOf(calendar) && table.IsAncestorOf(overlay));
                Assert.Same(state.SelectedBackup, history.SelectedItem);
                Assert.Same(view.FindName("SaveHistoryIdentityActions"), preview.Parent);
                Assert.Same(state.PreviewBackupCommand, preview.Command);

                Assert.True(preview.Focus());
                Assert.Same(preview, Keyboard.FocusedElement);
                Fit(500, 500);
                Assert.Same(view.FindName("SaveHistorySummaryActions"), preview.Parent);
                Assert.Equal(4d, Assert.IsType<WrapPanel>(preview.Parent).Margin.Top);
                Assert.Equal(4d, Assert.IsType<Border>(view.FindName("SaveHistorySummaryCard")).Margin.Bottom);
                Assert.Same(preview, Keyboard.FocusedElement);
                Assert.Equal(1, Grid.GetRow(facts));
                Assert.Same(state.SelectedBackup, history.SelectedItem);
                Assert.True(table.IsAncestorOf(calendar) && table.IsAncestorOf(overlay));
                Assert.InRange(history.ActualHeight, history.MinHeight - 1, history.MaxHeight + 1);

                Fit(1400, 880);
                Assert.Same(view.FindName("SaveHistoryIdentityActions"), preview.Parent);
                Assert.Same(preview, Keyboard.FocusedElement);
                Assert.Same(state.PreviewBackupCommand, preview.Command);
                Assert.Same(preview, VisualButtons(view).Single(button =>
                    AutomationProperties.GetName(button) == "预览当前游戏备份范围"));
                Assert.Same(state.SelectedBackup, history.SelectedItem);

                Rect Bounds(FrameworkElement element)
                    => element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));
            }
            catch (Exception ex) { error = ex; }
            finally { window.Close(); }

            void Fit(double width, double height)
            {
                window.Width = width;
                window.Height = height;
                view.ApplyResponsiveLayout(width, height);
                window.UpdateLayout();
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                window.UpdateLayout();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Shared history header WPF dispatcher timed out.");
        Assert.Null(error);
    }

    private static System.Collections.Generic.IEnumerable<ButtonBase> VisualButtons(DependencyObject root)
    {
        if (root is ButtonBase button) yield return button;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            foreach (var child in VisualButtons(VisualTreeHelper.GetChild(root, index)))
                yield return child;
    }

    public sealed class HistoryState
    {
        public HistoryState()
        {
            SelectedBackup = new BackupVersionDto { BackupId = "shared-header-version", PlayniteId = "shared-header-game" };
            Backups.Add(SelectedBackup!);
        }

        public int SaveTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new() { PlayniteId = "shared-header-game", Name = "跨栏历史夹具" };
        public ObservableCollection<BackupVersionDto> Backups { get; } = new();
        public BackupVersionDto? SelectedBackup { get; set; }
        public ICommand PreviewBackupCommand { get; } = new PreviewCommand();

        private sealed class PreviewCommand : ICommand
        {
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) { }
        }
    }
}
