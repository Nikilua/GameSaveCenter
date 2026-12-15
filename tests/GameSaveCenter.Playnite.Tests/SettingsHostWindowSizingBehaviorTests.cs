using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Settings;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class SettingsHostWindowSizingBehaviorTests
{
    [Fact]
    public void SettingsWindowTracksOnlyAnExplicitOwnerAndLeavesUnownedHostAlone()
    {
        RunSta(() =>
        {
            EnsureApplicationResources();
            VerifyOwnedWindowTracksOwner();
            VerifyUnownedWindowIsUnchanged();
            VerifyCapturedHostTracksWithoutOwner();
        });
    }

    private static void VerifyCapturedHostTracksWithoutOwner()
    {
        var main = CreateWindow(1040, 720);
        var settingsHost = CreateWindow(1480, 1080);
        var view = new GameSaveCenterSettingsView(main);
        main.Show();
        settingsHost.Content = view;
        try
        {
            settingsHost.Show();
            DrainDispatcher();
            Assert.Null(settingsHost.Owner);
            AssertWindowFitsOwner(settingsHost, main);
            Assert.Equal(1040, main.Width);
            Assert.Equal(720, main.Height);
            main.Width = 920;
            main.Height = 620;
            main.UpdateLayout();
            DrainDispatcher();
            AssertWindowFitsOwner(settingsHost, main);
            settingsHost.Content = null;
            DrainDispatcher();
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxWidth);
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxHeight);
        }
        finally
        {
            settingsHost.Content = null;
            settingsHost.Close();
            main.Close();
        }
    }

    private static void VerifyOwnedWindowTracksOwner()
    {
        var fixtureRoot = Path.Combine(Path.GetTempPath(), "gsc-settings-owner-size-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixtureRoot);
        var worker = Path.Combine(fixtureRoot, "GameSaveCenter.Worker.exe");
        var saves = Path.Combine(fixtureRoot, "Saves");
        var media = Path.Combine(fixtureRoot, "Media");
        File.WriteAllText(worker, "synthetic worker placeholder");
        Directory.CreateDirectory(saves);
        Directory.CreateDirectory(media);
        var settings = new GameSaveCenterSettings
        {
            WorkerExecutable = worker,
            LudusaviBackupDirectory = saves,
            MediaArchiveDirectory = media,
            HealthInspectionEnabled = false,
            EnableUiAnimations = false
        };
        var view = new GameSaveCenterSettingsView { DataContext = settings };
        var owner = CreateWindow(width: 1040, height: 720);
        var settingsHost = CreateWindow(width: 1480, height: 1080);
        var originalOwnerWidth = owner.Width;
        var originalOwnerHeight = owner.Height;
        owner.Show();
        settingsHost.Owner = owner;
        settingsHost.Content = view;

        try
        {
            settingsHost.Show();
            DrainDispatcher();

            AssertWindowFitsOwner(settingsHost, owner);
            Assert.Equal(originalOwnerWidth, owner.Width);
            Assert.Equal(originalOwnerHeight, owner.Height);
            view.ApplyThemeForAudit(GameSaveCenterThemeMode.Light);
            settingsHost.UpdateLayout();
            CaptureSettingsViewIfRequested(view, "settings-owner-light-1040x720.png");

            owner.Width = 920;
            owner.Height = 620;
            owner.UpdateLayout();
            DrainDispatcher();
            AssertWindowFitsOwner(settingsHost, owner);
            view.ApplyThemeForAudit(GameSaveCenterThemeMode.Dark);
            settingsHost.UpdateLayout();
            CaptureSettingsViewIfRequested(view, "settings-owner-dark-920x620-reduced-motion.png");
            var search = (TextBox)view.FindName("SettingsSearchTextBox")!;
            Assert.True(search.Focus());
            Keyboard.Focus(search);
            Assert.Same(search, Keyboard.FocusedElement);

            var smallerSettingsWidth = settingsHost.Width;
            owner.Width = 1240;
            owner.Height = 820;
            owner.UpdateLayout();
            DrainDispatcher();
            AssertWindowFitsOwner(settingsHost, owner);
            Assert.Equal(smallerSettingsWidth, settingsHost.Width);

            settingsHost.Content = null;
            DrainDispatcher();
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxWidth);
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxHeight);
        }
        finally
        {
            settingsHost.Content = null;
            settingsHost.Close();
            owner.Close();
            try { Directory.Delete(fixtureRoot, true); } catch { }
        }
    }

    private static void VerifyUnownedWindowIsUnchanged()
    {
        var settingsHost = CreateWindow(width: 1040, height: 720);
        settingsHost.Content = new GameSaveCenterSettingsView();
        try
        {
            settingsHost.Show();
            DrainDispatcher();

            Assert.Equal(1040, settingsHost.Width);
            Assert.Equal(720, settingsHost.Height);
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxWidth);
            Assert.Equal(double.PositiveInfinity, settingsHost.MaxHeight);
        }
        finally
        {
            settingsHost.Content = null;
            settingsHost.Close();
        }
    }

    private static void AssertWindowFitsOwner(Window settingsHost, Window owner)
    {
        Assert.True(settingsHost.MaxWidth <= owner.ActualWidth + 1,
            $"Settings MaxWidth {settingsHost.MaxWidth:F1} exceeded owner width {owner.ActualWidth:F1}.");
        Assert.True(settingsHost.MaxHeight <= owner.ActualHeight + 1,
            $"Settings MaxHeight {settingsHost.MaxHeight:F1} exceeded owner height {owner.ActualHeight:F1}.");
        Assert.True(settingsHost.ActualWidth <= owner.ActualWidth + 1,
            $"Settings width {settingsHost.ActualWidth:F1} exceeded owner width {owner.ActualWidth:F1}.");
        Assert.True(settingsHost.ActualHeight <= owner.ActualHeight + 1,
            $"Settings height {settingsHost.ActualHeight:F1} exceeded owner height {owner.ActualHeight:F1}.");
    }

    private static Window CreateWindow(double width, double height)
        => new()
        {
            Width = width,
            Height = height,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            Opacity = 0.01
        };

    private static void EnsureApplicationResources()
    {
        var application = Application.Current ?? new Application();
        application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if (!application.Resources.Contains("BaseTextBlockStyle"))
            application.Resources.Add("BaseTextBlockStyle", new Style(typeof(TextBlock)));
    }

    private static void DrainDispatcher()
    {
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
    }

    private static void CaptureSettingsViewIfRequested(GameSaveCenterSettingsView view, string fileName)
    {
        var outputRoot = Environment.GetEnvironmentVariable("GSC_SETTINGS_OWNER_SIZE_CAPTURE_DIR");
        if (string.IsNullOrWhiteSpace(outputRoot) || view.ActualWidth <= 0 || view.ActualHeight <= 0)
            return;

        Directory.CreateDirectory(outputRoot);
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(view.ActualWidth)),
            Math.Max(1, (int)Math.Ceiling(view.ActualHeight)),
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(outputRoot, fileName));
        encoder.Save(stream);
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null)
            throw new Xunit.Sdk.XunitException(failure.ToString());
    }
}
