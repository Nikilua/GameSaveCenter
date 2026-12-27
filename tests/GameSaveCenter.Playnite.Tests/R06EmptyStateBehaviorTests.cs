using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Views;
using Xunit;
using WorkspaceStatePresenter = GameSaveCenter.Playnite.Controls.WorkspaceStatePresenter;

namespace GameSaveCenter.Playnite.Tests;

public sealed class R06EmptyStateBehaviorTests
{
    [Fact]
    public void HistoryHitTestResolvesInlineTextOnlyToItsOwnButton()
    {
        RunSta(() =>
        {
            var run = new System.Windows.Documents.Run("选择游戏");
            var label = new TextBlock(new System.Windows.Documents.Bold(run));
            var owner = new Button { Content = label };
            var sibling = new Button { Content = "刷新" };
            var panel = new StackPanel { Children = { owner, sibling } };
            panel.Measure(new Size(320, 200));
            panel.Arrange(new Rect(0, 0, 320, 200));
            Assert.True(RealHostUiAuditService.HistoryHitBelongsTo(owner, run));
            Assert.True(RealHostUiAuditService.HistoryHitBelongsTo(owner, owner));
            Assert.False(RealHostUiAuditService.HistoryHitBelongsTo(sibling, run));
            Assert.False(RealHostUiAuditService.HistoryHitBelongsTo(owner, null));
        });
    }

    [Fact]
    public void EmptyHistoryCanReachLastHeaderAndRestoresVirtualizationWithRows()
    {
        RunSta(() =>
        {
            var state = new SavePageState();
            var view = new SaveCenterView { DataContext = state };
            var window = new Window { Width = 600, Height = 550, Content = view, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
            try
            {
                window.Show();
                view.ApplyResponsiveLayout(600, 550);
                PumpLayout(window);
                var grid = (DataGrid)view.FindName("SaveHistoryGrid");
                var scroll = Assert.IsType<ScrollViewer>(grid.Template.FindName("DG_ScrollViewer", grid));
                var headers = Assert.IsType<DataGridColumnHeadersPresenter>(scroll.Template.FindName("PART_ColumnHeadersPresenter", scroll));
                var last = grid.Columns.Single(column => Equals(column.Header, "大小"));
                Assert.True(scroll.ScrollableWidth > 0);
                scroll.ScrollToRightEnd();
                PumpLayout(window);
                var header = Assert.IsType<DataGridColumnHeader>(headers.ItemContainerGenerator.ContainerFromIndex(grid.Columns.IndexOf(last)));
                Assert.InRange(header.TranslatePoint(new Point(), grid).X + header.ActualWidth, grid.ActualWidth - 2, grid.ActualWidth + 2);
                var extent = scroll.ExtentWidth;
                last.Visibility = Visibility.Collapsed;
                PumpLayout(window);
                Assert.True(scroll.ExtentWidth < extent);
                last.Visibility = Visibility.Visible;
                state.Backups.Add(new BackupVersionDto { BackupId = "loaded" });
                PumpLayout(window);
                Assert.True(scroll.CanContentScroll);
                Assert.True(grid.EnableRowVirtualization && grid.EnableColumnVirtualization);
                Assert.Equal(0, ((ItemsPresenter)scroll.Content).MinWidth);
                state.Backups.Clear();
                PumpLayout(window);
                Assert.True(scroll.ScrollableWidth > 0);
                var extra = new DataGridTextColumn { Header = "附加列", Width = new DataGridLength(120) };
                grid.Columns.Add(extra);
                PumpLayout(window);
                Assert.Equal(extent + extra.ActualWidth, scroll.ExtentWidth, 1);
                extra.Width = new DataGridLength(160);
                PumpLayout(window);
                Assert.Equal(extent + extra.ActualWidth, scroll.ExtentWidth, 1);
                grid.Columns.Remove(extra);
                PumpLayout(window);
                Assert.Equal(extent, scroll.ExtentWidth, 1);
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaveTablesKeepHeadersAndSeparateLoadingEmptyCompletedAndFailureStates(bool dark)
    {
        RunSta(() =>
        {
            var state = new SavePageState();
            var view = new SaveCenterView { DataContext = state };
            var mode = dark ? GameSaveCenter.Playnite.Settings.GameSaveCenterThemeMode.Dark : GameSaveCenter.Playnite.Settings.GameSaveCenterThemeMode.Light;
            GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, mode, false), true, true);
            var window = new Window
            {
                Width = 1040,
                Height = 700,
                Content = view,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                PumpLayout(window);

                var history = (DataGrid)view.FindName("SaveHistoryGrid")!;
                var candidates = (DataGrid)view.FindName("SaveCandidateGrid")!;
                var historyEmptySurface = (Border)view.FindName("SaveHistoryEmptyStateSurface")!;
                var historyEmpty = (TextBlock)view.FindName("SaveHistoryEmptyStateText")!;
                var historyScanButton = (Button)view.FindName("SaveHistoryEmptyStateScanButton")!;
                var footer = (Grid)view.FindName("SaveHistoryFooterGrid")!;
                var jumps = ((WrapPanel)view.FindName("SaveHistoryFooterActions")!).Children.OfType<Button>()
                    .Where(button => button.Content is "最近版本" or "较早版本").ToArray();
                Assert.Equal(2, jumps.Length);
                var historyNoResults = (Border)view.FindName("SaveHistoryNoResultsEmptyState")!;
                var clearHistoryFilters = (Button)view.FindName("SaveHistoryClearFiltersButton")!;
                var candidateEmpty = (TextBlock)view.FindName("SaveCandidateEmptyStateText")!;
                var historyPresenter = (WorkspaceStatePresenter)view.FindName("SaveHistoryStatePresenter")!;
                var candidatePresenter = (WorkspaceStatePresenter)view.FindName("SaveCandidateStatePresenter")!;

                Assert.Equal(7, history.Columns.Count);
                Assert.Equal(4, candidates.Columns.Count);
                Assert.Equal(new[] { "时间", "类型", "文件数", "大小", "设备", "备注", "状态" }, history.Columns.Select(column => column.Header).ToArray());
                Assert.Equal(new[] { "可信度", "状态", "路径", "依据" }, candidates.Columns.Select(column => column.Header).ToArray());

                state.SetState("Loading", historyOverlay: true, candidateOverlay: true);
                PumpLayout(window);
                AssertBelowHeaders(history, historyPresenter);
                Assert.Equal(Visibility.Visible, historyPresenter.Visibility);
                Assert.Equal(Visibility.Visible, candidatePresenter.Visibility);
                Assert.Equal(Visibility.Collapsed, historyEmptySurface.Visibility);
                Assert.Equal(Visibility.Collapsed, candidateEmpty.Visibility);

                state.SetState("Empty", historyOverlay: false, candidateOverlay: false);
                PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, historyPresenter.Visibility);
                Assert.Equal(Visibility.Collapsed, candidatePresenter.Visibility);
                Assert.Equal(Visibility.Visible, historyEmptySurface.Visibility);
                Assert.Equal(Visibility.Collapsed, footer.Visibility);
                state.SelectGame(null);
                PumpLayout(window);
                Assert.Contains("选择游戏", historyEmpty.Text);
                Assert.Same(historyEmpty, AutomationProperties.GetLabeledBy(historyEmptySurface));
                Assert.False(historyScanButton.IsVisible);
                Assert.All(jumps, button => Assert.Equal(Visibility.Collapsed, button.Visibility));
                Assert.False(historyScanButton.Focus());
                AssertBelowHeaders(history, historyEmptySurface);
                state.SelectGame(new { Name = "测试游戏" });
                PumpLayout(window);
                Assert.True(historyScanButton.IsVisible);
                Assert.Contains("暂无存档历史", historyEmpty.Text);
                AssertBelowHeaders(history, historyEmptySurface, historyScanButton);
                window.Width = 760;
                window.Height = 540;
                view.ApplyResponsiveLayout(760, 540);
                PumpLayout(window);
                AssertBelowHeaders(history, historyEmptySurface, historyScanButton);
                var health = (TextBlock)view.FindName("SaveHistoryHealthText")!;
                var match = (TextBlock)view.FindName("SaveHistoryMatchText")!;
                state.SelectGame(new GameStatusDto { Name = "已匹配游戏", LudusaviMatched = true,
                    HealthState = "Risk", HealthSummary = "最近游玩后没有备份" });
                PumpLayout(window);
                Assert.Equal("健康度：风险", health.Text);
                Assert.Equal("最近游玩后没有备份", AutomationProperties.GetHelpText(health));
                Assert.Equal("规则已匹配", match.Text);
                Assert.Same(state.DetectPathsCommand, historyScanButton.Command);
                state.SetToolAvailable(true);
                PumpLayout(window);
                Assert.Equal("预览备份", historyScanButton.Content);
                Assert.Same(state.PreviewBackupCommand, historyScanButton.Command);
                Assert.Contains("预览", AutomationProperties.GetName(historyScanButton));
                Assert.Contains("不创建备份", AutomationProperties.GetHelpText(historyScanButton));
                AssertBelowHeaders(history, historyEmptySurface, historyScanButton);
                var preview = (Border)view.FindName("SaveBackupPreviewCard")!;
                Assert.False(preview.IsVisible);
                historyScanButton.Command!.Execute(null);
                PumpLayout(window);
                Assert.True(preview.IsVisible);
                Assert.Empty(state.Backups);
                state.SelectGame(new GameStatusDto { Name = "未匹配游戏", LudusaviMatched = false,
                    HealthSummary = "尚未识别存档规则" });
                PumpLayout(window);
                Assert.Equal("健康度：未知", health.Text);
                Assert.Equal("尚未识别存档规则", AutomationProperties.GetHelpText(health));
                Assert.Equal("规则未匹配", match.Text);
                AssertBelowHeaders(history, historyEmptySurface, historyScanButton);
                Assert.False(preview.IsVisible);
                Assert.Equal("立即扫描存档路径", historyScanButton.Content);
                Assert.Contains("扫描", AutomationProperties.GetName(historyScanButton));
                Assert.Same(state.DetectPathsCommand, historyScanButton.Command);
                window.Width = 1440;
                window.Height = 900;
                view.ApplyResponsiveLayout(1440, 900);
                PumpLayout(window);
                AssertBelowHeaders(history, historyEmptySurface, historyScanButton);
                var count = history.Columns.Single(column => Equals(column.Header, "文件数"));
                count.Width = new DataGridLength(64);
                PumpLayout(window);
                var label = FindCountLabel(history);
                Assert.NotNull(label);
                var measure = new TextBlock { Text = label!.Text, FontFamily = label.FontFamily,
                    FontWeight = label.FontWeight, FontSize = label.FontSize };
                measure.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.True(label.ActualWidth + 0.5 >= measure.DesiredSize.Width,
                    $"文件数 header: available={label.ActualWidth}, required={measure.DesiredSize.Width}");
                window.Width = 1040;
                window.Height = 700;
                view.ApplyResponsiveLayout(1040, 700);
                PumpLayout(window);
                Assert.Equal(Visibility.Visible, historyScanButton.Visibility);
                Assert.Same(state.DetectPathsCommand, historyScanButton.Command);
                Assert.Contains("不创建备份", AutomationProperties.GetHelpText(historyScanButton));
                Assert.Equal(Visibility.Visible, candidateEmpty.Visibility);
                Assert.Contains("首次读取为空", candidateEmpty.Text);

                state.SetState("Ready", historyOverlay: false, candidateOverlay: false);
                PumpLayout(window);
                Assert.Equal(Visibility.Visible, candidateEmpty.Visibility);
                Assert.Contains("候选处理完成", candidateEmpty.Text);

                state.SetState("Error", historyOverlay: true, candidateOverlay: true);
                PumpLayout(window);
                AssertBelowHeaders(history, historyPresenter, RetryButton(historyPresenter));
                var tabs = (TabControl)view.FindName("SaveWorkspaceTabs")!;
                tabs.SelectedIndex = 1;
                PumpLayout(window);
                AssertBelowHeaders(candidates, candidatePresenter, RetryButton(candidatePresenter));
                tabs.SelectedIndex = 0;
                PumpLayout(window);
                Assert.Equal(Visibility.Visible, historyPresenter.Visibility);
                Assert.Equal(Visibility.Collapsed, footer.Visibility);
                Assert.Equal(Visibility.Visible, candidatePresenter.Visibility);
                Assert.Equal(Visibility.Collapsed, historyEmptySurface.Visibility);
                Assert.Equal(Visibility.Collapsed, candidateEmpty.Visibility);

                Assert.Same(state.LoadDetailsCommand, historyPresenter.RetryCommand);
                Assert.Same(state.LoadDetailsCommand, candidatePresenter.RetryCommand);
                historyPresenter.RetryCommand!.Execute(null);
                Assert.Equal(1, state.RetryCount);
                for (var index = 0; index < 80; index++) state.Backups.Add(new BackupVersionDto { BackupId = "transition-" + index });
                state.SetState("Ready", false, false);
                view.ApplyResponsiveLayout(1040, 700);
                PumpLayout(window);
                var scroll = FindScroll(history);
                Assert.True(scroll.ViewportHeight > 0 && scroll.ScrollableHeight > 0);
                scroll.ScrollToEnd(); PumpLayout(window);
                Assert.True(scroll.VerticalOffset >= scroll.ScrollableHeight - 1);
                state.Backups.Clear();
                state.SetState("Empty", false, false); PumpLayout(window);
                Assert.True(scroll.VerticalOffset <= scroll.ScrollableHeight + 1);
                Assert.True(scroll.ScrollableHeight <= 1, "Empty table must release the old scroll extent.");
                Assert.Equal(Visibility.Visible, historyEmptySurface.Visibility);
                state.SetState("Error", true, false); PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, historyEmptySurface.Visibility);
                Assert.Equal(Visibility.Visible, historyPresenter.Visibility);
                state.Backups.Add(new BackupVersionDto { BackupId = "cached" });
                state.SetState("Stale", false, false); PumpLayout(window);
                Assert.Single(history.Items.Cast<object>());
                Assert.Equal(Visibility.Collapsed, historyEmptySurface.Visibility);
                state.SetState("Ready", false, false); PumpLayout(window);
                Assert.True(scroll.ViewportHeight > 0 && scroll.VerticalOffset <= scroll.ScrollableHeight + 1);

                state.SetHistoryFilterEmpty(true);
                PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, footer.Visibility);
                Assert.Equal(Visibility.Collapsed, historyEmptySurface.Visibility);
                Assert.Equal(Visibility.Visible, historyNoResults.Visibility);
                Assert.All(jumps, button => Assert.Equal(Visibility.Collapsed, button.Visibility));
                AssertBelowHeaders(history, historyNoResults, clearHistoryFilters);
                Assert.Equal(Visibility.Visible, clearHistoryFilters.Visibility);
                Assert.Same(state.ClearBackupHistoryFiltersCommand, clearHistoryFilters.Command);
                Assert.Equal("清除存档历史筛选", AutomationProperties.GetName(clearHistoryFilters));
                Assert.True(clearHistoryFilters.Focus());
                Keyboard.Focus(clearHistoryFilters);
                Assert.Same(clearHistoryFilters, Keyboard.FocusedElement);
                state.SetState("Error", true, false);
                PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, historyNoResults.Visibility);
                Assert.Equal(Visibility.Visible, historyPresenter.Visibility);
                state.SetState("Ready", false, false);
                PumpLayout(window);
                Assert.Equal(Visibility.Visible, historyNoResults.Visibility);
                clearHistoryFilters.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, clearHistoryFilters));
                clearHistoryFilters.Command!.Execute(null);
                PumpLayout(window);
                Assert.Equal(1, state.ClearHistoryFiltersCount);
                Assert.Equal(Visibility.Visible, footer.Visibility);
                Assert.All(jumps, button => Assert.Equal(Visibility.Visible, button.Visibility));
                Assert.Equal(Visibility.Collapsed, historyNoResults.Visibility);
                Assert.True(history.IsKeyboardFocusWithin);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaveHistoryRecoveryStatesRemainReadableAndKeyboardReachableInNarrowThemes(bool dark)
    {
        RunSta(() =>
        {
            var state = new SavePageState();
            state.Backups.Add(new BackupVersionDto { BackupId = "narrow-filtered-history" });
            state.SetState("Ready", false, false);
            state.SetHistoryFilterEmpty(true);
            var view = new SaveCenterView { DataContext = state, Width = 760, Height = 640 };
            var mode = dark ? GameSaveCenter.Playnite.Settings.GameSaveCenterThemeMode.Dark : GameSaveCenter.Playnite.Settings.GameSaveCenterThemeMode.Light;
            GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, mode, false), true, true);
            var window = new Window { Width = 760, Height = 640, Content = view, ShowInTaskbar = false, WindowStyle = WindowStyle.None };

            try
            {
                window.Show();
                PumpLayout(window);

                var noResults = (Border)view.FindName("SaveHistoryNoResultsEmptyState")!;
                var clear = (Button)view.FindName("SaveHistoryClearFiltersButton")!;
                var firstEmpty = (Border)view.FindName("SaveHistoryEmptyStateSurface")!;
                Assert.Equal(Visibility.Visible, noResults.Visibility);
                Assert.Equal(Visibility.Collapsed, firstEmpty.Visibility);
                Assert.True(noResults.ActualWidth > 0 && noResults.ActualWidth <= 480);
                Assert.True(clear.IsEnabled && clear.IsTabStop);
                Assert.True(clear.Focus());
                Keyboard.Focus(clear);
                Assert.Same(clear, Keyboard.FocusedElement);

                clear.Command!.Execute(null);
                PumpLayout(window);
                Assert.Equal(Visibility.Collapsed, noResults.Visibility);

                state.Backups.Clear();
                state.SetState("Empty", false, false);
                PumpLayout(window);
                var scan = (Button)view.FindName("SaveHistoryEmptyStateScanButton")!;
                Assert.Equal(Visibility.Visible, firstEmpty.Visibility);
                Assert.True(scan.IsEnabled && scan.IsTabStop);
                Assert.True(firstEmpty.ActualWidth > 0 && firstEmpty.ActualWidth <= 480);
                Assert.Contains("不创建备份", AutomationProperties.GetHelpText(scan));
                view.Width = 390;
                view.Height = 380;
                state.SelectGame(new GameStatusDto { Name = "B - Wesnoth Bowman", HealthState = "Unknown" });
                var facts = (WrapPanel)view.FindName("SaveHistoryIdentityFacts")!;
                // Reserve the space taken by a loaded cover and the card padding.
                facts.MaxWidth = 320;
                view.ApplyResponsiveLayout(390, 380);
                PumpLayout(window);
                var health = (TextBlock)view.FindName("SaveHistoryHealthText")!;
                var match = (TextBlock)view.FindName("SaveHistoryMatchText")!;
                Assert.True(match.TranslatePoint(new Point(), facts).Y < health.TranslatePoint(new Point(0, health.ActualHeight), facts).Y,
                    $"The rule status wrapped below the health badge at {facts.ActualWidth} DIP.");
                var toggle = (CheckBox)view.FindName("HistoryEmptyFilters")!;
                var toolbar = (Border)view.FindName("SaveHistoryToolbarSurface")!;
                Assert.True(toggle.IsVisible);
                Assert.False(toolbar.IsVisible);
                var page = (ScrollViewer)view.FindName("SaveHistoryPageScrollViewer")!;
                page.ScrollToTop();
                PumpLayout(window);
                var bottom = scan.TranslatePoint(new Point(0, scan.ActualHeight), page).Y;
                Assert.InRange(bottom, scan.ActualHeight, page.ViewportHeight);
                DashboardView.FocusWorkspaceSearchTarget(GameSaveCenter.Playnite.ViewModels.WorkspaceKind.Saves,
                    _ => view, new TextBox());
                PumpLayout(window);
                Assert.True(toolbar.IsVisible);
                Assert.True(toggle.IsChecked);
                var search = (TextBox)view.FindName("SaveHistorySearchTextBox")!;
                Assert.Same(search, Keyboard.FocusedElement);
                view.Width = 760;
                view.ApplyResponsiveLayout(760, 380);
                PumpLayout(window);
                toggle.IsChecked = false;
                Assert.Same(search, Keyboard.FocusedElement);
                view.Width = 390;
                view.ApplyResponsiveLayout(390, 380);
                PumpLayout(window);
                Assert.True(toolbar.IsVisible);
                Assert.Same(search, Keyboard.FocusedElement);
                toggle.Focus();
                toggle.IsChecked = false;
                state.Backups.Add(new BackupVersionDto { BackupId = "first" });
                state.SetState("Ready", false, false);
                PumpLayout(window);
                Assert.False(toggle.IsVisible);
                Assert.True(toolbar.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SaveSourceUsesStateAwareRetryAndDoesNotUseBusyAsAnEmptySignal()
    {
        var root = FindRepositoryRoot();
        var view = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var state = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.WorkspaceStates.cs"));
        var implementation = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("SaveDetailsState", view);
        Assert.Contains("SaveHistoryStateOverlayVisible", view);
        Assert.Contains("SaveCandidateStateOverlayVisible", view);
        Assert.Contains("RetryCommand=\"{Binding LoadDetailsCommand}\"", view);
        Assert.Contains("CompleteSaveDetailsLoad();", implementation);
        Assert.Contains("FailSaveDetailsLoad(ex)", implementation);
        Assert.Contains("WorkspaceDataState.Error", state);
        Assert.Contains("WorkspaceDataState.Stale", state);
        Assert.DoesNotContain("DataTrigger Binding=\"{Binding IsBusy}\" Value=\"False\"", view);
    }

    private sealed class SavePageState : INotifyPropertyChanged
    {
        public int SaveTabIndex { get; set; }
        public ObservableCollection<BackupVersionDto> Backups { get; } = new ObservableCollection<BackupVersionDto>();
        public ObservableCollection<SavePathCandidateDto> SaveCandidates { get; } = new ObservableCollection<SavePathCandidateDto>();
        public object? SelectedGame { get; private set; } = new { Name = "测试游戏" };
        public void SelectGame(object? game)
        {
            SelectedGame = game;
            BackupPreview = new BackupPreviewDto();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackupPreview)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedGame)));
        }
        public object? SelectedBackup { get; set; }
        public object? SelectedCandidate { get; set; }
        public ICommand LoadDetailsCommand { get; }
        public string SaveDetailsState { get; private set; } = "Empty";
        public string SaveDetailsPresenterState => SaveDetailsState == "Stale" ? "Degraded" : SaveDetailsState;
        public string SaveDetailsStateTitle => SaveDetailsState == "Error" ? "存档列表读取失败" : "状态";
        public string SaveDetailsStateMessage => SaveDetailsState == "Error" ? "读取失败，请重试。" : string.Empty;
        public string SaveDetailsStateDetail => SaveDetailsState == "Error" ? "合成错误" : string.Empty;
        public bool SaveHistoryStateOverlayVisible { get; private set; }
        public bool SaveCandidateStateOverlayVisible { get; private set; }
        public bool SaveDetailsStaleVisible => SaveDetailsState == "Stale";
        public bool SaveHistoryHasNoRecords => SaveDetailsState == "Empty" || (SaveDetailsState == "Ready" && Backups.Count == 0);
        private bool hasNoFilterResults;
        public bool BackupHistoryHasNoFilterResults => hasNoFilterResults && (SaveDetailsState == "Ready" || SaveDetailsState == "Stale");
        public string SaveCandidateEmptyText { get; private set; } = "暂无待处理的存档路径候选\n首次读取为空；可以点击“立即扫描”重新检测候选目录。";
        public int RetryCount { get; private set; }
        public int ClearHistoryFiltersCount { get; private set; }
        public ICommand DetectPathsCommand { get; }
        public ICommand PreviewBackupCommand { get; }
        public BackupPreviewDto BackupPreview { get; private set; } = new BackupPreviewDto();
        public object Snapshot { get; private set; } = new { LudusaviAvailable = false };
        public void SetToolAvailable(bool available)
        {
            Snapshot = new { LudusaviAvailable = available };
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Snapshot)));
        }
        public ICommand ClearBackupHistoryFiltersCommand { get; }

        public SavePageState()
        {
            LoadDetailsCommand = new TestCommand(() => RetryCount++);
            DetectPathsCommand = new TestCommand(() => { });
            PreviewBackupCommand = new TestCommand(() =>
            {
                BackupPreview = new BackupPreviewDto { State = "Ready", Summary = "预计备份 1 个文件。" };
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackupPreview)));
            });
            ClearBackupHistoryFiltersCommand = new TestCommand(() =>
            {
                ClearHistoryFiltersCount++;
                hasNoFilterResults = false;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackupHistoryHasNoFilterResults)));
            });
        }

        public void SetHistoryFilterEmpty(bool value)
        {
            hasNoFilterResults = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackupHistoryHasNoFilterResults)));
        }

        public void SetState(string state, bool historyOverlay, bool candidateOverlay)
        {
            SaveDetailsState = state;
            SaveHistoryStateOverlayVisible = historyOverlay;
            SaveCandidateStateOverlayVisible = candidateOverlay;
            SaveCandidateEmptyText = state == "Empty"
                ? "暂无待处理的存档路径候选\n首次读取为空；可以点击“立即扫描”重新检测候选目录。"
                : "当前没有新的待处理存档路径候选\n候选处理完成或本次扫描没有新结果；可以点击“立即扫描”重新检测。";
            foreach (var name in new[]
            {
                nameof(SaveDetailsState), nameof(SaveDetailsPresenterState), nameof(SaveDetailsStateTitle),
                nameof(SaveDetailsStateMessage), nameof(SaveDetailsStateDetail), nameof(SaveHistoryStateOverlayVisible),
                nameof(SaveCandidateStateOverlayVisible), nameof(SaveDetailsStaleVisible), nameof(SaveCandidateEmptyText),
                nameof(SaveHistoryHasNoRecords), nameof(BackupHistoryHasNoFilterResults)
            })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class TestCommand : ICommand
    {
        private readonly Action execute;

        public TestCommand(Action execute) => this.execute = execute;

        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }
    }

    private static string FindRepositoryRoot()
        => TestRepositoryContext.Root;

    private static ButtonBase RetryButton(WorkspaceStatePresenter presenter) =>
        Assert.IsAssignableFrom<ButtonBase>(presenter.Template.FindName("RetryButton", presenter));

    private static void AssertBelowHeaders(DataGrid grid, FrameworkElement surface, ButtonBase? action = null)
    {
        Assert.True(surface.IsVisible, surface.Name);
        var scroll = FindScroll(grid);
        var headers = Assert.IsType<DataGridColumnHeadersPresenter>(
            scroll.Template.FindName("PART_ColumnHeadersPresenter", scroll));
        Assert.True(headers.ActualHeight > 0);
        var bottom = headers.TranslatePoint(new Point(0, headers.ActualHeight), grid).Y;
        var top = surface.TranslatePoint(new Point(), grid).Y;
        Assert.True(top >= bottom + 8, $"{surface.Name}: top={top}, header bottom={bottom}");
        if (action != null)
        {
            Assert.True(action.IsVisible);
            var center = action.TranslatePoint(new Point(action.ActualWidth / 2, action.ActualHeight / 2), grid);
            Assert.InRange(center.Y, bottom, grid.ActualHeight);
            var root = Window.GetWindow(grid);
            var hit = root.InputHitTest(grid.TranslatePoint(center, root)) as DependencyObject;
            Assert.True(hit != null && (hit == action || action.IsAncestorOf(hit)), action.Name);
        }
    }

    private static TextBlock? FindCountLabel(DependencyObject root)
    {
        if (root is TextBlock text && text.Text == "文件数") return text;
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var label = FindCountLabel(System.Windows.Media.VisualTreeHelper.GetChild(root, index));
            if (label != null) return label;
        }
        return null;
    }

    private static ScrollViewer FindScroll(DependencyObject root)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is ScrollViewer viewer) return viewer;
            try { return FindScroll(child); } catch (InvalidOperationException) { }
        }
        throw new InvalidOperationException("Production table scroll viewer missing");
    }

    private static void PumpLayout(Window window)
    {
        window.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        window.UpdateLayout();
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
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }
}
