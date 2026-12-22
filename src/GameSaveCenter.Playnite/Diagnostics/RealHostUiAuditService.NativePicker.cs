using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // Only the protected visual lane sets this flag. No product input fallback is permitted.
    private static async Task CaptureNativePickerAsync(DashboardView dashboard, Window window, string outputRoot,
        string theme, Guid game, int width, int height, bool dimensionMatch)
    {
        if (Environment.GetEnvironmentVariable("GSC_UI_AUDIT_REAL_PICKER_POINTER") != "1") return;
        var rows = new List<object>();
        var status = "not-verified";
        string? failure = null;
        string? photo = null;
        var stage = "preflight";
        var desk = IntPtr.Zero;
        var hwnd = IntPtr.Zero;
        string? desktopName = null;
        string? threadDesktopName = null;
        using var process = Process.GetCurrentProcess();
        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT");
        var scale = GetRenderScale(dashboard);
        var report = Path.Combine(outputRoot, $"picker-native-{width}x{height}.json");

        try
        {
            RequirePicker(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
                && Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
                && Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") == "Nikilua/GameSaveCenter"
                && Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") == "pull_request"
                && Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") == "dot/ui-blueprint-20261215"
                && Environment.GetEnvironmentVariable("GITHUB_BASE_REF") == "main"
                && Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") == "after-wide",
                "Only the protected hosted PR lane may use OS input.");
            var checkout = Path.GetFullPath(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "");
            var profile = Path.Combine(checkout, ".tmp", "blueprint-host-profile");
            var arguments = Environment.GetCommandLineArgs();
            var hostExecutable = Environment.GetEnvironmentVariable("GSC_BLUEPRINT_HOST_EXE");
            var pipe = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME");
            const string pipePrefix = "GameSaveCenter.Worker.Audit.";
            RequirePicker(!string.IsNullOrEmpty(hostExecutable) && PickerEqualPath(process.MainModule?.FileName, hostExecutable!)
                && !string.IsNullOrEmpty(pipe) && pipe!.StartsWith(pipePrefix, StringComparison.Ordinal)
                && pipe == Environment.GetEnvironmentVariable("GameSaveCenter__PipeName")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GSC_UI_AUDIT_EVENT_PIPE_NAME")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"),
                "The pinned executable or private Worker pipes could not be reconciled.");
            RequirePicker(ReferenceEquals(window, Application.Current.MainWindow) && IsGenuinelyEmbeddedDashboard(dashboard)
                && process.ProcessName == "Playnite.DesktopApp"
                && arguments.Skip(1).Count(a => a == "--userdatadir") == 1
                && Array.IndexOf(arguments, "--userdatadir") + 1 < arguments.Length
                && PickerEqualPath(arguments[Array.IndexOf(arguments, "--userdatadir") + 1], profile)
                && PickerEqualPath(dashboard.PluginForAudit.PlayniteApi.Paths.ConfigurationPath, profile)
                && PickerEqualPath(outputRoot, Path.Combine(checkout, "artifacts", "ui-qa", "blueprint-host"))
                && Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"), out var fixture)
                && Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var seedRun)
                && fixture != Guid.Empty && fixture == seedRun
                && !string.IsNullOrEmpty(commit) && commit == Environment.GetEnvironmentVariable("GSC_BLUEPRINT_EXPECTED_SHA")
                && typeof(DashboardView).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                    .InformationalVersion.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true,
                "The installed assembly, existing fixture or isolated host identity is not verified.");
            var marker = JObject.Parse(File.ReadAllText(Path.Combine(profile, ".gsc-playnite-audit-profile.json")));
            RequirePicker((int?)marker["SchemaVersion"] == 2 && (string?)marker["CreatedBy"] == "blueprint-host-ci"
                && Guid.TryParse((string?)marker["ProfileId"], out _)
                && PickerEqualPath((string?)marker["ProfilePath"], profile) && PickerEqualPath((string?)marker["RepositoryRoot"], checkout),
                "The private Playnite profile marker does not match.");
            RequirePicker(dimensionMatch && Environment.UserInteractive && process.SessionId != 0,
                "Exact requested viewport or interactive Windows session is unavailable.");
            desk = PickerNative.OpenInputDesktop(0, false, 1); // DESKTOP_READOBJECTS, no switching
            hwnd = new WindowInteropHelper(window).Handle;
            desktopName = PickerNative.DesktopName(desk);
            threadDesktopName = PickerNative.DesktopName(PickerNative.GetThreadDesktop(PickerNative.GetCurrentThreadId()));
            RequirePicker(desk != IntPtr.Zero && hwnd != IntPtr.Zero && desktopName != null
                && string.Equals(desktopName, threadDesktopName, StringComparison.OrdinalIgnoreCase),
                "No matching interactive desktop and Playnite HWND.");
            window.Activate(); // No forced focus, session switching, or privilege changes.
            await WaitForRenderAsync(dashboard.Dispatcher);
            EnsureForeground();

            var shell = FindVisualChildren<AcrylicProductionShellView>(dashboard).Single(s => s.IsVisible);
            var button = (Button)shell.FindName("GameContextButton");
            var picker = (FrameworkElement)shell.FindName("PickerOverlay");
            var pickerSearch = (TextBox)shell.FindName("GameSearchTextBox");
            var command = (ButtonBase)shell.FindName("HeaderCommandDirectoryButton");
            var commandOverlay = (FrameworkElement)shell.FindName("CommandDirectoryOverlay");
            var commandSearch = (TextBox)shell.FindName("CommandDirectorySearchTextBox");
            var notification = (ButtonBase)shell.FindName("HeaderNotificationsButton");
            var body = (Grid)button.Content;
            var icon = body.Children.OfType<ContentControl>().Single();
            var labels = body.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().ToArray();
            var arrow = body.Children.OfType<System.Windows.Shapes.Path>().Single();
            RequirePicker(labels.Length == 2 && labels.All(l => !string.IsNullOrWhiteSpace(l.Text))
                && !picker.IsVisible && !commandOverlay.IsVisible, "The real game context is not ready.");
            var model = dashboard.ViewModelForAudit;
            RequirePicker(string.Equals(model.SelectedGame?.PlayniteId, game.ToString("D"), StringComparison.OrdinalIgnoreCase),
                "The synthetic game changed.");
            // WPF returns a zero-width insertion caret, not a glyph box, from GetCharacterRect.
            // Use opposite sides of the first laid-out character, keeping the sample within visible text.
            Point SampleText(TextBlock label, string name, out double textRight)
            {
                stage = name + "-geometry";
                var leading = label.ContentStart.GetInsertionPosition(LogicalDirection.Forward);
                var trailing = leading.GetNextInsertionPosition(LogicalDirection.Forward);
                RequirePicker(trailing != null, "The rendered label has no next insertion position.");
                var before = leading.GetCharacterRect(LogicalDirection.Forward);
                var after = trailing!.GetCharacterRect(LogicalDirection.Backward);
                var end = label.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
                rows.Add(new { stage, label.ActualWidth, label.ActualHeight,
                    LeadingCaret = before.ToString(), TrailingCaret = after.ToString(), EndCaret = end.ToString() });
                RequirePicker(!before.IsEmpty && !after.IsEmpty && !end.IsEmpty,
                    "The rendered label's insertion geometry is unavailable.");
                var left = Math.Max(0, Math.Min(before.X, after.X));
                var right = Math.Min(label.ActualWidth, Math.Max(before.X, after.X));
                var top = Math.Max(0, Math.Max(before.Top, after.Top));
                var bottom = Math.Min(label.ActualHeight, Math.Min(before.Bottom, after.Bottom));
                RequirePicker(right - left > 1 && bottom - top > 1,
                    "No visible interval spans the rendered label's first character.");
                var visibleEnd = Math.Min(label.ActualWidth, Math.Max(right, end.Right));
                textRight = label.TranslatePoint(new Point(visibleEnd, 0), button).X;
                return label.TranslatePoint(new Point((left + right) / 2, (top + bottom) / 2), button);
            }
            Point Center(FrameworkElement element)
                => element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), button);
            var title = SampleText(labels[0], "title", out var titleRight);
            var platform = SampleText(labels[1], "platform", out var platformRight);
            stage = "center-gap-geometry";
            var textRight = Math.Max(titleRight, platformRight);
            var arrowLeft = arrow.TranslatePoint(new Point(), button).X;
            rows.Add(new { stage, TextRight = textRight, ArrowLeft = arrowLeft });
            RequirePicker(arrowLeft - textRight > 6, "There is no verified blank gap between text and the arrow.");
            var points = new[]
            {
                ("icon", Center(icon)), ("title", title), ("platform", platform),
                ("center-gap", new Point((textRight + arrowLeft) / 2, button.ActualHeight / 2)),
                ("arrow", Center(arrow)),
                ("left-edge", new Point(4, button.ActualHeight / 2)),
                ("right-edge", new Point(button.ActualWidth - 4, button.ActualHeight / 2))
            };
            foreach (var (name, point) in points)
            {
                stage = name;
                var opens = 0;
                DependencyPropertyChangedEventHandler visibility = (_, e) => { if (Equals(e.NewValue, true)) opens++; };
                picker.IsVisibleChanged += visibility;
                try
                {
                    await MouseClick(button, point);
                    await AwaitPicker(() => picker.IsVisible && pickerSearch.IsKeyboardFocused, "Picker/search focus was not reached.");
                    RequirePicker(opens == 1 && !commandOverlay.IsVisible, "Expected exactly one picker opening, no command search.");
                    if (name == "title")
                    {
                        photo = $"picker-native-{width}x{height}-open.png";
                        UiDiagnosticsExporters.SavePng(dashboard, Path.Combine(outputRoot, photo), scale);
                    }
                    Escape(pickerSearch);
                    await AwaitPicker(() => !picker.IsVisible && button.IsKeyboardFocused, "Escape did not close and restore focus.");
                    rows.Add(new { stage, OpenCount = opens, SearchFocused = true, EscapeRestoredFocus = true });
                }
                finally { picker.IsVisibleChanged -= visibility; }
            }
            stage = "command-search";
            await MouseClick(command, new Point(command.ActualWidth / 2, command.ActualHeight / 2));
            await AwaitPicker(() => commandOverlay.IsVisible && commandSearch.IsKeyboardFocused, "Independent command search did not open.");
            RequirePicker(!picker.IsVisible, "Command search also opened the picker.");
            Escape(commandSearch);
            await AwaitPicker(() => !commandOverlay.IsVisible, "Command search did not close.");
            rows.Add(new { stage, CommandSearchFocused = true, PickerOpen = false });

            stage = "notifications";
            if (notification.IsVisible || width == 1600)
            {
                await MouseClick(notification, new Point(notification.ActualWidth / 2, notification.ActualHeight / 2));
                await AwaitPicker(() => model.CurrentWorkspace == WorkspaceKind.Notifications, "Independent notifications did not navigate.");
                RequirePicker(!picker.IsVisible && !commandOverlay.IsVisible, "Notifications opened a picker or command search.");
                rows.Add(new { stage, IndependentNavigation = true });
                dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Saves); // restore only harness navigation
                model.SaveTabIndex = 0;
            }
            else rows.Add(new { stage, IndependentNavigation = false, Reason = "Not exposed at this actual viewport." });
            status = "passed";
        }
        catch (Exception exception) { failure = exception.Message; }
        finally
        {
            if (desk != IntPtr.Zero) PickerNative.CloseDesktop(desk);
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = status, Stage = stage, Failure = failure, Commit = commit, Process = process.Id,
                WindowHandle = hwnd.ToInt64(), Desktop = desktopName, ThreadDesktop = threadDesktopName,
                Input = "Windows SendInput; not physical hardware",
                RequestedWidth = width, RequestedHeight = height, ActualWidth = dashboard.ActualWidth,
                ActualHeight = dashboard.ActualHeight, theme, scale, photo, Rows = rows
            }, report);
        }

        void EnsureForeground()
        {
            var foreground = PickerNative.GetForegroundWindow();
            var foregroundThread = PickerNative.GetWindowThreadProcessId(foreground, out var owner);
            var heldKeys = new[] { 1, 2, 0x10, 0x11, 0x12, 0x5B, 0x5C }
                .Where(k => PickerNative.GetAsyncKeyState(k) < 0).ToArray();
            var cursorReady = PickerNative.GetCursorPos(out var cursor);
            if (!window.IsVisible || !window.IsActive || !cursorReady || foreground != hwnd
                || foregroundThread != PickerNative.GetCurrentThreadId() || owner != (uint)process.Id
                || Mouse.Captured != null || heldKeys.Length != 0)
            {
                rows.Add(new { stage, Guard = "before-input", window.IsVisible, window.IsActive,
                    CursorReady = cursorReady, cursor.X, cursor.Y, Foreground = foreground.ToInt64(), Owner = owner,
                    ForegroundThread = foregroundThread, ExpectedThread = PickerNative.GetCurrentThreadId(),
                    HeldKeys = heldKeys, Capture = PickerRoute(Mouse.Captured as DependencyObject) });
                throw new InvalidOperationException("The verified Playnite window is no longer the sole foreground input target.");
            }
        }

        async Task MouseClick(ButtonBase target, Point point)
        {
            EnsureForeground();
            RequirePicker(target.IsLoaded && target.IsVisible && target.IsEnabled && ReferenceEquals(Window.GetWindow(target), window)
                && point.X > 0 && point.Y > 0 && point.X < target.ActualWidth && point.Y < target.ActualHeight,
                "This sample is outside the actual enabled button.");
            var screen = target.PointToScreen(point);
            var px = new PickerNative.Point { X = checked((int)Math.Round(screen.X)), Y = checked((int)Math.Round(screen.Y)) };
            RequirePicker(NativeWindowAt(px), "Screen point is not inside the exact Playnite HWND.");
            var routed = window.InputHitTest(window.PointFromScreen(new Point(px.X, px.Y))) as DependencyObject;
            rows.Add(new { stage, px.X, px.Y, PreflightRoute = PickerRoute(routed), Capture = PickerRoute(Mouse.Captured as DependencyObject) });
            RequirePicker(PickerRoutesTo(routed, target), "WPF preflight sees an obstruction; no click was sent.");
            RequirePicker(PickerNative.SetCursorPos(px.X, px.Y), "Windows did not move the cursor.");
            await Task.Delay(60);
            EnsureForeground();
            RequirePicker(PickerNative.GetCursorPos(out var actual) && actual.X == px.X && actual.Y == px.Y && NativeWindowAt(px)
                && PickerRoutesTo(window.InputHitTest(window.PointFromScreen(new Point(px.X, px.Y))) as DependencyObject, target),
                "The input point changed after hover; no click was sent.");

            var clickCount = 0;
            var trace = new List<object>();
            var nativeMessages = new List<object>();
            var source = HwndSource.FromHwnd(hwnd);
            RequirePicker(source != null, "The Playnite window has no WPF native message source.");
            HwndSourceHook observeNative = (IntPtr _, int message, IntPtr hit, IntPtr __, ref bool handled) =>
            {
                // Mouse activation, hit testing, capture/cancel and client/non-client click traffic.
                if (nativeMessages.Count < 32 && (message == 0x0021 || message == 0x0084 || message == 0x0215
                    || message == 0x001F || message == 0x0201 || message == 0x0202 || message == 0x0203
                    || message == 0x00A1 || message == 0x00A2))
                    nativeMessages.Add(new { Message = $"0x{message:X4}", HitOrButtons = hit.ToInt64(), HandledAtHook = handled });
                return IntPtr.Zero; // Read-only: never handles or redirects a host message.
            };
            var hostDown = false;
            var hostUp = false;
            var pluginDown = false;
            var pluginUp = false;
            MouseButtonEventHandler pointer = (sender, e) =>
            {
                if (e.ChangedButton != MouseButton.Left) return;
                var host = ReferenceEquals(sender, window);
                if (e.RoutedEvent == Mouse.PreviewMouseDownEvent) { if (host) hostDown = true; else pluginDown = true; }
                if (e.RoutedEvent == Mouse.PreviewMouseUpEvent) { if (host) hostUp = true; else pluginUp = true; }
                trace.Add(new
                {
                    Layer = host ? "PlayniteWindow" : "PluginDashboard",
                    Event = e.RoutedEvent.Name, OriginalSource = PickerRoute(e.OriginalSource as DependencyObject),
                    e.Handled, Capture = PickerRoute(Mouse.Captured as DependencyObject)
                });
            };
            RoutedEventHandler click = (_, _) => clickCount++;
            var events = new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent };
            foreach (var routedEvent in events)
            {
                window.AddHandler(routedEvent, pointer, true);
                dashboard.AddHandler(routedEvent, pointer, true);
            }
            target.AddHandler(ButtonBase.ClickEvent, click, true);
            source!.AddHook(observeNative);
            uint downSubmitted = 0, upSubmitted = 0, releaseSubmitted = 0;
            object? heldTarget = null;
            bool? nativeDownObserved = null;
            bool? wpfDownObserved = null;
            long? nativeHit = null;
            try
            {
                EnsureForeground();
                // WindowFromPoint can be correct even if the host chrome classifies the point as caption.
                // Ask the already verified same-thread window (read-only WM_NCHITTEST) before real input.
                nativeHit = PickerNative.HitTest(hwnd, px).ToInt64();
                RequirePicker(nativeHit == 1, "Playnite does not classify the verified sample as client area.");
                downSubmitted = PickerNative.Send(PickerNative.MouseButton(2));
                RequirePicker(downSubmitted == 1, "Windows rejected the mouse-down packet.");
                // Allow the native and WPF message pumps to consume down while the button is still held.
                await Task.Delay(100);
                nativeDownObserved = PickerNative.GetAsyncKeyState(1) < 0;
                wpfDownObserved = Mouse.LeftButton == MouseButtonState.Pressed;
                var pointerReady = PickerNative.GetCursorPos(out var held);
                var heldWindow = pointerReady ? PickerNative.WindowFromPoint(held) : IntPtr.Zero;
                var heldForeground = PickerNative.GetForegroundWindow();
                PickerNative.GetWindowThreadProcessId(heldWindow, out var pointerOwner);
                PickerNative.GetWindowThreadProcessId(heldForeground, out var foregroundOwner);
                heldTarget = new { window.IsActive, PointerReady = pointerReady, held.X, held.Y,
                    Foreground = heldForeground.ToInt64(), ForegroundOwner = foregroundOwner,
                    HitWindow = heldWindow.ToInt64(), PointerOwner = pointerOwner,
                    NativeCapture = PickerNative.GetCapture().ToInt64(),
                    WpfCapture = PickerRoute(Mouse.Captured as DependencyObject),
                    DirectlyOver = PickerRoute(Mouse.DirectlyOver as DependencyObject),
                    OwnedPlayniteDialog = ObservePlayniteMessageBox(heldForeground, foregroundOwner) };
                RequirePicker(window.IsActive && heldForeground == hwnd && pointerReady && held.X == px.X
                    && held.Y == px.Y && heldWindow == hwnd,
                    "The verified Playnite pointer target changed while the button was down.");
                upSubmitted = PickerNative.Send(PickerNative.MouseButton(4));
                RequirePicker(upSubmitted == 1, "Windows rejected the mouse-up packet.");
                await AwaitPicker(() => clickCount > 0, "The real button did not receive a click.");
                await WaitForRenderAsync(dashboard.Dispatcher);
                RequirePicker(clickCount == 1 && hostDown && hostUp && pluginDown && pluginUp,
                    "Expected exactly one click after down/up at both native-host and plugin routes.");
            }
            finally
            {
                // The trusted ephemeral runner had no held buttons before our packet. Undo only
                // our held button, even if the pointer moved. No second down, focus forcing or UI click.
                if (downSubmitted == 1 && upSubmitted == 0 && PickerNative.GetAsyncKeyState(1) < 0
                    && (PickerNative.GetForegroundWindow() == hwnd || PickerNative.GetCapture() == hwnd)
                    && SameInputDesktop())
                    releaseSubmitted = PickerNative.Send(PickerNative.MouseButton(4));
                source.RemoveHook(observeNative);
                target.RemoveHandler(ButtonBase.ClickEvent, click);
                foreach (var routedEvent in events)
                {
                    window.RemoveHandler(routedEvent, pointer);
                    dashboard.RemoveHandler(routedEvent, pointer);
                }
                rows.Add(new { stage, NativeHit = nativeHit, DownSubmitted = downSubmitted, UpSubmitted = upSubmitted,
                    NativeDownObserved = nativeDownObserved, WpfDownObserved = wpfDownObserved,
                    HeldTarget = heldTarget, ReleaseSubmitted = releaseSubmitted,
                    NativeMessages = nativeMessages, ClickCount = clickCount, Events = trace });
            }
        }

        void Escape(TextBox field)
        {
            EnsureForeground();
            RequirePicker(field.IsKeyboardFocused && ReferenceEquals(Window.GetWindow(field), window)
                && PickerNative.GetAsyncKeyState(0x1B) >= 0, "Escape would target the wrong focused field.");
            var inserted = PickerNative.Send(PickerNative.Escape(0), PickerNative.Escape(2));
            if (inserted == 1 && PickerNative.GetForegroundWindow() == hwnd && field.IsKeyboardFocused)
                PickerNative.Send(PickerNative.Escape(2));
            RequirePicker(inserted == 2, "Windows rejected or only partially accepted Escape.");
        }

        object? ObservePlayniteMessageBox(IntPtr foreground, uint owner)
        {
            // Observe only the actual Playnite SDK host's message box in the guarded
            // synthetic profile. Never dismiss it or invoke a dialog action.
            if (foreground == IntPtr.Zero || foreground == hwnd || owner != (uint)process.Id) return null;
            var modal = Application.Current.Windows.OfType<Window>().FirstOrDefault(candidate =>
                candidate.IsVisible && candidate.GetType().Name == "MessageBoxWindow"
                && new WindowInteropHelper(candidate).Handle == foreground);
            if (modal == null) return null;
            var stack = (new StackTrace(false).GetFrames() ?? Array.Empty<StackFrame>())
                .Select(frame => frame.GetMethod()).Where(method =>
                {
                    var name = method?.DeclaringType?.Namespace;
                    return name != null && (name.StartsWith("Playnite", StringComparison.Ordinal)
                        || name.StartsWith("GameSaveCenter", StringComparison.Ordinal));
                }).Select(method => method!.DeclaringType!.FullName + "." + method.Name).Take(22).ToArray();
            return new
            {
                Type = modal.GetType().FullName, Title = ShortText(modal.Title),
                Owner = new WindowInteropHelper(modal).Owner.ToInt64(),
                Labels = FindVisualChildren<TextBlock>(modal).Select(text => ShortText(text.Text))
                    .Where(text => !string.IsNullOrWhiteSpace(text)).Distinct().Take(8).ToArray(),
                Buttons = FindVisualChildren<Button>(modal).Select(button => ShortText(button.Content as string))
                    .Where(text => !string.IsNullOrWhiteSpace(text)).Distinct().Take(8).ToArray(),
                HostCallStack = stack
            };

            static string ShortText(string? value) => (value ?? "").Length > 300 ? value!.Substring(0, 300) : value ?? "";
        }

        bool SameInputDesktop()
        {
            var current = PickerNative.OpenInputDesktop(0, false, 1);
            if (current == IntPtr.Zero) return false;
            try { return string.Equals(desktopName, PickerNative.DesktopName(current), StringComparison.OrdinalIgnoreCase); }
            finally { PickerNative.CloseDesktop(current); }
        }

        bool NativeWindowAt(PickerNative.Point point) => PickerNative.WindowFromPoint(point) == hwnd;
    }

    private static bool PickerEqualPath(string? value, string expected) => !string.IsNullOrWhiteSpace(value)
        && string.Equals(Path.GetFullPath(value!).TrimEnd('\\'), expected.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static void RequirePicker(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task AwaitPicker(Func<bool> done, string diagnostic)
    {
        var clock = Stopwatch.StartNew();
        while (!done() && clock.Elapsed < TimeSpan.FromSeconds(2)) await Task.Delay(25);
        RequirePicker(done(), diagnostic);
    }

    private static bool PickerRoutesTo(DependencyObject? node, DependencyObject target)
    {
        for (; node != null; node = PickerParent(node))
            if (ReferenceEquals(node, target)) return true;
        return false;
    }

    private static DependencyObject? PickerParent(DependencyObject node)
    {
        if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
            return VisualTreeHelper.GetParent(node);
        return node is ContentElement content
            ? ContentOperations.GetParent(content) ?? (content as FrameworkContentElement)?.Parent
            : null;
    }

    private static string[] PickerRoute(DependencyObject? node)
    {
        var names = new List<string>();
        for (; node != null && names.Count < 12; node = PickerParent(node))
            names.Add(node is FrameworkElement element
                ? $"{node.GetType().Name}#{element.Name} (Z={Panel.GetZIndex(element)})"
                : node.GetType().Name);
        return names.ToArray();
    }

    private static class PickerNative
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Point { internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct MouseInput { internal int X, Y; internal uint Data, Flags, Time; internal UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] internal struct KeyInput { internal ushort Key, Scan; internal uint Flags, Time; internal UIntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)] internal struct InputData
        {
            [FieldOffset(0)] internal MouseInput Mouse;
            [FieldOffset(0)] internal KeyInput Key;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Input { internal uint Kind; internal InputData Data; }

        [DllImport("user32.dll")] internal static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] internal static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll")] internal static extern IntPtr GetThreadDesktop(uint threadId);
        [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode)]
        private static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder value, uint bytes, out uint needed);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern IntPtr GetCapture();
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] internal static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr SendMessage(
            IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] input, int size);

        internal static string? DesktopName(IntPtr desktop)
        {
            if (desktop == IntPtr.Zero) return null;
            var name = new StringBuilder(256);
            return GetUserObjectInformation(desktop, 2, name, (uint)(name.Capacity * sizeof(char)), out _) ? name.ToString() : null;
        }

        internal static IntPtr HitTest(IntPtr hwnd, Point point)
            => SendMessage(hwnd, 0x0084, IntPtr.Zero, new IntPtr((point.X & 0xFFFF) | ((point.Y & 0xFFFF) << 16)));
        internal static Input MouseButton(uint flags) => new Input { Data = new InputData { Mouse = new MouseInput { Flags = flags } } };
        internal static Input Escape(uint flags) => new Input { Kind = 1, Data = new InputData { Key = new KeyInput { Key = 0x1B, Flags = flags } } };
        internal static uint Send(params Input[] input)
        {
            var size = Marshal.SizeOf(typeof(Input));
            if (size != (IntPtr.Size == 8 ? 40 : 28)) return 0;
            return SendInput((uint)input.Length, input, size);
        }
    }
}
