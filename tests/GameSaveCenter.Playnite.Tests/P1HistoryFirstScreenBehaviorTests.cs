using System;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class P1HistoryFirstScreenBehaviorTests
{
    [Theory]
    [InlineData(typeof(SaveCenterView), "SaveHistoryPageScrollViewer", "SaveHistoryGrid")]
    [InlineData(typeof(MediaCenterView), "MediaCurrentPageScrollViewer", "MediaGrid")]
    [InlineData(typeof(TaskCenterView), "TaskPageScrollViewer", "TaskGrid")]
    public void WorkspaceFitsOnFirstNavigationWithoutAWindowResize(Type pageType, string viewerName, string gridName)
    {
        RunSta(() =>
        {
            var window = new Window
            {
                Width = 1000, Height = 802, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, ShowActivated = false
            };
            try
            {
                window.Show();
                FrameworkElement view;
                Action<double, double> layout;
                if (pageType == typeof(MediaCenterView))
                {
                    var media = new MediaCenterView();
                    ((TabControl)media.FindName("MediaTabControl")).SelectedIndex = 1;
                    view = media;
                    layout = media.ApplyResponsiveLayout;
                }
                else if (pageType == typeof(TaskCenterView))
                {
                    var tasks = new TaskCenterView();
                    view = tasks;
                    layout = tasks.ApplyResponsiveLayout;
                }
                else
                {
                    var saves = new SaveCenterView();
                    view = saves;
                    layout = saves.ApplyResponsiveLayout;
                }
                window.Content = view;
                layout(window.ActualWidth, window.ActualHeight);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                window.UpdateLayout();
                var page = (ScrollViewer)view.FindName(viewerName);
                var grid = (FrameworkElement)view.FindName(gridName);
                Assert.True(page.ViewportHeight > 0);
                Assert.InRange(page.ScrollableHeight, 0, 2);
                Assert.InRange(grid.ActualHeight, page.ViewportHeight * 0.6, page.ViewportHeight);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void NormalSelectionIsNotAStaleDraftButRealPreviewStillInvalidates()
    {
        var vm = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var type = typeof(DashboardViewModel);
        type.GetField("commandRefreshScheduled", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(vm, true);
        var reset = type.GetMethod("ResetRestorePlanMappingPreview", BindingFlags.Instance | BindingFlags.NonPublic)!;
        reset.Invoke(vm, new object?[] { null });
        Assert.Equal(string.Empty, vm.RestorePlanDraftStatus);

        type.GetField("restorePlanMappingPreview", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(vm,
            new RestoreMappingPreviewDto { Success = true });
        reset.Invoke(vm, new object?[] { null });
        Assert.Null(vm.RestorePlanMappingPreview);
        Assert.False(vm.CanSaveRestorePlanDraft);
        Assert.Contains("重新预览", vm.RestorePlanDraftStatus);

        reset.Invoke(vm, new object?[] { null });
        Assert.Equal(string.Empty, vm.RestorePlanDraftStatus);
        type.GetField("restorePlanPreviewPending", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(vm, true);
        var generation = type.GetField("restorePlanPreviewGeneration", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var before = (long)generation.GetValue(vm)!;
        reset.Invoke(vm, new object?[] { null });
        Assert.True((long)generation.GetValue(vm)! > before);
        Assert.Contains("重新预览", vm.RestorePlanDraftStatus);
    }

    [Fact]
    public void NarrowHistoryKeepsSelectionAndScrollAnchorsWhenClosingStackedDetails()
    {
        RunSta(() =>
        {
            var state = new HistoryFixture();
            var view = new SaveCenterView { DataContext = state, Width = 520, Height = 396 };
            view.SystemMotionEnabledProviderForBehaviorTest = () => false;
            var window = new Window
            {
                Content = view, Width = 520, Height = 396, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, ShowActivated = false
            };
            try
            {
                window.Show();
                Settle(window, view);
                var tabs = (TabControl)view.FindName("SaveWorkspaceTabs");
                var history = (DataGrid)view.FindName("SaveHistoryGrid");
                var page = (ScrollViewer)view.FindName("SaveHistoryPageScrollViewer");
                var open = (ButtonBase)view.FindName("SaveHistoryCompactDetailsButton");
                var close = (ButtonBase)view.FindName("SaveHistoryCloseInspectorButton");
                var frame = (Border)view.FindName("SaveHistoryInspectorFrame");
                Assert.Equal(6, tabs.Items.Count);
                Assert.Equal(7, history.Items.Count);
                Assert.Same(state.SelectedBackup, history.SelectedItem);
                Assert.True(history.IsVisible && open.IsVisible);
                var viewMenu = (Expander)view.FindName("SaveHistoryViewConfigurationExpander");
                Assert.Same(view.FindName("SaveHistoryFooterActions"), viewMenu.Parent);
                Assert.Same(view.FindName("SaveHistorySearchTextBox"), view.HistorySearchTarget);
                Assert.False(((FrameworkElement)view.FindName("SaveScopeBanner")).IsVisible);
                Assert.False(frame.IsVisible);
                Assert.Equal(0d, page.VerticalOffset);
                var inner = Assert.IsType<ScrollViewer>(history.Template!.FindName("DG_ScrollViewer", history));
                Assert.True(page.ScrollableHeight > 0);
                Assert.True(inner.ScrollableHeight > 0);
                page.ScrollToVerticalOffset(Math.Min(26, page.ScrollableHeight));
                inner.ScrollToVerticalOffset(Math.Min(2, inner.ScrollableHeight));
                window.UpdateLayout();
                var outerOffset = page.VerticalOffset;
                var innerOffset = inner.VerticalOffset;
                Assert.True(outerOffset > 0 && innerOffset > 0);

                open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle(window, view);
                Assert.True(frame.IsVisible && close.IsVisible);
                Assert.Same(view.FindName("SaveHistoryLayout"), frame.Parent);
                Assert.True(page.IsAncestorOf(frame));
                Assert.Equal(1, Grid.GetRow(frame));
                Assert.True(history.IsEnabled);
                Assert.Same(state.SelectedBackup, history.SelectedItem);

                var details = (ScrollViewer)view.FindName("SaveHistoryActionsScrollViewer");
                Assert.InRange(details.ActualHeight, 1, details.MaxHeight + 1);
                var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(details), Environment.TickCount, Key.Escape)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                };
                details.RaiseEvent(escape);
                Settle(window, view);
                Assert.True(escape.Handled);
                Assert.False(frame.IsVisible);
                Assert.True(history.IsEnabled);
                Assert.Same(state.SelectedBackup, history.SelectedItem);
                Assert.Equal(outerOffset, page.VerticalOffset, 1);
                Assert.Equal(innerOffset, inner.VerticalOffset, 1);

                open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle(window, view);
                view.Width = 1280;
                window.Width = 1280;
                Settle(window, view);
                Assert.True(frame.IsVisible && history.IsEnabled);
                Assert.Same(view.FindName("SaveHistoryLayout"), frame.Parent);
                Assert.True(((Grid)frame.Parent).ColumnDefinitions[2].ActualWidth > 0);
                Assert.Same(view.FindName("SaveHistoryToolbarActions"), viewMenu.Parent);

                tabs.SelectedIndex = 1;
                Settle(window, view);
                Assert.Null(view.HistorySearchTarget);
                Assert.True(((FrameworkElement)view.FindName("SaveScopeBanner")).IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void WideHistoryClosesAndReopensTheSelectedDetailsWithKeyboardFocus()
    {
        RunSta(() =>
        {
            var state = new HistoryFixture();
            var view = new SaveCenterView { DataContext = state, Width = 1280, Height = 740 };
            view.SystemMotionEnabledProviderForBehaviorTest = () => false;
            var window = new Window
            {
                Content = view, Width = 1280, Height = 740, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, ShowActivated = true
            };
            try
            {
                window.Show();
                window.Activate();
                Settle(window, view);
                var grid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var frame = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var details = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryActionsScrollViewer"));
                var close = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCloseInspectorButton"));
                var open = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryWideDetailsButton"));
                var compactOpen = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCompactDetailsButton"));
                var original = grid.SelectedItem;
                var widthWithInspector = grid.ActualWidth;

                Assert.Same(state.Backups[0], original);
                Assert.Equal(7, grid.Items.Count);
                Assert.Equal(2, Grid.GetColumn(frame));
                Assert.True(frame.IsVisible && close.IsVisible);
                Assert.False(open.IsVisible || compactOpen.IsVisible);
                Assert.Same(close, Keyboard.Focus(close));

                close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle(window, view);
                Assert.False(frame.IsVisible || close.IsVisible || compactOpen.IsVisible);
                Assert.True(open.IsVisible);
                Assert.True(Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(original)).IsKeyboardFocusWithin);
                Assert.Same(original, grid.SelectedItem);
                Assert.True(grid.ActualWidth > widthWithInspector);

                open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle(window, view);
                Assert.Equal(2, Grid.GetColumn(frame));
                Assert.True(frame.IsVisible && close.IsVisible);
                Assert.False(open.IsVisible || compactOpen.IsVisible);
                Assert.Same(close, Keyboard.FocusedElement);
                Assert.Same(original, grid.SelectedItem);

                var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(details),
                    Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                details.RaiseEvent(escape);
                Settle(window, view);
                Assert.True(escape.Handled);
                Assert.False(frame.IsVisible);
                Assert.True(Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(original)).IsKeyboardFocusWithin);
                Assert.Same(original, grid.SelectedItem);

                grid.SetCurrentValue(DataGrid.SelectedItemProperty, state.Backups[1]);
                Settle(window, view);
                Assert.True(frame.IsVisible && close.IsVisible);
                Assert.False(open.IsVisible || compactOpen.IsVisible);
                Assert.Same(state.Backups[1], grid.SelectedItem);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void Settle(Window window, SaveCenterView view)
    {
        window.UpdateLayout();
        view.ApplyResponsiveLayout(view.Width, view.Height);
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        window.UpdateLayout();
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private sealed class HistoryFixture
    {
        public HistoryFixture()
        {
            for (var index = 0; index < 7; index++)
                Backups.Add(new BackupVersionDto
                {
                    BackupId = $"synthetic-{index}", PlayniteId = "synthetic",
                    SourceDevice = "fixture", FileCount = 1, CreatedUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc).AddMinutes(-index)
                });
            SelectedBackup = Backups[0];
        }

        public ObservableCollection<BackupVersionDto> Backups { get; } = new();
        public BackupVersionDto? SelectedBackup { get; set; }
        public string BackupHistorySearchText { get; set; } = string.Empty;
        public int SaveTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new() { PlayniteId = "synthetic", Name = "同名合成游戏" };
    }
}
