using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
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

public sealed class R21FocusVisualRegressionBehaviorTests
{
    [Fact]
    public void ProductionPickerKeepsVisibleFocusAcrossScrollThemeSwitchAndClose()
    {
        TestRepositoryContext.AssertAssemblyMatchesSource();
        Exception? failure = null;
        var trace = new List<string>();

        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                using var picker = CreatePicker(2000);
                var shell = new AcrylicProductionShellView();
                var dashboard = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
                typeof(DashboardViewModel)
                    .GetField("gamePicker", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(dashboard, picker);
                typeof(AcrylicProductionShellView)
                    .GetField("viewModel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(shell, dashboard);

                var contextButton = (Button)shell.FindName("GameContextButton")!;
                var overlay = (Grid)shell.FindName("PickerOverlay")!;
                var search = (TextBox)shell.FindName("GameSearchTextBox")!;
                Assert.Null(search.ToolTip);
                Assert.Equal("搜索游戏、平台或状态", System.Windows.Automation.AutomationProperties.GetHelpText(search));
                var list = (ListBox)shell.FindName("PickerList")!;
                list.ItemsSource = picker.ItemsView;
                window = new Window
                {
                    Content = shell,
                    Width = 900,
                    Height = 640,
                    ShowInTaskbar = false,
                    ShowActivated = true,
                    // Keep the physical cursor from opening a tooltip that consumes Escape.
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = SystemParameters.VirtualScreenLeft - 1100,
                    Top = SystemParameters.VirtualScreenTop,
                    WindowStyle = WindowStyle.None,
                    Opacity = 0.01
                };

                window.Show();
                window.Activate();
                FlushLayout(window);
                Assert.True(contextButton.IsVisible, "the production game picker trigger must remain visible before opening the overlay");

                shell.OpenGamePicker();
                FlushLayout(window);
                Assert.Equal(Visibility.Visible, overlay.Visibility);
                Assert.True(search.Focus());
                Assert.Same(search, Keyboard.Focus(search));
                FlushLayout(window);
                Assert.Same(search, Keyboard.FocusedElement);

                FlushLayout(window);
                var scrollViewer = FindScrollViewer(list);
                Assert.True(scrollViewer.ScrollableHeight > 0, "the synthetic picker must expose a scrollable viewport");

                list.ScrollIntoView(list.Items[list.Items.Count - 1]);
                Assert.True(WaitFor(window, () => list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) is ListBoxItem),
                    "the production picker should realize the item requested by ScrollIntoView");
                var lastItem = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1));
                Assert.NotNull(lastItem.FocusVisualStyle);
                Assert.Same(search, Keyboard.FocusedElement);
                Assert.True(search.IsVisible && search.ActualWidth > 0 && search.ActualHeight > 0);
                Assert.NotNull(search.FocusVisualStyle);
                trace.Add($"scroll: selected={list.SelectedIndex}; focused={search.IsKeyboardFocusWithin}; lastVisible={lastItem.IsVisible}; lastSize={lastItem.ActualWidth:0.###}x{lastItem.ActualHeight:0.###}");

                var light = AdaptiveThemePaletteFactory.Create(shell, true, 78, GameSaveCenterThemeMode.Light);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(shell.Resources, light, true, true);
                FlushLayout(window);
                var lightAccent = ReadBrushColor(shell.Resources["GscAccentBrush"]);
                Assert.Same(search, Keyboard.FocusedElement);
                Assert.True(search.IsVisible);
                Assert.NotNull(search.FocusVisualStyle);

                var dark = AdaptiveThemePaletteFactory.Create(shell, true, 78, GameSaveCenterThemeMode.Dark);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(shell.Resources, dark, true, true);
                FlushLayout(window);
                var darkAccent = ReadBrushColor(shell.Resources["GscAccentBrush"]);
                Assert.NotEqual(lightAccent, darkAccent);
                Assert.Same(search, Keyboard.FocusedElement);
                Assert.True(search.IsVisible);
                Assert.NotNull(search.FocusVisualStyle);
                trace.Add($"theme: lightAccent={lightAccent}; darkAccent={darkAccent}; focused={search.IsKeyboardFocusWithin}; visible={search.IsVisible}");

                contextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                FlushLayout(window);
                Assert.Equal(Visibility.Collapsed, overlay.Visibility);
                Assert.Same(contextButton, Keyboard.FocusedElement);
                Assert.True(contextButton.IsVisible && contextButton.Focusable && contextButton.IsKeyboardFocusWithin);
                Assert.NotNull(contextButton.FocusVisualStyle);
                trace.Add($"close: overlay={overlay.Visibility}; returned={contextButton.IsKeyboardFocusWithin}; visible={contextButton.IsVisible}");

                var host = (ContentControl)shell.FindName("PageHost")!;
                var saves = new SaveCenterView();
                var choose = (Button)saves.FindName("SaveHistoryChooseGameButton")!;
                var scan = (Button)saves.FindName("SaveHistoryEmptyStateScanButton")!;
                var tabs = (TabControl)saves.FindName("SaveWorkspaceTabs")!;
                host.Content = saves;
                foreach (var palette in new[] { dark, light })
                {
                    AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(shell.Resources, palette, true, true);
                    saves.DataContext = new HistoryState();
                    FlushLayout(window);
                    Assert.Same(shell.OpenGamePickerCommand, choose.Command);
                    Assert.True(choose.IsVisible, $"button={choose.Visibility}, tab={tabs.SelectedIndex}, page={saves.IsVisible}, host={host.IsVisible}");
                    Assert.True(choose.IsEnabled, "picker command disabled");
                    Assert.True(choose.Focus(), $"focusable={choose.Focusable}, size={choose.RenderSize}");
                    FlushLayout(window);
                    var center = choose.TranslatePoint(new Point(choose.ActualWidth / 2, choose.ActualHeight / 2), window);
                    var hit = window.InputHitTest(center) as DependencyObject;
                    Assert.True(hit == choose || (hit != null && choose.IsAncestorOf(hit)), $"button center={center}, hit={hit}");
                    Assert.False(scan.IsVisible);
                    var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(choose);
                    ((System.Windows.Automation.Provider.IInvokeProvider)peer).Invoke();
                    Assert.True(WaitFor(window, () => shell.IsGamePickerOpen && search.IsKeyboardFocusWithin),
                        $"open={shell.IsGamePickerOpen}, focus={Keyboard.FocusedElement}");
                    FlushLayout(window);
                    search.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(search), 0, Key.Escape)
                        { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                    FlushLayout(window);
                    Assert.False(shell.IsGamePickerOpen, "Escape should return to save history");
                    Assert.Same(choose, Keyboard.FocusedElement);
                    window.Width = 680;
                    window.Height = 430;
                    saves.ApplyResponsiveLayout(680, 430);
                    FlushLayout(window);
                    var page = (ScrollViewer)saves.FindName("SaveHistoryPageScrollViewer")!;
                    var top = choose.TranslatePoint(new Point(), page).Y;
                    Assert.True(top >= 0 && top + choose.ActualHeight <= page.ViewportHeight + 1,
                        $"focused button: top={top}, height={choose.ActualHeight}, viewport={page.ViewportHeight}");
                    Assert.Same(choose, Keyboard.FocusedElement);
                    page.ScrollToTop();
                    FlushLayout(window);
                    Assert.Equal(0, page.VerticalOffset);
                    window.Width = 900;
                    window.Height = 640;
                    saves.ApplyResponsiveLayout(900, 640);
                    FlushLayout(window);
                    saves.DataContext = new HistoryState { SelectedGame = new object() };
                    FlushLayout(window);
                    Assert.False(choose.IsVisible);
                    Assert.True(scan.IsVisible);
                }
                host.Content = null;
                FlushLayout(window);
                Assert.Null(choose.Command);

                shell.OpenGamePicker();
                FlushLayout(window);
                var previous = picker.SelectedItem!;
                list.ScrollIntoView(previous);
                FlushLayout(window);
                void Press(FrameworkElement source, Key key) =>
                    source.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(source), 0, key)
                        { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Assert.True(list.Focus());
                Press(list, Key.Home);
                list.SelectedItem = previous;
                FlushLayout(window);
                Assert.Same(previous, list.SelectedItem);
                var filter = (ComboBox)shell.FindName("GamePickerStatusComboBox")!;
                Assert.True(filter.Focus());
                Press(filter, Key.Enter);
                Assert.True(shell.IsGamePickerOpen);
                filter.IsDropDownOpen = true;
                Press(filter, Key.Escape);
                Assert.True(shell.IsGamePickerOpen);
                filter.IsDropDownOpen = false;
                Assert.True(search.Focus());
                Press(search, Key.ImeProcessed);
                Assert.True(shell.IsGamePickerOpen);
                var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(previous)!;
                picker.SearchText = "没有匹配的游戏";
                // Deliberately do not pump the dispatcher until both input paths have run.
                Assert.True(picker.ItemsView.Contains(previous));
                Press(search, Key.Enter);
                Assert.True(shell.IsGamePickerOpen);
                var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                    { RoutedEvent = Mouse.PreviewMouseDownEvent };
                row.RaiseEvent(click);
                Assert.True(click.Handled);
                Assert.Same(previous, picker.SelectedItem);
                Assert.True(shell.IsGamePickerOpen);
                picker.SearchText = previous.Name;
                Assert.True(picker.MatchesCurrentFilter(previous), previous.Name);
                Assert.Same(previous, list.SelectedItem);
                Assert.True(search.IsKeyboardFocusWithin);
                Press(search, Key.Enter);
                Assert.False(shell.IsGamePickerOpen, "Enter should accept a matching game");
                Assert.Same(previous, picker.SelectedItem);
            }
            catch (Exception caught)
            {
                failure = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        Assert.NotEmpty(trace);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PickerDistinguishesUnavailableAndFilteredGamesAndRestoresSearchFocus(bool dark)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                using var picker = CreatePicker(0);
                var shell = new AcrylicProductionShellView();
                var mode = dark ? GameSaveCenterThemeMode.Dark : GameSaveCenterThemeMode.Light;
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(shell.Resources,
                    AdaptiveThemePaletteFactory.Create(shell, true, 78, mode), true, true);
                var overlay = (Grid)shell.FindName("PickerOverlay")!;
                var message = (TextBlock)shell.FindName("PickerEmptyMessage")!;
                var clear = (Button)shell.FindName("PickerClearFiltersButton")!;
                var refresh = (Button)shell.FindName("PickerRefreshButton")!;
                var refreshes = 0;
                var refreshCommand = new RelayCommand(_ => refreshes++);
                var search = (TextBox)shell.FindName("GameSearchTextBox")!;
                var list = (ListBox)shell.FindName("PickerList")!;
                overlay.DataContext = new { GamePicker = picker, IsBusy = true, IsWorkerOffline = true, RefreshCommand = refreshCommand };
                overlay.Visibility = Visibility.Visible;
                window = new Window { Content = shell, Width = 900, Height = 640, ShowInTaskbar = false, Opacity = 0.01 };
                window.Show();
                window.Activate();
                FlushLayout(window);
                Assert.True(message.IsVisible);
                Assert.Contains("正在读取", message.Text);
                Assert.False(clear.IsVisible);
                Assert.False(refresh.IsVisible);
                overlay.DataContext = new { GamePicker = picker, IsBusy = false, IsWorkerOffline = true, RefreshCommand = refreshCommand };
                FlushLayout(window);
                Assert.Contains("未连接", message.Text);
                Assert.True(refresh.IsVisible && refresh.IsEnabled);
                Assert.Same(refreshCommand, refresh.Command);
                picker.SearchText = "保留搜索";
                picker.RefreshNow();
                var status = picker.StatusFilter;
                Assert.True(refresh.Focus());
                var refreshPeer = new System.Windows.Automation.Peers.ButtonAutomationPeer(refresh);
                ((System.Windows.Automation.Provider.IInvokeProvider)refreshPeer).Invoke();
                Assert.True(WaitFor(window, () => search.IsKeyboardFocusWithin && refreshes == 1));
                Assert.True(overlay.IsVisible);
                Assert.Equal("保留搜索", picker.SearchText);
                Assert.Equal(status, picker.StatusFilter);
                overlay.DataContext = new { GamePicker = picker, IsBusy = false, IsWorkerOffline = false, RefreshCommand = refreshCommand };
                FlushLayout(window);
                Assert.Contains("Playnite", message.Text);
                Assert.True(refresh.IsVisible);
                Assert.False(clear.IsVisible);

                picker.SetItems(new[] { new GameStatusDto { PlayniteId = "test", Name = "当前游戏" } });
                picker.SearchText = "没有匹配";
                picker.RefreshNow();
                FlushLayout(window);
                Assert.Contains("筛选", message.Text);
                Assert.False(refresh.IsVisible);
                Assert.True(clear.IsVisible && clear.Focus());
                FlushLayout(window);
                var center = clear.TranslatePoint(new Point(clear.ActualWidth / 2, clear.ActualHeight / 2), window);
                var hit = window.InputHitTest(center) as DependencyObject;
                Assert.True(hit == clear || (hit != null && clear.IsAncestorOf(hit)), $"button center={center}, hit={hit}");
                Assert.Same(picker.ClearFiltersCommand, clear.Command);
                var sort = picker.SortMode;
                var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(clear);
                ((System.Windows.Automation.Provider.IInvokeProvider)peer).Invoke();
                Assert.True(WaitFor(window, () => search.IsKeyboardFocusWithin && list.HasItems));
                Assert.False(picker.HasActiveFilters);
                Assert.Equal(sort, picker.SortMode);
                Assert.False(message.IsVisible);
                Assert.True(overlay.IsVisible);
            }
            catch (Exception caught) { failure = caught; }
            finally { window?.Close(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    private static GamePickerViewModel CreatePicker(int count)
    {
        var picker = new GamePickerViewModel();
        picker.StatusFilter = "全部";
        picker.SetItems(
            Enumerable.Range(0, count)
                .Select(index => new GameStatusDto
                {
                    PlayniteId = $"r21-focus-{index:0000}",
                    Name = $"焦点回归游戏 {index:0000}",
                    Platform = GamePlatformKind.Other,
                    IsInstalled = true,
                    LudusaviMatched = true
                })
                .ToArray(),
            "r21-focus-0000");
        return picker;
    }

    private static ScrollViewer FindScrollViewer(DependencyObject root)
    {
        var scrollViewer = FindVisualChild<ScrollViewer>(root);
        Assert.NotNull(scrollViewer);
        return scrollViewer!;
    }

    private static T? FindVisualChild<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) return match;
            var descendant = FindVisualChild<T>(child);
            if (descendant != null) return descendant;
        }

        return null;
    }

    private static Color ReadBrushColor(object value)
        => Assert.IsType<SolidColorBrush>(value).Color;

    private sealed class HistoryState
    {
        public int SaveTabIndex { get; set; }
        public object? SelectedGame { get; set; }
        public bool SaveHistoryHasNoRecords => true;
    }

    private static void FlushLayout(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.Loaded, new Action(() => { }));
        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
        window.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
        window.UpdateLayout();
    }

    private static bool WaitFor(Window window, Func<bool> predicate)
    {
        var frame = new DispatcherFrame();
        var deadline = DateTime.UtcNow.AddMilliseconds(1500);
        var timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(10)
        };
        timer.Tick += (_, __) =>
        {
            if (predicate() || DateTime.UtcNow >= deadline)
            {
                timer.Stop();
                frame.Continue = false;
            }
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
        return predicate();
    }
}
