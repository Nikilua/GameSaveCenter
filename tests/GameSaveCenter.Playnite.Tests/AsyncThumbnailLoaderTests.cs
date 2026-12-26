using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameSaveCenter.Playnite.Converters;
using Xunit;

namespace GameSaveCenter.Playnite.Tests
{
    [Collection("ThumbnailLoader")]
    public sealed class AsyncThumbnailLoaderTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "GameSaveCenter.Thumbnail.Tests", Guid.NewGuid().ToString("N"));

        public AsyncThumbnailLoaderTests()
        {
            Directory.CreateDirectory(root);
        }

        [Fact]
        public async Task LoadAsync_ReturnsFrozenBoundedImage()
        {
            var path = Path.Combine(root, "thumb.png");
            WritePng(path, 60);

            var image = await AsyncThumbnailLoader.LoadAsync(path, 96, System.Threading.CancellationToken.None);

            Assert.NotNull(image);
            Assert.True(image!.IsFrozen);
            Assert.True(image.PixelWidth <= 96);
        }

        [Fact]
        public async Task LoadAsync_MissingFile_ReturnsNull()
        {
            Assert.Null(await AsyncThumbnailLoader.LoadAsync(Path.Combine(root, "missing.png"), 96, System.Threading.CancellationToken.None));
        }

        [Fact]
        public async Task LoadAsync_ServesCachedInstanceForUnchangedFile()
        {
            var path = Path.Combine(root, "cached.png");
            WritePng(path, 90);

            var first = await AsyncThumbnailLoader.LoadAsync(path, 96, System.Threading.CancellationToken.None);
            var second = await AsyncThumbnailLoader.LoadAsync(path, 96, System.Threading.CancellationToken.None);

            Assert.Same(first, second);
        }

        [Fact]
        public async Task CachedCoverSkipsHeaderReadButReplacementUsesNewOrientation()
        {
            var path = Path.Combine(root, "portrait.png");
            WritePng(path, 60, 120, 15);
            var first = await AsyncThumbnailLoader.LoadAsync(path, 384, CancellationToken.None, preserveSourceSize: true);
            Assert.NotNull(first);
            Assert.Equal(120, first!.PixelHeight);
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var cached = await AsyncThumbnailLoader.LoadAsync(path, 512, CancellationToken.None, preserveSourceSize: true);
                Assert.Same(first, cached);
            }
            var timestamp = File.GetLastWriteTimeUtc(path);
            WritePng(path, 240, 80, 20);
            File.SetLastWriteTimeUtc(path, timestamp.AddSeconds(5));
            var replacement = await AsyncThumbnailLoader.LoadAsync(path, 128, CancellationToken.None, preserveSourceSize: true);
            Assert.NotNull(replacement);
            Assert.Equal(128, replacement!.PixelWidth);
            Assert.True(replacement.PixelHeight < replacement.PixelWidth);
            AsyncThumbnailLoader.ClearCache();
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Null(await AsyncThumbnailLoader.LoadAsync(path, 128, CancellationToken.None, preserveSourceSize: true));
        }

        [Fact]
        public void CacheAccountsForHighBitDepthAndRowPadding()
        {
            long Estimate(PixelFormat format, int stride) => AsyncThumbnailLoader.EstimateCacheBytes(
                BitmapSource.Create(3, 2, 96, 96, format, null, new byte[stride * 2], stride));
            Assert.Equal(24L, Estimate(PixelFormats.Gray8, 4));
            Assert.Equal(24L, Estimate(PixelFormats.Bgra32, 12));
            Assert.Equal(40L, Estimate(PixelFormats.Rgb48, 20));
            Assert.Equal(48L, Estimate(PixelFormats.Rgba64, 24));
        }

        [Fact]
        public async Task CaseOnlyPathChangeRefreshesTheSameEvictionEntry()
        {
            AsyncThumbnailLoader.ClearCache();
            var path = Path.Combine(root, "artwork.png");
            var alias = Path.Combine(root, "ARTWORK.PNG");
            WritePng(path, 90);
            var first = await AsyncThumbnailLoader.LoadAsync(path, 48, CancellationToken.None);
            Assert.NotNull(first);
            var limit = AsyncThumbnailLoader.CaptureDiagnostics().CacheLimit;
            for (var i = 1; i < limit; i++)
                await AsyncThumbnailLoader.LoadAsync(path, 48 + i, CancellationToken.None);

            Assert.Same(first, await AsyncThumbnailLoader.LoadAsync(alias, 48, CancellationToken.None));
            await AsyncThumbnailLoader.LoadAsync(path, 48 + limit, CancellationToken.None);
            Assert.Same(first, await AsyncThumbnailLoader.LoadAsync(path, 48, CancellationToken.None));
            Assert.Equal(limit, AsyncThumbnailLoader.CaptureDiagnostics().CacheCount);
        }

        [Fact]
        public async Task ConcurrentArtworkRequestsDecodeOncePerPhysicalSize()
        {
            AsyncThumbnailLoader.ClearCache();
            AsyncThumbnailLoader.ResetDiagnostics();
            var path = Path.Combine(root, "shared.png");
            WritePng(path, 1536, 864, 90);

            var images = await Task.WhenAll(Enumerable.Range(0, 24).Select(index =>
                AsyncThumbnailLoader.LoadAsync(path, index % 2 == 0 ? 1024 : 512,
                    CancellationToken.None, preserveSourceSize: true)));

            Assert.Equal(1024, images[0]!.PixelWidth);
            Assert.Equal(512, images[1]!.PixelWidth);
            for (int i = 2; i < images.Length; i++)
                Assert.Same(images[i % 2], images[i]);
            var diagnostics = AsyncThumbnailLoader.CaptureDiagnostics();
            Assert.Equal(2, diagnostics.DecodeStartCount);
            Assert.Equal(22, diagnostics.CacheHitCount);
            Assert.InRange(diagnostics.CachedBytes, 1, diagnostics.CacheByteLimit);
        }

        [Fact]
        public async Task CancellingOwnerAndWaiterKeepsRemainingArtworkRequestAlive()
        {
            var path = Path.Combine(root, "handoff.png");
            WritePng(path, 320, 180, 91);
            using var owner = new CancellationTokenSource();
            using var waiter = new CancellationTokenSource();
            var gate = (SemaphoreSlim)typeof(AsyncThumbnailLoader).GetField("Gate",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            var held = 0;
            Task<BitmapSource?> remaining;
            try
            {
                while (gate.Wait(0)) held++;
                var first = AsyncThumbnailLoader.LoadAsync(path, 256, owner.Token);
                await WaitForQueue(1);
                var second = AsyncThumbnailLoader.LoadAsync(path, 256, waiter.Token);
                remaining = AsyncThumbnailLoader.LoadAsync(path, 256, CancellationToken.None);
                await WaitForQueue(3);
                waiter.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
                owner.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
                Assert.Equal(1, AsyncThumbnailLoader.PendingDecodeRequests);
            }
            finally
            {
                if (held > 0) gate.Release(held);
            }
            Assert.NotNull(await remaining);
            Assert.Equal(0, AsyncThumbnailLoader.PendingDecodeRequests);
            Assert.Same(await remaining, await AsyncThumbnailLoader.LoadAsync(path, 256, CancellationToken.None));

            static async Task WaitForQueue(int count)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                while (AsyncThumbnailLoader.PendingDecodeRequests != count)
                    await Task.Delay(10, timeout.Token);
            }
        }

        [Fact]
        public async Task LoadAsync_InvalidImageReturnsNullAndDoesNotKeepTheFileOpen()
        {
            var path = Path.Combine(root, "invalid.png");
            File.WriteAllText(path, "not an image");

            Assert.Null(await AsyncThumbnailLoader.LoadAsync(path, 96, CancellationToken.None));

            File.Delete(path);
            Assert.False(File.Exists(path));
        }

        [Fact]
        public async Task LoadAsync_GifAndUnsupportedExtensionAreHandledWithinBounds()
        {
            var gifPath = Path.Combine(root, "animated.gif");
            var unsupportedPath = Path.Combine(root, "unsupported.tiff");
            WriteGif(gifPath, 32, 20, 171);
            File.Copy(gifPath, unsupportedPath);

            var image = await AsyncThumbnailLoader.LoadAsync(gifPath, 48, CancellationToken.None);
            var unsupported = await AsyncThumbnailLoader.LoadAsync(unsupportedPath, 96, CancellationToken.None);

            Assert.NotNull(image);
            Assert.True(image!.IsFrozen);
            Assert.InRange(image.PixelWidth, 32, 48);
            Assert.InRange(image.PixelHeight, 20, 30);
            Assert.Null(unsupported);
            File.Delete(unsupportedPath);
            Assert.False(File.Exists(unsupportedPath));
        }

        [Fact]
        public async Task LoadAsync_ConcurrentScrollWindowStaysWithinDecodeAndCacheBounds()
        {
            AsyncThumbnailLoader.ClearCache();
            AsyncThumbnailLoader.ResetDiagnostics();
            var paths = Enumerable.Range(0, 120)
                .Select(index =>
                {
                    var path = Path.Combine(root, "window-" + index + ".png");
                    WritePng(path, 64, 64, (byte)index);
                    return path;
                })
                .ToArray();

            var images = await Task.WhenAll(paths.Select(path => AsyncThumbnailLoader.LoadAsync(path, 96, CancellationToken.None)));
            Assert.All(images, image => Assert.NotNull(image));

            var diagnostics = AsyncThumbnailLoader.CaptureDiagnostics();
            Assert.Equal(120, diagnostics.RequestCount);
            Assert.InRange(diagnostics.PeakConcurrentDecodes, 1, 3);
            Assert.InRange(diagnostics.CacheCount, 1, diagnostics.CacheLimit);
            Assert.Equal(diagnostics.DecodeStartCount, diagnostics.DecodeSuccessCount);

            foreach (var path in paths)
                File.Delete(path);
            Assert.All(paths, path => Assert.False(File.Exists(path)));
        }

        [Fact]
        public async Task LoadAsync_CancelledRequestDoesNotReturnAnImage()
        {
            var path = Path.Combine(root, "cancelled.png");
            WritePng(path, 64, 64, 91);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => AsyncThumbnailLoader.LoadAsync(path, 96, cancellation.Token));
        }

        public void Dispose()
        {
            try { Directory.Delete(root, true); }
            catch { }
        }

        private static void WritePng(string path, byte value)
            => WritePng(path, 1, 1, value);

        private static void WritePng(string path, int width, int height, byte value)
        {
            var pixels = Enumerable.Repeat(value, width * height * 4).ToArray();
            for (var index = 0; index < width * height; index++)
            {
                pixels[index * 4 + 1] = (byte)(255 - value);
                pixels[index * 4 + 2] = 127;
                pixels[index * 4 + 3] = 255;
            }

            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }

        private static void WriteGif(string path, int width, int height, byte value)
        {
            var pixels = Enumerable.Repeat(value, width * height * 4).ToArray();
            for (var index = 0; index < width * height; index++)
            {
                pixels[index * 4 + 1] = (byte)(255 - value);
                pixels[index * 4 + 2] = 127;
                pixels[index * 4 + 3] = 255;
            }

            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            var encoder = new GifBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }
    }
}
