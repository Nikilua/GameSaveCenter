using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Newtonsoft.Json;

namespace GameSaveCenter.Playnite.Tests;

internal sealed partial class RuntimeMotionEvidence
{
    // Bounded opt-in capture of the one synthetic history-inspector case. Pixel
    // snapshots are created during the callback; PNG encoding waits until after
    // the test pumps the transitions. The ordinary suite does neither.
    private sealed class RenderedFrameEvidence
    {
        private const int MiddleFramesPerPhase = 3;
        private const double MaxPixelsWide = 680;
        private const double MaxPixelsHigh = 480;
        private readonly string outputDirectory;
        private readonly string captureId;
        private readonly List<(Frame State, BitmapSource Bitmap)> frames = new();
        private string? captureError;
        private bool capturing;

        private RenderedFrameEvidence(string outputDirectory, string captureId)
        {
            this.outputDirectory = outputDirectory;
            this.captureId = captureId;
        }

        public static RenderedFrameEvidence? Create(string scenario, string captureId)
        {
            var directory = Environment.GetEnvironmentVariable("GSC_HISTORY_MOTION_FRAME_DIRECTORY");
            return scenario == "save-details" && !string.IsNullOrWhiteSpace(directory)
                ? new RenderedFrameEvidence(directory, captureId) : null;
        }

        public void TryCapture(string phase, string source, int ordinal, double elapsedMs, TimeSpan? renderingTime,
            FrameworkElement target, Point offset)
        {
            if (capturing || captureError != null)
                return;

            var isOpen = phase == "details-open";
            var isClose = phase == "details-close";
            var reduced = phase == "reduced-motion-cancels-open-clock" || phase == "reduced-motion-close-is-immediate";
            if (!isOpen && !isClose && !reduced)
                return;

            var state = source == "state";
            string kind;
            if (state)
                kind = reduced ? "reduced-state" : "before-toggle";
            else if (!reduced && renderingTime.HasValue && target.IsVisible && target.Opacity > 0.02 && target.Opacity < 0.98
                     && (isOpen ? offset.Y > 0.1 : offset.Y < -0.1))
                kind = "animated-middle";
            else if (isClose && renderingTime.HasValue && target.Visibility == Visibility.Collapsed)
                kind = "closed-settled";
            else
                return;

            var sameKind = frames.Select(x => x.State).Where(x => x.Phase == phase && x.Kind == kind).ToList();
            var renderingMs = renderingTime?.TotalMilliseconds;
            if (sameKind.Count >= (kind == "animated-middle" ? MiddleFramesPerPhase : 1)
                || (renderingMs.HasValue && sameKind.Any(x => x.RenderingMs == renderingMs)))
                return;
            var previous = sameKind.LastOrDefault();
            if (previous != null && kind == "animated-middle"
                && Math.Abs(target.Opacity - previous.Opacity) < 0.025 && Math.Abs(offset.Y - previous.OffsetY) < 0.2)
                return;
            if (!(Window.GetWindow(target)?.Content is FrameworkElement view)
                || !view.IsLoaded || view.ActualWidth <= 0 || view.ActualHeight <= 0)
                return;

            capturing = true;
            try
            {
                var value = new Frame
                {
                    File = $"{captureId}-{ordinal:D4}-{phase}.png", Axis = "DIP",
                    Phase = phase, Kind = kind, Source = source, Ordinal = ordinal,
                    ElapsedMs = elapsedMs, RenderingMs = renderingMs, Opacity = target.Opacity,
                    OffsetY = offset.Y, Visibility = target.Visibility.ToString(), IsVisible = target.IsVisible,
                    HitTestVisible = target.IsHitTestVisible,
                    OpacityAnimated = DependencyPropertyHelper.GetValueSource(target, UIElement.OpacityProperty).IsAnimated,
                    OffsetAnimated = target.RenderTransform is TranslateTransform transform &&
                        DependencyPropertyHelper.GetValueSource(transform, TranslateTransform.YProperty).IsAnimated,
                    WidthDip = view.ActualWidth, HeightDip = view.ActualHeight
                };
                var scale = Math.Min(1, Math.Min(MaxPixelsWide / view.ActualWidth, MaxPixelsHigh / view.ActualHeight));
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth * scale),
                    (int)Math.Ceiling(view.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                bitmap.Render(view);
                bitmap.Freeze();
                frames.Add((value, bitmap));
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            {
                captureError = ex.GetType().Name;
            }
            finally
            {
                capturing = false;
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(outputDirectory);
            foreach (var (value, bitmap) in frames)
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output = new FileStream(Path.Combine(outputDirectory, value.File), FileMode.CreateNew);
                encoder.Save(output);
            }
            var report = new
            {
                CaptureId = captureId,
                Commit = typeof(RuntimeMotionEvidence).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .SingleOrDefault(x => x.Key == "GscBuildCommit")?.Value,
                Source = "ControlledWpfWindow-ProductionSaveCenterView-SyntheticHistory",
                Input = "routed WPF clicks; not physical input",
                TimingBoundary = "R08's test-only one-second selection duration and test motion-provider override; recording adds rendering work; not Playnite, product latency or DWM presentation",
                CaptureError = captureError,
                Frames = frames.Select(x => x.State).ToList()
            };
            File.WriteAllText(Path.Combine(outputDirectory, captureId + ".json"),
                JsonConvert.SerializeObject(report, Formatting.Indented));
        }

        private sealed class Frame
        {
            public string File { get; set; } = "";
            public string Phase { get; set; } = "";
            public string Kind { get; set; } = "";
            public string Source { get; set; } = "";
            public int Ordinal { get; set; }
            public double ElapsedMs { get; set; }
            public double? RenderingMs { get; set; }
            public double Opacity { get; set; }
            public string Axis { get; set; } = "";
            public double OffsetY { get; set; }
            public string Visibility { get; set; } = "";
            public bool IsVisible { get; set; }
            public bool HitTestVisible { get; set; }
            public bool OpacityAnimated { get; set; }
            public bool OffsetAnimated { get; set; }
            public double WidthDip { get; set; }
            public double HeightDip { get; set; }
        }
    }
}
