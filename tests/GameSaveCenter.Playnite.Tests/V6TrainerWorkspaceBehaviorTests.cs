using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;
using TrainerButton = GameSaveCenter.Playnite.Controls.Button;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V6TrainerWorkspaceBehaviorTests
{
    [Theory]
    [InlineData(GameSaveCenterThemeMode.Dark, false)]
    [InlineData(GameSaveCenterThemeMode.Light, false)]
    [InlineData(GameSaveCenterThemeMode.Dark, true)]
    public void EmptyImportsLeadTheListAndRemainReachableAsToolsLoad(GameSaveCenterThemeMode theme, bool highContrast)
    {
        RunSta(() =>
        {
            using var fixture = new NonLaunchingToolFixture();
            var view = CreateView(fixture, theme, highContrast);
            var window = CreateWindow(view, 620, 500);
            try
            {
                var tabs = Named<TabControl>(view, "TrainerWorkspaceTabs");
                tabs.SelectedIndex = 0;
                window.Show();
                Layout(view, window, 620, 500);

                Assert.Equal(new[] { "已绑定工具", "导入确认", "FLiNG 在线库", "可下载版本" },
                    tabs.Items.Cast<TabItem>().Select(item => Assert.IsType<string>(item.Header)).ToArray());
                var toolbar = Named<WrapPanel>(view, "TrainerToolsToolbar");
                var list = Named<ListBox>(view, "TrainerToolsList");
                var dropHint = Named<TextBlock>(view, "TrainerToolsDropHint");
                var presenters = Descendants<WorkspaceStatePresenter>(view).ToList();
                var empty = presenters.Single(item => item.Title == "暂无已安装工具");
                var loading = presenters.Single(item => item.State == "Loading" && item.Title == "正在读取游戏工具");
                var pending = Named<Border>(view, "TrainerPendingBanner");
                Assert.True(empty.IsVisible && dropHint.IsVisible);
                Assert.Equal(VerticalAlignment.Top, empty.VerticalAlignment);
                Assert.True(empty.ActualHeight + 20 < list.ActualHeight,
                    $"Empty feedback should not be a full-height nested card (presenter {empty.ActualHeight}, list {list.ActualHeight}).");

                var buttons = toolbar.Children.OfType<TrainerButton>().ToArray();
                Assert.Equal(new[] { "导入修改器", "导入目录", "导入 CT", "更多导入" }, buttons.Select(b => b.Content.ToString()).ToArray());
                Assert.Same(fixture.ImportTrainerCommand, buttons[0].Command);
                Assert.Same(fixture.ImportToolFolderCommand, buttons[1].Command);
                Assert.Same(fixture.ImportCheatTableCommand, buttons[2].Command);
                Assert.Contains("目录", AutomationProperties.GetHelpText(buttons[0]));
                Assert.All(buttons, button =>
                {
                    Assert.True(button.IsVisible && button.IsEnabled && button.Focusable);
                    var bounds = button.TransformToAncestor(toolbar)
                        .TransformBounds(new Rect(new Point(), button.RenderSize));
                    Assert.InRange(bounds.Left, -1, toolbar.ActualWidth);
                    Assert.InRange(bounds.Right, bounds.Left, toolbar.ActualWidth + 1);
                });
                var overflow = buttons[3];
                overflow.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Layout(view, window, 620, 500);
                var menu = Assert.IsType<ContextMenu>(overflow.ContextMenu);
                Assert.True(menu.IsOpen);
                var custom = Assert.IsType<MenuItem>(Assert.Single(menu.Items.Cast<object>()));
                Assert.Same(fixture.ImportCustomLaunchItemCommand, custom.Command);
                menu.IsOpen = false;

                fixture.HasPendingGameToolEntrySelection = true;
                Layout(view, window, 620, 500);
                Assert.True(pending.IsVisible);
                Assert.False(dropHint.IsVisible);
                fixture.HasPendingGameToolEntrySelection = false;

                fixture.IsTrainerToolsLoading = true;
                Layout(view, window, 620, 500);
                Assert.True(loading.IsVisible);
                Assert.False(empty.IsVisible);
                Assert.False(dropHint.IsVisible);
                fixture.IsTrainerToolsLoading = false;
                fixture.AddTools();
                Layout(view, window, 620, 500);
                Assert.Equal(2, list.Items.Count);
                Assert.False(loading.IsVisible || empty.IsVisible || dropHint.IsVisible);
                Assert.True(VirtualizingPanel.GetIsVirtualizing(list));
                Assert.Equal(VirtualizationMode.Recycling, VirtualizingPanel.GetVirtualizationMode(list));
                Assert.Equal(0, fixture.ExecutedCommands);
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    [InlineData(GameSaveCenterThemeMode.Light)]
    public void RealToolDtosKeepAvailabilityRepairPathAndDraftOnCompactRoundTrip(GameSaveCenterThemeMode theme)
    {
        RunSta(() =>
        {
            using var fixture = new NonLaunchingToolFixture();
            fixture.AddTools();
            fixture.SelectedGameTool = fixture.ManagedTool;
            var view = CreateView(fixture, theme, false);
            var window = CreateWindow(view, 1280, 800);
            try
            {
                var tabs = Named<TabControl>(view, "TrainerWorkspaceTabs");
                tabs.SelectedIndex = 0;
                window.Show();
                window.Activate();
                Layout(view, window, 1280, 800);
                var list = Named<ListBox>(view, "TrainerToolsList");
                var inspector = Named<ScrollViewer>(view, "TrainerToolsSettingsScrollViewer");
                var editor = Named<Border>(view, "TrainerEditor");
                var availability = Named<TextBlock>(view, "TrainerVersionAvailability");
                var launch = Named<TrainerButton>(view, "TrainerLaunchGameToolButton");
                var save = Named<TrainerButton>(view, "TrainerSaveSettings");
                var repair = Descendants<TrainerButton>(editor)
                    .Single(button => AutomationProperties.GetName(button) == "重新定位所选外部启动项");
                var path = Descendants<TextBox>(editor)
                    .Single(box => AutomationProperties.GetName(box) == "工具完整路径（可选择）");
                Assert.True(inspector.IsVisible && availability.IsVisible && launch.IsEnabled);
                Assert.Equal("所选版本文件已就绪", availability.Text);
                Assert.False(repair.IsVisible);
                Assert.True(path.IsReadOnly);
                Assert.Equal(fixture.ManagedTool.ActiveVersion.EntryPath, path.Text);

                list.SelectedItem = fixture.MissingExternalTool;
                Layout(view, window, 1280, 800);
                Assert.Same(fixture.MissingExternalTool, fixture.SelectedGameTool);
                Assert.Same(fixture.MissingExternalTool.ActiveVersion, fixture.SelectedGameToolVersion);
                Assert.True(availability.IsVisible && fixture.SelectedGameToolVersion?.IsAvailable == false);
                Assert.True(repair.IsVisible && repair.IsEnabled);
                Assert.Same(fixture.RelocateGameToolCommand, repair.Command);
                Assert.Equal("文件缺失。可在下方重新定位外部启动项。", availability.Text);
                Assert.False(launch.IsEnabled);
                Assert.Equal(fixture.MissingExternalTool.ActiveVersion.EntryPath, path.Text);
                var name = Descendants<TextBox>(editor)
                    .Single(box => AutomationProperties.GetName(box) == "工具名称");
                name.SetCurrentValue(TextBox.TextProperty, "仍未保存的工具名称");
                name.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                Layout(view, window, 1280, 800);
                Assert.Equal("仍未保存的工具名称", fixture.MissingExternalTool.DisplayName);
                Assert.Equal("保存设置 *", save.Content);

                // Force the existing drawer flow without invoking any business action.
                Named<WrapPanel>(view, "TrainerToolsToolbar").Children.OfType<TrainerButton>().First().Focus();
                window.Width = 620;
                window.Height = 500;
                Layout(view, window, 620, 500);
                var details = Named<TrainerButton>(view, "TrainerToolsCompactDetailsButton");
                Assert.True(details.IsVisible && !inspector.IsVisible);
                details.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Layout(view, window, 620, 500);
                var back = Named<TrainerButton>(view, "TrainerEditorBack");
                Assert.True(inspector.IsVisible && availability.IsVisible && back.IsVisible);
                Assert.True(repair.IsVisible && !launch.IsEnabled);
                Assert.Equal("保存设置 *", save.Content);
                back.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Layout(view, window, 620, 500);
                Assert.False(inspector.IsVisible);
                Assert.True(details.IsVisible);
                Assert.Same(fixture.MissingExternalTool, list.SelectedItem);
                Assert.Equal(0, fixture.ExecutedCommands);
            }
            finally { window.Close(); }
        });
    }

    private static TrainerCenterView CreateView(NonLaunchingToolFixture fixture, GameSaveCenterThemeMode theme, bool highContrast)
    {
        var view = new TrainerCenterView { DataContext = fixture };
        var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, highContrast);
        AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: false, motionEnabled: false);
        AdaptiveThemePaletteFactory.SetHighContrastActive(view, highContrast);
        return view;
    }

    private static Window CreateWindow(TrainerCenterView view, double width, double height) => new()
    {
        Content = view, Width = width, Height = height, ShowInTaskbar = false
    };

    private static void Layout(TrainerCenterView view, Window window, double width, double height)
    {
        view.ApplyResponsiveLayout(width, height);
        window.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        window.UpdateLayout();
    }

    private static T Named<T>(FrameworkElement view, string name) where T : class =>
        Assert.IsType<T>(view.FindName(name));

    private static IEnumerable<T> Descendants<T>(DependencyObject source)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(source); index++)
        {
            var child = VisualTreeHelper.GetChild(source, index);
            if (child is T typed) yield return typed;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var sta = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        }) { IsBackground = true };
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        Assert.True(sta.Join(TimeSpan.FromSeconds(30)), "Trainer WPF fixture timed out.");
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private sealed class NonLaunchingToolFixture : INotifyPropertyChanged, IDisposable
    {
        private readonly string fixtureRoot = Path.Combine(Path.GetTempPath(), "gsc-v6-trainer-" + Guid.NewGuid().ToString("N"));
        private GameToolDto? selectedTool;
        private GameToolVersionDto? selectedVersion;
        private bool isLoading;
        private bool hasPendingImport;

        public NonLaunchingToolFixture()
        {
            Directory.CreateDirectory(fixtureRoot);
            var inertTable = Path.Combine(fixtureRoot, "metadata-only.ct");
            File.WriteAllText(inertTable, "<CheatTable><CheatEntries /></CheatTable>");
            ManagedTool = CreateTool("managed", "本地表格", GameToolType.CheatTable, inertTable);
            MissingExternalTool = CreateTool("missing", "尚未定位的外部启动项", GameToolType.CustomExecutable,
                Path.Combine(fixtureRoot, "never-created.exe"));
            ImportTrainerCommand = Deny();
            ImportToolFolderCommand = Deny();
            ImportCheatTableCommand = Deny();
            ImportCustomLaunchItemCommand = Deny();
            LaunchGameToolCommand = Deny(() => SelectedGameToolVersion?.IsAvailable == true);
            RelocateGameToolCommand = Deny(() => SelectedGameTool?.IsExternalReference == true);
            SaveGameToolCommand = Deny();
            OpenGameToolDirectoryCommand = Deny();
            DeleteGameToolCommand = Deny();
            CopyPathCommand = Deny();
            ConfirmGameToolImportCommand = Deny();
            CancelGameToolImportCommand = Deny();
        }

        public GameStatusDto SelectedGame { get; } = new() { PlayniteId = "isolated-v6", Name = "隔离测试游戏" };
        public ImageSource? SelectedGameIcon => null;
        public ObservableCollection<GameToolDto> GameTools { get; } = new();
        public bool IsLaunchingGameTool => false;
        public bool HasPendingGameToolEntrySelection
        {
            get => hasPendingImport;
            set { hasPendingImport = value; Changed(nameof(HasPendingGameToolEntrySelection)); }
        }
        public GameToolEntryCandidateDto[] ImportEntryCandidates { get; } = new[]
        {
            new GameToolEntryCandidateDto { RelativePath = "candidate-a.exe" },
            new GameToolEntryCandidateDto { RelativePath = "candidate-b.exe" }
        };
        public GameToolEntryCandidateDto? SelectedImportEntryCandidate { get; set; }
        public GameToolRunningOption[] GameToolIfAlreadyRunningOptions { get; } = new[]
        {
            new GameToolRunningOption(GameToolIfAlreadyRunning.Skip, "已有实例：跳过启动")
        };
        public GameToolRiskOption[] GameToolRiskCategoryOptions { get; } = new[]
        {
            new GameToolRiskOption(GameToolRiskCategory.Unknown, "未分类（反作弊游戏需授权）")
        };
        public GameToolDto ManagedTool { get; }
        public GameToolDto MissingExternalTool { get; }
        public int ExecutedCommands { get; private set; }
        public ICommand ImportTrainerCommand { get; }
        public ICommand ImportToolFolderCommand { get; }
        public ICommand ImportCheatTableCommand { get; }
        public ICommand ImportCustomLaunchItemCommand { get; }
        public ICommand LaunchGameToolCommand { get; }
        public ICommand RelocateGameToolCommand { get; }
        public ICommand SaveGameToolCommand { get; }
        public ICommand OpenGameToolDirectoryCommand { get; }
        public ICommand DeleteGameToolCommand { get; }
        public ICommand CopyPathCommand { get; }
        public ICommand ConfirmGameToolImportCommand { get; }
        public ICommand CancelGameToolImportCommand { get; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsTrainerToolsLoading
        {
            get => isLoading;
            set { isLoading = value; Changed(nameof(IsTrainerToolsLoading)); }
        }

        public GameToolDto? SelectedGameTool
        {
            get => selectedTool;
            set
            {
                if (ReferenceEquals(selectedTool, value)) return;
                selectedTool = value;
                Changed(nameof(SelectedGameTool));
                selectedVersion = value?.ActiveVersion;
                Changed(nameof(SelectedGameToolVersion));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public GameToolVersionDto? SelectedGameToolVersion
        {
            get => selectedVersion;
            set
            {
                if (ReferenceEquals(selectedVersion, value)) return;
                selectedVersion = value;
                Changed(nameof(SelectedGameToolVersion));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public void AddTools()
        {
            GameTools.Add(ManagedTool);
            GameTools.Add(MissingExternalTool);
        }

        private static GameToolDto CreateTool(string id, string name, GameToolType type, string path) => new()
        {
            ToolId = id, PlayniteId = "isolated-v6", ToolType = type, SourceType = GameToolSourceType.Manual,
            DisplayName = name, ActiveVersionId = id + "-version", AutoStart = false, RequiresAdmin = false,
            Versions = new List<GameToolVersionDto>
            {
                new() { ToolId = id, VersionId = id + "-version", VersionName = "1.0", EntryPath = path, IsAvailable = File.Exists(path) }
            }
        };

        private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        private ICommand Deny(Func<bool>? canExecute = null) => new RelayCommand(_ =>
        {
            ExecutedCommands++;
            throw new InvalidOperationException("This fixture must never launch, import, save or call a real tool.");
        }, _ => canExecute?.Invoke() ?? true);

        public void Dispose()
        {
            File.Delete(Path.Combine(fixtureRoot, "metadata-only.ct"));
            Directory.Delete(fixtureRoot);
        }
    }
}
