using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class TaskTerminalStageViewTests
{
    [Theory]
    [InlineData(TaskState.Succeeded, "已完成", "任务结果")]
    [InlineData(TaskState.Failed, "扫描中", "最后报告阶段")]
    [InlineData(TaskState.Cancelled, "扫描中", "最后报告阶段")]
    public void ProductionQueueAndSelectedInspectorUseTheSameStageProjection(TaskState state, string stage, string heading)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                const string report = "公共媒体扫描完成，自动归类 0 个，待人工归类 3 个";
                var item = new TaskStatusDto
                {
                    TaskId = "task-stage-projection",
                    TaskType = "MediaInbox",
                    GameName = "公共媒体收件箱",
                    State = state,
                    ProgressPercent = 100,
                    StageMessage = report
                };
                var context = new Fixture(item);
                var view = new TaskCenterView { DataContext = context };
                var grid = Assert.IsType<DataGrid>(view.FindName("TaskGrid"));
                var window = new Window
                {
                    Content = view, Width = 1400, Height = 750, ShowInTaskbar = false, ShowActivated = false
                };
                try
                {
                    window.Show();
                    view.ApplyResponsiveLayout(window.ActualWidth, window.ActualHeight);
                    grid.SelectedItem = item;
                    grid.ScrollIntoView(item);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    window.UpdateLayout();
                    var column = Assert.Single(grid.Columns, column => Equals(column.Header, "阶段"));
                    Assert.Equal(stage, Assert.IsType<TextBlock>(column.GetCellContent(item)).Text);

                    Assert.Equal(heading, Assert.IsType<TextBlock>(view.FindName("TaskStageHeading")).Text);
                    Assert.Equal(stage, Assert.IsType<TextBlock>(view.FindName("TaskStageValue")).Text);
                    var lastReport = Assert.IsType<TextBlock>(view.FindName("TaskStageReport"));
                    Assert.Equal("最后报告：" + report, lastReport.Text);
                    Assert.Equal(report, lastReport.ToolTip);
                    Assert.Same(item, grid.SelectedItem);
                }
                finally
                {
                    window.Close();
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(25)), "Task Center stage binding test did not finish.");
        Assert.Null(failure);
    }

    private sealed class Fixture
    {
        public Fixture(TaskStatusDto selected)
        {
            SelectedTask = selected;
            TasksView = new ObservableCollection<TaskStatusDto> { selected };
        }

        public ObservableCollection<TaskStatusDto> TasksView { get; }
        public TaskStatusDto SelectedTask { get; set; }
    }
}
