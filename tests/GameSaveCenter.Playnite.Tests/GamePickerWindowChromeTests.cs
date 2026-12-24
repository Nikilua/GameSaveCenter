using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class GamePickerWindowChromeTests
{
    [Fact]
    public void EmbeddedPickerTemplateInheritsClientHitTestingWithoutChangingTheHeader()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var shell = new AcrylicProductionShellView();
                var picker = Assert.IsType<Button>(shell.FindName("GameContextButton"));
                var header = Assert.IsType<Border>(shell.FindName("HeaderSurface"));
                var actions = Assert.IsType<WrapPanel>(shell.FindName("HeaderActionsPanel"));

                shell.Measure(new Size(1280, 800));
                shell.Arrange(new Rect(0, 0, 1280, 800));
                picker.ApplyTemplate();

                var hitSurface = Assert.IsType<Border>(picker.Template.FindName("Chrome", picker));
                Assert.True(WindowChrome.GetIsHitTestVisibleInChrome(picker));
                Assert.True(WindowChrome.GetIsHitTestVisibleInChrome(hitSurface));
                Assert.False(WindowChrome.GetIsHitTestVisibleInChrome(header));
                Assert.False(WindowChrome.GetIsHitTestVisibleInChrome(actions));
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        }) { IsBackground = true };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Picker chrome inheritance test did not complete.");
        failure?.Throw();
    }
}
