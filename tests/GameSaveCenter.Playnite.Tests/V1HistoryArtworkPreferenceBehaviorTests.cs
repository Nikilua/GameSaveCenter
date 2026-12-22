using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class V1HistoryArtworkPreferenceBehaviorTests
{
    [Fact]
    public void ExistingPreferenceHidesBothDecorativeHistoryArtSlotsWithoutReservingSummaryHeight()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var state = new HistoryAppearance();
            var view = new SaveCenterView { DataContext = state };
            var window = new Window { Width = 1040, Height = 700, Content = view, ShowInTaskbar = false };
            try
            {
                window.Show();
                window.Activate();
                Settle();
                var tabs = Assert.IsType<TabControl>(view.FindName("SaveWorkspaceTabs"));
                var identity = Assert.IsAssignableFrom<FrameworkElement>(view.FindName("SaveHistoryGameIdentity"));
                Assert.Equal(0, tabs.SelectedIndex);
                Assert.Equal("历史版本", Assert.IsType<TabItem>(tabs.SelectedItem).Header);
                Assert.True(identity.IsLoaded && identity.IsVisible);
                var background = Assert.IsType<BlueprintGameArtwork>(view.FindName("SaveHistoryBackgroundArt"));
                var cover = Assert.IsType<BlueprintGameArtwork>(view.FindName("SaveHistoryCoverArt"));
                var summary = Assert.IsAssignableFrom<FrameworkElement>(view.FindName("SaveHistorySummaryCard"));
                Assert.Equal(BlueprintArtworkSource.BackgroundOnly, background.Source);
                Assert.Equal(BlueprintArtworkSource.CoverOnly, cover.Source);
                Assert.True(identity.IsAncestorOf(background) && identity.IsAncestorOf(cover));
                Assert.Same(state.SelectedGame, background.Game);
                Assert.Same(state.SelectedGame, cover.Game);
                Assert.True(background.IsVisible);
                Assert.True(cover.IsVisible);
                Assert.False(background.IsHitTestVisible);
                Assert.False(cover.IsHitTestVisible);
                Assert.False(background.HasVisibleArtwork);
                Assert.False(cover.HasVisibleArtwork);
                var noArtworkHeight = summary.ActualHeight;
                var noArtworkIdentityHeight = identity.ActualHeight;
                Assert.True(noArtworkIdentityHeight > 0);

                state.IsHistoryGameArtworkEnabled = false;
                Settle();
                Assert.Equal(Visibility.Collapsed, background.Visibility);
                Assert.Equal(Visibility.Collapsed, cover.Visibility);
                Assert.Equal(noArtworkHeight, summary.ActualHeight, 1);
                Assert.Equal(noArtworkIdentityHeight, identity.ActualHeight, 1);

                state.IsHistoryGameArtworkEnabled = true;
                Settle();
                Assert.True(background.IsVisible);
                Assert.True(cover.IsVisible);
                Assert.Equal(noArtworkHeight, summary.ActualHeight, 1);
                Assert.Equal(noArtworkIdentityHeight, identity.ActualHeight, 1);
            }
            catch (Exception ex) { error = ex; }
            finally { window.Close(); }

            void Settle()
            {
                view.ApplyResponsiveLayout(1040, 700);
                window.UpdateLayout();
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                window.UpdateLayout();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "History art WPF dispatcher timed out.");
        Assert.Null(error);
    }

    [Fact]
    public void HistoryPreferenceProjectionUsesTheRealExistingGameBackgroundSetting()
    {
        var vm = File.ReadAllText(Path.Combine(TestRepositoryContext.Root, "src", "GameSaveCenter.Playnite",
            "ViewModels", "DashboardViewModel.cs"));
        Assert.Contains("public bool IsHistoryGameArtworkEnabled => selectedGameBackgroundPreferenceApplied;", vm);
        Assert.Contains("var followGameBackground = plugin.Settings.FollowSelectedGameBackground;", vm);
        Assert.Contains("OnPropertyChanged(nameof(IsHistoryGameArtworkEnabled));", vm);
    }

    public sealed class HistoryAppearance : INotifyPropertyChanged
    {
        private bool enabled = true;

        // The real TabControl binds this route TwoWay. A preference-only fake
        // leaves that binding unresolved and cannot prove that the History tab is active.
        public int SaveTabIndex { get; set; }
        public GameStatusDto SelectedGame { get; } = new()
        {
            PlayniteId = "9c703270-e6d5-4c71-8a8b-76d86bff3a90",
            Name = "无封面和背景的历史夹具"
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        public bool IsHistoryGameArtworkEnabled
        {
            get => enabled;
            set
            {
                enabled = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsHistoryGameArtworkEnabled)));
            }
        }
    }
}
