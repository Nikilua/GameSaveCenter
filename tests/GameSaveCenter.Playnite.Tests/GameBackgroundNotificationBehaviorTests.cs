using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class GameBackgroundNotificationBehaviorTests
{
    private const string ImageProperty = nameof(DashboardViewModel.SelectedGameBackground);
    private const string AmbientProperty = nameof(DashboardViewModel.SelectedGameBackgroundAmbientBrush);
    private const string MaterialProperty = nameof(DashboardViewModel.HasSelectedGameBackgroundAmbientMaterial);
    private const string PreferenceProperty = nameof(DashboardViewModel.IsHistoryGameArtworkEnabled);

    [Fact]
    public void FallbackAndCachedReferencesDoNotNotifyButNewFrozenArtworkAndFallbackDo()
    {
        RunSta(() =>
        {
            var model = NewModel();
            var notifications = Track(model);
            var (firstImage, firstBrush) = CreateArtwork(32);
            var (secondImage, secondBrush) = CreateArtwork(91);

            // The refresh resets all three values, then the no-art result publishes
            // the same fallback again. Neither write should refresh the glass resources.
            Publish(model, null, null);
            Publish(model, null, null);
            Assert.Empty(notifications);
            Assert.Equal(0, GlassNotificationCount(notifications));

            Publish(model, firstImage, firstBrush);
            Assert.Same(firstImage, model.SelectedGameBackground);
            Assert.Same(firstBrush, model.SelectedGameBackgroundAmbientBrush);
            Assert.True(model.HasSelectedGameBackgroundAmbientMaterial);
            Assert.Equal(new[] { ImageProperty, AmbientProperty, MaterialProperty }, notifications);
            Assert.Equal(2, GlassNotificationCount(notifications));

            notifications.Clear();
            Publish(model, firstImage, firstBrush);
            Assert.Empty(notifications);

            Publish(model, secondImage, secondBrush);
            Assert.Same(secondImage, model.SelectedGameBackground);
            Assert.Same(secondBrush, model.SelectedGameBackgroundAmbientBrush);
            Assert.True(model.HasSelectedGameBackgroundAmbientMaterial);
            Assert.Equal(new[] { ImageProperty, AmbientProperty }, notifications);
            Assert.Equal(1, GlassNotificationCount(notifications));

            notifications.Clear();
            Publish(model, null, null);
            Publish(model, null, null);
            Assert.Null(model.SelectedGameBackground);
            Assert.Null(model.SelectedGameBackgroundAmbientBrush);
            Assert.False(model.HasSelectedGameBackgroundAmbientMaterial);
            Assert.Equal(new[] { ImageProperty, AmbientProperty, MaterialProperty }, notifications);
            Assert.Equal(2, GlassNotificationCount(notifications));
        });
    }

    [Fact]
    public void TurningOffArtworkStillCancelsAndInvalidatesThePendingLoadAndClearsRealArtworkOnce()
    {
        RunSta(() =>
        {
            using var picker = new GamePickerViewModel();
            var a = new GameStatusDto { PlayniteId = "11111111-1111-1111-1111-111111111111", Name = "同名游戏" };
            var b = new GameStatusDto { PlayniteId = "22222222-2222-2222-2222-222222222222", Name = "同名游戏" };
            picker.SetItems(new[] { a, b }, b.PlayniteId);
            var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
            SetField(plugin, "<Settings>k__BackingField", new GameSaveCenterSettings { FollowSelectedGameBackground = false });
            var model = NewModel();
            SetField(model, "plugin", plugin);
            SetField(model, "gamePicker", picker);
            SetField(model, "selectedGameBackgroundPreferenceApplied", true);
            SetField(model, "selectedGameBackgroundGeneration", 3L);
            using var cancellation = new CancellationTokenSource();
            var cancelled = 0;
            using var registration = cancellation.Token.Register(() => cancelled++);
            SetField(model, "selectedGameBackgroundCancellation", cancellation);
            var (image, ambient) = CreateArtwork(67);
            Publish(model, image, ambient);
            var notifications = Track(model);

            model.ApplySelectedGameBackgroundPreference();
            model.ApplySelectedGameBackgroundPreference();

            Assert.Equal(1, cancelled);
            Assert.Equal(4L, Assert.IsType<long>(Field(model, "selectedGameBackgroundGeneration").GetValue(model)));
            Assert.Null(Field(model, "selectedGameBackgroundCancellation").GetValue(model));
            Assert.Equal(b.PlayniteId, model.SelectedGame.PlayniteId);
            Assert.False(model.IsHistoryGameArtworkEnabled);
            Assert.Null(model.SelectedGameBackground);
            Assert.Null(model.SelectedGameBackgroundAmbientBrush);
            Assert.False(model.HasSelectedGameBackgroundAmbientMaterial);
            Assert.Equal(new[] { PreferenceProperty, ImageProperty, AmbientProperty, MaterialProperty }, notifications);
        });
    }

    private static DashboardViewModel NewModel()
        => (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));

    private static List<string> Track(DashboardViewModel model)
    {
        var notifications = new List<string>();
        model.PropertyChanged += (_, notification) => notifications.Add(notification.PropertyName!);
        return notifications;
    }

    // DashboardView.OnViewModelPropertyChanged reacts to both properties. Counting
    // real VM events measures invalidation requests, not WPF rendering duration.
    private static int GlassNotificationCount(IEnumerable<string> notifications)
        => notifications.Count(name => name == AmbientProperty || name == MaterialProperty);

    private static (BitmapSource Image, Brush Ambient) CreateArtwork(byte value)
    {
        var pixels = new byte[] { value, 20, 200, 255, value, 20, 200, 255,
                                  value, 20, 200, 255, value, 20, 200, 255 };
        var image = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, pixels, 8);
        image.Freeze();
        var ambient = PlayniteGameBackgroundProvider.CreateAmbientBrush(image);
        Assert.True(ambient.IsFrozen);
        return (image, ambient);
    }

    private static void Publish(DashboardViewModel model, ImageSource? image, Brush? ambient)
    {
        SetProperty(model, ImageProperty, image);
        SetProperty(model, AmbientProperty, ambient);
        SetProperty(model, MaterialProperty, image != null);
    }

    private static void SetProperty(DashboardViewModel model, string name, object? value)
        => typeof(DashboardViewModel).GetProperty(name)!.GetSetMethod(true)!.Invoke(model, new[] { value });

    private static FieldInfo Field(object target, string name)
        => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void SetField(object target, string name, object value)
        => Field(target, name).SetValue(target, value);

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Artwork notification fixture did not finish in its STA.");
        failure?.Throw();
    }
}
