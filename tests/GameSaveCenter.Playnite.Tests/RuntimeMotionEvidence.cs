using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace GameSaveCenter.Playnite.Tests;

/// <summary>
/// Optional, timestamped samples from real WPF CompositionTarget.Rendering callbacks.
/// Set GSC_MOTION_EVIDENCE_PATH to write; ordinary test runs stay side-effect free.
/// </summary>
internal sealed partial class RuntimeMotionEvidence : IDisposable
{
    private const string Header = "capture_id,phase,source,elapsed_ms,frame,opacity,x_dip,y_dip,visibility,is_visible,is_hit_test_visible";
    private readonly string? outputPath;
    private readonly string captureId;
    private readonly RenderedFrameEvidence? renderedFrames;
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private readonly List<string> rows = new List<string>();
    private FrameworkElement? target;
    private string phase = "untracked";
    private int frame;
    private bool disposed;

    public RuntimeMotionEvidence(string scenario)
    {
        outputPath = Environment.GetEnvironmentVariable("GSC_MOTION_EVIDENCE_PATH");
        captureId = $"{scenario}-{DateTime.UtcNow:yyyyMMddTHHmmssfffZ}";
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            renderedFrames = RenderedFrameEvidence.Create(scenario, captureId);
            CompositionTarget.Rendering += OnRendering;
        }
        else
            outputPath = null;
    }

    public bool Enabled => outputPath != null;

    public void Track(string nextPhase, FrameworkElement element)
    {
        if (!Enabled)
            return;

        phase = nextPhase;
        target = element;
        Capture("state");
    }

    public void Stop()
        => target = null;

    private void OnRendering(object? sender, EventArgs e)
        => Capture("rendering", (e as RenderingEventArgs)?.RenderingTime);

    private void Capture(string source, TimeSpan? renderingTime = null)
    {
        if (target == null || disposed)
            return;

        var offset = target.RenderTransform.Transform(new Point(0, 0));
        var elapsed = stopwatch.Elapsed.TotalMilliseconds;
        var ordinal = ++frame;
        rows.Add(string.Join(",", new[]
        {
            Csv(captureId),
            Csv(phase),
            source,
            elapsed.ToString("F3", CultureInfo.InvariantCulture),
            ordinal.ToString(CultureInfo.InvariantCulture),
            target.Opacity.ToString("F4", CultureInfo.InvariantCulture),
            offset.X.ToString("F3", CultureInfo.InvariantCulture),
            offset.Y.ToString("F3", CultureInfo.InvariantCulture),
            target.Visibility.ToString(),
            target.IsVisible ? "true" : "false",
            target.IsHitTestVisible ? "true" : "false"
        }));
        renderedFrames?.TryCapture(phase, source, ordinal, elapsed, renderingTime, target, offset);
    }

    private static string Csv(string value)
        => "\"" + value.Replace("\"", "\"\"") + "\"";

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        if (outputPath != null)
            CompositionTarget.Rendering -= OnRendering;
        if (outputPath == null || rows.Count == 0)
            return;

        var fullPath = Path.GetFullPath(outputPath);
        var parent = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        var writeHeader = !File.Exists(fullPath) || new FileInfo(fullPath).Length == 0;
        using (var writer = new StreamWriter(
            new FileStream(fullPath, FileMode.Append, FileAccess.Write, FileShare.Read),
            new UTF8Encoding(false)))
        {
            if (writeHeader)
                writer.WriteLine(Header);
            foreach (var row in rows)
                writer.WriteLine(row);
        }
        renderedFrames?.Save();
    }
}
