using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json;
using Xunit;
using Xunit.Abstractions;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R11SaveWpf")]
public sealed class R7HistoryInterruptionBehaviorTests
{
    private const int Repetitions = 3;
    private static readonly TimeSpan SampleDuration = TimeSpan.FromMilliseconds(1400);
    private readonly ITestOutputHelper output;

    public R7HistoryInterruptionBehaviorTests(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompactHistoryInterruptionKeepsTheLastActionSelectionAndRealKeyboardFocus(bool motion)
    {
        ExceptionDispatchInfo? failure = null;
        var stages = new List<object>();
        var completed = 0;
        var evidenceDirectory = Environment.GetEnvironmentVariable("GSC_HISTORY_INTERRUPTION_DIRECTORY");
        var mode = motion ? "normal" : "reduced";
        string? closedImage = null;
        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var version = new BackupVersionDto { BackupId = "r7-focus-fixture" };
                var view = new SaveCenterView
                {
                    DataContext = new R08MotionReverseBehaviorTests.SaveHistoryInspectorSelectionFixture(version),
                    SystemMotionEnabledProviderForBehaviorTest = () => motion
                };
                AdaptiveThemePaletteFactory.SetMotionEnabledActive(view, motion);
                view.Resources["GscMotionSelection"] = new Duration(SampleDuration);
                var grid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var frame = Assert.IsType<Border>(view.FindName("SaveHistoryInspectorFrame"));
                var scroll = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryActionsScrollViewer"));
                var page = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryPageScrollViewer"));
                var launcher = Assert.IsAssignableFrom<ButtonBase>(view.FindName("SaveHistoryCompactDetailsButton"));
                var historyOpenFlag = typeof(SaveCenterView).GetField("historyInspectorOpen", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("The selected history inspector open state is unavailable.");
                frame.Resources["GscMotionSelection"] = new Duration(SampleDuration);
                window = new Window
                {
                    Content = view, Width = 900, Height = 640, ShowInTaskbar = false, ShowActivated = true,
                    WindowStyle = WindowStyle.None, Opacity = 0.01
                };
                AutomationProperties.SetName(window, "历史详情中断和焦点测试宿主");
                window.Show();
                window.Activate();
                window.UpdateLayout();
                view.ApplyResponsiveLayout(744, 460);
                window.UpdateLayout();
                RenderUntil(() => window.IsActive && LauncherHit(), "active history fixture and rendered launcher", requireRendering: true);
                Assert.Same(version, grid.SelectedItem);
                Assert.Equal(Visibility.Collapsed, frame.Visibility);
                var watch = Stopwatch.StartNew();
                var escPressCount = 0;
                var firstEscClosedInnerSurface = false;

                for (var iteration = 1; iteration <= Repetitions; iteration++)
                {
                    page.ScrollToTop();
                    window.UpdateLayout();
                    Assert.Same(launcher, Keyboard.Focus(launcher));
                    escPressCount = 0;
                    firstEscClosedInnerSurface = false;
                    Capture(iteration, "before-open");
                    ClickLauncher();
                    if (motion)
                    {
                        RenderUntil(() => OpeningInFlight() && scroll.IsKeyboardFocusWithin,
                            "opening with detail focus", requireRendering: true);
                        Capture(iteration, "opening-intermediate");
                        var beforeEscape = frame.Opacity;
                        EscapeFromFocusedDetails();
                        Assert.True(frame.IsVisible);
                        Assert.False(frame.IsHitTestVisible);
                        launcher.BringIntoView();
                        window.UpdateLayout();
                        RenderUntil(() => frame.IsVisible && !frame.IsHitTestVisible && HasClock()
                            && frame.Opacity > .001 && frame.Opacity < beforeEscape - .005 && LauncherHit(),
                            "exiting inspector with a still-clickable reopen control", requireRendering: true);
                        Capture(iteration, "closing-intermediate");
                        // The close must still be animated when the hit-tested reopen is issued.
                        Assert.True(!IsHistoryDetailOpen() && frame.IsVisible && !frame.IsHitTestVisible && HasClock(),
                            "The reopened operation must start while the prior exit is still active.");
                        var closingOpacity = frame.Opacity;
                        ClickLauncher(() =>
                        {
                            Capture(iteration, "reopen-routed-before-layout");
                            Assert.True(IsHistoryDetailOpen(), "The real routed Click did not reopen the selected version.");
                        });
                        Capture(iteration, "reopen-layout-observed");
                        Assert.True(frame.IsVisible && frame.IsHitTestVisible,
                            "The real reopen did not reactivate the visible inspector.");

                        // WPF's new clock is not considered animated until a frame
                        // beyond its starting point. Prove real opening progress,
                        // not a synchronous clock flag or just the final open state.
                        var reopenProgressObserved = false;
                        try
                        {
                            RenderUntil(() => IsHistoryDetailOpen() && frame.IsVisible && frame.IsHitTestVisible && HasClock()
                                && frame.Opacity > closingOpacity + .01 && frame.Opacity < .99
                                && scroll.IsKeyboardFocusWithin && ReferenceEquals(version, grid.SelectedItem),
                                "reopening frame reversed the active exit and retained detail focus", requireRendering: true);
                            reopenProgressObserved = true;
                        }
                        finally
                        {
                            Capture(iteration, reopenProgressObserved ? "reopen-clock-active" : "reopen-last-observed");
                        }
                        RenderUntil(OpenSettled, "reopened, no stale close and detail focus");
                    }
                    else
                    {
                        Assert.True(OpenClockFree(), "Reduced motion: opening must reach the visible state without an animation.");
                        Capture(iteration, "reduced-open-immediate");
                        RenderUntil(OpenSettled, "reduced open and detail focus");
                        EscapeFromFocusedDetails();
                        Assert.True(ClosedClockFree(), "Reduced motion: Escape must collapse without a pending animation.");
                        Capture(iteration, "reduced-close-immediate");
                        RenderUntil(ClosedSettled, "reduced close, usable list and launcher focus");
                        ClickLauncher();
                        Assert.True(OpenClockFree(), "Reduced motion: reopening must be instant and clock-free.");
                        RenderUntil(OpenSettled, "reduced reopen and detail focus");
                    }
                    Capture(iteration, "reopen-settled");
                    EscapeFromFocusedDetails();
                    if (!motion)
                        Assert.True(ClosedClockFree(), "The last reduced-motion Escape must collapse without an animation.");
                    RenderUntil(ClosedSettled, "last Escape wins, no hidden hit blocker and launcher refocused",
                        requireRendering: true);
                    Capture(iteration, "last-close-settled");
                    completed++;
                }
                if (!string.IsNullOrWhiteSpace(evidenceDirectory))
                {
                    var image = $"{mode}-closed-settled.png";
                    UiDiagnosticsExporters.SavePng(view, Path.Combine(evidenceDirectory, image));
                    closedImage = image;
                }

                bool HasClock() => DependencyPropertyHelper.GetValueSource(frame, UIElement.OpacityProperty).IsAnimated
                    || (frame.RenderTransform is TranslateTransform transform &&
                        DependencyPropertyHelper.GetValueSource(transform, TranslateTransform.YProperty).IsAnimated);

                bool OpeningInFlight() => frame.IsVisible && frame.IsHitTestVisible && HasClock()
                    && frame.Opacity > .08 && frame.Opacity < .9;

                bool OpenClockFree() => frame.IsVisible && frame.IsHitTestVisible && !HasClock()
                    && Math.Abs(frame.Opacity - 1) < .001
                    && Math.Abs(frame.RenderTransform.Transform(new Point(0, 0)).Y) < .001;

                bool IsHistoryDetailOpen() => (bool)historyOpenFlag.GetValue(view)!;

                bool OpenSettled() => IsHistoryDetailOpen() && OpenClockFree()
                    && scroll.IsKeyboardFocusWithin && ReferenceEquals(version, grid.SelectedItem);

                bool ClosedClockFree() => frame.Visibility == Visibility.Collapsed && !HasClock();

                bool ClosedSettled() => !IsHistoryDetailOpen() && ClosedClockFree()
                    && launcher.IsKeyboardFocused && LauncherHit() && ReferenceEquals(version, grid.SelectedItem);

                bool LauncherHit()
                {
                    if (!launcher.IsLoaded || !launcher.IsVisible || !launcher.IsEnabled || launcher.ActualWidth <= 0 ||
                        launcher.ActualHeight <= 0 || !view.IsAncestorOf(launcher)) return false;
                    var center = launcher.TranslatePoint(new Point(launcher.ActualWidth / 2, launcher.ActualHeight / 2), view);
                    var hit = view.InputHitTest(center) as DependencyObject;
                    return hit != null && (ReferenceEquals(hit, launcher) || launcher.IsAncestorOf(hit));
                }

                void ClickLauncher(Action? afterRoutedClick = null)
                {
                    Assert.True(LauncherHit(), "Do not invoke a hidden, disabled or covered control in the interruption fixture.");
                    launcher.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    afterRoutedClick?.Invoke();
                    window.UpdateLayout();
                }

                void EscapeFromFocusedDetails()
                {
                    escPressCount = 0;
                    firstEscClosedInnerSurface = false;
                    var innerSurfaces = VisibleInnerSurfaceChecks().ToArray();
                    PressEscape();
                    if (!frame.IsVisible || !frame.IsHitTestVisible)
                        return;

                    // An open tooltip/peek can legitimately consume Escape before
                    // the inspector. Require actual dismissal and retained focus;
                    // a dead or incorrectly routed first press must not be hidden.
                    Assert.True(innerSurfaces.Any(isOpen => !isOpen()),
                        "Escape did not start closing details or dismiss an observed inner surface.");
                    Assert.Same(version, grid.SelectedItem);
                    Assert.True(scroll.IsKeyboardFocusWithin, "Dismissing the inner surface must retain detail focus.");
                    firstEscClosedInnerSurface = true;
                    PressEscape();
                    Assert.True(!frame.IsVisible || !frame.IsHitTestVisible,
                        "The second Escape did not start closing the focused history detail.");
                }

                IEnumerable<Func<bool>> VisibleInnerSurfaceChecks()
                {
                    foreach (PresentationSource presentation in PresentationSource.CurrentSources)
                    {
                        if (!ReferenceEquals(presentation.Dispatcher, view.Dispatcher) ||
                            presentation.RootVisual is not Visual root)
                            continue;
                        foreach (var isOpen in FindOpen(root))
                            yield return isOpen;
                    }

                    IEnumerable<Func<bool>> FindOpen(DependencyObject node)
                    {
                        if (node is ToolTip { IsOpen: true, PlacementTarget: UIElement tooltipOwner } tip &&
                            view.IsAncestorOf(tooltipOwner))
                            yield return () => tip.IsOpen;
                        if (node is Popup { IsOpen: true, PlacementTarget: UIElement popupOwner } popup &&
                            view.IsAncestorOf(popupOwner))
                            yield return () => popup.IsOpen;
                        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                            foreach (var child in FindOpen(VisualTreeHelper.GetChild(node, index)))
                                yield return child;
                    }
                }

                void PressEscape()
                {
                    Assert.True(scroll.IsKeyboardFocusWithin, "Escape is routed from the actual current keyboard focus.");
                    var focused = Assert.IsAssignableFrom<UIElement>(Keyboard.FocusedElement);
                    var source = PresentationSource.FromVisual(focused)
                        ?? throw new InvalidOperationException("The focused details control has no presentation source.");
                    var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent
                    };
                    escPressCount++;
                    focused.RaiseEvent(args);
                    Assert.True(args.Handled, "The production details control did not handle routed Escape.");
                    window.UpdateLayout();
                }

                void Capture(int iteration, string at)
                {
                    stages.Add(new
                    {
                        Iteration = iteration, Stage = at, ElapsedMs = watch.Elapsed.TotalMilliseconds,
                        VersionId = (grid.SelectedItem as BackupVersionDto)?.BackupId, ExpectedVersionId = version.BackupId,
                        HistoryDetailOpen = IsHistoryDetailOpen(), Visibility = frame.Visibility.ToString(),
                        frame.IsVisible, frame.IsHitTestVisible, frame.Opacity,
                        OffsetY = frame.RenderTransform.Transform(new Point(0, 0)).Y,
                        Animated = HasClock(), Focus = (Keyboard.FocusedElement as FrameworkElement)?.Name,
                        FocusInsideDetails = scroll.IsKeyboardFocusWithin,
                        FocusOnLauncher = launcher.IsKeyboardFocused, LauncherHit = LauncherHit(),
                        EscPressCount = escPressCount, FirstEscClosedInnerSurface = firstEscClosedInnerSurface
                    });
                    Assert.Same(version, grid.SelectedItem);
                }
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                window?.Close();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        output.WriteLine($"history interruption: motion={motion}; completed={completed}/{Repetitions}; observed stages={stages.Count}");
        if (!string.IsNullOrWhiteSpace(evidenceDirectory))
        {
            Directory.CreateDirectory(evidenceDirectory);
            var report = new
            {
                Commit = typeof(R7HistoryInterruptionBehaviorTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .SingleOrDefault(x => x.Key == "GscBuildCommit")?.Value,
                Source = "ControlledWpfWindow-ProductionSaveCenterView-SyntheticHistory",
                Input = "rendered hit-tested WPF routed Click and Escape from actual keyboard focus; not physical input",
                TimingBoundary = "1.4s test-only selection clock; no Playnite, OS preference, physical keyboard or latency claim",
                Motion = mode, PlannedRepetitions = Repetitions, CompletedRepetitions = completed,
                FinalClosedImage = closedImage, Error = failure?.SourceException.ToString(), Stages = stages
            };
            var file = Path.Combine(evidenceDirectory, $"interruption-{mode}.json");
            File.WriteAllText(file, JsonConvert.SerializeObject(report, Formatting.Indented));
        }
        failure?.Throw();
        Assert.Equal(Repetitions, completed);
    }

    private static void RenderUntil(Func<bool> condition, string stage, bool requireRendering = false)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromSeconds(4) };
        var renderedStateObserved = false;
        EventHandler rendering = (_, _) =>
        {
            if (!condition()) return;
            renderedStateObserved = true;
            frame.Continue = false;
        };
        EventHandler deadline = (_, _) => frame.Continue = false;
        CompositionTarget.Rendering += rendering;
        timer.Tick += deadline;
        try
        {
            if (requireRendering || !condition())
            {
                timer.Start();
                Dispatcher.PushFrame(frame);
            }
            Assert.True(condition() && (!requireRendering || renderedStateObserved),
                $"Timed out observing {stage} in the rendered WPF view.");
        }
        finally
        {
            timer.Stop();
            timer.Tick -= deadline;
            CompositionTarget.Rendering -= rendering;
        }
    }
}
