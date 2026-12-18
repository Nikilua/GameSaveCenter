using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    private static readonly Guid SettingsAuditPluginId = Guid.Parse("66e9f2d7-67bb-43ef-b62a-b8e60734fcec");
    private const int OriginalInterval = 30;
    private const int CancelledInterval = 79;
    private const int SavedInterval = 47;

    private sealed class HostedSettings
    {
        public HostedSettings(Window window, FrameworkElement view)
        {
            Window = window;
            View = view;
            Interval = (TextBox)view.FindName("DefaultBackupIntervalMinutesTextBox");
            Tabs = (ListBox)view.FindName("SettingsSectionTabs");
        }

        public Window Window { get; }
        public FrameworkElement View { get; }
        public TextBox Interval { get; }
        public ListBox Tabs { get; }
    }

    private async void RunRound3Settings(string directory, string runId, bool smoke, string phase)
    {
        if (!smoke || (phase != "before" && phase != "after")
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main")
            return;

        string? resultPath = null;
        var evidence = new Dictionary<string, object> { ["RunId"] = runId, ["Phase"] = phase, ["Status"] = "failed" };
        try
        {
            var profile = AssertBackupSmokeProfile(directory, runId, PlayniteApi.Paths.ConfigurationPath, out var profileId);
            resultPath = Path.Combine(directory, "round3-settings-" + phase + ".json");
            var launchId = Environment.GetEnvironmentVariable("GSC_ROUND3_SETTINGS_LAUNCH_ID") ?? "";
            var commit = Environment.GetEnvironmentVariable("GSC_BUILD_COMMIT") ?? "";
            var pipe = "GscBackupSmoke." + Guid.Parse(runId).ToString("N");
            var workerData = Path.Combine(profile, "GameSaveCenter");
            var config = Path.Combine(profile, "ExtensionsData", SettingsAuditPluginId.ToString("D"), "config.json");
            var desktop = Process.GetCurrentProcess();
            Require(Guid.TryParseExact(launchId, "D", out _) && commit.Length == 40
                && !File.Exists(resultPath) && File.Exists(config)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__DataDirectory"), workerData)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__PipeName"), pipe)
                && Eq(Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName"), pipe + ".Events")
                && Eq(desktop.ProcessName, "Playnite.DesktopApp") && PlayniteApi.Database.Games.Count == 0,
                "Invalid empty Playnite profile, isolated configuration or process identity.");
            RejectReparse(config);
            evidence["ProfileId"] = profileId;
            evidence["LaunchId"] = launchId;
            evidence["Commit"] = commit;
            evidence["HostPid"] = desktop.Id;
            evidence["PipeName"] = pipe;
            evidence["Source"] = "Installed Playnite AddonsWindow, production settings control, private Worker IPC; no physical input";

            evidence["Stage"] = "verify-installed-plugin-and-private-worker";
            var main = Application.Current.MainWindow;
            await WaitFor(() => main != null && new WindowInteropHelper(main).Handle != IntPtr.Zero,
                "No actual Playnite main window.");
            OpenSaveCenter();
            FrameworkElement? dashboard = null;
            await WaitFor(() => (dashboard = Nodes(main!).OfType<FrameworkElement>()
                .SingleOrDefault(view => view.GetType().FullName == "GameSaveCenter.Playnite.Views.DashboardView"
                    && view.IsVisible && view.IsLoaded && ReferenceEquals(Window.GetWindow(view), main))) != null,
                "No embedded dashboard.");
            var assembly = dashboard!.GetType().Assembly;
            Require(IsChild(assembly.Location, Path.Combine(profile, "Extensions"))
                && assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    .EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true, "Wrong installed product identity.");
            evidence["PluginSHA256"] = Digest(assembly.Location);
            var plugin = Value(dashboard, "PluginForAudit");
            var pluginSettings = Value(plugin, "Settings");
            var snapshotType = Assembly.Load(assembly.GetReferencedAssemblies().Single(item => item.Name == "GameSaveCenter.Contracts"))
                .GetType("GameSaveCenter.Contracts.WorkerSettingsSnapshotDto", throwOnError: true)!;
            var query = plugin.GetType().GetMethods().Single(m => m.Name == "RequestAsync" && m.IsGenericMethodDefinition)
                .MakeGenericMethod(snapshotType);
            await (Task)plugin.GetType().GetMethod("EnsureWorkerAsync", Type.EmptyTypes)!.Invoke(plugin, null)!;

            async Task<int> WorkerInterval()
            {
                var response = (Task)query.Invoke(plugin, new object[] { "settings.get", new object(), TimeSpan.FromSeconds(10), CancellationToken.None })!;
                await response;
                var snapshot = Value(response, "Result");
                Require(Eq(Value(snapshot, "DataDirectory") as string, workerData)
                    && Eq(Value(snapshot, "LudusaviBackupDirectory") as string, Path.Combine(profile, "fixture-saves"))
                    && Eq(Value(snapshot, "MediaArchiveDirectory") as string, Path.Combine(profile, "fixture-media"))
                    && string.IsNullOrEmpty(Value(snapshot, "RcloneExecutable") as string)
                    && new[] { "EnableCloudUpload", "RcloneDestinationConfigured", "EnableLocalMirror", "EnableMediaSync",
                        "EnableProcessDetection", "EnableSessionSavePathDetection", "HealthInspectionEnabled" }
                        .All(flag => Equals(Value(snapshot, flag), false)), "Private Worker settings scope is not safe.");
                return Convert.ToInt32(Value(snapshot, "DefaultBackupIntervalMinutes"), CultureInfo.InvariantCulture);
            }
            int DraftInterval() => Convert.ToInt32(Value(pluginSettings, "DefaultBackupIntervalMinutes"), CultureInfo.InvariantCulture);
            string HashConfig() { RejectReparse(config); return Digest(config); }

            async Task<HostedSettings> OpenSettings()
            {
                Exception? openError = null;
                _ = main!.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    try { PlayniteApi.MainView.OpenPluginSettings(SettingsAuditPluginId); }
                    catch (Exception exception) { openError = exception; }
                }));
                Window? host = null;
                FrameworkElement? settings = null;
                await WaitFor(() =>
                {
                    if (openError != null) throw new InvalidOperationException("Playnite failed to open the plugin settings.", openError);
                    host = Application.Current.Windows.OfType<Window>().SingleOrDefault(window => window.IsVisible
                        && window.GetType().FullName == "Playnite.DesktopApp.Windows.AddonsWindow"
                        && new WindowInteropHelper(window).Handle != IntPtr.Zero);
                    settings = host == null ? null : Nodes(host).OfType<FrameworkElement>()
                        .SingleOrDefault(view => view.IsLoaded && view.IsVisible
                            && view.GetType().FullName == "GameSaveCenter.Playnite.Settings.GameSaveCenterSettingsView"
                            && ReferenceEquals(view.DataContext, pluginSettings) && ReferenceEquals(Window.GetWindow(view), host));
                    return settings != null && Equals(Value(pluginSettings, "HasPendingEdit"), true);
                }, "Could not observe actual AddonsWindow with active GameSaveCenter edit buffer.");
                var ui = new HostedSettings(host!, settings!);
                var names = ui.Tabs.Items.OfType<ListBoxItem>().Select(item => item.Content as string);
                Require(names.SequenceEqual(new[] { "常规与目录", "备份与恢复", "外观与可访问性", "自动化与媒体", "设置迁移" }),
                    "The production settings categories no longer match the audited routes.");
                return ui;
            }

            async Task HostButton(Window window, string name)
            {
                // In Playnite 10.56 the command getters create fresh commands, so match the
                // actual button binding, same host DataContext, live Window and CanExecute.
                var button = Nodes(window).OfType<Button>().Single(control => control.IsVisible && control.IsEnabled
                    && ReferenceEquals(control.DataContext, window.DataContext)
                    && BindingOperations.GetBinding(control, ButtonBase.CommandProperty)?.Path.Path == name);
                Require(button.Command?.CanExecute(button.CommandParameter) == true, "Host action is not executable: " + name);
                Invoke(button);
                await WaitFor(() => !window.IsVisible && Equals(Value(pluginSettings, "HasPendingEdit"), false),
                    "Host action did not close the settings window and finish the edit: " + name);
            }

            async Task SelectAutomation(HostedSettings ui)
            {
                ui.Tabs.SetCurrentValue(Selector.SelectedIndexProperty, 3);
                ui.Interval.BringIntoView();
                await WaitFor(() => ui.Interval.IsVisible && ui.Interval.IsEnabled && ui.Interval.ActualWidth > 0
                    && PresentationSource.FromVisual(ui.Interval) != null, "Numeric production input is unavailable.");
                Require((ui.View.FindName("HealthInspectionIntervalFields") as UIElement)?.IsEnabled == false,
                    "Disabled restoration inspection must disable its dependent settings.");
            }

            async Task EditInterval(HostedSettings ui, int value)
            {
                await SelectAutomation(ui);
                ui.Interval.SetCurrentValue(TextBox.TextProperty, value.ToString(CultureInfo.InvariantCulture));
                ui.Interval.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Require(!Validation.GetHasError(ui.Interval) && DraftInterval() == value, "The production input did not update its edit buffer.");
            }

            var expected = phase == "before" ? OriginalInterval : SavedInterval;
            Require(DraftInterval() == expected && await WorkerInterval() == expected, "Unexpected initial setting in plugin or private Worker.");
            evidence["InitialInterval"] = expected;
            var initial = HashConfig();
            evidence["ConfigInitialSha256"] = initial;
            if (phase == "after")
            {
                evidence["Stage"] = "verify-different-process-and-config";
                var previous = Path.Combine(directory, "round3-settings-before.json");
                RejectReparse(previous);
                using var input = File.OpenRead(previous);
                var first = (Dictionary<string, object>)Json().ReadObject(input);
                Require(Equals(first["Status"], "passed") && Equals(first["RunId"], runId) && Equals(first["ProfileId"], profileId)
                    && Equals(first["Commit"], commit) && !Equals(first["LaunchId"], launchId)
                    && Convert.ToInt32(first["HostPid"], CultureInfo.InvariantCulture) != desktop.Id
                    && Equals(first["ConfigAfterSaveSha256"], initial), "Restart does not match the saved first session.");
                evidence["Stage"] = "read-actual-control-after-restart";
                var restarted = await OpenSettings();
                await SelectAutomation(restarted);
                Require(restarted.Interval.Text == SavedInterval.ToString(CultureInfo.InvariantCulture), "Restarted settings control did not load persisted value.");
                Capture(restarted.View, directory, "round3-settings-04-restart");
                await HostButton(restarted.Window, "CancelCommand");
                Require(HashConfig() == initial && await WorkerInterval() == SavedInterval, "Read-only reopen changed persisted settings.");
            }
            else
            {
                evidence["Stage"] = "search-and-cancel";
                var cancelled = await OpenSettings();
                var search = (TextBox)cancelled.View.FindName("SettingsSearchTextBox");
                var summary = (TextBlock)cancelled.View.FindName("SettingsSearchSummary");
                var clear = (ButtonBase)cancelled.View.FindName("SettingsSearchClearButton");
                var originalTab = cancelled.Tabs.SelectedIndex;
                search.SetCurrentValue(TextBox.TextProperty, "巡检");
                await WaitFor(() => summary.IsVisible && summary.Text.StartsWith("找到", StringComparison.Ordinal)
                    && cancelled.Tabs.SelectedIndex == 3, "The matching setting did not move to the automation category.");
                search.SetCurrentValue(TextBox.TextProperty, "gsc-settings-synthetic-no-results-482");
                await WaitFor(() => summary.Text.Contains("没有找到") && clear.IsVisible && clear.IsEnabled, "Search did not expose a usable no-results/clear state.");
                Invoke(clear);
                await WaitFor(() => search.Text.Length == 0 && !summary.IsVisible && cancelled.Tabs.SelectedIndex == originalTab,
                    "Clearing search did not restore category and drop the summary.");
                evidence["SearchScenarios"] = "matching / no results / real clear button / original category restored";
                await SelectAutomation(cancelled);
                cancelled.Interval.SetCurrentValue(TextBox.TextProperty, "invalid-round3-number");
                cancelled.Interval.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Require(Validation.GetHasError(cancelled.Interval) && DraftInterval() == OriginalInterval
                    && HashConfig() == initial, "An invalid numeric field mutated the edit value or config.");
                evidence["InvalidNumericInputRejectedWithoutMutation"] = true;
                await EditInterval(cancelled, CancelledInterval);
                Capture(cancelled.View, directory, "round3-settings-01-discard-draft");
                Require(HashConfig() == initial && await WorkerInterval() == OriginalInterval, "Editing wrote the file or changed the Worker before Save.");
                await HostButton(cancelled.Window, "CancelCommand");
                Require(DraftInterval() == OriginalInterval && HashConfig() == initial
                    && await WorkerInterval() == OriginalInterval, "Playnite Cancel changed persisted or Worker settings.");
                evidence["ConfigAfterCancelSha256"] = HashConfig();

                evidence["Stage"] = "reopen-edit-save";
                var saved = await OpenSettings();
                Require(!ReferenceEquals(saved.Window, cancelled.Window) && DraftInterval() == OriginalInterval, "Cancel reopen did not start a new window at the original value.");
                await EditInterval(saved, SavedInterval);
                Capture(saved.View, directory, "round3-settings-02-save-draft");
                await HostButton(saved.Window, "ConfirmCommand");
                var afterSave = HashConfig();
                Require(afterSave != initial, "Playnite Save did not change the scoped config.");
                var wait = Stopwatch.StartNew();
                while (await WorkerInterval() != SavedInterval)
                {
                    if (wait.Elapsed > TimeSpan.FromSeconds(15)) throw new TimeoutException("The private Worker did not read the saved interval.");
                    await Task.Delay(200);
                }
                evidence["ConfigAfterSaveSha256"] = afterSave;
                evidence["PrivateWorkerSavedInterval"] = SavedInterval;
                evidence["Stage"] = "reopen-read-after-save";
                var reopened = await OpenSettings();
                await SelectAutomation(reopened);
                Require(!ReferenceEquals(reopened.Window, saved.Window)
                    && reopened.Interval.Text == SavedInterval.ToString(CultureInfo.InvariantCulture), "Saved value was not shown on reopening settings.");
                Capture(reopened.View, directory, "round3-settings-03-reopen-after-save");
                await HostButton(reopened.Window, "CancelCommand");
                Require(HashConfig() == afterSave, "Reopening and cancelling changed persisted configuration.");
            }
            evidence["Status"] = "passed";
            evidence["Stage"] = "complete";
        }
        catch (Exception exception)
        {
            // Diagnostics may be published. Never include a raw config, a path, or secrets.
            evidence["Diagnostic"] = exception is InvalidOperationException or TimeoutException
                ? exception.Message : exception.GetType().Name;
        }
        finally
        {
            if (resultPath != null)
            {
                try
                {
                    using (var output = new FileStream(resultPath + ".writing", FileMode.CreateNew))
                        Json().WriteObject(output, evidence);
                    File.Move(resultPath + ".writing", resultPath);
                }
                catch (Exception exception)
                {
                    global::Playnite.SDK.LogManager.GetLogger().Warn("Round 3 settings could not publish evidence: " + exception.GetType().Name);
                }
            }
        }
    }
}
