using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("NotificationInboxWpf")]
public sealed class NotificationInboxViewBehaviorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowInboxKeepsEmptyActionsBelowColumnHeaders(bool filtered)
    {
        RunSta(() =>
        {
            var data = new NotificationInboxData { NotificationInboxHasNoFilterResults = filtered };
            data.NotificationInboxLoadStatus = "正在更新通知…";
            if (filtered)
            {
                data.NotificationInboxItems.Add(new NotificationInboxItem(new NotificationRecordDto()));
                data.NotificationInboxItems.Clear();
            }
            var view = new NotificationInboxView { DataContext = data };
            var window = new Window { Content = view, Width = 405, Height = 426, WindowStyle = WindowStyle.None,
                ShowInTaskbar = false, ShowActivated = false, Opacity = 0.01 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var summary = (TextBlock)view.FindName("NotificationSummaryStatus");
                Assert.Equal(data.NotificationInboxLoadStatus, summary.Text);
                data.NotificationInboxLoadStatus = string.Empty;
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                Assert.Equal(data.NotificationInboxCountSummary, summary.Text);
                var grid = (DataGrid)view.FindName("NotificationGrid");
                var card = (Border)view.FindName(filtered ? "NotificationNoResultsEmptyState" : "NotificationNoRecordsEmptyState");
                var header = FindVisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid)
                    .First(h => h.IsVisible && h.ActualWidth > 0);
                var bottom = header.TranslatePoint(new Point(0, header.ActualHeight), view).Y;
                Assert.True(summary.TranslatePoint(new Point(0, summary.ActualHeight), view).Y < bottom);
                Assert.True(card.IsVisible && card.ActualHeight > 0);
                Assert.True(card.TranslatePoint(new Point(), view).Y >= bottom + 4);
                if (!filtered) return;
                var clear = (Button)view.FindName("NotificationClearFiltersButton");
                Assert.True(clear.Focus());
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                window.UpdateLayout();
                Assert.InRange(clear.TranslatePoint(new Point(), view).Y, bottom, view.ActualHeight - clear.ActualHeight);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void ClearFiltersResetsSearchAndScopeToCurrentGame()
    {
        RunSta(() =>
        {
            var data = new NotificationInboxData { NotificationInboxHasNoFilterResults = true };
            var view = new NotificationInboxView { DataContext = data };
            var window = new Window { Content = view, Width = 900, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var search = Assert.IsType<TextBox>(view.FindName("NotificationInboxSearchTextBox"));
                var severity = Assert.IsType<ComboBox>(view.FindName("NotificationSeverityFilterComboBox"));
                var time = Assert.IsType<ComboBox>(view.FindName("NotificationTimeFilterComboBox"));
                var gameScope = Assert.IsType<ComboBox>(view.FindName("NotificationGameScopeComboBox"));
                var clear = Assert.IsAssignableFrom<Button>(view.FindName("NotificationClearFiltersButton"));
                search.Text = "合成查询";
                gameScope.SelectedIndex = 1;
                severity.SelectedIndex = 1;
                time.SelectedIndex = 1;
                Assert.True(clear.Focus());
                Keyboard.Focus(clear);
                Assert.Same(clear, Keyboard.FocusedElement);
                clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, clear));
                Assert.Equal(string.Empty, search.Text);
                Assert.Equal(0, severity.SelectedIndex);
                Assert.Equal(0, time.SelectedIndex);
                Assert.Equal(1, gameScope.SelectedIndex);
                Assert.Same(search, Keyboard.FocusedElement);
                Assert.Equal(string.Empty, data.NotificationInboxSearchText);
                Assert.Equal("全部级别", data.NotificationSeverityFilter);
                Assert.Equal("全部时间", data.NotificationTimeFilter);
                Assert.Equal("当前游戏", data.NotificationGameScopeFilter);
                Assert.Contains("不会修改通知记录或已读状态", AutomationProperties.GetHelpText(clear));
                Assert.Equal(0, data.MarkSelectedExecutions + data.MarkVisibleExecutions + data.ClearReadExecutions);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void GameScopeKeepsKeyboardFocusAndOffersAllGamesFromEmptyResults()
    {
        RunSta(() =>
        {
            var data = new NotificationInboxData
            {
                NotificationInboxHasNoFilterResults = true,
                HasSelectedNotificationScopeGame = false
            };
            var view = new NotificationInboxView { DataContext = data };
            var window = new Window { Content = view, Width = 900, Height = 600, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var scope = Assert.IsType<ComboBox>(view.FindName("NotificationGameScopeComboBox"));
                var viewAll = Assert.IsAssignableFrom<Button>(view.FindName("NotificationViewAllGamesButton"));
                Assert.Equal(Visibility.Collapsed, viewAll.Visibility);
                Assert.Equal("通知游戏范围", AutomationProperties.GetName(scope));
                Assert.Contains("Playnite 游戏 ID", AutomationProperties.GetHelpText(scope));
                Assert.True(scope.IsEnabled);
                Assert.Equal("选择游戏后可以按稳定 ID 查看对应通知。", ((TextBlock)view.FindName("NotificationGameScopeDescription")!).Text);
                Assert.True(scope.Focus());
                Keyboard.Focus(scope);
                scope.SelectedIndex = 1;
                window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                Assert.Same(scope, Keyboard.FocusedElement);
                Assert.Equal("当前游戏", data.NotificationGameScopeFilter);
                Assert.Equal("当前没有已选游戏；此范围暂时为空。", ((TextBlock)view.FindName("NotificationGameScopeDescription")!).Text);
                Assert.Equal(Visibility.Visible, viewAll.Visibility);
                Assert.Same(data.ShowAllNotificationGamesCommand, viewAll.Command);
                Assert.Contains("不会修改记录或已读状态", AutomationProperties.GetHelpText(viewAll));
                viewAll.Command.Execute(null);
                Assert.Equal("全部游戏", data.NotificationGameScopeFilter);
                window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                Assert.Equal(Visibility.Collapsed, viewAll.Visibility);
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void GameScopeRestoresKeyboardFocusAndSpaceReopensAfterEscape(GameSaveCenterThemeMode themeMode)
    {
        RunSta(() =>
        {
            var view = new NotificationInboxView { DataContext = new NotificationInboxData() };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(
                view,
                glassEnabled: true,
                strengthPercent: 78,
                themeMode: themeMode,
                highContrastOverride: false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(
                view.Resources,
                palette,
                glassEnabled: true,
                motionEnabled: false);
            AdaptiveThemePaletteFactory.SetHighContrastActive(view, false);
            AdaptiveThemePaletteFactory.SetMotionEnabledActive(view, false);
            var window = new Window { Content = view, Width = 760, Height = 640, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Opacity = 0.01 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var scope = Assert.IsType<ComboBox>(view.FindName("NotificationGameScopeComboBox"));
                Assert.True(scope.Focus());
                Keyboard.Focus(scope);
                scope.IsDropDownOpen = true;
                Assert.True(scope.IsDropDownOpen);

                var source = PresentationSource.FromVisual(scope);
                Assert.NotNull(source);
                scope.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Escape)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                });
                scope.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Escape)
                {
                    RoutedEvent = Keyboard.KeyDownEvent
                });
                Assert.False(scope.IsDropDownOpen);

                // Mirror the observed host result after Escape: the dropdown closes,
                // but keyboard focus is left on the owning window.
                Keyboard.ClearFocus();
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));

                Assert.Same(scope, Keyboard.FocusedElement);
                var selectedItem = scope.SelectedItem;
                var spaceArgs = new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Space)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                };
                scope.RaiseEvent(spaceArgs);

                Assert.True(spaceArgs.Handled);
                Assert.True(scope.IsDropDownOpen);
                Assert.Same(selectedItem, scope.SelectedItem);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void NewNotificationDoesNotTakeKeyboardFocusFromSearch()
    {
        RunSta(() =>
        {
            var data = new NotificationInboxData();
            var selected = new NotificationInboxItem(new NotificationRecordDto
            {
                NotificationId = "notice-existing",
                Title = "当前通知",
                Summary = "已有通知摘要"
            });
            data.NotificationInboxItems.Add(selected);
            data.SelectedNotification = selected;

            var view = new NotificationInboxView { DataContext = data };
            var window = new Window
            {
                Content = view,
                Width = 900,
                Height = 600,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                Opacity = 0.01
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                var search = Assert.IsType<TextBox>(view.FindName("NotificationInboxSearchTextBox"));
                var grid = Assert.IsType<DataGrid>(view.FindName("NotificationGrid"));
                grid.UpdateLayout();
                Assert.True(search.Focus());
                Keyboard.Focus(search);
                Assert.Same(search, Keyboard.FocusedElement);
                Assert.Same(selected, grid.SelectedItem);

                data.NotificationInboxItems.Insert(0, new NotificationInboxItem(new NotificationRecordDto
                {
                    NotificationId = "notice-new",
                    Title = "新到通知",
                    Summary = "后台增加的通知摘要"
                }));
                window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                grid.UpdateLayout();

                Assert.Same(search, Keyboard.FocusedElement);
                Assert.Equal("notice-new", data.NotificationInboxItems[0].NotificationId);
                Assert.Same(selected, grid.SelectedItem);
                Assert.Equal("notice-existing", ((NotificationInboxItem)grid.SelectedItem!).NotificationId);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void DenseNotificationTitleKeepsItsFullTextAvailableToMouseAndAutomation()
    {
        RunSta(() =>
        {
            const string title = "一个很长的通知标题，说明后台存档校验失败并保留完整信息";
            var data = new NotificationInboxData();
            var item = new NotificationInboxItem(new NotificationRecordDto
            {
                NotificationId = "notice-long-title",
                Title = title,
                Source = "存档校验",
                Summary = "标题在密集列表中单行显示。"
            });
            data.NotificationInboxItems.Add(item);

            var view = new NotificationInboxView { DataContext = data };
            var window = new Window
            {
                Content = view,
                Width = 900,
                Height = 600,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                Opacity = 0.01
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                var grid = Assert.IsType<DataGrid>(view.FindName("NotificationGrid"));
                grid.ScrollIntoView(item);
                window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                grid.UpdateLayout();
                var row = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(item));
                var titleColumn = Assert.IsType<DataGridTemplateColumn>(grid.Columns[1]);
                Assert.Equal("Title", titleColumn.SortMemberPath);
                Assert.Equal("Title", Assert.IsType<Binding>(titleColumn.ClipboardContentBinding).Path.Path);
                var titleCell = Assert.IsAssignableFrom<ContentPresenter>(titleColumn.GetCellContent(row));
                var titleText = Assert.IsType<TextBlock>(FindTextBlock(titleCell, title));
                var sourceText = Assert.IsType<TextBlock>(FindTextBlock(titleCell, "通知来源"));

                Assert.Equal(TextWrapping.NoWrap, titleText.TextWrapping);
                Assert.Equal(TextTrimming.CharacterEllipsis, titleText.TextTrimming);
                Assert.Equal(title, titleText.ToolTip);
                Assert.Equal(title, AutomationProperties.GetName(titleText));
                Assert.Equal("来源：存档校验", sourceText.Text);
                Assert.Equal("来源：存档校验", sourceText.ToolTip);
                Assert.Equal("通知来源", AutomationProperties.GetName(sourceText));
                Assert.Equal("存档校验", AutomationProperties.GetHelpText(sourceText));
                Assert.True(grid.EnableRowVirtualization);
                Assert.True(grid.EnableColumnVirtualization);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void CompactLayoutKeepsListOpenAndMakesDetailsAnExplicitToggle()
    {
        RunSta(() =>
        {
            var view = new NotificationInboxView { DataContext = new NotificationInboxData() };
            view.ApplyResponsiveLayout(744, 460);
            var details = Assert.IsType<Border>(view.FindName("NotificationInspectorCard"));
            var button = Assert.IsAssignableFrom<Button>(view.FindName("NotificationCompactDetailsButton"));
            var list = Assert.IsType<Border>(view.FindName("NotificationTableFrame"));
            var detailsRow = Assert.IsType<RowDefinition>(view.FindName("NotificationCompactInspectorRow"));

            Assert.Equal(Visibility.Collapsed, details.Visibility);
            Assert.Equal(Visibility.Visible, button.Visibility);
            Assert.Equal(1, Grid.GetRowSpan(list));

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
            Assert.Equal(Visibility.Visible, details.Visibility);
            Assert.Equal(150, detailsRow.Height.Value);
            Assert.Equal("收起详情", button.Content);

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
            Assert.Equal(Visibility.Collapsed, details.Visibility);
            Assert.Equal("查看详情", button.Content);
        });
    }

    [Fact]
    public void GameScopeUsesItsOwnRowInCompactAndWideLayouts()
    {
        RunSta(() =>
        {
            var view = new NotificationInboxView { DataContext = new NotificationInboxData() };
            var scope = Assert.IsType<ComboBox>(view.FindName("NotificationGameScopeComboBox"));
            var scopeActions = Assert.IsType<Grid>(view.FindName("NotificationScopeActionsGrid"));
            var actions = Assert.IsType<WrapPanel>(view.FindName("NotificationReadActions"));

            view.ApplyResponsiveLayout(744, 460);
            Assert.Equal(1, Grid.GetRow(scopeActions));
            Assert.Equal(0, Grid.GetRow(scope));
            Assert.Equal(0, Grid.GetRow(actions));
            Assert.Equal(2, Grid.GetColumn(actions));

            view.ApplyResponsiveLayout(520, 460);
            Assert.Equal(2, Grid.GetRow(scopeActions));
            Assert.Equal(1, Grid.GetRow(actions));
            Assert.Equal(3, Grid.GetColumnSpan(actions));

            view.ApplyResponsiveLayout(1200, 800);
            Assert.Equal(1, Grid.GetRow(scopeActions));
            Assert.Equal(0, Grid.GetRow(actions));
            Assert.Equal(2, Grid.GetColumn(actions));
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void ShellEquivalentNarrowInboxKeepsFiltersAndBatchScopeReachable(
        GameSaveCenterThemeMode themeMode)
    {
        RunSta(() =>
        {
            var probeRoot = Environment.GetEnvironmentVariable("GSC_NOTIFICATION_PROBE_ROOT");
            const string longGameName = "合成验收用超长游戏标题：星海档案馆的冬日航行、午夜观测站、旧大陆任务与离线存档纪念完整版";
            foreach (var (windowWidth, windowHeight, contentWidth, contentHeight) in new[]
                     {
                         (980, 640, 684d, 400d),
                         (1040, 700, 744d, 460d)
                     })
            {
                var data = new NotificationInboxData
                {
                    HasSelectedNotificationScopeGame = false,
                    NotificationScopeGameName = longGameName
                };
                for (var index = 0; index < 4; index++)
                {
                    var item = new NotificationInboxItem(new NotificationRecordDto
                    {
                        NotificationId = $"notice-shell-{index}",
                        Severity = index == 0 ? NotificationSeverity.Error : NotificationSeverity.Warning,
                        Title = index == 0
                            ? $"{longGameName} · 会话退出备份失败"
                            : $"演示游戏 {index + 1} · 后台存档检查完成",
                        Source = "游戏会话",
                        Summary = "已生成并保留后台任务摘要。",
                        GameId = $"synthetic-game-{index}",
                        CreatedUtc = DateTime.UtcNow.AddMinutes(-index * 5),
                        IsRead = index > 0
                    });
                    data.NotificationInboxItems.Add(item);
                }
                data.SelectedNotification = data.NotificationInboxItems[0];
                Assert.Equal(1, data.NotificationUnreadCount);
                Assert.Equal("最近 30 天 · 最多 500 条 · 未读 1 · 显示 4/4", data.NotificationInboxCountSummary);

                var view = new NotificationInboxView { DataContext = data };
                var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(
                    view,
                    glassEnabled: true,
                    strengthPercent: 78,
                    themeMode: themeMode,
                    highContrastOverride: false);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(
                    view.Resources,
                    palette,
                    glassEnabled: true,
                    motionEnabled: false);
                AdaptiveThemePaletteFactory.SetHighContrastActive(view, false);
                AdaptiveThemePaletteFactory.SetMotionEnabledActive(view, false);

                var window = new Window
                {
                    Content = view,
                    Width = contentWidth,
                    Height = contentHeight,
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    ShowActivated = false,
                    Opacity = 0.01
                };
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    var windowChromeWidth = Math.Max(0, window.ActualWidth - view.ActualWidth);
                    var windowChromeHeight = Math.Max(0, window.ActualHeight - view.ActualHeight);
                    window.Width += windowChromeWidth;
                    window.Height += windowChromeHeight;
                    window.UpdateLayout();
                    view.ApplyResponsiveLayout(contentWidth, contentHeight);
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();

                    var filterGrid = Assert.IsType<Grid>(view.FindName("NotificationFilterGrid"));
                    var searchHost = Assert.IsType<Grid>(view.FindName("NotificationInboxSearchHost"));
                    var scopeActions = Assert.IsType<Grid>(view.FindName("NotificationScopeActionsGrid"));
                    var search = Assert.IsType<TextBox>(view.FindName("NotificationInboxSearchTextBox"));
                    var severity = Assert.IsType<ComboBox>(view.FindName("NotificationSeverityFilterComboBox"));
                    var time = Assert.IsType<ComboBox>(view.FindName("NotificationTimeFilterComboBox"));
                    var scope = Assert.IsType<ComboBox>(view.FindName("NotificationGameScopeComboBox"));
                    var scopeDescription = Assert.IsType<TextBlock>(view.FindName("NotificationGameScopeDescription"));
                    var refresh = Assert.IsAssignableFrom<Button>(view.FindName("NotificationInboxRefreshButton"));
                    var compactDetails = Assert.IsAssignableFrom<Button>(view.FindName("NotificationCompactDetailsButton"));
                    var markSelected = Assert.IsAssignableFrom<Button>(view.FindName("NotificationMarkSelectedReadButton"));
                    var markVisible = Assert.IsAssignableFrom<Button>(view.FindName("NotificationMarkVisibleReadButton"));
                    var clearRead = Assert.IsAssignableFrom<Button>(view.FindName("NotificationClearReadButton"));
                    var grid = Assert.IsType<DataGrid>(view.FindName("NotificationGrid"));
                    var firstItem = data.NotificationInboxItems[0];

                    Assert.InRange(Math.Abs(view.ActualWidth - contentWidth), 0, 1);
                    Assert.InRange(Math.Abs(view.ActualHeight - contentHeight), 0, 1);
                    Assert.True(filterGrid.ActualWidth > 600, $"filter width={filterGrid.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    var denseFilterLayout = contentWidth >= 680 && contentWidth < 980;
                    Assert.Equal(0, Grid.GetRow(searchHost));
                    Assert.Equal(denseFilterLayout ? 0 : 1, Grid.GetRow(severity));
                    Assert.Equal(denseFilterLayout ? 0 : 1, Grid.GetRow(time));
                    Assert.Equal(denseFilterLayout ? 1 : 2, Grid.GetRow(scopeActions));
                    Assert.Equal(denseFilterLayout ? 1 : 0, Grid.GetColumn(severity));
                    Assert.Equal(denseFilterLayout ? 2 : 1, Grid.GetColumn(time));
                    Assert.Equal(denseFilterLayout ? 1 : 5, Grid.GetColumnSpan(searchHost));
                    Assert.True(search.IsVisible && search.ActualWidth >= 250, $"search={search.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    Assert.True(severity.IsVisible && severity.ActualWidth >= 120, $"severity={severity.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    Assert.True(time.IsVisible && time.ActualWidth >= 120, $"time={time.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    Assert.True(scope.IsVisible && scope.ActualWidth >= 160, $"scope={scope.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    Assert.True(markSelected.IsVisible && markVisible.IsVisible && clearRead.IsVisible);
                    Assert.True(refresh.IsVisible && compactDetails.IsVisible);
                    Assert.Equal("选择游戏后可以按稳定 ID 查看对应通知。", scopeDescription.Text);
                    Assert.Equal(scopeDescription.Text, scopeDescription.ToolTip);
                    Assert.Equal("通知游戏范围说明", AutomationProperties.GetName(scopeDescription));
                    Assert.Equal(scopeDescription.Text, AutomationProperties.GetHelpText(scopeDescription));
                    Assert.True(scopeDescription.ActualWidth >= filterGrid.ActualWidth - 20,
                        $"scope description={scopeDescription.ActualWidth:0.##} at {windowWidth}x{windowHeight}");
                    Assert.Equal("全部游戏", data.NotificationGameScopeFilter);

                    grid.ScrollIntoView(firstItem);
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();
                    var row = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(firstItem));
                    Assert.InRange(Math.Abs(row.ActualHeight - (denseFilterLayout ? 44 : 52)), 0, 1);
                    var titleCell = Assert.IsType<DataGridTemplateColumn>(grid.Columns[1]).GetCellContent(row);
                    Assert.NotNull(titleCell);
                    var titleText = Assert.IsType<TextBlock>(FindTextBlock(titleCell!, firstItem.Title));
                    Assert.Equal(firstItem.Title, titleText.ToolTip);
                    Assert.Equal(firstItem.Title, AutomationProperties.GetName(titleText));
                    var visibleRows = CountFullyVisibleRows(grid);
                    if (denseFilterLayout)
                        Assert.True(visibleRows >= 3, $"{windowWidth}x{windowHeight} should keep three complete rows visible in the dense compact layout; rows={visibleRows}, grid={grid.ActualWidth:0.##}x{grid.ActualHeight:0.##}");

                    CaptureNarrowNotificationProbe(
                        view,
                        probeRoot,
                        $"notifications-{themeMode.ToString().ToLowerInvariant()}-{windowWidth}x{windowHeight}-all-games.png");

                    scope.SelectedIndex = 1;
                    data.HasSelectedNotificationScopeGame = true;
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();
                    Assert.Contains(longGameName, scopeDescription.Text, StringComparison.Ordinal);
                    Assert.Equal(scopeDescription.Text, scopeDescription.ToolTip);
                    Assert.Equal(scopeDescription.Text, AutomationProperties.GetHelpText(scopeDescription));
                    var visibleScopeText = new FormattedText(
                        scopeDescription.Text,
                        scopeDescription.Language.GetSpecificCulture(),
                        scopeDescription.FlowDirection,
                        new Typeface(scopeDescription.FontFamily, scopeDescription.FontStyle, scopeDescription.FontWeight, scopeDescription.FontStretch),
                        scopeDescription.FontSize,
                        scopeDescription.Foreground,
                        VisualTreeHelper.GetDpi(scopeDescription).PixelsPerDip);
                    visibleScopeText.MaxTextWidth = scopeDescription.ActualWidth;
                    Assert.True(visibleScopeText.Height <= scopeDescription.ActualHeight + 1,
                        $"full current game label needs {visibleScopeText.Height:0.##} DIP high at {windowWidth}x{windowHeight}; available {scopeDescription.ActualHeight:0.##} DIP");
                    CaptureNarrowNotificationProbe(
                        view,
                        probeRoot,
                        $"notifications-{themeMode.ToString().ToLowerInvariant()}-{windowWidth}x{windowHeight}-long-current-game.png");

                    data.HasSelectedNotificationScopeGame = false;
                    data.NotificationInboxItems.Clear();
                    data.NotificationInboxHasNoFilterResults = true;
                    Assert.False(data.NotificationInboxHasNoRecords);
                    Assert.Equal(1, data.NotificationUnreadCount);
                    Assert.Equal("最近 30 天 · 最多 500 条 · 未读 1 · 显示 0/4", data.NotificationInboxCountSummary);
                    var noRecords = Assert.IsType<Border>(view.FindName("NotificationNoRecordsEmptyState"));
                    var noResults = Assert.IsType<Border>(view.FindName("NotificationNoResultsEmptyState"));
                    noResults.GetBindingExpression(UIElement.VisibilityProperty)?.UpdateTarget();
                    var viewAll = Assert.IsAssignableFrom<Button>(view.FindName("NotificationViewAllGamesButton"));
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();

                    Assert.Equal("当前游戏", data.NotificationGameScopeFilter);
                    Assert.Equal("当前没有已选游戏；此范围暂时为空。", scopeDescription.Text);
                    Assert.Equal(scopeDescription.Text, AutomationProperties.GetHelpText(scopeDescription));
                    Assert.Equal(Visibility.Collapsed, noRecords.Visibility);
                    Assert.Equal(Visibility.Visible, noResults.Visibility);
                    Assert.Equal(Visibility.Visible, viewAll.Visibility);
                    Assert.Same(data.ShowAllNotificationGamesCommand, viewAll.Command);
                    Assert.True(search.IsVisible && severity.IsVisible && time.IsVisible && scope.IsVisible);
                    Assert.True(markSelected.IsVisible && markVisible.IsVisible && clearRead.IsVisible);
                    CaptureNarrowNotificationProbe(
                        view,
                        probeRoot,
                        $"notifications-{themeMode.ToString().ToLowerInvariant()}-{windowWidth}x{windowHeight}-no-current-game.png");

                    if (!string.IsNullOrWhiteSpace(probeRoot))
                    {
                        Directory.CreateDirectory(probeRoot);
                        var metrics = FormattableString.Invariant(
                            $"{themeMode} window={windowWidth}x{windowHeight} content={view.ActualWidth:0.##}x{view.ActualHeight:0.##} grid={grid.ActualWidth:0.##}x{grid.ActualHeight:0.##} visibleRows={visibleRows} search={search.ActualWidth:0.##} severity={severity.ActualWidth:0.##} time={time.ActualWidth:0.##} scope={scope.ActualWidth:0.##} actions={markSelected.ActualWidth:0.##}/{markVisible.ActualWidth:0.##}/{clearRead.ActualWidth:0.##}");
                        File.AppendAllText(Path.Combine(probeRoot, "notification-layout-metrics.txt"), metrics + Environment.NewLine);
                    }
                }
                finally
                {
                    window.Close();
                }
            }
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void CompactHostColumnFitKeepsAutoScrollAvailable(GameSaveCenterThemeMode themeMode)
    {
        RunSta(() =>
        {
            var probeRoot = Environment.GetEnvironmentVariable("GSC_NOTIFICATION_PROBE_ROOT");
            foreach (var contentWidth in new[] { 800d, 684d })
            {
                var data = new NotificationInboxData
                {
                    HasSelectedNotificationScopeGame = false,
                    NotificationScopeGameName = "合成验收游戏：长标题与后台存档摘要"
                };
                for (var index = 0; index < 20; index++)
                {
                    data.NotificationInboxItems.Add(new NotificationInboxItem(new NotificationRecordDto
                    {
                        NotificationId = $"notice-column-fit-{index}",
                        Severity = index == 0 ? NotificationSeverity.Error : NotificationSeverity.Success,
                        Title = index == 0 ? "后台存档检查未完成" : $"合成游戏 {index + 1} · 存档摘要已生成",
                        Source = "游戏会话",
                        Summary = "后台检查已结束，完整摘要和时间保留在通知详情中。",
                        GameId = $"synthetic-game-{index % 2}",
                        CreatedUtc = DateTime.UtcNow.AddMinutes(-index * 5),
                        IsRead = index > 0
                    }));
                }
                data.SelectedNotification = data.NotificationInboxItems[0];

                var view = new NotificationInboxView { DataContext = data };
                var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(
                    view,
                    glassEnabled: true,
                    strengthPercent: 78,
                    themeMode: themeMode,
                    highContrastOverride: false);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(
                    view.Resources,
                    palette,
                    glassEnabled: true,
                    motionEnabled: false);
                AdaptiveThemePaletteFactory.SetHighContrastActive(view, false);
                AdaptiveThemePaletteFactory.SetMotionEnabledActive(view, false);

                var window = new Window
                {
                    Content = view,
                    Width = contentWidth,
                    Height = 560,
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    ShowActivated = false,
                    Opacity = 0.01
                };
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    view.ApplyResponsiveLayout(contentWidth, 560);
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();

                    var grid = Assert.IsType<DataGrid>(view.FindName("NotificationGrid"));
                    var scrollViewer = Assert.Single(FindVisualChildren<ScrollViewer>(grid));
                    grid.UpdateLayout();
                    Assert.Equal(7, grid.Columns.Count);
                    Assert.Equal(ScrollBarVisibility.Auto, grid.HorizontalScrollBarVisibility);
                    Assert.True(grid.EnableRowVirtualization);
                    Assert.True(grid.EnableColumnVirtualization);
                    var stateColumn = grid.Columns[6];

                    CaptureNarrowNotificationProbe(
                        view,
                        probeRoot,
                        $"notification-columns-{themeMode.ToString().ToLowerInvariant()}-{contentWidth:0}x560.png");

                    if (!string.IsNullOrWhiteSpace(probeRoot))
                    {
                        Directory.CreateDirectory(probeRoot);
                        var metrics = FormattableString.Invariant(
                            $"{themeMode} content={contentWidth:0} grid={grid.ActualWidth:0.##} extent={scrollViewer.ExtentWidth:0.##} viewport={scrollViewer.ViewportWidth:0.##} horizontal={scrollViewer.ComputedHorizontalScrollBarVisibility} columns={grid.Columns.Sum(column => column.ActualWidth):0.##} readState={stateColumn.ActualWidth:0.##}");
                        File.AppendAllText(Path.Combine(probeRoot, "notification-column-fit-metrics.txt"), metrics + Environment.NewLine);
                    }

                    Assert.True(stateColumn.ActualWidth >= 70,
                        $"read-state column width={stateColumn.ActualWidth:0.##} at content width={contentWidth:0}");
                    var stateHeader = Assert.Single(
                        FindVisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid),
                        header => ReferenceEquals(header.Column, stateColumn));
                    var stateHeaderText = Assert.Single(
                        FindVisualChildren<TextBlock>(stateHeader),
                        text => string.Equals(text.Text, "状态", StringComparison.Ordinal));
                    var firstItem = data.NotificationInboxItems[0];
                    grid.ScrollIntoView(firstItem);
                    window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                    window.UpdateLayout();
                    grid.UpdateLayout();
                    var row = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(firstItem));
                    var stateCell = Assert.IsAssignableFrom<FrameworkElement>(stateColumn.GetCellContent(row));
                    var stateText = Assert.Single(
                        FindVisualChildren<TextBlock>(stateCell),
                        text => string.Equals(text.Text, firstItem.ReadStateDisplay, StringComparison.Ordinal));
                    Assert.Equal(firstItem.ReadStateDisplay, stateText.Text);

                    if (contentWidth < 800)
                    {
                        Assert.Equal(Visibility.Visible, scrollViewer.ComputedHorizontalScrollBarVisibility);
                        Assert.True(scrollViewer.ExtentWidth > scrollViewer.ViewportWidth + 1,
                            $"narrow fallback should scroll horizontally: extent={scrollViewer.ExtentWidth:0.##}, viewport={scrollViewer.ViewportWidth:0.##}");
                        scrollViewer.ScrollToHorizontalOffset(scrollViewer.ScrollableWidth);
                        window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                        window.UpdateLayout();
                        grid.UpdateLayout();
                        row = Assert.IsType<DataGridRow>(grid.ItemContainerGenerator.ContainerFromItem(firstItem));
                        stateCell = Assert.IsAssignableFrom<FrameworkElement>(stateColumn.GetCellContent(row));
                        stateText = Assert.Single(
                            FindVisualChildren<TextBlock>(stateCell),
                            text => string.Equals(text.Text, firstItem.ReadStateDisplay, StringComparison.Ordinal));
                    }

                    static Rect BoundsInAncestor(FrameworkElement element, System.Windows.Media.Visual ancestor)
                        => element.TransformToAncestor(ancestor).TransformBounds(new Rect(new Point(), element.RenderSize));

                    var headerBounds = BoundsInAncestor(stateHeaderText, grid);
                    var stateBounds = BoundsInAncestor(stateText, grid);
                    Assert.True(headerBounds.Left >= -1 && headerBounds.Right <= scrollViewer.ViewportWidth + 1,
                        $"state header must fit after horizontal positioning: bounds={headerBounds}, viewport={scrollViewer.ViewportWidth:0.##}, content={contentWidth:0}");
                    Assert.True(stateBounds.Left >= -1 && stateBounds.Right <= scrollViewer.ViewportWidth + 1,
                        $"read state must fit after horizontal positioning: bounds={stateBounds}, viewport={scrollViewer.ViewportWidth:0.##}, content={contentWidth:0}");

                    if (contentWidth < 800)
                    {
                        CaptureNarrowNotificationProbe(
                            view,
                            probeRoot,
                            $"notification-columns-{themeMode.ToString().ToLowerInvariant()}-{contentWidth:0}x560-status-visible-after-scroll.png");
                    }
                }
                finally
                {
                    window.Close();
                }
            }
        });
    }

    [Fact]
    public void ReadActionsUseBoundCommandsAndExposeTheirSafetyScopeToAutomation()
    {
        RunSta(() =>
        {
            var data = new NotificationInboxData();
            data.SelectedNotification = new NotificationInboxItem(new NotificationRecordDto
            {
                NotificationId = "notice-1",
                IssueKey = "issue-1",
                OccurrenceCount = 2,
                GameId = "playnite-game-1",
                TaskId = "task-1",
                FirstTaskId = "task-original",
                Title = "任务失败",
                Summary = "保留的通知摘要"
            });
            var view = new NotificationInboxView { DataContext = data };
            var window = new Window
            {
                Content = view,
                Width = 744,
                Height = 460,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                Opacity = 0.01
            };

            try
            {
                window.Show();
                window.UpdateLayout();
                window.Dispatcher.Invoke(DispatcherPriority.DataBind, new Action(() => { }));
                view.ApplyResponsiveLayout(744, 460);

                var actionBar = Assert.IsType<WrapPanel>(view.FindName("NotificationReadActions"));
                var markSelected = Assert.IsAssignableFrom<Button>(view.FindName("NotificationMarkSelectedReadButton"));
                var markVisible = Assert.IsAssignableFrom<Button>(view.FindName("NotificationMarkVisibleReadButton"));
                var clearRead = Assert.IsAssignableFrom<Button>(view.FindName("NotificationClearReadButton"));
                var noRecords = Assert.IsType<Border>(view.FindName("NotificationNoRecordsEmptyState"));
                var noResults = Assert.IsType<Border>(view.FindName("NotificationNoResultsEmptyState"));
                var openGame = Assert.IsAssignableFrom<Button>(view.FindName("NotificationOpenGameButton"));
                var openTask = Assert.IsAssignableFrom<Button>(view.FindName("NotificationOpenTaskButton"));
                var openFirstTask = Assert.IsAssignableFrom<Button>(view.FindName("NotificationOpenFirstTaskButton"));
                var detailTime = Assert.IsType<TextBlock>(view.FindName("NotificationDetailTime"));
                detailTime.GetBindingExpression(TextBlock.TextProperty)?.UpdateTarget();
                BindingOperations.GetBindingExpression(detailTime, AutomationProperties.HelpTextProperty)?.UpdateTarget();
                Assert.Equal(data.SelectedNotification!.CreatedRelativeDisplay, detailTime.Text);
                Assert.Equal(data.SelectedNotification.CreatedFullDisplay, AutomationProperties.GetHelpText(detailTime));
                markSelected.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();
                markVisible.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();
                clearRead.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();
                openGame.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();
                openTask.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();
                openFirstTask.GetBindingExpression(Button.CommandProperty)?.UpdateTarget();

                var scopeActions = Assert.IsType<Grid>(view.FindName("NotificationScopeActionsGrid"));
                Assert.Equal(1, Grid.GetRow(scopeActions));
                Assert.Equal(0, Grid.GetRow(actionBar));
                Assert.Equal(2, Grid.GetColumn(actionBar));
                Assert.Equal(markSelected.Margin, markVisible.Margin);
                Assert.Equal(markVisible.Margin, clearRead.Margin);
                Assert.Equal(markSelected.MinHeight, markVisible.MinHeight);
                Assert.Equal(markVisible.MinHeight, clearRead.MinHeight);
                Assert.Equal(VerticalAlignment.Center, markSelected.VerticalAlignment);
                Assert.Equal(VerticalAlignment.Center, markVisible.VerticalAlignment);
                Assert.Equal(VerticalAlignment.Center, clearRead.VerticalAlignment);
                Assert.Equal(1, Grid.GetColumnSpan(noRecords));
                Assert.Equal(1, Grid.GetColumnSpan(noResults));
                Assert.Same(view.FindResource("GscRedesignEmptyStateSurface"), noRecords.Style);
                Assert.Same(view.FindResource("GscRedesignEmptyStateSurface"), noResults.Style);
                Assert.True(ReferenceEquals(data.MarkSelectedNotificationReadCommand, markSelected.Command), "Selected-read command binding");
                Assert.True(ReferenceEquals(data.MarkVisibleNotificationsReadCommand, markVisible.Command), "Visible-read command binding");
                Assert.True(ReferenceEquals(data.ClearReadNotificationRecordsCommand, clearRead.Command), "Clear-read command binding");
                Assert.True(ReferenceEquals(data.OpenSelectedNotificationGameCommand, openGame.Command), "Open-game command binding");
                Assert.True(ReferenceEquals(data.OpenSelectedNotificationTaskCommand, openTask.Command), "Open-task command binding");
                Assert.True(ReferenceEquals(data.OpenSelectedNotificationFirstTaskCommand, openFirstTask.Command), "Open-first-task command binding");
                Assert.Equal("标记所选通知为已读", AutomationProperties.GetName(markSelected));
                Assert.Contains("被筛除的通知保持原状态", AutomationProperties.GetHelpText(markVisible));
                Assert.Contains("不会删除任务、审计日志或恢复证据", AutomationProperties.GetHelpText(clearRead));
                Assert.Contains("稳定游戏 ID", AutomationProperties.GetHelpText(openGame));
                Assert.Contains("任务稳定 ID", AutomationProperties.GetHelpText(openTask));
                Assert.Equal(Visibility.Visible, openGame.Visibility);
                Assert.Equal(Visibility.Visible, openTask.Visibility);
                Assert.Equal(Visibility.Visible, openFirstTask.Visibility);

                markSelected.Command.Execute(null);
                markVisible.Command.Execute(null);
                clearRead.Command.Execute(null);
                Assert.Equal(1, data.MarkSelectedExecutions);
                Assert.Equal(1, data.MarkVisibleExecutions);
                Assert.Equal(1, data.ClearReadExecutions);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null)
            throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    private static TextBlock? FindTextBlock(DependencyObject parent, string automationName)
    {
        if (parent is TextBlock textBlock
            && string.Equals(AutomationProperties.GetName(textBlock), automationName, StringComparison.Ordinal))
            return textBlock;

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var found = FindTextBlock(VisualTreeHelper.GetChild(parent, index), automationName);
            if (found != null) return found;
        }

        return null;
    }

    private static int CountFullyVisibleRows(DataGrid grid)
    {
        var count = 0;
        foreach (var row in FindVisualChildren<DataGridRow>(grid))
        {
            if (!row.IsVisible || row.ActualHeight <= 0) continue;
            var bounds = row.TransformToAncestor(grid).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
            if (bounds.Top >= 0 && bounds.Bottom <= grid.ActualHeight + 1)
                count++;
        }
        return count;
    }

    private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T typed) yield return typed;
            foreach (var descendant in FindVisualChildren<T>(child)) yield return descendant;
        }
    }

    private static void CaptureNarrowNotificationProbe(FrameworkElement view, string? probeRoot, string fileName)
    {
        if (string.IsNullOrWhiteSpace(probeRoot)) return;
        var root = Path.GetFullPath(probeRoot);
        var allowedRoot = Path.GetFullPath(Path.Combine(TestRepositoryContext.Root, ".tmp")) + Path.DirectorySeparatorChar;
        Assert.StartsWith(allowedRoot, root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        Directory.CreateDirectory(root);
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(view.ActualWidth)),
            Math.Max(1, (int)Math.Ceiling(view.ActualHeight)),
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(root, fileName));
        encoder.Save(stream);
    }

    private sealed class NotificationInboxData : INotifyPropertyChanged
    {
        private string notificationGameScopeFilter = "全部游戏";
        public int MarkSelectedExecutions { get; private set; }
        public int MarkVisibleExecutions { get; private set; }
        public int ClearReadExecutions { get; private set; }
        public ObservableCollection<NotificationInboxItem> NotificationInboxItems { get; } = new ObservableCollection<NotificationInboxItem>();
        public string[] NotificationSeverityOptions { get; } = new[] { "全部级别", "错误", "警告", "成功", "信息" };
        public string[] NotificationTimeOptions { get; } = new[] { "全部时间", "最近24小时", "最近7天", "最近30天" };
        public string[] NotificationGameScopeOptions { get; } = new[] { "全部游戏", "当前游戏" };
        public NotificationInboxItem? SelectedNotification { get; set; }
        public string NotificationSeverityFilter { get; set; } = "全部级别";
        public string NotificationTimeFilter { get; set; } = "全部时间";
        public string NotificationGameScopeFilter
        {
            get => notificationGameScopeFilter;
            set
            {
                if (notificationGameScopeFilter == value) return;
                notificationGameScopeFilter = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationGameScopeFilter)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanShowAllGamesFromNotificationEmptyState)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationGameScopeDescription)));
            }
        }
        private bool hasSelectedNotificationScopeGame = true;
        public string NotificationScopeGameName { get; set; } = "测试游戏";
        public string NotificationGameScopeDescription => HasSelectedNotificationScopeGame
            ? $"当前游戏：{NotificationScopeGameName} · 使用 Playnite 游戏 ID 匹配"
            : NotificationGameScopeFilter == "当前游戏"
                ? "当前没有已选游戏；此范围暂时为空。"
                : "选择游戏后可以按稳定 ID 查看对应通知。";
        public bool HasSelectedNotificationScopeGame
        {
            get => hasSelectedNotificationScopeGame;
            set
            {
                if (hasSelectedNotificationScopeGame == value) return;
                hasSelectedNotificationScopeGame = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasSelectedNotificationScopeGame)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationGameScopeDescription)));
            }
        }
        public bool CanShowAllGamesFromNotificationEmptyState => NotificationGameScopeFilter == "当前游戏";
        public System.Windows.Input.ICommand ShowAllNotificationGamesCommand { get; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public string NotificationInboxSearchText { get; set; } = string.Empty;
        private int totalNotificationRecords;
        private int totalUnreadNotifications;
        public int NotificationUnreadCount => totalUnreadNotifications;
        public string NotificationInboxCountSummary => totalNotificationRecords == 0
            ? "最近 30 天 · 暂无记录"
            : $"最近 30 天 · 最多 500 条 · 未读 {NotificationUnreadCount} · 显示 {NotificationInboxItems.Count}/{totalNotificationRecords}";
        public bool NotificationInboxHasNoRecords => totalNotificationRecords == 0;
        public bool NotificationInboxHasNoFilterResults { get; set; }
        public string NotificationInboxErrorMessage => string.Empty;
        public bool HasNotificationInboxError => false;
        private string loadStatus = string.Empty;
        public string NotificationInboxLoadStatus
        {
            get => loadStatus;
            set
            {
                loadStatus = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationInboxLoadStatus)));
            }
        }
        public bool HasSelectedNotificationGameId => !string.IsNullOrWhiteSpace(SelectedNotification?.GameId);
        public bool HasSelectedNotificationTaskId => !string.IsNullOrWhiteSpace(SelectedNotification?.TaskId);
        public bool HasSelectedNotificationFirstTaskId => SelectedNotification?.HasIssue == true
            && !string.IsNullOrWhiteSpace(SelectedNotification.FirstTaskId)
            && !string.Equals(SelectedNotification.FirstTaskId, SelectedNotification.TaskId, StringComparison.Ordinal);
        public string NotificationContextMessage => "这条通知保留了摘要。";
        public System.Windows.Input.ICommand RefreshNotificationInboxCommand { get; } = new RelayCommand(_ => { });
        public System.Windows.Input.ICommand MarkSelectedNotificationReadCommand { get; }
        public System.Windows.Input.ICommand MarkVisibleNotificationsReadCommand { get; }
        public System.Windows.Input.ICommand ClearReadNotificationRecordsCommand { get; }
        public System.Windows.Input.ICommand OpenSelectedNotificationGameCommand { get; } = new RelayCommand(_ => { });
        public System.Windows.Input.ICommand OpenSelectedNotificationTaskCommand { get; } = new RelayCommand(_ => { });
        public System.Windows.Input.ICommand OpenSelectedNotificationFirstTaskCommand { get; } = new RelayCommand(_ => { });

        public NotificationInboxData()
        {
            NotificationInboxItems.CollectionChanged += (_, args) =>
            {
                if (args.NewItems != null)
                {
                    foreach (NotificationInboxItem item in args.NewItems)
                    {
                        totalNotificationRecords++;
                        if (!item.Record.IsRead)
                            totalUnreadNotifications++;
                    }
                }
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationInboxHasNoRecords)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationUnreadCount)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotificationInboxCountSummary)));
            };
            MarkSelectedNotificationReadCommand = new RelayCommand(_ => MarkSelectedExecutions++);
            MarkVisibleNotificationsReadCommand = new RelayCommand(_ => MarkVisibleExecutions++);
            ClearReadNotificationRecordsCommand = new RelayCommand(_ => ClearReadExecutions++);
            ShowAllNotificationGamesCommand = new RelayCommand(_ => NotificationGameScopeFilter = "全部游戏");
        }
    }
}

[CollectionDefinition("NotificationInboxWpf", DisableParallelization = true)]
public sealed class NotificationInboxWpfCollection
{
}
