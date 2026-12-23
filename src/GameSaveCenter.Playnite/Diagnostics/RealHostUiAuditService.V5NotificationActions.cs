using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // One opt-in probe, after the last ordinary screenshot. The only write to
    // app state is the real mark-visible-read command on one verified local
    // record in this disposable profile. No data are seeded or reset here.
    private static async Task CaptureV5NotificationActionsAsync(DashboardView dashboard, string outputRoot, string theme)
    {
        if (theme != "Dark" || Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") != "after"
            || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
            || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
            || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
            || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
            || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main")
            return;

        var commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT");
        var checkout = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE");
        if (string.IsNullOrWhiteSpace(checkout)
            || !PickerEqualPath(outputRoot, Path.Combine(checkout!, "artifacts", "ui-qa", "blueprint-host"))
            || !V5NotificationRegularPath(outputRoot, checkout!))
            return;

        var dir = Path.Combine(outputRoot, "v5-notification-actions");
        // Do not touch or follow a pre-existing output link, including a dangling one.
        if (Directory.GetFileSystemEntries(outputRoot).Any(path =>
                string.Equals(Path.GetFileName(path), Path.GetFileName(dir), StringComparison.OrdinalIgnoreCase)))
            return;
        Directory.CreateDirectory(dir);
        var report = Path.Combine(dir, "notification-actions.json");
        var clock = Stopwatch.StartNew();
        var deadline = TimeSpan.FromSeconds(12);
        var stage = "verify-private-host";
        var status = "not-verified";
        string? failure = null, taskId = null, notificationId = null;
        Guid? profileId = null, runId = null;
        int? hostPid = null, workerPid = null, candidateWorkerPid = null, nativeErrorCode = null;
        var frames = new List<object>();
        var model = dashboard.ViewModelForAudit;
        var initialWorkspace = model.CurrentWorkspace;
        var initialScope = model.NotificationGameScopeFilter;
        var initialSearch = model.NotificationInboxSearchText;
        var initialNotificationId = model.SelectedNotification?.NotificationId;
        var initialFocus = Keyboard.FocusedElement as FrameworkElement;
        var selectedGame = model.SelectedGame?.PlayniteId ?? string.Empty;
        var originalTaskFilters = (model.TaskSearchText, model.TaskStatusFilter, model.TaskGameFilter,
            model.TaskTypeFilter, model.TaskHistoryScope, model.TaskHistoryRange);
        var taskLinkInvoked = false;
        var opened = false;
        var markInvoked = false;
        var markVerified = false;
        var uiReadVerified = false;
        long? markInvokedAtMs = null, workerReadObservedAtMs = null, uiReadObservedAtMs = null;
        var linkedTaskVerified = false;
        var returned = false;
        var cleanupRestored = false;
        var focusRestored = false;
        NotificationInboxView? view = null;
        Dictionary<string, bool>? priorReadFlags = null, currentScopeReadFlags = null, finalReadFlags = null;

        try
        {
            using var host = Process.GetCurrentProcess();
            var profile = Path.Combine(checkout!, ".tmp", "blueprint-host-profile");
            var arguments = Environment.GetCommandLineArgs();
            var position = Array.IndexOf(arguments, "--userdatadir");
            var hostExe = Environment.GetEnvironmentVariable("GSC_BLUEPRINT_HOST_EXE");
            var pipe = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_PIPE_NAME");
            const string pipePrefix = "GameSaveCenter.Worker.Audit.";
            Require(IsGenuinelyEmbeddedDashboard(dashboard)
                && ReferenceEquals(Window.GetWindow(dashboard), Application.Current?.MainWindow)
                && host.ProcessName == "Playnite.DesktopApp"
                && !string.IsNullOrWhiteSpace(hostExe) && PickerEqualPath(host.MainModule?.FileName, hostExe!)
                && position > 0 && position + 1 < arguments.Length
                && arguments.Skip(1).Count(value => value == "--userdatadir") == 1
                && PickerEqualPath(arguments[position + 1], profile)
                && PickerEqualPath(dashboard.PluginForAudit.PlayniteApi.Paths.ConfigurationPath, profile)
                && !string.IsNullOrWhiteSpace(pipe) && pipe!.StartsWith(pipePrefix, StringComparison.Ordinal)
                && Guid.TryParseExact(pipe!.Substring(pipePrefix.Length), "N", out _)
                && pipe == Environment.GetEnvironmentVariable("GameSaveCenter__PipeName")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GSC_UI_AUDIT_EVENT_PIPE_NAME")
                && pipe + ".Events" == Environment.GetEnvironmentVariable("GameSaveCenter__EventPipeName")
                && !string.IsNullOrWhiteSpace(commit) && commit == Environment.GetEnvironmentVariable("GSC_BLUEPRINT_EXPECTED_SHA")
                && BuildIdentity.ForAssembly(typeof(RealHostUiAuditService).Assembly).EndsWith("+" + commit, StringComparison.Ordinal),
                "Exact hosted Playnite, private IPC and assembly identity not proven.");
            hostPid = host.Id;
            // Host process age bounds the old runner's 150s report wait from
            // above, since that wait begins after the process is launched.
            Require(DateTime.UtcNow - host.StartTime.ToUniversalTime() + deadline < TimeSpan.FromSeconds(132),
                "Not enough remaining time for optional notification evidence without affecting the existing audit.");
            var seed = Path.Combine(profile, "audit-fixtures");
            var markerPath = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
            var fixturePath = Path.Combine(seed, "hosted-media-fixture.json");
            Require(PickerEqualPath(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY"), seed)
                && V5NotificationRegularPath(markerPath, checkout!)
                && V5NotificationRegularPath(fixturePath, checkout!), "Isolated fixture files were not verified.");
            var marker = JObject.Parse(File.ReadAllText(markerPath));
            var receipt = JObject.Parse(File.ReadAllText(fixturePath));
            Require((int?)marker["SchemaVersion"] == 2 && (string?)marker["CreatedBy"] == "blueprint-host-ci"
                && PickerEqualPath((string?)marker["RepositoryRoot"], checkout!)
                && PickerEqualPath((string?)marker["ProfilePath"], profile)
                && Guid.TryParse((string?)marker["ProfileId"], out var markerId) && markerId != Guid.Empty
                && Guid.TryParse((string?)receipt["ProfileId"], out var receiptId) && receiptId == markerId
                && Guid.TryParse((string?)receipt["RunId"], out var receiptRun) && receiptRun != Guid.Empty
                && (new[] { "GSC_UI_AUDIT_SEED_RUN_ID", "GSC_UI_AUDIT_HISTORY_FIXTURE", "GSC_UI_AUDIT_MEDIA_FIXTURE" })
                    .All(name => Guid.TryParse(Environment.GetEnvironmentVariable(name), out var requested) && requested == receiptRun)
                && (int?)receipt["FixtureVersion"] == 2 && (string?)receipt["Commit"] == commit
                && (string?)receipt["Source"] == "IsolatedRealWorkerPrivateIpc"
                && (bool?)receipt["LocalOnly"] == true && (bool?)receipt["ExternalTransferEnabled"] == false
                && Guid.TryParse((string?)receipt["A"], out var a) && a != Guid.Empty
                && Guid.TryParse((string?)receipt["B"], out var b) && b != Guid.Empty && b != a
                && Guid.TryParse(selectedGame, out var selected) && (selected == a || selected == b)
                && !model.HasNavigationReturnTarget, "Fresh synthetic profile, game or real import receipt did not match.");
            profileId = Guid.Parse((string)marker["ProfileId"]!);
            runId = Guid.Parse((string)receipt["RunId"]!);
            taskId = (string?)receipt["ImportTaskId"];
            Require(Guid.TryParseExact(taskId, "N", out _), "The real Worker import task has no stable ID.");

            var expectedWorker = Path.Combine(profile, "Extensions", "GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec",
                "Worker", "GameSaveCenter.Worker.exe");
            stage = "verify-private-worker-process-list";
            var workers = Process.GetProcessesByName("GameSaveCenter.Worker");
            try
            {
                Require(workers.Length == 1 && V5NotificationRegularPath(expectedWorker, checkout!),
                    "Expected one live Worker and the scoped regular Worker executable.");
                candidateWorkerPid = workers[0].Id;
                stage = "verify-private-worker-image";
                Require(PickerEqualPath(ReadV5NotificationWorkerImage(candidateWorkerPid.Value), expectedWorker),
                    "The live Worker image does not match the exact isolated executable.");
                workerPid = candidateWorkerPid;
            }
            finally
            {
                foreach (var worker in workers) worker.Dispose();
            }

            stage = "verify-private-worker-handshake-and-settings";
            var handshake = await Read<WorkerHandshakeDto>(MessageTypes.Handshake, new { });
            var settings = await Read<WorkerSettingsSnapshotDto>(MessageTypes.GetSettings, new { });
            Require(handshake.BuildIdentity == (string?)receipt["WorkerBuild"]
                && handshake.BuildIdentity.EndsWith("+" + commit, StringComparison.Ordinal)
                && PickerEqualPath(settings.DataDirectory, Path.Combine(profile, "GameSaveCenter"))
                && PickerEqualPath(settings.MediaArchiveDirectory, Path.Combine(profile, "fixture-media"))
                && settings.CloudUploadQueuePaused && !settings.EnableCloudUpload && !settings.EnableLocalMirror
                && !settings.RcloneDestinationConfigured && string.IsNullOrEmpty(settings.RcloneExecutable),
                "The connected Worker is not the verified local-only fixture Worker.");

            stage = "verify-real-unread-and-current-filter";
            var before = await ReadRecords();
            var match = before.Where(item => item.TaskId == taskId).ToArray();
            Require(match.Length == 1 && !match[0].IsRead && string.IsNullOrEmpty(match[0].GameId)
                && match[0].Severity == NotificationSeverity.Success && !string.IsNullOrWhiteSpace(match[0].NotificationId),
                "Exactly one unread global success for the real import task was not present.");
            notificationId = match[0].NotificationId;
            priorReadFlags = ReadFlags(before);
            var nav = FindVisualChildren<RadioButton>(dashboard).SingleOrDefault(item => item.Name == "NavNotifications");
            Require(nav != null && nav.IsEnabled && HasHostedViewportArea(nav, dashboard), "Visible notification navigation unavailable.");
            var selectNav = UIElementAutomationPeer.CreatePeerForElement(nav!)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
            Require(selectNav != null && AutomationProperties.GetName(nav!) == "打开通知收件箱", "Notification navigation provider unavailable.");
            selectNav!.Select();
            opened = true;
            await Wait("The production notification view did not load the real record.", () =>
                MountedView() && Ready() && model.NotificationRecords.Any(row => row.NotificationId == notificationId && !row.IsRead));

            var scope = Control<ComboBox>("NotificationGameScopeComboBox");
            var search = Control<TextBox>("NotificationInboxSearchTextBox");
            Require(scope.IsEnabled && search.IsEnabled && HasHostedViewportArea(scope, dashboard)
                && HasHostedViewportArea(search, dashboard), "The actual scope or search controls are unavailable.");
            search.SetCurrentValue(TextBox.TextProperty, taskId);
            search.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            SelectScope(NotificationInboxFilter.CurrentGame);
            await Wait("Current game did not exclude the unrelated global record.", () =>
                Ready() && InScope(NotificationInboxFilter.CurrentGame) && Rows().Length == 0
                && Control<Border>("NotificationNoResultsEmptyState").IsVisible
                && !Control<ButtonBase>("NotificationMarkVisibleReadButton").IsEnabled);
            currentScopeReadFlags = ReadFlags(await ReadRecords());
            Require(FlagsMatch(currentScopeReadFlags, false), "Read state changed in the excluded current-game scope.");
            Capture("01-current-excludes-global");

            stage = "mark-sole-visible-unread";
            SelectScope(NotificationInboxFilter.AllGames);
            await Wait("The all-game filtered view did not show exactly the real unread notification.",
                () => Ready() && InScope(NotificationInboxFilter.AllGames) && SoleSelected(false));
            Capture("02-all-before-unread");
            var mark = Control<ButtonBase>("NotificationMarkVisibleReadButton");
            Require(Ready() && InScope(NotificationInboxFilter.AllGames) && SoleSelected(false)
                && ReferenceEquals(mark.Command, model.MarkVisibleNotificationsReadCommand),
                "The precise filtered scope or real bulk-read command changed.");
            Invoke(mark, "将当前筛选结果中的未读通知全部标为已读");
            markInvoked = true;
            markInvokedAtMs = clock.ElapsedMilliseconds;

            // Observe the actual Worker independently of a possibly stale grid or
            // delayed ViewModel reload, without invoking or mutating anything again.
            stage = "observe-exact-worker-read";
            while (true)
            {
                finalReadFlags = ReadFlags(await ReadRecords());
                if (FlagsMatch(finalReadFlags, true))
                {
                    markVerified = true;
                    workerReadObservedAtMs = clock.ElapsedMilliseconds;
                    break;
                }
                Require(FlagsMatch(finalReadFlags, false), "The private Worker did not preserve all other record statuses.");
                var remaining = deadline - clock.Elapsed;
                if (remaining <= TimeSpan.Zero)
                    throw new TimeoutException("The private Worker never reported the required read change within the audit budget.");
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(remaining.TotalMilliseconds, 120)));
            }

            stage = "verify-production-read-row";
            await Wait("The exact notification did not become read in the production view.",
                () => Ready() && InScope(NotificationInboxFilter.AllGames) && SoleSelected(true));
            uiReadVerified = true;
            uiReadObservedAtMs = clock.ElapsedMilliseconds;
            Capture("03-all-after-read");

            stage = "open-exact-linked-task";
            var openTask = Control<ButtonBase>("NotificationOpenTaskButton");
            if (!HasHostedViewportArea(openTask, dashboard))
            {
                var details = Control<ButtonBase>("NotificationCompactDetailsButton");
                if (HasHostedViewportArea(details, dashboard))
                {
                    Invoke(details, "查看所选通知详情");
                    await Render();
                }
                openTask = Control<ButtonBase>("NotificationOpenTaskButton");
                if (openTask.IsVisible) openTask.BringIntoView();
                await Render();
            }
            Require(SoleSelected(true) && ReferenceEquals(openTask.Command, model.OpenSelectedNotificationTaskCommand),
                "The original read notification is not attached to the task link.");
            Invoke(openTask, "打开通知最近关联任务");
            taskLinkInvoked = true;
            await Wait("The production link did not select the exact Worker task.",
                () => model.CurrentWorkspace == WorkspaceKind.Tasks && !model.IsTaskPageLoading && !model.TaskPageLoadFailed
                    && model.SelectedTask?.TaskId == taskId && model.TaskSearchText == taskId && model.TaskTotalCount == 1
                    && model.NavigationReturnLabel == "返回通知"
                    && FindVisualChildren<TaskCenterView>(dashboard).FirstOrDefault(candidate => candidate.IsLoaded && candidate.IsVisible)
                        ?.FindName("TaskGrid") is DataGrid taskGrid
                    && taskGrid.IsVisible && taskGrid.Items.OfType<TaskStatusDto>().Select(row => row.TaskId).SequenceEqual(new[] { taskId }));
            linkedTaskVerified = true;
            Capture("04-exact-task-link");

            stage = "return-original-notification";
            var back = FindVisualChildren<ButtonBase>(dashboard).SingleOrDefault(item => item.Name == "HeaderBackButton");
            Require(back != null && ReferenceEquals(back.Command, model.ReturnToNavigationSourceCommand), "The real return command was unavailable.");
            Invoke(back!, "返回通知");
            await Wait("Returning did not preserve the all-game scope, exact search and source notification.",
                () => MountedView() && Ready() && InScope(NotificationInboxFilter.AllGames) && SoleSelected(true)
                    && !model.HasNavigationReturnTarget);
            returned = true;
            Capture("05-return-same-notification");
            stage = "complete";
            status = "passed";

            void SelectScope(string scopeName)
            {
                Require(scope.Items.Contains(scopeName), "The actual notification scope choice is missing.");
                scope.SetCurrentValue(Selector.SelectedItemProperty, scopeName);
                scope.GetBindingExpression(Selector.SelectedItemProperty)?.UpdateSource();
            }
        }
        catch (Exception ex)
        {
            if (ex is Win32Exception native) nativeErrorCode = native.NativeErrorCode;
            failure = ex is InvalidOperationException || ex is TimeoutException || ex is Win32Exception
                ? ex.GetType().Name + ": " + ex.Message : ex.GetType().Name;
            Logger.Warn("Hosted notification evidence stopped at " + stage + ": " + ex.GetType().Name);
        }
        finally
        {
            // The profile is disposable. Restore UI state only; do not rewrite the
            // tested persisted read flag or make a second notification mutation.
            if (opened)
            {
                try
                {
                    model.NotificationInboxSearchText = initialSearch;
                    model.NotificationGameScopeFilter = initialScope;
                    if (initialNotificationId != null)
                        model.SelectedNotification = model.NotificationInboxItems.FirstOrDefault(row => row.NotificationId == initialNotificationId);
                    if (taskLinkInvoked && returned)
                    {
                        model.TaskSearchText = originalTaskFilters.TaskSearchText;
                        model.TaskStatusFilter = originalTaskFilters.TaskStatusFilter;
                        model.TaskGameFilter = originalTaskFilters.TaskGameFilter;
                        model.TaskTypeFilter = originalTaskFilters.TaskTypeFilter;
                        model.TaskHistoryScope = originalTaskFilters.TaskHistoryScope;
                        model.TaskHistoryRange = originalTaskFilters.TaskHistoryRange;
                    }
                    if (model.CurrentWorkspace != initialWorkspace)
                        dashboard.ApplyWorkspaceForAudit(initialWorkspace);
                    if (initialFocus != null && initialFocus.IsVisible && initialFocus.IsEnabled && initialFocus.Focusable)
                        focusRestored = ReferenceEquals(Keyboard.Focus(initialFocus), initialFocus);
                    cleanupRestored = model.CurrentWorkspace == initialWorkspace
                        && model.NotificationGameScopeFilter == initialScope && model.NotificationInboxSearchText == initialSearch
                        && (initialNotificationId == null || model.SelectedNotification?.NotificationId == initialNotificationId)
                        && model.SelectedGame?.PlayniteId == selectedGame && !model.HasNavigationReturnTarget;
                }
                catch (Exception ex)
                {
                    Logger.Warn("Hosted notification UI cleanup was not verified: " + ex.GetType().Name);
                }
            }
            UiDiagnosticsExporters.WriteJson(new
            {
                Status = status, Stage = stage, Failure = failure, Commit = commit, RunId = runId, ProfileId = profileId,
                HostPid = hostPid, WorkerPid = workerPid, CandidateWorkerPid = candidateWorkerPid, NativeErrorCode = nativeErrorCode,
                WorkerImageQuery = "QueryFullProcessImageNameW/PROCESS_QUERY_LIMITED_INFORMATION",
                SelectedGame = selectedGame, TaskId = taskId, NotificationId = notificationId,
                MarkVisibleInvoked = markInvoked, MarkVisibleInvokedAtMs = markInvokedAtMs,
                ExactWorkerReadChange = markVerified, WorkerReadObservedAtMs = workerReadObservedAtMs,
                ExactProductionReadRow = uiReadVerified, ProductionReadRowObservedAtMs = uiReadObservedAtMs,
                ExactTaskLink = linkedTaskVerified,
                ReturnedToSameFilteredNotification = returned, CleanupRestored = cleanupRestored, FocusRestored = focusRestored,
                ReadStateRestored = false, Before = priorReadFlags, CurrentScope = currentScopeReadFlags, After = finalReadFlags,
                ElapsedMs = clock.ElapsedMilliseconds, Frames = frames,
                Input = "Embedded Playnite WPF controls and automation providers; no physical input, fake records, cloud, or task command"
            }, report);
        }

        bool MountedView()
        {
            if (model.CurrentWorkspace != WorkspaceKind.Notifications) return false;
            view = FindVisualChildren<NotificationInboxView>(dashboard).SingleOrDefault(item => item.IsLoaded && item.IsVisible);
            return view != null;
        }

        T Control<T>(string name) where T : FrameworkElement
            => view?.FindName(name) as T ?? throw new InvalidOperationException("Missing production notification control " + name);

        NotificationInboxItem[] Rows() => Control<DataGrid>("NotificationGrid").Items.OfType<NotificationInboxItem>().ToArray();
        bool InScope(string value) => model.NotificationGameScopeFilter == value && model.NotificationInboxSearchText == taskId
            && Equals(Control<ComboBox>("NotificationGameScopeComboBox").SelectedItem, value)
            && Control<TextBox>("NotificationInboxSearchTextBox").Text == taskId && model.SelectedGame?.PlayniteId == selectedGame;
        bool SoleSelected(bool isRead)
        {
            var grid = Control<DataGrid>("NotificationGrid");
            var rows = grid.Items.OfType<NotificationInboxItem>().ToArray();
            return rows.Length == 1 && rows[0].NotificationId == notificationId && rows[0].TaskId == taskId
                && rows[0].IsRead == isRead && model.SelectedNotification?.NotificationId == notificationId
                && ReferenceEquals(grid.SelectedItem, rows[0])
                && grid.ItemContainerGenerator.ContainerFromItem(rows[0]) is DataGridRow row
                && HasHostedViewportArea(row, dashboard);
        }
        bool Ready() => !model.IsBusy && !model.IsNotificationInboxLoading && !model.IsNotificationInboxMutating && !model.HasNotificationInboxError;

        Task<List<NotificationRecordDto>> ReadRecords() => Read<List<NotificationRecordDto>>(
            MessageTypes.GetNotificationRecords, new NotificationRecordsQueryDto { Limit = 500 });

        Task<T> Read<T>(string type, object payload)
        {
            var remaining = deadline - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) throw new TimeoutException("Notification probe exceeded its own budget.");
            if (type != MessageTypes.Handshake && type != MessageTypes.GetSettings && type != MessageTypes.GetNotificationRecords)
                throw new InvalidOperationException("Unexpected notification audit request.");
            return dashboard.PluginForAudit.RequestAsync<T>(type, payload, TimeSpan.FromMilliseconds(Math.Min(remaining.TotalMilliseconds, 2500)));
        }

        Dictionary<string, bool> ReadFlags(IEnumerable<NotificationRecordDto> records)
            => records.ToDictionary(row => row.NotificationId, row => row.IsRead, StringComparer.Ordinal);

        bool FlagsMatch(Dictionary<string, bool> actual, bool expectedRead)
            => priorReadFlags != null && actual.Count == priorReadFlags.Count && priorReadFlags.All(pair =>
                actual.TryGetValue(pair.Key, out var value) && value == (pair.Key == notificationId ? expectedRead : pair.Value));

        async Task Render()
        {
            if (!await WaitForHostedMediaRenderAsync(dashboard.Dispatcher, clock, deadline, _ => { }, stage))
                throw new TimeoutException("The private notification probe did not settle within its own bounded budget.");
        }

        async Task Wait(string expectation, Func<bool> test)
        {
            do
            {
                try { await Render(); }
                catch (TimeoutException) { throw new TimeoutException(expectation); }
                if (test()) return;
            } while (clock.Elapsed < deadline);
            throw new TimeoutException(expectation);
        }

        void Invoke(ButtonBase button, string name)
        {
            Require(clock.Elapsed < deadline && button.IsEnabled && HasHostedViewportArea(button, dashboard)
                && AutomationProperties.GetName(button) == name, "The expected restricted production button was not actionable.");
            var action = UIElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            Require(action != null, "The expected production button has no Invoke provider.");
            action!.Invoke();
        }

        void Capture(string scenario)
        {
            var path = Path.Combine(dir, scenario + ".png");
            UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
            using var hash = SHA256.Create();
            using var file = File.OpenRead(path);
            frames.Add(new { Scenario = scenario, Image = Path.GetFileName(path), model.CurrentWorkspace,
                Scope = model.NotificationGameScopeFilter, SearchIsExactTaskId = model.NotificationInboxSearchText == taskId,
                SelectedNotificationId = model.SelectedNotification?.NotificationId, SelectedTaskId = model.SelectedTask?.TaskId,
                WidthDip = dashboard.ActualWidth, HeightDip = dashboard.ActualHeight,
                PngSha256 = BitConverter.ToString(hash.ComputeHash(file)).Replace("-", string.Empty) });
        }

        void Require(bool observed, string expectation)
        {
            if (!observed) throw new InvalidOperationException(expectation);
        }
    }

    // Never enumerate the other process's modules or request memory/read-write
    // rights. Match its full Win32 image using a least-privilege process handle.
    private static string ReadV5NotificationWorkerImage(int processId)
    {
        const uint processQueryLimitedInformation = 0x1000;
        const uint stillActive = 259;
        var handle = V5NotificationImageNative.OpenProcess(processQueryLimitedInformation, false, checked((uint)processId));
        if (handle == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION) failed.");
        try
        {
            var image = new StringBuilder(32768);
            var length = (uint)image.Capacity;
            if (!V5NotificationImageNative.QueryFullProcessImageName(handle, 0, image, ref length))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "QueryFullProcessImageNameW failed.");
            if (!V5NotificationImageNative.GetExitCodeProcess(handle, out var exitCode))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "GetExitCodeProcess failed.");
            if (length == 0 || exitCode != stillActive)
                throw new InvalidOperationException("The queried Worker image is empty or the Worker already exited.");
            return image.ToString();
        }
        finally
        {
            V5NotificationImageNative.CloseHandle(handle);
        }
    }

    private static class V5NotificationImageNative
    {
        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

        [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder image, ref uint length);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr handle);
    }

    private static bool V5NotificationRegularPath(string path, string checkout)
    {
        var root = Path.GetFullPath(checkout).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return false;
        for (string? item = full; item != null; item = Path.GetDirectoryName(item))
        {
            if ((!File.Exists(item) && !Directory.Exists(item)) || (File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                return false;
            if (string.Equals(item, root, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
