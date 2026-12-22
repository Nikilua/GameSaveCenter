using System;
using System.Collections.Generic;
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
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class V1HistoryInspectorHierarchyBehaviorTests
{
    [Fact]
    public void EmptyCoverDoesNotLeadTheCompactInspectorAndMappingDetailsCanExpand()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var state = new InspectorState();
            var view = new SaveCenterView { DataContext = state };
            var window = new Window
            {
                Width = 620, Height = 500, Content = view, WindowStyle = WindowStyle.None, ShowInTaskbar = false
            };
            try
            {
                window.Show();
                Settle();
                var opener = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCompactDetailsButton"));
                Assert.True(opener.IsVisible);
                opener.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Settle();

                var inspector = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var risk = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorAvailabilityHint"));
                var cover = Assert.IsType<Border>(view.FindName("SaveHistoryVersionCoverGroup"));
                var metadata = Assert.IsType<Border>(view.FindName("SaveHistoryVersionMetadata"));
                var mapping = Assert.IsType<Expander>(view.FindName("SaveHistoryMappingSummaryExpander"));
                Assert.True(inspector.IsVisible && risk.IsVisible && cover.IsVisible && metadata.IsVisible);
                var preview = Descendants<ButtonBase>(inspector).Single(button =>
                    AutomationProperties.GetName(button) == "只读预览恢复映射");
                var compare = Descendants<ButtonBase>(inspector).Single(button =>
                    AutomationProperties.GetName(button) == "在历史详情中比较 A 与 B 版本");
                Assert.Same(state.PreviewRestorePlanMappingCommand, preview.Command);
                Assert.Same(state.CompareBackupCommand, compare.Command);
                Assert.True(Coordinate(preview) < Coordinate(risk) && Coordinate(compare) < Coordinate(risk));
                Assert.True(Coordinate(risk) < Coordinate(cover));
                Assert.True(Coordinate(metadata) < Coordinate(mapping));
                Assert.Equal(new Thickness(0), cover.Padding);
                Assert.Equal(new Thickness(0), cover.BorderThickness);
                Assert.False(Descendants<AsyncThumbnailImage>(cover).Single(image =>
                    AutomationProperties.GetName(image) == "存档封面预览").IsVisible);
                Assert.Contains(Descendants<ButtonBase>(cover), button => ReferenceEquals(button.Command, state.ChooseBackupCoverCommand));
                Assert.Contains(Descendants<ButtonBase>(cover), button => ReferenceEquals(button.Command, state.ClearBackupCoverCommand));

                var header = Assert.IsType<StackPanel>(mapping.Header);
                Assert.Equal(state.RestorePlanMappingPreview.Summary, Descendants<TextBlock>(header).Last().Text);
                Assert.False(mapping.IsExpanded);
                mapping.IsExpanded = true;
                Settle();
                Assert.True(Assert.IsType<TextBlock>(mapping.Content).IsVisible);
                Assert.Same(state.SelectedBackup, ((DataGrid)view.FindName("SaveHistoryGrid")!).SelectedItem);

                var versionId = Assert.IsType<TextBlock>(view.FindName("SaveHistoryInspectorVersionId"));
                Assert.Equal(1, Grid.GetRow(versionId));
                Assert.Equal(new Thickness(8, 6, 8, 6), risk.Padding);
                window.Width = 500;
                Settle(500);
                Assert.Equal(0, Grid.GetRow(versionId));
                Assert.Equal(1, Grid.GetColumn(versionId));
                Assert.Equal(state.SelectedBackup!.BackupId, versionId.Text);
                Assert.Equal(state.SelectedBackup.BackupId, Assert.IsType<string>(versionId.ToolTip));
                Assert.Equal(state.SelectedBackup.BackupId, AutomationProperties.GetHelpText(versionId));
                Assert.Equal(TextTrimming.CharacterEllipsis, versionId.TextTrimming);
                Assert.Equal(new Thickness(8, 2, 8, 2), risk.Padding);
                Assert.Equal(state.RestoreAvailabilityHint, Assert.IsType<TextBlock>(risk.Child).Text);
                Assert.True(Coordinate(preview) < Coordinate(risk) && Coordinate(compare) < Coordinate(risk));
                Assert.True(Coordinate(risk) < Coordinate(cover));
            }
            catch (Exception ex) { error = ex; }
            finally { window.Close(); }

            double Coordinate(FrameworkElement element)
                => element.TransformToAncestor(view).Transform(new Point(0, 0)).Y;

            void Settle(double width = 620)
            {
                view.ApplyResponsiveLayout(width, 500);
                window.UpdateLayout();
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                window.UpdateLayout();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Inspector hierarchy WPF dispatcher timed out.");
        Assert.Null(error);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T element) yield return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            foreach (var child in Descendants<T>(VisualTreeHelper.GetChild(root, index)))
                yield return child;
    }

    public sealed class InspectorState
    {
        public InspectorState()
        {
            SelectedBackup = new BackupVersionDto
            {
                BackupId = "hierarchy-version", PlayniteId = "hierarchy-game", FileCount = 2, TotalBytes = 8096
            };
            Backups.Add(SelectedBackup!);
        }
        public int SaveTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new() { PlayniteId = "hierarchy-game", Name = "详情层级夹具" };
        public ObservableCollection<BackupVersionDto> Backups { get; } = new();
        public BackupVersionDto? SelectedBackup { get; set; }
        public BackupCoverDto CurrentBackupCover { get; } = new() { State = BackupCoverState.None };
        public string BackupCoverStatus => "未设置封面";
        public string RestoreAvailabilityHint => "恢复暂不可用，请核对当前选中版本。";
        public RestoreMappingPreviewDto RestorePlanMappingPreview { get; } = new()
        {
            Summary = "两个文件，仍需核对最新路径。", PreviewedUtc = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc)
        };
        public ICommand PreviewRestorePlanMappingCommand { get; } = new TestCommand();
        public ICommand CompareBackupCommand { get; } = new TestCommand();
        public ICommand ChooseBackupCoverCommand { get; } = new TestCommand();
        public ICommand ClearBackupCoverCommand { get; } = new TestCommand();

        private sealed class TestCommand : ICommand
        {
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) { }
        }
    }
}
