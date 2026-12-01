using System.IO.Pipes;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Ipc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class TaskEventBroadcasterTests
{
    [Fact]
    public async Task IdleDisconnectedClientReleasesItsSlotBeforeTheNextTaskEvent()
    {
        var name = $"GameSaveCenter.Worker.Tests.Events.{Guid.NewGuid():N}";
        var broadcaster = new TaskEventBroadcaster();
        using var service = new TaskEventPipeServerService(
            broadcaster, new WorkerOptions { EventPipeName = name },
            NullLogger<TaskEventPipeServerService>.Instance, TimeSpan.FromMilliseconds(200));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        await service.StartAsync(token);
        try
        {
            using (var initial = new NamedPipeClientStream(".", name, PipeDirection.In, PipeOptions.Asynchronous))
            {
                await initial.ConnectAsync(3000, token);
                using var reader = new StreamReader(initial);
                var heartbeat = await ReadEnvelope(reader);
                Assert.Equal(MessageTypes.TaskEventHeartbeat, heartbeat.Type);
                Assert.Equal(1, broadcaster.SubscriberCount);
            }

            while (broadcaster.SubscriberCount != 0)
                await Task.Delay(20, token);

            using var replacement = new NamedPipeClientStream(".", name, PipeDirection.In, PipeOptions.Asynchronous);
            await replacement.ConnectAsync(3000, token);
            using var replacementReader = new StreamReader(replacement);
            Assert.Equal(MessageTypes.TaskEventHeartbeat, (await ReadEnvelope(replacementReader)).Type);
            broadcaster.Publish(new TaskChangeEventDto
            {
                Sequence = 2,
                Task = new TaskStatusDto { TaskId = "synthetic-reconnected-task", State = TaskState.Running }
            });
            IpcEnvelope message;
            do
            {
                message = await ReadEnvelope(replacementReader);
            }
            while (message.Type == MessageTypes.TaskEventHeartbeat);
            Assert.Equal(MessageTypes.TaskEvent, message.Type);
            var change = JsonSerializer.Deserialize<TaskChangeEventDto>(message.PayloadJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal("synthetic-reconnected-task", change?.Task?.TaskId);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await service.StopAsync(stopTimeout.Token);
        }

        async Task<IpcEnvelope> ReadEnvelope(StreamReader reader)
        {
            var line = Assert.IsType<string>(await reader.ReadLineAsync(token));
            return Assert.IsType<IpcEnvelope>(JsonSerializer.Deserialize<IpcEnvelope>(
                line, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        }
    }

    [Fact]
    public async Task Publish_FansOutIndependentTaskSnapshots()
    {
        var broadcaster = new TaskEventBroadcaster();
        using var first = broadcaster.Subscribe();
        using var second = broadcaster.Subscribe();
        var change = new TaskChangeEventDto
        {
            Sequence = 42,
            OccurredUtc = new DateTime(2026, 9, 20, 1, 2, 3, DateTimeKind.Utc),
            Task = new TaskStatusDto { TaskId = "task", TaskType = "Backup", State = TaskState.Running, ProgressPercent = 30 }
        };
        change.Task.StageMessage = "正在扫描存档";
        change.Task.CancellationState = TaskCancellationStates.Finalizing;

        broadcaster.Publish(change);
        change.Task.ProgressPercent = 99;

        var firstEvent = await first.Reader.ReadAsync();
        var secondEvent = await second.Reader.ReadAsync();
        Assert.Equal(42, firstEvent.Sequence);
        Assert.Equal(change.OccurredUtc, firstEvent.OccurredUtc);
        Assert.Equal(30, firstEvent.Task.ProgressPercent);
        Assert.Equal("正在扫描存档", firstEvent.Task.StageMessage);
        Assert.Equal(TaskCancellationStates.Finalizing, firstEvent.Task.CancellationState);
        Assert.Equal(30, secondEvent.Task.ProgressPercent);
        Assert.NotSame(firstEvent.Task, secondEvent.Task);
    }

    [Fact]
    public async Task Dispose_CompletesOnlyThatSubscriber()
    {
        var broadcaster = new TaskEventBroadcaster();
        var closed = broadcaster.Subscribe();
        using var active = broadcaster.Subscribe();
        closed.Dispose();

        Assert.False(await closed.Reader.WaitToReadAsync());
        broadcaster.Publish(new TaskChangeEventDto { Sequence = 1, Task = new TaskStatusDto { TaskId = "still-active" } });
        Assert.Equal("still-active", (await active.Reader.ReadAsync()).Task.TaskId);
    }

    [Fact]
    public void RepeatedSubscribeDisposeLeavesNoSubscriberResidue()
    {
        var broadcaster = new TaskEventBroadcaster();
        for (var i = 0; i < 200; i++)
        {
            using (var subscription = broadcaster.Subscribe())
            {
                Assert.Equal(1, broadcaster.SubscriberCount);
                broadcaster.Publish(new TaskChangeEventDto
                {
                    Sequence = i,
                    Task = new TaskStatusDto { TaskId = $"subscriber-{i}" }
                });
            }

            Assert.Equal(0, broadcaster.SubscriberCount);
        }
    }

    [Fact]
    public void SlowSubscriberSeesOnlyBoundedDropOldestWindow()
    {
        var broadcaster = new TaskEventBroadcaster();
        List<TaskChangeEventDto> received;
        using (var subscription = broadcaster.Subscribe())
        {
            for (var i = 0; i < 200; i++)
            {
                broadcaster.Publish(new TaskChangeEventDto
                {
                    Sequence = i,
                    Task = new TaskStatusDto { TaskId = $"event-{i}" }
                });
            }

            received = new List<TaskChangeEventDto>();
            while (subscription.Reader.TryRead(out var change))
                received.Add(change);
        }

        Assert.Equal(128, received.Count);
        Assert.Equal(72, received[0].Sequence);
        Assert.Equal(199, received[^1].Sequence);
        Assert.Equal(0, broadcaster.SubscriberCount);
    }

    [Fact]
    public void TerminalOutcomeSurvivesLaterProgressPressure()
    {
        var broadcaster = new TaskEventBroadcaster();
        using var subscription = broadcaster.Subscribe();

        broadcaster.Publish(new TaskChangeEventDto
        {
            Sequence = 1,
            Task = new TaskStatusDto { TaskId = "terminal-first", State = TaskState.Failed }
        });
        for (var i = 0; i < 200; i++)
        {
            broadcaster.Publish(new TaskChangeEventDto
            {
                Sequence = i + 2,
                Task = new TaskStatusDto { TaskId = $"progress-{i}", State = TaskState.Running }
            });
        }

        var received = new List<TaskChangeEventDto>();
        while (subscription.Reader.TryRead(out var change)) received.Add(change);

        Assert.Equal(128, received.Count);
        Assert.Contains(received, change => change.Sequence == 1 && change.Task.State == TaskState.Failed);
        Assert.Equal(201, received[^1].Sequence);
    }
}
