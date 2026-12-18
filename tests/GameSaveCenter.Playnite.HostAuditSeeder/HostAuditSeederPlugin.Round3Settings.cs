using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using System.Xml;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    private static readonly Guid SettingsAuditPluginId = Guid.Parse("66e9f2d7-67bb-43ef-b62a-b8e60734fcec");
    private const int OriginalInterval = 30;
    private const int CancelledInterval = 79;
    private const int SavedInterval = 47;

    private sealed class HostedSettings
    {
        public HostedSettings(Window window, FrameworkElement view, DispatcherOperation modal)
        {
            Window = window;
            Modal = modal;
            View = view;
            Interval = (TextBox)view.FindName("DefaultBackupIntervalMinutesTextBox");
            Tabs = (ListBox)view.FindName("SettingsSectionTabs");
        }

        public Window Window { get; }
        public DispatcherOperation Modal { get; }
        public FrameworkElement View { get; }
        public TextBox Interval { get; }
        public ListBox Tabs { get; }
    }

    private sealed class PersistedAuditSettings
    {
        public PersistedAuditSettings(string sha256, int interval, string serializedPendingEdit)
        {
            Sha256 = sha256;
            Interval = interval;
            SerializedPendingEdit = serializedPendingEdit;
        }

        public string Sha256 { get; }
        public int Interval { get; }
        public string SerializedPendingEdit { get; }
    }

    private static PersistedAuditSettings ReadPersistedAuditSettings(string config)
    {
        RejectReparse(config);
        using var file = File.OpenRead(config);
        Require(file.Length > 0 && file.Length <= 1024 * 1024, "Unexpected isolated settings file size.");
        using var snapshot = new MemoryStream((int)file.Length);
        file.CopyTo(snapshot);
        var bytes = snapshot.ToArray();
        using var reader = JsonReaderWriterFactory.CreateJsonReader(bytes, new XmlDictionaryReaderQuotas());
        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);
        var root = document.DocumentElement;
        Require(root?.GetAttribute("type") == "object", "The isolated settings config is not a JSON object.");
        var fields = root!.ChildNodes.OfType<XmlElement>().ToArray();
        var persistedInterval = fields.SingleOrDefault(field => field.LocalName == "DefaultBackupIntervalMinutes");
        var interval = 0;
        Require(persistedInterval?.GetAttribute("type") == "number"
            && int.TryParse(persistedInterval.InnerText, NumberStyles.None, CultureInfo.InvariantCulture, out interval),
            "The persisted backup interval is missing or is not an integer.");
        var editing = fields.SingleOrDefault(field => field.LocalName == "HasPendingEdit");
        snapshot.Position = 0;
        // The workflow never publishes the config, only a byte hash and these two allowlisted values.
        return new PersistedAuditSettings(Hash(snapshot), interval, editing?.GetAttribute("type") == "boolean"
            ? (Equals(editing.InnerText, "true") ? "true" : "false") : "absent");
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
            // R5 exercises Settings only. Opening Dashboard loads preferences and can independently
            // schedule SavePluginSettings, which would contaminate the exact restart byte comparison.
            // Read the same loaded instance that Playnite's AddonsViewModel uses, without opening it.
            object? loadedPlugin = null;
            await WaitFor(() =>
            {
                var extensions = Value(main!.DataContext, "Extensions");
                var registry = Value(extensions, "Plugins") as IDictionary;
                loadedPlugin = Value(registry?[SettingsAuditPluginId], "Plugin");
                return loadedPlugin != null;
            }, "The exact installed plugin did not appear in Playnite's loaded extension registry.");
            var plugin = loadedPlugin!;
            var assembly = plugin.GetType().Assembly;
            Require(plugin.GetType().FullName == "GameSaveCenter.Playnite.GameSaveCenterPlugin"
                && Equals(Value(plugin, "Id"), SettingsAuditPluginId)
                && IsChild(assembly.Location, Path.Combine(profile, "Extensions"))
                && assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    .EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true, "Wrong installed product identity.");
            evidence["PluginSHA256"] = Digest(assembly.Location);
            evidence["SettingsBaselineSource"] = "Installed Playnite extension registry; no Dashboard opened";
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
                // Playnite 10.56's OpenPluginSettings API opens PluginSettingsWindow,
                // not AddonsWindow. Use the actual main-menu Add-ons command (also bound to F9).
                Require(main!.DataContext?.GetType().FullName == "Playnite.DesktopApp.ViewModels.DesktopAppViewModel",
                    "The main Playnite command owner was not found.");
                var addons = Value(main.DataContext, "OpenAddonsCommand") as ICommand;
                Require(addons?.CanExecute(null) == true, "The Playnite Add-ons menu command is not available.");
                Require(!Application.Current.Windows.OfType<Window>().Any(window => window.IsVisible
                    && window.GetType().FullName == "Playnite.DesktopApp.Windows.AddonsWindow"),
                    "A different Add-ons window is already open.");
                var modal = main.Dispatcher.InvokeAsync(() => addons!.Execute(null), DispatcherPriority.Background);
                evidence["SettingsOpenProgress"] = "host-addons-command-invoked";

                Window? host = null;
                await WaitFor(() =>
                {
                    if (modal.Task.IsFaulted)
                        throw new InvalidOperationException("The Playnite Add-ons menu command failed.", modal.Task.Exception);
                    if (modal.Status is DispatcherOperationStatus.Completed or DispatcherOperationStatus.Aborted)
                        throw new InvalidOperationException("The Playnite Add-ons command returned before exposing the real modal window.");
                    host = Application.Current.Windows.OfType<Window>().SingleOrDefault(window => window.IsVisible
                        && window.GetType().FullName == "Playnite.DesktopApp.Windows.AddonsWindow"
                        && window.GetType().Assembly == main.GetType().Assembly
                        && new WindowInteropHelper(window).Handle != IntPtr.Zero
                        && window.DataContext?.GetType().FullName == "Playnite.DesktopApp.ViewModels.AddonsViewModel");
                    return host != null;
                }, "Could not observe the Playnite Add-ons modal window.");
                evidence["SettingsOpenProgress"] = "native-addons-window-verified";

                // This is the real AddonsWindow tree and its GenericPlugins data binding.
                // Match the exact loaded plugin object plus its GUID, never a localized caption.
                TreeViewItem? group = null;
                await WaitFor(() => (group = Nodes(host!).OfType<TreeViewItem>().SingleOrDefault(item =>
                    item.IsVisible && ReferenceEquals(item.DataContext, host!.DataContext)
                    && BindingOperations.GetBinding(item, ItemsControl.ItemsSourceProperty)?.Path.Path == "GenericPlugins")) != null,
                    "The Playnite installed plugin settings branch did not materialize.");
                var entry = group!.Items.Cast<object>().SingleOrDefault(item =>
                    ReferenceEquals(Value(item, "Plugin"), plugin)
                    && Equals(Value(plugin, "Id"), SettingsAuditPluginId));
                Require(entry != null, "The exact installed GameSaveCenter plugin is absent from the settings tree.");
                group.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
                TreeViewItem? container = null;
                await WaitFor(() => (container = group.ItemContainerGenerator.ContainerFromItem(entry) as TreeViewItem) is TreeViewItem node
                    && node.IsVisible && node.IsEnabled && ReferenceEquals(Window.GetWindow(node), host),
                    "The exact installed plugin's real tree row did not materialize.");
                container!.BringIntoView();
                container.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
                evidence["SettingsOpenProgress"] = "exact-installed-plugin-tree-item-selected";

                FrameworkElement? settings = null;
                await WaitFor(() =>
                {
                    settings = Nodes(host!).OfType<FrameworkElement>()
                        .SingleOrDefault(view => view.IsLoaded && view.IsVisible
                            && view.GetType().FullName == "GameSaveCenter.Playnite.Settings.GameSaveCenterSettingsView"
                            && ReferenceEquals(view.DataContext, pluginSettings) && ReferenceEquals(Window.GetWindow(view), host));
                    return host!.IsVisible && container.IsSelected && settings != null
                        && modal.Status == DispatcherOperationStatus.Executing
                        && Equals(Value(pluginSettings, "HasPendingEdit"), true);
                }, "The selected plugin did not expose its production view and active edit buffer.");
                evidence["SettingsOpenProgress"] = "actual-plugin-edit-buffer-active";
                evidence["SettingsRoute"] = "Playnite 10.56 main Add-ons command, native AddonsWindow settings tree, exact plugin ID";
                var ui = new HostedSettings(host!, settings!, modal);
                var names = ui.Tabs.Items.OfType<ListBoxItem>().Select(item => item.Content as string);
                Require(names.SequenceEqual(new[] { "常规与目录", "备份与恢复", "外观与可访问性", "自动化与媒体", "设置迁移" }),
                    "The production settings categories no longer match the audited routes.");
                return ui;
            }

            async Task HostButton(HostedSettings ui, string name)
            {
                // In Playnite 10.56 the command getters create fresh commands, so match the
                // actual button binding, same host DataContext, live Window and CanExecute.
                var button = Nodes(ui.Window).OfType<Button>().Single(control => control.IsVisible && control.IsEnabled
                    && ReferenceEquals(control.DataContext, ui.Window.DataContext)
                    && BindingOperations.GetBinding(control, ButtonBase.CommandProperty)?.Path.Path == name);
                Require(button.Command?.CanExecute(button.CommandParameter) == true, "Host action is not executable: " + name);
                Invoke(button);
                await WaitFor(() => !ui.Window.IsVisible && Equals(Value(pluginSettings, "HasPendingEdit"), false)
                    && ui.Modal.Status == DispatcherOperationStatus.Completed,
                    "Host action did not close the settings window and finish the edit: " + name);
                await ui.Modal.Task;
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
            Require(!Nodes(main!).OfType<FrameworkElement>().Any(view => view.IsLoaded && view.IsVisible
                && view.GetType().FullName == "GameSaveCenter.Playnite.Views.DashboardView"),
                "The settings-only test requires Playnite's library without an active Dashboard preference writer.");
            var loadedInterval = DraftInterval();
            var workerInterval = await WorkerInterval();
            var initialSnapshot = ReadPersistedAuditSettings(config);
            var initial = initialSnapshot.Sha256;
            evidence["InitialInterval"] = loadedInterval;
            evidence["InitialPrivateWorkerInterval"] = workerInterval;
            evidence["ConfigInitialInterval"] = initialSnapshot.Interval;
            evidence["ConfigInitialSerializedPendingEdit"] = initialSnapshot.SerializedPendingEdit;
            evidence["ConfigInitialSha256"] = initial;
            Require(loadedInterval == expected && workerInterval == expected && initialSnapshot.Interval == expected,
                "The installed plugin, independent config read and private Worker did not agree on the initial interval.");
            if (phase == "after")
            {
                evidence["Stage"] = "verify-different-process-and-config";
                var previous = Path.Combine(directory, "round3-settings-before.json");
                RejectReparse(previous);
                using var input = File.OpenRead(previous);
                var first = (Dictionary<string, object>)Json().ReadObject(input);
                Require(Equals(first["Status"], "passed") && Equals(first["RunId"], runId) && Equals(first["ProfileId"], profileId)
                    && Equals(first["Commit"], commit) && Equals(first["Phase"], "before") && Equals(first["PipeName"], pipe)
                    && Equals(first["PluginSHA256"], evidence["PluginSHA256"])
                    && !Equals(first["LaunchId"], launchId) && Convert.ToInt32(first["HostPid"], CultureInfo.InvariantCulture) != desktop.Id,
                    "Restart did not verify the same isolated input and a different actual host process.");
                evidence["PriorSavedConfigSha256"] = first["ConfigAfterSaveSha256"];
                evidence["PriorSavedConfigSerializedPendingEdit"] = first["ConfigAfterSaveSerializedPendingEdit"];
                Require(Convert.ToInt32(first["ConfigAfterSaveInterval"], CultureInfo.InvariantCulture) == SavedInterval
                    && Equals(first["ConfigAfterSaveSha256"], initial),
                    "The saved config bytes changed between sessions; exact restart SHA-256 did not match.");
                evidence["Stage"] = "read-actual-control-after-restart";
                var restarted = await OpenSettings();
                await SelectAutomation(restarted);
                Require(restarted.Interval.Text == SavedInterval.ToString(CultureInfo.InvariantCulture), "Restarted settings control did not load persisted value.");
                Capture(restarted.View, directory, "round3-settings-04-restart");
                await HostButton(restarted, "CancelCommand");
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
                await HostButton(cancelled, "CancelCommand");
                Require(DraftInterval() == OriginalInterval && HashConfig() == initial
                    && await WorkerInterval() == OriginalInterval, "Playnite Cancel changed persisted or Worker settings.");
                evidence["ConfigAfterCancelSha256"] = HashConfig();

                evidence["Stage"] = "reopen-edit-save";
                var saved = await OpenSettings();
                Require(!ReferenceEquals(saved.Window, cancelled.Window) && DraftInterval() == OriginalInterval, "Cancel reopen did not start a new window at the original value.");
                await EditInterval(saved, SavedInterval);
                Capture(saved.View, directory, "round3-settings-02-save-draft");
                await HostButton(saved, "ConfirmCommand");
                var savedSnapshot = ReadPersistedAuditSettings(config);
                var afterSave = savedSnapshot.Sha256;
                evidence["ConfigAfterSaveInterval"] = savedSnapshot.Interval;
                evidence["ConfigAfterSaveSerializedPendingEdit"] = savedSnapshot.SerializedPendingEdit;
                evidence["ConfigAfterSaveSha256"] = afterSave;
                Require(afterSave != initial && savedSnapshot.Interval == SavedInterval,
                    "Playnite Save did not write the new interval into the scoped config.");
                var wait = Stopwatch.StartNew();
                while (await WorkerInterval() != SavedInterval)
                {
                    if (wait.Elapsed > TimeSpan.FromSeconds(15)) throw new TimeoutException("The private Worker did not read the saved interval.");
                    await Task.Delay(200);
                }
                evidence["PrivateWorkerSavedInterval"] = SavedInterval;
                evidence["Stage"] = "reopen-read-after-save";
                var reopened = await OpenSettings();
                await SelectAutomation(reopened);
                Require(!ReferenceEquals(reopened.Window, saved.Window)
                    && reopened.Interval.Text == SavedInterval.ToString(CultureInfo.InvariantCulture), "Saved value was not shown on reopening settings.");
                Capture(reopened.View, directory, "round3-settings-03-reopen-after-save");
                await HostButton(reopened, "CancelCommand");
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
