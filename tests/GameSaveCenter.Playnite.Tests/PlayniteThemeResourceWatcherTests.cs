using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Infrastructure;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class PlayniteThemeResourceWatcherTests
{
    [Fact]
    public void HostResourceChangesRefreshOnceAndStopAfterDisposal()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new Window { Width = 400, Height = 300, ShowActivated = false, ShowInTaskbar = false, Opacity = 0.01 };
                window.Resources["ThemeDarkStyle"] = true;
                var page = new UserControl();
                window.Content = page;
                window.Show();
                var calls = 0;
                var watcher = new PlayniteThemeResourceWatcher(page, () => calls++);
                void Drain() => Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                try
                {
                    Drain();
                    var initial = calls;
                    window.Resources["ThemeDarkStyle"] = false;
                    window.Resources["AccentBrush"] = System.Windows.Media.Brushes.CornflowerBlue;
                    Drain();
                    Assert.Equal(initial + 1, calls);
                    page.Resources["AccentBrush"] = System.Windows.Media.Brushes.Coral;
                    Drain();
                    Assert.Equal(initial + 1, calls);
                    watcher.Dispose();
                    window.Resources["ThemeDarkStyle"] = true;
                    Drain();
                    Assert.Equal(initial + 1, calls);
                }
                finally { watcher.Dispose(); window.Close(); }
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        if (error != null) throw new Exception("Theme watcher test failed.", error);
    }
}
