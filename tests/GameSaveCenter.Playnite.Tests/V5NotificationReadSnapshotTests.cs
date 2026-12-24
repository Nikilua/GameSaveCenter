using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Reflection;
using System.Runtime.Serialization;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V5NotificationReadSnapshotTests
{
    [Theory]
    [InlineData(true, "same title")]
    [InlineData(false, "updated title")]
    public void SameIdRefreshPublishesTheActualUpdatedRowAndPreservesStableSelection(bool read, string title)
    {
        // Invoke the production filtering path with a fresh Worker-shaped snapshot;
        // the production grid is bound to this exact public ItemsSource and selection.
        var model = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        var capturedAtUtc = DateTime.UtcNow;
        var old = Row("same title", false);
        var unchanged = new NotificationInboxItem(new NotificationRecordDto
        {
            NotificationId = "synthetic-other-record", Title = "unrelated item", CreatedUtc = capturedAtUtc
        });
        var displayed = new BatchObservableCollection<NotificationInboxItem>();
        SetField("<NotificationInboxItems>k__BackingField", displayed);
        SetField("notificationInboxSearchText", string.Empty);
        SetField("notificationGameScopeFilter", NotificationInboxFilter.AllGames);
        SetField("notificationSeverityFilter", NotificationInboxFilter.AllSeverities);
        SetField("notificationTimeFilter", NotificationInboxFilter.AllTime);
        SetField("notificationInboxErrorMessage", string.Empty);
        SetField("notificationContextStatusMessage", string.Empty);
        SetField("<NotificationRecords>k__BackingField", new BatchObservableCollection<NotificationRecordDto>());
        var apply = typeof(DashboardViewModel).GetMethod("ApplyNotificationInboxFilters", BindingFlags.Instance | BindingFlags.NonPublic)!;
        SetField("allNotificationInboxItems", new[] { unchanged, old });
        apply.Invoke(model, new object?[] { old.NotificationId });
        Assert.Same(old, model.SelectedNotification);
        Assert.Same(old, model.NotificationInboxItems[1]);
        Assert.True(model.CanMarkSelectedNotificationRead);

        var resets = new List<NotifyCollectionChangedAction>();
        displayed.CollectionChanged += (_, e) => resets.Add(e.Action);
        var updated = Row(title, read);
        SetField("allNotificationInboxItems", new[] { unchanged, updated });
        apply.Invoke(model, new object?[] { old.NotificationId });

        var item = model.NotificationInboxItems[1]; // actual ItemsSource object, not just selected ID
        Assert.Same(updated, item);
        Assert.Same(item, model.SelectedNotification); // remains non-first by stable ID
        Assert.Same(unchanged, model.NotificationInboxItems[0]);
        Assert.Equal("synthetic-stable-record", item.NotificationId);
        Assert.Equal("synthetic-stable-task", item.TaskId);
        Assert.Equal(title, item.Title);
        Assert.Equal(read, item.IsRead);
        Assert.Equal(read ? "已读" : "未读", item.ReadStateDisplay);
        Assert.Equal(!read, model.CanMarkSelectedNotificationRead);

        apply.Invoke(model, new object?[] { old.NotificationId }); // same live snapshot, same filter
        Assert.Same(updated, model.NotificationInboxItems[1]);
        Assert.Same(updated, model.SelectedNotification);
        Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(resets));

        void SetField(string name, object value)
            => typeof(DashboardViewModel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, value);

        NotificationInboxItem Row(string rowTitle, bool isRead) => new(new NotificationRecordDto
        {
            NotificationId = "synthetic-stable-record",
            TaskId = "synthetic-stable-task",
            Title = rowTitle,
            CreatedUtc = capturedAtUtc,
            IsRead = isRead
        });
    }
}
