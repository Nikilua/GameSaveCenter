using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GameSaveCenter.Playnite.Diagnostics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class UiAuditEffectiveVisibilityTests
{
    [Theory]
    [InlineData(Visibility.Hidden, 1d)]
    [InlineData(Visibility.Collapsed, 1d)]
    [InlineData(Visibility.Hidden, 1.5d)]
    [InlineData(Visibility.Collapsed, 1.5d)]
    public void SameSixDipOverflowBlocksWhileVisibleButNotUnderHiddenGrandparent(Visibility parentVisibility, double dpiScale)
    {
        Exception? failure = null;
        var output = Path.Combine(Path.GetTempPath(), "gsc-audit-visible-overflow-" + Guid.NewGuid().ToString("N"));
        var gateDirectory = Path.Combine(output, "gates");
        var gate = Path.Combine(gateDirectory, "CHILD_LAYOUT_OVERFLOW.json");
        var thread = new Thread(() =>
        {
            try
            {
                var root = new Grid { Width = 100, Height = 100 };
                var hiddenParent = new Grid { Name = "ProbeAncestor" };
                var canvas = new Canvas();
                var child = new Border { Name = "OverflowProbe", Width = 26, Height = 20, Background = Brushes.Red };
                Canvas.SetLeft(child, 80);
                canvas.Children.Add(child);
                hiddenParent.Children.Add(canvas);
                root.Children.Add(hiddenParent);
                VisualTreeHelper.SetRootDpi(root, new DpiScale(dpiScale, dpiScale));
                root.Measure(new Size(100, 100));
                root.Arrange(new Rect(0, 0, 100, 100));
                root.UpdateLayout();

                var dpi = VisualTreeHelper.GetDpi(root);
                Assert.Equal(dpiScale, dpi.DpiScaleX);
                Assert.Equal(dpiScale, dpi.DpiScaleY);

                Assert.False(root.IsVisible); // detached WPF harness, not a reason to ignore a visible declaration
                Assert.Null(RealHostUiAuditService.FindExplicitlyHiddenLayoutAncestor(child));
                Assert.Equal(106d, RightEdge(), 6);
                RealHostUiAuditService.CheckChildLayoutOverflow(root, output, "workspace-test", "Test");
                Assert.True(File.Exists(gate), $"Expected an overflow gate at {dpiScale:P0} WPF scale.");
                Assert.Contains("OverflowProbe: 80,0-106,20 (root 100x100)", File.ReadAllText(gate));
                Assert.Contains("route=workspace-test", File.ReadAllText(gate));

                // Do not run a layout pass: model the retained descendant bounds from
                // the previous workspace after its owning view has been hidden.
                hiddenParent.Visibility = parentVisibility;
                Assert.Equal(Visibility.Visible, child.Visibility);
                Assert.False(child.IsVisible);
                Assert.Same(hiddenParent, RealHostUiAuditService.FindExplicitlyHiddenLayoutAncestor(child));
                Assert.Equal(106d, RightEdge(), 6);
                RealHostUiAuditService.CheckChildLayoutOverflow(root, output, "workspace-test", "Test");
                Assert.False(File.Exists(gate));
                var report = JObject.Parse(File.ReadAllText(Path.Combine(gateDirectory, "overflow-classification.json")));
                Assert.Empty((JArray)report["RealFixedLayoutOverflow"]!);
                var diagnostic = Assert.Single((JArray)report["AuditFalsePositive"]!).ToString();
                Assert.Contains("reason=hidden-ancestor", diagnostic);
                Assert.Contains("Grid#ProbeAncestor", diagnostic);
                Assert.Contains($"ancestorVisibility={parentVisibility}/False", diagnostic);
                Assert.Contains("childVisibility=Visible/False", diagnostic);

                double RightEdge() => child.TransformToAncestor(root)
                    .TransformBounds(new Rect(0, 0, child.ActualWidth, child.ActualHeight)).Right;
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "WPF overflow regression did not exit.");
            Assert.Null(failure);
        }
        finally
        {
            if (!thread.IsAlive && Directory.Exists(output))
                Directory.Delete(output, recursive: true);
        }
    }
}
