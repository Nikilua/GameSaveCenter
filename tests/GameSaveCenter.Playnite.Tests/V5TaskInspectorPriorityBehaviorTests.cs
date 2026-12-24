using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V5TaskInspectorPriorityBehaviorTests
{
    [Fact]
    public void ActualInspectorPromotesReportedResultAndActionsAndAnimatesOnlyRunningWork()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var done = Row("done", TaskState.Succeeded, 100);
                var running = Row("running", TaskState.Running, -1);
                var failed = Row("failed", TaskState.Failed, 32);
                var fixture = new Fixture(done, running, failed);
                var view = new TaskCenterView
                {
                    DataContext = fixture,
                    SystemMotionEnabledProviderForAudit = () => true,
                    UiAnimationsEnabled = true
                };
                var host = new Grid { Width = 1360, Height = 760 };
                host.Children.Add(view);
                window = new Window
                {
                    Content = host, Width = 1360, Height = 760, WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false, ShowActivated = false
                };
                window.Show();
                view.ApplyResponsiveLayout(1360, 760);
                var queue = Assert.IsType<DataGrid>(view.FindName("TaskGrid"));
                var stage = Assert.IsType<Border>(view.FindName("TaskInspectorStageCard"));
                var report = Assert.IsType<TextBlock>(view.FindName("TaskStageReport"));
                var progressPanel = Assert.IsType<StackPanel>(view.FindName("TaskInspectorLiveProgressPanel"));
                var progress = Assert.IsType<ProgressBar>(view.FindName("TaskInspectorLiveProgress"));
                var diagnostics = Assert.IsType<Expander>(view.FindName("TaskTechnicalDetailsExpander"));
                var retry = Assert.IsAssignableFrom<System.Windows.Controls.Primitives.ButtonBase>(
                    view.FindName("TaskInspectorRetryButton"));
                queue.SelectedItem = done;
                Settle();
                Assert.True(stage.IsVisible);
                Assert.Contains("真实完成摘要", report.Text);
                Assert.Equal(Visibility.Collapsed, progressPanel.Visibility);
                Assert.False(progress.IsIndeterminate);
                Assert.False(diagnostics.IsExpanded);
                Assert.True(stage.TranslatePoint(new Point(), view).Y < diagnostics.TranslatePoint(new Point(), view).Y);
                // Keep the existing details→retry tab sequence; collapsed
                // diagnostics no longer contains a repeated heading in front of it.
                Assert.True(diagnostics.TranslatePoint(new Point(), view).Y <= retry.TranslatePoint(new Point(), view).Y);
                Assert.Same(fixture.RetryTaskCommand, retry.Command);
                Assert.False(retry.IsEnabled);

                var taskColumn = Assert.Single(queue.Columns, column => Equals(column.Header, "任务"));
                Assert.True(taskColumn.MinWidth >= 96);
                Assert.Equal(done.TaskTypeDisplay, Assert.IsType<TextBlock>(taskColumn.GetCellContent(done)).Text);

                queue.SelectedItem = running;
                Settle();
                Assert.True(progressPanel.IsVisible);
                Assert.True(progress.IsIndeterminate);
                view.UiAnimationsEnabled = false;
                Assert.False(progress.IsIndeterminate);
                view.UiAnimationsEnabled = true;

                queue.SelectedItem = failed;
                Settle();
                Assert.True(Assert.IsType<Border>(view.FindName("TaskInspectorErrorCard")).IsVisible);
                Assert.True(retry.IsEnabled);
                Assert.Same(failed, fixture.SelectedTask);
                Assert.Equal(Visibility.Collapsed, progressPanel.Visibility);
                Assert.False(progress.IsIndeterminate);
                diagnostics.IsExpanded = true;
                Settle();
                var fields = Assert.IsType<StackPanel>(diagnostics.Content).Children.OfType<TextBlock>().Select(text => text.Text);
                Assert.Contains(fields, text => text.Contains(failed.TaskId));
                Assert.Contains(fields, text => text.Contains("32%"));
                Assert.Equal(0, fixture.RetryInvocations);

                void Settle()
                {
                    view.ApplyResponsiveLayout(1360, 760);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(window.UpdateLayout));
                    window.UpdateLayout();
                }
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                window?.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Task inspector dispatcher did not finish.");
        Assert.Null(failure);
    }

    private static TaskStatusDto Row(string id, TaskState state, int percent)
        => new()
        {
            TaskId = id, GameId = "synthetic-gsc-v5", GameName = "合成游戏", TaskType = "MediaInbox",
            State = state, ProgressPercent = percent, CreatedUtc = DateTime.UtcNow,
            StageMessage = state == TaskState.Succeeded ? "真实完成摘要" : "正在扫描媒体",
            ErrorMessage = state == TaskState.Failed ? "隔离样本无法读取" : string.Empty
        };

    private sealed class Fixture : INotifyPropertyChanged
    {
        private TaskStatusDto selectedTask;
        public ObservableCollection<TaskStatusDto> TasksView { get; }
        public ICommand RetryTaskCommand { get; }
        public int RetryInvocations { get; private set; }
        public string SelectedTaskRetryGuidance => "仅在验证操作允许后才重试。";
        public TaskStatusDto SelectedTask
        {
            get => selectedTask;
            set
            {
                if (ReferenceEquals(selectedTask, value)) return;
                selectedTask = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedTask)));
                CommandManager.InvalidateRequerySuggested();
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        public Fixture(params TaskStatusDto[] tasks)
        {
            selectedTask = tasks[0];
            TasksView = new ObservableCollection<TaskStatusDto>(tasks);
            RetryTaskCommand = new RelayCommand(_ => RetryInvocations++, _ => SelectedTask?.State == TaskState.Failed);
        }
    }
}
