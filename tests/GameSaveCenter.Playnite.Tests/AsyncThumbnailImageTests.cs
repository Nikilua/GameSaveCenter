using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Converters;
using Xunit;

namespace GameSaveCenter.Playnite.Tests
{
    [Collection("ThumbnailLoader")]
    public sealed class AsyncThumbnailImageTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Thumbnail.Tests", Guid.NewGuid().ToString("N"));

        public AsyncThumbnailImageTests()
        {
            Directory.CreateDirectory(root);
        }

        [Fact]
        public void SourcePathSetBeforeLoadDoesNotStartUntilTheImageIsVisible()
        {
            var path = Path.Combine(root, "visible.png");
            WritePng(path, 64, 64, 31);
            AsyncThumbnailLoader.ClearCache();
            AsyncThumbnailLoader.ResetDiagnostics();

            Exception? exception = null;
            long requestsBeforeShow = -1;
            long requestsAfterShow = -1;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var image = new AsyncThumbnailImage { SourcePath = path, PreviewWidth = 96 };
                    requestsBeforeShow = AsyncThumbnailLoader.CaptureDiagnostics().RequestCount;
                    window = CreateWindow(image);
                    window.Show();
                    window.UpdateLayout();
                    PumpUntil(window.Dispatcher, () => image.Source != null, TimeSpan.FromSeconds(3));
                    requestsAfterShow = AsyncThumbnailLoader.CaptureDiagnostics().RequestCount;
                }
                catch (Exception caught)
                {
                    exception = caught;
                }
                finally
                {
                    window?.Close();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Null(exception);
            Assert.Equal(0, requestsBeforeShow);
            Assert.True(requestsAfterShow >= 1);
        }

        [Fact]
        public void LoadingFeedbackWaitsForSustainedWorkAndClearsWhenContentArrives()
        {
            var path = Path.Combine(root, "loading-feedback.png");
            WritePng(path, 96, 96, 117);
            AsyncThumbnailLoader.ClearCache();

            Exception? exception = null;
            var decodeReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowPublish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var phase = "starting the STA thread";
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    Volatile.Write(ref phase, "opening the delayed thumbnail window");
                    var delayedImage = new AsyncThumbnailImage
                    {
                        PreviewWidth = 96,
                        LoadingFeedbackDelayForTest = TimeSpan.FromMilliseconds(80)
                    };
                    delayedImage.BeforePublishAsyncForTest = () =>
                    {
                        decodeReady.TrySetResult(true);
                        return allowPublish.Task;
                    };
                    window = CreateWindow(delayedImage);
                    window.Show();
                    window.UpdateLayout();
                    delayedImage.SourcePath = path;

                    Assert.Equal("Loading", delayedImage.PreviewState);
                    Assert.False(delayedImage.IsLoadingFeedbackReady);
                    Volatile.Write(ref phase, "waiting for decode and the loading cue");
                    PumpUntil(window.Dispatcher, () => decodeReady.Task.IsCompleted && delayedImage.IsLoadingFeedbackReady, TimeSpan.FromSeconds(5));
                    Assert.True(decodeReady.Task.IsCompleted, "The thumbnail did not reach the UI publication boundary.");
                    Assert.Equal("Loading", delayedImage.PreviewState);
                    Assert.True(delayedImage.IsLoadingFeedbackReady);

                    Volatile.Write(ref phase, "publishing the delayed thumbnail");
                    allowPublish.TrySetResult(true);
                    PumpUntil(window.Dispatcher, () => delayedImage.Source != null, TimeSpan.FromSeconds(3));
                    Assert.Equal("Ready", delayedImage.PreviewState);
                    Assert.False(delayedImage.IsLoadingFeedbackReady);

                    window.Close();
                    window = null;

                    // The now-cached bitmap is a quick response. Its longer grace interval
                    // makes the absence of a transient loading cue deterministic.
                    Volatile.Write(ref phase, "publishing the cached thumbnail");
                    var quickImage = new AsyncThumbnailImage
                    {
                        PreviewWidth = 96,
                        LoadingFeedbackDelayForTest = TimeSpan.FromSeconds(2)
                    };
                    window = CreateWindow(quickImage);
                    window.Show();
                    window.UpdateLayout();
                    quickImage.SourcePath = path;
                    PumpUntil(window.Dispatcher, () => quickImage.Source != null, TimeSpan.FromSeconds(3));
                    Assert.Equal("Ready", quickImage.PreviewState);
                    Assert.False(quickImage.IsLoadingFeedbackReady);
                }
                catch (Exception caught)
                {
                    exception = caught;
                }
                finally
                {
                    Volatile.Write(ref phase, "closing the test window");
                    allowPublish.TrySetResult(true);
                    window?.Close();
                }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), $"The thumbnail test did not finish while {Volatile.Read(ref phase)}.");

            Assert.Null(exception);
        }

        [Fact]
        public void ReplacingPathNeverLeavesTheOldImageVisible()
        {
            var oldPath = Path.Combine(root, "old.png");
            var newPath = Path.Combine(root, "new.png");
            WritePng(oldPath, 800, 800, 11);
            WritePng(newPath, 64, 64, 231);
            AsyncThumbnailLoader.ClearCache();

            Exception? exception = null;
            byte firstPixel = 0;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var image = new AsyncThumbnailImage { PreviewWidth = 96 };
                    window = CreateWindow(image);
                    window.Show();
                    window.UpdateLayout();
                    image.SourcePath = oldPath;
                    image.SourcePath = newPath;
                     PumpUntil(window.Dispatcher, () => image.Source != null, TimeSpan.FromSeconds(3));
                     var source = Assert.IsAssignableFrom<BitmapSource>(image.Source);
                     Assert.Equal("96 × 96 px", image.PreviewDimensions);
                     var stride = source.PixelWidth * 4;
                    var pixels = new byte[stride * source.PixelHeight];
                    source.CopyPixels(pixels, stride, 0);
                    firstPixel = pixels[0];
                }
                catch (Exception caught)
                {
                    exception = caught;
                }
                finally
                {
                    window?.Close();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Null(exception);
            Assert.Equal((byte)231, firstPixel);
        }

        [Fact]
        public void ClearingPathRejectsAnAlreadyQueuedPreviewFailure()
        {
            var path = Path.Combine(root, "late-failure.png");
            WritePng(path, 96, 96, 73);
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                var image = new AsyncThumbnailImage();
                var window = CreateWindow(image);
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    var dispatcher = window.Dispatcher;
                    var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var ready = new TaskCompletionSource<bool>();
                    image.BeforePublishAsyncForTest = () =>
                    {
                        ready.TrySetResult(true);
                        return release.Task;
                    };
                    image.SourcePath = path;
                    PumpUntil(dispatcher, () => ready.Task.IsCompleted, TimeSpan.FromSeconds(5));
                    Assert.True(ready.Task.IsCompleted);

                    // Hold the UI thread until the worker has queued its failure callback.
                    using var queued = new ManualResetEventSlim();
                    void Posted(object? sender, DispatcherHookEventArgs args)
                    {
                        if (args.Operation.Priority == DispatcherPriority.Background) queued.Set();
                    }
                    dispatcher.Hooks.OperationPosted += Posted;
                    try
                    {
                        release.SetException(new IOException("Preview failed"));
                        Assert.True(queued.Wait(TimeSpan.FromSeconds(5)));
                    }
                    finally { dispatcher.Hooks.OperationPosted -= Posted; }
                    image.SourcePath = string.Empty;
                    dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Assert.Equal("NoImage", image.PreviewState);
                    Assert.False(image.IsLoadingFeedbackReady);
                }
                catch (Exception caught) { exception = caught; }
                finally { window.Close(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(exception);
        }

        [Fact]
        public void UnloadedImageRejectsACompletedDecodeQueuedForUiAndReleasesItsSource()
        {
            var path = Path.Combine(root, "unloaded.png");
            WritePng(path, 96, 96, 73);
            AsyncThumbnailLoader.ClearCache();

            Exception? exception = null;
            var decodeReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowPublish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var image = new AsyncThumbnailImage { PreviewWidth = 96 };
                    var unloaded = false;
                    var readyAfterUnload = false;
                    image.PreviewStateChanged += (_, _) =>
                    {
                        if (unloaded && image.PreviewState == "Ready")
                            readyAfterUnload = true;
                    };
                    image.BeforePublishAsyncForTest = () =>
                    {
                        decodeReady.TrySetResult(true);
                        return allowPublish.Task;
                    };
                    window = CreateWindow(image);
                    window.Show();
                    window.UpdateLayout();
                    image.SourcePath = path;

                    PumpUntil(window.Dispatcher, () => decodeReady.Task.IsCompleted, TimeSpan.FromSeconds(5));
                    Assert.True(decodeReady.Task.IsCompleted, "The decoded result did not reach the UI publication boundary.");
                    Assert.Equal("Loading", image.PreviewState);
                    window.Close();
                    unloaded = true;
                    Assert.Null(image.Source);
                    Assert.Empty(image.PreviewDimensions);
                    Assert.Empty(image.SourceDimensions);

                    allowPublish.TrySetResult(true);
                    PumpFor(window.Dispatcher, TimeSpan.FromMilliseconds(150));

                    Assert.Null(image.Source);
                    Assert.Empty(image.PreviewDimensions);
                    Assert.Empty(image.SourceDimensions);
                    Assert.False(readyAfterUnload);
                }
                catch (Exception caught)
                {
                    exception = caught;
                }
                finally
                {
                    allowPublish.TrySetResult(true);
                    window?.Close();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(exception);
        }

        [Fact]
        public void ArtworkFallsBackToCoverAndClearsWhenSwitchingGames()
        {
            var broken = Path.Combine(root, "broken.png");
            File.WriteAllText(broken, "invalid");
            var cover = Path.Combine(root, "cover.png");
            WritePng(cover, 64, 96, 42);
            Exception? error = null;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var game = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "A" };
                    var art = new Views.BlueprintGameArtwork((id, isCover) =>
                        id == "A" ? (isCover ? cover : broken) : null) { Game = game };
                    window = CreateWindow(art);
                    window.Show();
                    var current = (System.Windows.Shapes.Rectangle)art.Children[1];
                    void ExpectCover()
                    {
                        PumpUntil(art.Dispatcher, () => current.Fill != null, TimeSpan.FromSeconds(5));
                        Assert.False(art.ArtworkUnavailable);
                        Assert.True(art.HasVisibleArtwork);
                        var brush = Assert.IsType<System.Windows.Media.ImageBrush>(current.Fill);
                        var bitmap = Assert.IsAssignableFrom<BitmapSource>(brush.ImageSource);
                        Assert.Equal(bitmap.PixelWidth * 3, bitmap.PixelHeight * 2);
                    }
                    ExpectCover();
                    Infrastructure.AdaptiveThemePaletteFactory.SetHighContrastActive(art, true);
                    Assert.False(art.HasVisibleArtwork);
                    Assert.False(art.ArtworkUnavailable);
                    foreach (System.Windows.Shapes.Rectangle layer in art.Children) Assert.Null(layer.Fill);
                    Infrastructure.AdaptiveThemePaletteFactory.SetHighContrastActive(art, false);
                    ExpectCover();
                    art.Source = Views.BlueprintArtworkSource.BackgroundOnly;
                    PumpUntil(art.Dispatcher, () => art.ArtworkUnavailable, TimeSpan.FromSeconds(2));
                    Assert.True(art.ArtworkUnavailable);
                    Assert.False(art.HasVisibleArtwork);
                    foreach (System.Windows.Shapes.Rectangle layer in art.Children) Assert.Null(layer.Fill);
                    art.Source = Views.BlueprintArtworkSource.CoverOnly;
                    ExpectCover();
                    art.Source = Views.BlueprintArtworkSource.BackgroundThenCover;
                    ExpectCover();
                    art.Game = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "B" };
                    PumpUntil(art.Dispatcher, () => art.ArtworkUnavailable, TimeSpan.FromSeconds(2));
                    Assert.True(art.ArtworkUnavailable);
                    foreach (System.Windows.Shapes.Rectangle layer in art.Children) Assert.Null(layer.Fill);
                    art.Game = game;
                    ExpectCover();
                    window.Content = null;
                    PumpUntil(art.Dispatcher, () => current.Fill == null, TimeSpan.FromSeconds(2));
                    Assert.Null(current.Fill);
                    window.Content = art;
                    ExpectCover();
                }
                catch (Exception ex) { error = ex; }
                finally { window?.Close(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
        }

        [Theory]
        [InlineData(true, 300)]
        [InlineData(true, 200)]
        [InlineData(false, 300)]
        public void BannerCoverKeepsTheSubjectInTheVisibleHalf(bool isCover, int height)
        {
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var banner = new Views.BlueprintGameBanner();
                    var art = Assert.IsType<Views.BlueprintGameArtwork>(banner.FindName("Art"));
                    art.Visibility = Visibility.Visible;
                    var pixels = new byte[200 * height * 4];
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < 200; x++)
                    {
                        var i = (y * 200 + x) * 4;
                        pixels[i + 1] = (byte)(y < 20 || y >= height - 20 ? 255 : 0);
                        pixels[i + 2] = (byte)(x >= 95 && x < 105 ? 255 : 0);
                        pixels[i + 3] = 255;
                    }
                    var cover = BitmapSource.Create(200, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, pixels, 800);
                    var layer = (System.Windows.Shapes.Rectangle)art.Children[1];
                    layer.Fill = art.CreateBrush(cover, isCover);
                    art.Measure(new Size(800, 192));
                    art.Arrange(new Rect(0, 0, 800, 192));
                    var frame = new RenderTargetBitmap(800, 192, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    frame.Render(art);
                    byte Sample(int y, int channel)
                    {
                        var sample = new byte[4];
                        frame.CopyPixels(new Int32Rect(576, y, 1, 1), sample, 4, 0);
                        return sample[channel];
                    }
                    if (isCover)
                    {
                        Assert.True(Sample(96, 2) > 150, "The red center stripe should be visible at 72% of banner width.");
                        Assert.True(Sample(5, 1) > 150 && Sample(186, 1) > 150, "Cover lost its top or bottom edge.");
                    }
                    else Assert.Equal(0, Sample(96, 2));
                    Assert.Equal(new Rect(0, 0, 1, 1), art.CreateBrush(cover, false).Viewport);
                    Assert.Equal(new Rect(0, 0, 1, 1), new Views.BlueprintGameArtwork().CreateBrush(cover, true).Viewport);
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
        }

        [Theory]
        [InlineData(640, 1, 640)]
        [InlineData(640, 1.25, 896)]
        [InlineData(640, 1.5, 1024)]
        [InlineData(1280, 2, 2048)]
        public void ArtworkDecodeTracksPhysicalWidth(double width, double scale, int expected)
            => Assert.Equal(expected, Views.BlueprintGameArtwork.DecodeWidth(width, scale));

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CachedArtworkUsesTheLatestRoleForTheSameGame(bool motion)
        {
            var path = Path.Combine(root, "shared.png");
            WritePng(path, 64, 96, 42);
            Exception? error = null;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var coverOnly = true;
                    var art = new Views.BlueprintGameArtwork((_, cover) => cover == coverOnly ? path : null)
                    {
                        CoverViewport = new Rect(.44, 0, .56, 1),
                        Game = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "A" }
                    };
                    art.SetValue(Infrastructure.AdaptiveThemePaletteFactory.MotionEnabledActiveProperty, motion);
                    window = CreateWindow(art);
                    window.Show();
                    var layer = (System.Windows.Shapes.Rectangle)art.Children[1];
                    System.Windows.Media.ImageBrush Expect(Rect viewport)
                    {
                        PumpUntil(art.Dispatcher, () => layer.Fill is System.Windows.Media.ImageBrush brush &&
                            brush.Viewport == viewport, TimeSpan.FromSeconds(3));
                        var result = Assert.IsType<System.Windows.Media.ImageBrush>(layer.Fill);
                        Assert.Equal(viewport, result.Viewport);
                        return result;
                    }
                    var bitmap = Expect(art.CoverViewport).ImageSource;
                    coverOnly = false;
                    art.Game = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "A" };
                    Assert.Same(bitmap, Expect(new Rect(0, 0, 1, 1)).ImageSource);
                    coverOnly = true;
                    art.Game = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "A" };
                    Assert.Same(bitmap, Expect(art.CoverViewport).ImageSource);
                    art.SetValue(Infrastructure.AdaptiveThemePaletteFactory.MotionEnabledActiveProperty, false);
                    Assert.Equal(1d, layer.Opacity);
                    Assert.Null(((System.Windows.Shapes.Rectangle)art.Children[0]).Fill);
                }
                catch (Exception ex) { error = ex; }
                finally { window?.Close(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
            Assert.Null(error);
        }

        [Fact]
        public void ArtworkTracksRootDpiWithoutResizingAndRejectsSupersededGames()
        {
            var background = Path.Combine(root, "landscape.png");
            var cover = Path.Combine(root, "portrait.png");
            WritePng(background, 1024, 512, 42);
            WritePng(cover, 512, 1024, 99);
            Exception? error = null;
            var thread = new Thread(() =>
            {
                Window? window = null;
                try
                {
                    var a = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "A" };
                    var b = new GameSaveCenter.Contracts.GameStatusDto { PlayniteId = "B" };
                    var art = new Views.BlueprintGameArtwork((id, isCover) =>
                        id == "A" ? background : isCover ? cover : null) { Game = a, Width = 240 };
                    art.SetValue(Infrastructure.AdaptiveThemePaletteFactory.MotionEnabledActiveProperty, false);
                    window = CreateWindow(art);
                    window.Width = 320;
                    window.Show();
                    window.UpdateLayout();
                    var layer = (System.Windows.Shapes.Rectangle)art.Children[1];
                    void Expect(int width, int height)
                    {
                        bool Matches() => layer.Fill is System.Windows.Media.ImageBrush brush
                            && brush.ImageSource is BitmapSource image
                            && image.PixelWidth == width && image.PixelHeight == height;
                        PumpUntil(art.Dispatcher, Matches, TimeSpan.FromSeconds(3));
                        Assert.True(Matches(), $"Expected {width}x{height} at {System.Windows.Media.VisualTreeHelper.GetDpi(art).DpiScaleX}");
                        Assert.Equal(240d, art.ActualWidth);
                        Assert.Null(((System.Windows.Shapes.Rectangle)art.Children[0]).Fill);
                    }
                    void Scale(double scale) =>
                        System.Windows.Media.VisualTreeHelper.SetRootDpi(window, new DpiScale(scale, scale));
                    Scale(1);
                    Expect(256, 128);
                    Scale(1.5);
                    Expect(384, 192);
                    art.Game = b;
                    Assert.Null(layer.Fill);
                    Expect(192, 384);
                    Scale(2);
                    art.Game = a;
                    art.Game = b;
                    art.Game = a;
                    Assert.Null(layer.Fill);
                    Expect(512, 256);
                    Scale(1);
                    Expect(256, 128);
                }
                catch (Exception ex) { error = ex; }
                finally { window?.Close(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(25)));
            Assert.Null(error);
        }

        public void Dispose()
        {
            try { Directory.Delete(root, true); }
            catch { }
        }

        private static Window CreateWindow(UIElement content)
            => new Window
            {
                Content = content,
                Width = 120,
                Height = 120,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Opacity = 0.01
            };

        private static void PumpUntil(Dispatcher dispatcher, Func<bool> condition, TimeSpan timeout)
        {
            var frame = new DispatcherFrame();
            var started = DateTime.UtcNow;
            var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(10)
            };
            timer.Tick += (_, _) =>
            {
                if (condition() || DateTime.UtcNow - started >= timeout)
                {
                    timer.Stop();
                    frame.Continue = false;
                }
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void PumpFor(Dispatcher dispatcher, TimeSpan duration)
            => PumpUntil(dispatcher, () => false, duration);

        private static void WritePng(string path, int width, int height, byte value)
        {
            var pixels = new byte[width * height * 4];
            for (var index = 0; index < width * height; index++)
            {
                pixels[index * 4] = value;
                pixels[index * 4 + 1] = (byte)(255 - value);
                pixels[index * 4 + 2] = 127;
                pixels[index * 4 + 3] = 255;
            }

            var bitmap = BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, pixels, width * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }
    }
}
