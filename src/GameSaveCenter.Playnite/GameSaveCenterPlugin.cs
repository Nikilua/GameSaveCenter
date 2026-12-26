using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Controls;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Playnite.Diagnostics;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Ipc;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using WpfPath = System.Windows.Shapes.Path;
using WpfShape = System.Windows.Shapes.Shape;

namespace GameSaveCenter.Playnite
{
    /// <summary>Playnite UI and event bridge for GameSaveCenter.</summary>
    public sealed class GameSaveCenterPlugin : GenericPlugin
    {
        private static readonly Guid PluginId = Guid.Parse("66e9f2d7-67bb-43ef-b62a-b8e60734fcec");
        private readonly ILogger logger;
        private readonly WorkerIpcClient client;
        private readonly WorkerLauncher launcher;
        private readonly PlayniteGameAdapter adapter;
        private readonly SemaphoreSlim synchronizationGate = new SemaphoreSlim(1, 1);
        private readonly object synchronizationRequestGate = new object();
        private readonly SemaphoreSlim taskNotificationPollGate = new SemaphoreSlim(1, 1);
        // Keep the task-ID ledger for the existing source gate and historical monitor
        // semantics; outcome evidence below is the finer-grained duplicate policy.
        private readonly BoundedTaskIdSet notifiedTaskIds = new BoundedTaskIdSet();
        private readonly TaskNotificationDeduper taskNotificationDeduper = new TaskNotificationDeduper();
        private readonly BoundedTaskIdSet emittedSessionNotificationIds = new BoundedTaskIdSet();
        private readonly ConcurrentDictionary<string, SessionNotificationAccumulator> sessionNotifications = new ConcurrentDictionary<string, SessionNotificationAccumulator>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, TaskStatusDto>> pendingSessionTasks = new ConcurrentDictionary<string, ConcurrentDictionary<string, TaskStatusDto>>(StringComparer.OrdinalIgnoreCase);
        private Timer? taskNotificationTimer;
        private DateTime taskNotificationMonitorStartedUtc;
        private DateTime taskNotificationRetryAfterUtc = DateTime.MinValue;
        private int taskNotificationFailureCount;
        private DateTime lastTaskNotificationFailureLogUtc = DateTime.MinValue;
        private bool taskNotificationSnapshotInitialized;
        private bool taskNotificationMonitorDeferred;
        private long lastTaskNotificationSequence;
        private string lastSynchronizedLibraryFingerprint = string.Empty;
        private DateTime lastLibrarySynchronizationUtc = DateTime.MinValue;
        private readonly CancellationTokenSource lifetimeCancellation = new CancellationTokenSource();
        private DateTime largeLibraryStartupSyncNotBeforeUtc = DateTime.MinValue;
        private volatile int observedGameCount;
        private volatile bool interactiveSurfaceOpened;
        private Task? synchronizationTask;
        private bool synchronizationRequested;

        // A 500+ library must stay interactive even when the dashboard is opened for the
        // first time.  The durable SQLite snapshot is enough to render the shell; a full
        // catalog rematch is an explicit refresh operation, while game-started entries still
        // get matched through the single-game UpsertGames path.
        private const int VeryLargeLibraryThreshold = 500;
        // A partially imported 100+ game snapshot is already large enough to make an
        // automatic catalog request compete with Playnite's own library providers.  Keep
        // this separate from the 500+ cache-only threshold so the startup gate can protect
        // medium/large profiles as well as the user's 900+ profile.
        private const int LargeLibraryThreshold = 100;

        public GameSaveCenterPlugin(IPlayniteAPI api) : base(api)
        {
            logger = LogManager.GetLogger();
            client = new WorkerIpcClient();
            launcher = new WorkerLauncher(client);
            adapter = new PlayniteGameAdapter(api);
            Settings = new GameSaveCenterSettings(this);
            Properties = new GenericPluginProperties { HasSettings = true };
        }

        public override Guid Id => PluginId;
        public GameSaveCenterSettings Settings { get; }
        internal void LogSettingsLoadRecovery(Exception? exception, string message)
        {
            if (exception == null)
                logger.Warn(message);
            else
                logger.Warn(exception, message);
        }

        /// <summary>Session-only workspace memory for the current Playnite process.</summary>
        public WorkspaceKind? SessionLastWorkspace { get; set; }
        public event EventHandler? VisualSettingsChanged;
        public event EventHandler<UiNotificationEventArgs>? UiNotificationRequested;
        public event EventHandler<UiConfirmationEventArgs>? UiConfirmationRequested;
        public event EventHandler<UiChoiceEventArgs>? UiChoiceRequested;
        internal event Action<Guid>? PlayniteGameStarted;

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            // Establish the large-library quiet window before any Playnite library callback
            // can arrive.  Library providers may publish an update immediately after this
            // hook; configuring the gate here prevents that early callback from bypassing the
            // startup delay and submitting hundreds of Ludusavi requests while Playnite is
            // still importing games.
            ConfigureLargeLibraryStartupGate();
            var assembly = Assembly.GetExecutingAssembly();
            logger.Info($"GameSaveCenter {assembly.GetName().Version} loaded from {assembly.Location}; observed {observedGameCount} Playnite games.");
            // Unknown/large profiles deliberately keep the optional long-poll disabled until
            // the dashboard is opened.  Starting the monitor here creates pipe timeouts while
            // Playnite is still importing the library and provides no data that SQLite cannot
            // already provide.
            StartTaskNotificationMonitor();
            if (RealHostUiAuditService.ResolveRequestedOutput() != null)
            {
                logger.Info("Real host audit requested at application start; waiting for the user to open GameSaveCenter.");
                var dispatcher = PlayniteApi.MainView.UIDispatcher;
                FireAndForget(async () =>
                {
                    await Task.Delay(2000);
                    if (lifetimeCancellation.IsCancellationRequested) return;
                    _ = dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        try
                        {
                            if (lifetimeCancellation.IsCancellationRequested) return;
                            // SidebarItemType.View is opened by Playnite through Opened, not by
                            // invoking Activated. Use Playnite's own host command when the
                            // developer-only audit switch is active; otherwise ask the user to
                            // click the sidebar entry so DashboardView.OnLoaded captures truth.
                            if (!RealHostUiAuditService.TryOpenEmbeddedDashboardForAudit())
                                RealHostUiAuditService.NotifyUserToOpenDashboard(this);
                            // If the user never opens the sidebar, still produce controlled-host
                            // evidence after a short grace period. This fallback is explicitly
                            // marked controlled-host-window and never claims embedded truth.
                            FireAndForget(async () =>
                            {
                                await Task.Delay(8000);
                                if (lifetimeCancellation.IsCancellationRequested) return;
                                _ = dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                                {
                                    if (lifetimeCancellation.IsCancellationRequested) return;
                                    RealHostUiAuditService.EnsureDashboardCaptured(this);
                                }));
                            });
                        }
                        catch (Exception ex)
                        {
                            logger.Error(ex, "Real host audit startup prompt failed.");
                        }
                    }));
                });
            }
            if (Settings.AutoStartWorker)
            {
                // Playnite can invoke OnApplicationStarted before its library import has
                // populated Database.Games.  Treat a zero-count snapshot as "database not
                // ready", rather than starting the Worker and immediately submitting what
                // later becomes a 900+ game catalog.  The old 0.6.22 path did exactly that:
                // the first full snapshot arrived after this hook and queued one Ludusavi
                // process per title while Playnite was still starting.
                if (observedGameCount == 0)
                {
                    logger.Info("Playnite game database is not ready at application start; deferring GameSaveCenter Worker startup until the host library settles.");
                    FireAndForget(WaitForLibraryReadyAndStartWorkerAsync);
                }
                // A large profile still must not submit a catalog synchronization merely
                // because Playnite loaded the extension.  Starting the Worker itself is
                // cheap compared with a catalog rematch and can be done in the background
                // before the user opens the dashboard, so the first interactive request can
                // use the durable cache without waiting for SQLite initialization.
                else if (IsLargeLibrary())
                {
                    logger.Info($"Prewarming Worker for large Playnite library ({observedGameCount} games); catalog synchronization remains deferred until explicit user intent.");
                    FireAndForget(StartWorkerAndScheduleSynchronizationAsync);
                }
                else
                    FireAndForget(StartWorkerAndScheduleSynchronizationAsync);
            }
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            lifetimeCancellation.Cancel();
            StopTaskNotificationMonitor();
            taskNotificationMonitorDeferred = false;
            launcher.StopOwnedWorker();
        }

        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs args) => RequestLibrarySynchronization("library update");
        public override void OnGameInstalled(OnGameInstalledEventArgs args) => RequestLibrarySynchronization("game installed");
        public override void OnGameUninstalled(OnGameUninstalledEventArgs args) => RequestLibrarySynchronization("game uninstalled");

        public override void OnGameStarted(OnGameStartedEventArgs args)
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            PlayniteGameStarted?.Invoke(args.Game.Id);
            FireAndForget(async () =>
            {
                if (lifetimeCancellation.IsCancellationRequested) return;
                await EnsureWorkerAsync();
                if (lifetimeCancellation.IsCancellationRequested) return;
                await ApplySettingsCoreAsync();
                if (lifetimeCancellation.IsCancellationRequested) return;
                var descriptor = adapter.Convert(args.Game);
                await RequestAsync<object>(MessageTypes.UpsertGames, new[] { descriptor });
                if (lifetimeCancellation.IsCancellationRequested) return;
                var action = args.SourceAction == null ? null : adapter.ConvertSourceAction(args.Game, args.SourceAction);
                await RequestAsync<object>(MessageTypes.GameSessionStarted, new GameSessionEventDto
                {
                    PlayniteId = descriptor.PlayniteId, GameName = descriptor.Name, Source = SessionSourceKind.Playnite,
                    ProcessId = args.StartedProcessId, LaunchProfile = action?.Name ?? "Playnite", ProcessName = action == null ? string.Empty : System.IO.Path.GetFileNameWithoutExtension(action.Path),
                    StartedUtc = DateTime.UtcNow
                });
            });
        }

        public override void OnGameStopped(OnGameStoppedEventArgs args)
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            FireAndForget(async () =>
            {
                if (lifetimeCancellation.IsCancellationRequested) return;
                await EnsureWorkerAsync();
                if (lifetimeCancellation.IsCancellationRequested) return;
                await ApplySettingsCoreAsync();
                if (lifetimeCancellation.IsCancellationRequested) return;
                var descriptor = adapter.Convert(args.Game);
                var stopEvent = new GameSessionEventDto
                {
                    PlayniteId = descriptor.PlayniteId, GameName = descriptor.Name, Source = SessionSourceKind.Playnite,
                    StoppedUtc = DateTime.UtcNow, ElapsedSeconds = checked((long)Math.Min(args.ElapsedSeconds, (ulong)long.MaxValue))
                };
                var result = await RequestAsync<GameSessionStopResultDto>(MessageTypes.GameSessionStopped, stopEvent, TimeSpan.FromMinutes(3));
                if (lifetimeCancellation.IsCancellationRequested) return;
                var prompt = result?.ProtectionPrompt;
                if (result != null && result.ExpectedTaskCount > 0 && !string.IsNullOrWhiteSpace(result.SessionId))
                {
                    var session = sessionNotifications.GetOrAdd(result.SessionId, _ => new SessionNotificationAccumulator(result.GameName));
                    session.SetExpectedTaskCount(result.ExpectedTaskCount);
                    if (pendingSessionTasks.TryRemove(result.SessionId, out var pending))
                        foreach (var task in pending.Values) session.Add(task);
                    TryEmitSessionSummary(result.SessionId, session);
                }
                if (prompt?.NeedsPathConfirmation == true && !lifetimeCancellation.IsCancellationRequested)
                    ShowWarning(prompt.Message);
                if (prompt?.ShouldPrompt == true)
                {
                    if (lifetimeCancellation.IsCancellationRequested) return;
                    var choice = await ChooseAsync(
                        "预览发现可备份文件",
                        prompt.Message,
                        "开启退出备份",
                        "以后再说",
                        "不再提醒").ConfigureAwait(false);
                    if (choice.HasValue && !lifetimeCancellation.IsCancellationRequested)
                    {
                        await RequestAsync<object>(MessageTypes.ProtectionPromptDecision,
                            new ProtectionPromptDecisionDto { PlayniteId = prompt.PlayniteId, Choice = choice.Value }).ConfigureAwait(false);
                    }
                }
            });
        }

        public override IEnumerable<SidebarItem> GetSidebarItems()
        {
            var item = new SidebarItem
            {
                Title = "GameSaveCenter",
                Type = SiderbarItemType.View,
                // SidebarItem.Icon accepts an object. A themed Path lets Playnite's own
                // GlyphBrush recolor the supplied line icon when the desktop theme changes;
                // a static black PNG would disappear in dark themes.
                Icon = CreateThemeAwareSidebarIcon(),
                // A malformed XAML resource must not bring down Playnite's extension host. The
                // fallback keeps the sidebar usable and exposes the real exception in the
                // extension log instead of letting Playnite show its generic crash dialog.
                Opened = CreateDashboardViewSafely
            };
            yield return item;
        }

        internal static WpfPath CreateThemeAwareSidebarIcon()
        {
            var icon = new WpfPath
            {
                Data = Geometry.Parse(
                    "M12 3.8v5.1 M9.9 6.8L12 8.9l2.1-2.1 " +
                    "M6.8 10.9h10.4c1.25 0 2.35.82 2.72 2.02l.72 2.34a2.13 2.13 0 0 1-1.41 2.64c-.93.29-1.94-.04-2.51-.82l-.99-1.37a2.23 2.23 0 0 0-1.8-.93h-3.5c-.71 0-1.39.34-1.8.93l-.99 1.37c-.57.78-1.58 1.11-2.51.82a2.13 2.13 0 0 1-1.41-2.64l.72-2.34a2.85 2.85 0 0 1 2.72-2.02Z"),
                Width = 24,
                Height = 24,
                Stretch = Stretch.Uniform,
                StrokeThickness = 1.85,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
            icon.SetResourceReference(WpfShape.StrokeProperty, "GlyphBrush");
            return icon;
        }

        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            var context = GameMenuActionContext.Capture(args?.Games);
            if (context.IsEmpty) yield break;

            yield return new GameMenuItem
            {
                Description = "立即备份",
                MenuSection = "GameSaveCenter",
                Action = _ => FireAndForget(() => BackupFromQuickActionAsync(context))
            };
            yield return new GameMenuItem
            {
                Description = "同步媒体",
                MenuSection = "GameSaveCenter",
                Action = _ => FireAndForget(() => SyncMediaFromQuickActionAsync(context))
            };
            yield return new GameMenuItem
            {
                Description = "查看备份历史",
                MenuSection = "GameSaveCenter",
                Action = _ => FireAndForget(() => ShowBackupHistoryQuickActionAsync(context))
            };
            yield return new GameMenuItem
            {
                Description = "验证最新恢复点",
                MenuSection = "GameSaveCenter",
                Action = _ => FireAndForget(() => ValidateLatestReadinessQuickActionAsync(context))
            };
            yield return new GameMenuItem
            {
                Description = "游戏工具",
                MenuSection = "GameSaveCenter",
                Action = _ => FireAndForget(() => ShowGameToolsQuickActionAsync(context))
            };
            yield return new GameMenuItem
            {
                Description = "打开设置",
                MenuSection = "GameSaveCenter",
                Action = _ => PlayniteApi.MainView.OpenPluginSettings(Id)
            };
        }

        private async Task BackupFromQuickActionAsync(GameMenuActionContext context)
        {
            if (!TryResolveMenuGames(context, out var games)) return;
            await EnsureWorkerAsync().ConfigureAwait(false);
            await ApplySettingsCoreAsync().ConfigureAwait(false);
            var descriptors = games.Select(adapter.Convert).ToList();
            await RequestAsync<object>(MessageTypes.UpsertGames, descriptors).ConfigureAwait(false);
            await RequestAsync<object>(MessageTypes.BackupGame, new BackupRequestDto
            {
                PlayniteIds = descriptors.Select(x => x.PlayniteId).ToList(),
                Force = true,
                Reason = "ContextMenu"
            }).ConfigureAwait(false);
            ShowInfo($"已提交 {descriptors.Count} 个游戏的备份任务。");
        }

        private async Task SyncMediaFromQuickActionAsync(GameMenuActionContext context)
        {
            if (!TryResolveMenuGames(context, out var games)) return;
            if (!Settings.EnableMediaSync)
            {
                ShowInfo("媒体归档已关闭；请在插件设置中启用后再同步。");
                return;
            }

            await EnsureWorkerAsync().ConfigureAwait(false);
            await ApplySettingsCoreAsync().ConfigureAwait(false);
            var descriptors = games.Select(adapter.Convert).ToList();
            await RequestAsync<object>(MessageTypes.UpsertGames, descriptors).ConfigureAwait(false);
            await RequestAsync<TaskStatusDto[]>(MessageTypes.SyncMedia, new MediaSyncRequestDto
            {
                PlayniteIds = descriptors.Select(x => x.PlayniteId).ToList(),
                UploadAfterSync = Settings.EnableCloudUpload
            }, TimeSpan.FromMinutes(60)).ConfigureAwait(false);
            ShowInfo($"已提交 {descriptors.Count} 个游戏的媒体同步任务。");
        }

        private async Task ShowBackupHistoryQuickActionAsync(GameMenuActionContext context)
        {
            if (!TryResolveMenuGame(context, out var game)) return;
            await EnsureWorkerAsync().ConfigureAwait(false);
            var descriptor = adapter.Convert(game);
            await RequestAsync<object>(MessageTypes.UpsertGames, new[] { descriptor }).ConfigureAwait(false);
            var versions = await RequestAsync<List<BackupVersionDto>>(
                MessageTypes.ListBackups,
                new GameQueryDto { PlayniteId = descriptor.PlayniteId, ForceRefresh = true }).ConfigureAwait(false);
            if (versions.Count == 0)
            {
                ShowInfo($"{game.Name} 暂无备份历史。");
                return;
            }
            var lines = versions.Take(20).Select(FormatBackupHistoryQuickActionLine);
            ShowInfo($"{game.Name} 共 {versions.Count} 个备份版本：\n" + string.Join("\n", lines));
        }

        internal static string FormatBackupHistoryQuickActionLine(BackupVersionDto version)
            => $"时间：{version.CreatedRelativeDisplay}（{version.CreatedFullDisplay}） · {version.SizeDisplay} · {version.RestoreReadinessStatusDisplay}";

        private async Task ValidateLatestReadinessQuickActionAsync(GameMenuActionContext context)
        {
            if (!TryResolveMenuGame(context, out var game)) return;
            await EnsureWorkerAsync().ConfigureAwait(false);
            var descriptor = adapter.Convert(game);
            await RequestAsync<object>(MessageTypes.UpsertGames, new[] { descriptor }).ConfigureAwait(false);
            var versions = await RequestAsync<List<BackupVersionDto>>(
                MessageTypes.ListBackups,
                new GameQueryDto { PlayniteId = descriptor.PlayniteId, ForceRefresh = false }).ConfigureAwait(false);
            var latest = versions.FirstOrDefault();
            if (latest == null)
            {
                ShowInfo($"{game.Name} 暂无备份版本可验证。");
                return;
            }
            var readiness = await RequestAsync<RestoreReadinessDto>(
                MessageTypes.ValidateRestoreReadiness,
                new RestoreReadinessRequestDto { PlayniteId = descriptor.PlayniteId, BackupId = latest.BackupId }).ConfigureAwait(false);
            ShowInfo($"{game.Name} 最新恢复点：{readiness.StatusDisplay}\n{readiness.Summary}");
        }

        private async Task ShowGameToolsQuickActionAsync(GameMenuActionContext context)
        {
            if (!TryResolveMenuGame(context, out var game)) return;
            await EnsureWorkerAsync().ConfigureAwait(false);
            var descriptor = adapter.Convert(game);
            var tools = await RequestAsync<List<GameToolDto>>(
                MessageTypes.ListGameTools,
                new GameQueryDto { PlayniteId = descriptor.PlayniteId }).ConfigureAwait(false);
            if (tools.Count == 0)
            {
                ShowInfo($"{game.Name} 暂无已安装游戏工具。");
                return;
            }
            var lines = tools.Select(x => $"{x.DisplayName} · {x.TypeDisplay} · {(x.Enabled ? "已启用" : "已禁用")}");
            ShowInfo($"{game.Name} 共 {tools.Count} 个工具：\n" + string.Join("\n", lines));
        }

        private bool TryResolveMenuGames(GameMenuActionContext context, out IReadOnlyList<Game> games)
        {
            try
            {
                if (context.TryResolve(PlayniteApi.Database.Games, out games, out var missingGameId))
                    return true;

                ShowWarning($"上下文菜单目标已失效（{missingGameId:D}），未执行操作。请重新打开菜单后重试。");
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                logger.Warn(ex, "Could not resolve the captured game-menu target before starting its action.");
                ShowWarning("上下文菜单目标当前无法确认，未执行操作。请重新打开菜单后重试。");
            }

            games = Array.Empty<Game>();
            return false;
        }

        private bool TryResolveMenuGame(GameMenuActionContext context, out Game game)
        {
            if (TryResolveMenuGames(context, out var games) && games.Count > 0)
            {
                game = games[0];
                return true;
            }

            game = null!;
            return false;
        }

        public override ISettings GetSettings(bool firstRunSettings) => Settings;
        public override UserControl GetSettingsView(bool firstRunSettings) => CreateSettingsViewSafely();

        private UserControl CreateDashboardViewSafely()
        {
            try
            {
                // Enabling the extension should not submit a full 900+ game catalog job by
                // itself. Opening the dashboard is explicit user intent and releases this
                // startup gate. Keep the whole preamble inside the fallback boundary: during
                // Playnite profile switches Database.Games can briefly be unavailable.
                ObserveGameCount(GetPlayniteGameCount("dashboard creation"));
                interactiveSurfaceOpened = true;
                StartTaskNotificationMonitor();
                // Opening the dashboard is explicit user intent. Start the Worker in the
                // background so cache-first rendering remains non-blocking while commands and
                // the delayed catalog refresh can use a healthy pipe.
                FireAndForget(EnsureWorkerAsync);
                return new DashboardView(this);
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GameSaveCenter Dashboard failed to construct; showing the safe fallback view.");
                return SafeViewFactory.Create(
                    "GameSaveCenter 界面暂时无法加载",
                    "插件已阻止这次界面异常向 Playnite 冒泡。请查看 extensions.log 中的 GameSaveCenter 错误，并确认已安装最新版本。",
                    ex);
            }
        }

        internal DashboardView? CreateDashboardViewForAudit()
        {
            try
            {
                var view = CreateDashboardViewSafely();
                var dashboard = view as DashboardView;
                if (dashboard != null)
                    dashboard.AuditHostKind = RealHostUiAuditService.AuditHostKind.ControlledAuditWindow;
                return dashboard;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Failed to create the dashboard for the real host audit.");
                return null;
            }
        }

        private UserControl CreateSettingsViewSafely()
        {
            try
            {
                ObserveGameCount(GetPlayniteGameCount("settings view creation"));
                interactiveSurfaceOpened = true;
                StartTaskNotificationMonitor();
                // Some Playnite settings windows have no explicit Owner. Use the
                // application main window only as a sizing reference in that case.
                var hostWindow = Application.Current?.MainWindow;
                return new GameSaveCenterSettingsView(hostWindow) { DataContext = Settings };
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GameSaveCenter settings view failed to construct; showing the safe fallback view.");
                return SafeViewFactory.Create(
                    "GameSaveCenter 设置界面暂时无法加载",
                    "请查看 extensions.log 中的 GameSaveCenter 错误，并确认已安装最新版本。",
                    ex);
            }
        }

        public async Task EnsureWorkerAsync()
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            // On a 500+ game profile, a busy Worker can legitimately miss a short Ping while
            // SQLite or an explicit catalog refresh is running.  Killing that process loses
            // the in-flight durable work and creates the restart/pipe-timeout loop observed in
            // the user's 900+ game logs.  Keep the conservative stale-process recovery only
            // for smaller libraries; large libraries may retry without destructive recovery.
            await launcher.EnsureStartedAsync(
                Environment.ExpandEnvironmentVariables(Settings.WorkerExecutable),
                terminateUnhealthyProcess: !IsVeryLargeLibrary(),
                expectedVersion: Assembly.GetExecutingAssembly().GetName().Version?.ToString(),
                expectedBuildIdentity: BuildIdentity.ForAssembly(Assembly.GetExecutingAssembly()));
        }

        public void NotifyVisualSettingsChanged() => VisualSettingsChanged?.Invoke(this, EventArgs.Empty);

        public void ApplySettingsAsync()
        {
            ApplySettingsAsync(null);
        }

        public void ApplySettingsAsync(Action<Exception?>? completion)
        {
            // Settings changes do not change the Playnite game descriptors. Sending the
            // settings directly avoids turning every settings save into a 900-game Ludusavi
            // catalog refresh. Library callbacks and the explicit Dashboard refresh remain the
            // only paths that request catalog synchronization.
            if (lifetimeCancellation.IsCancellationRequested)
            {
                completion?.Invoke(new OperationCanceledException("GameSaveCenter plugin is shutting down."));
                return;
            }

            FireAndForget(async () =>
            {
                try
                {
                    await ApplySettingsAndAwaitAsync().ConfigureAwait(false);
                    NotifySettingsApplyCompletion(completion, null);
                }
                catch (Exception ex)
                {
                    NotifySettingsApplyCompletion(completion, ex);
                    throw;
                }
            });
        }

        private void NotifySettingsApplyCompletion(Action<Exception?>? completion, Exception? exception)
        {
            if (completion == null) return;
            try
            {
                completion(exception);
            }
            catch (Exception callbackException)
            {
                logger.Error(callbackException, "GameSaveCenter settings apply feedback callback failed.");
            }
        }

        public Task ApplySettingsAndAwaitAsync()
        {
            return ApplySettingsAndAwaitCoreAsync();
        }

        private async Task ApplySettingsAndAwaitCoreAsync()
        {
            await EnsureWorkerAsync().ConfigureAwait(false);
            await ApplySettingsCoreAsync().ConfigureAwait(false);
        }

        private void RequestLibrarySynchronization(string reason)
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            // A library callback can arrive while Playnite still exposes an empty database.
            // Do not enqueue an automatic synchronization from that transient snapshot; the
            // provider will publish another callback after import, and the delayed startup
            // probe will re-evaluate the real game count. This avoids a race where opening the
            // dashboard a few milliseconds later accidentally promotes the queued task to an
            // interactive 900+ game full refresh.
            // Capture the current count before the readiness check.  The old 0.6.22 race
            // returned early while observedGameCount was still zero, so a 900-game profile
            // could remain classified as an empty/small library until the dashboard was
            // opened.  That allowed the first partial library callback to take the eager
            // Worker path.  Keeping the largest settled snapshot is what makes the startup
            // gate monotonic and safe across Playnite's import callbacks.
            var currentGameCount = GetPlayniteGameCount("library callback");
            ObserveGameCount(currentGameCount);
            if (currentGameCount == 0)
            {
                logger.Debug($"Deferring automatic catalog synchronization because the Playnite library is not ready ({reason}).");
                return;
            }
            if (!interactiveSurfaceOpened && IsLargeLibrary())
            {
                logger.Debug($"Deferring large-library descriptor synchronization until GameSaveCenter is opened ({reason}).");
                return;
            }

            // The Worker persists changed descriptors synchronously but matches large batches
            // in a throttled background queue. Keep library callbacks useful after the
            // dashboard is open, including for 500+ game profiles, so a game installed in
            // Steam before or during the current Playnite session is searchable without a
            // manual refresh. The expensive Ludusavi work remains bounded by GameCatalogService.
            FireAndForget(SynchronizeAsync);
        }

        private bool IsLargeLibrary()
        {
            ObserveGameCount(GetPlayniteGameCount("large-library check"));
            return observedGameCount >= LargeLibraryThreshold;
        }

        /// <summary>
        /// Reads the Playnite game count without allowing a transient profile switch or
        /// shutdown state to escape through an extension callback.  Returning the largest
        /// observed count is intentionally conservative: a temporary zero/partial snapshot
        /// must never downgrade a 900+ profile into the eager Worker path.
        /// </summary>
        private int GetPlayniteGameCount(string reason)
        {
            try
            {
                return PlayniteApi.Database.Games.Count;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                logger.Debug(ex, $"Could not read Playnite game count during {reason}; retaining observed count {observedGameCount}.");
                return observedGameCount;
            }
        }

        private void ObserveGameCount(int currentCount)
        {
            // Playnite can briefly expose an empty or partial Database.Games collection while
            // a library provider is importing or shutting down. Never let that transient
            // snapshot downgrade a previously observed 500+ profile to the small-library
            // recovery path, which is allowed to terminate and restart a busy Worker.
            if (currentCount > observedGameCount)
                observedGameCount = currentCount;
        }

        private bool IsVeryLargeLibrary()
        {
            // Keep the largest settled snapshot observed so a transient Playnite database
            // count of zero (library import, shutdown, or provider refresh) cannot make a
            // 900+ game Worker look like a small-library process that is safe to terminate.
            var currentCount = GetPlayniteGameCount("very-large-library check");
            ObserveGameCount(currentCount);
            return observedGameCount >= VeryLargeLibraryThreshold;
        }

        /// <summary>
        /// Lets the dashboard choose a cache-first startup path without exposing the
        /// Playnite database or a full Game collection to the UI layer.
        /// </summary>
        public bool IsLargeLibraryForUi => observedGameCount >= 100;

        public Task<T> RequestAsync<T>(
            string type,
            object payload,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            // Some page commands and Playnite quick actions have several awaits between
            // their entry point and the next IPC call.  Keep the lifecycle boundary at the
            // shared request seam so an operation that was already in flight cannot submit
            // another command after Playnite has begun shutting down.
            if (lifetimeCancellation.IsCancellationRequested)
            {
                var stopped = new TaskCompletionSource<T>();
                stopped.SetException(new WorkerIpcCancellationException(
                    WorkerIpcCancellationReason.HostShutdown,
                    string.Empty,
                    type,
                    false));
                return stopped.Task;
            }
            return client.RequestAsync<T>(type, payload, timeout, cancellationToken, lifetimeCancellation.Token);
        }

        /// <summary>Returns the IPC RequestId and task IDs for write-operation reconciliation.</summary>
        public Task<WorkerRequestResult<T>> RequestWithTrackingAsync<T>(
            string type,
            object payload,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (lifetimeCancellation.IsCancellationRequested)
            {
                var stopped = new TaskCompletionSource<WorkerRequestResult<T>>();
                stopped.SetException(new WorkerIpcCancellationException(
                    WorkerIpcCancellationReason.HostShutdown,
                    string.Empty,
                    type,
                    false));
                return stopped.Task;
            }
            return client.RequestWithTrackingAsync<T>(type, payload, timeout, cancellationToken, lifetimeCancellation.Token);
        }

        /// <summary>
        /// Reads one catalog identity without synchronizing the library or starting a
        /// Ludusavi match wave. Live Playnite facts are overlaid locally so a stale Worker
        /// row can be distinguished from a game that has disappeared from the source.
        /// </summary>
        public async Task<GameDiscoveryDiagnosticDto> GetGameDiscoveryDiagnosticAsync(
            string playniteId,
            string statusFilter,
            string platformFilter,
            string searchText)
        {
            var normalizedId = (playniteId ?? string.Empty).Trim();
            if (normalizedId.Length == 0) throw new ArgumentException("请输入 Playnite 游戏 ID。", nameof(playniteId));
            var live = TryGetPlayniteDescriptor(normalizedId);
            GameDiscoveryDiagnosticDto result;
            try
            {
                await EnsureWorkerAsync().ConfigureAwait(false);
                result = await RequestAsync<GameDiscoveryDiagnosticDto>(
                    MessageTypes.GetGameDiagnostic,
                    new GameDiscoveryDiagnosticRequestDto
                    {
                        PlayniteId = normalizedId,
                        CurrentStatusFilter = statusFilter ?? "全部",
                        CurrentPlatformFilter = platformFilter ?? "全部",
                        CurrentSearchText = searchText ?? string.Empty
                    },
                    TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // A read-only diagnostic remains useful while the Worker is unavailable:
                // the live Playnite half still tells the user whether the source has the game.
                result = new GameDiscoveryDiagnosticDto
                {
                    PlayniteId = normalizedId,
                    WorkerReachable = false,
                    WorkerMessage = "Worker 当前不可用；请稍后重试诊断。",
                    CurrentStatusFilter = statusFilter ?? "全部",
                    CurrentPlatformFilter = platformFilter ?? "全部",
                    CurrentSearchText = searchText ?? string.Empty
                };
            }
            return OverlayLiveDiagnostic(result, live, normalizedId, statusFilter, platformFilter, searchText);
        }

        /// <summary>Synchronizes exactly one live descriptor; it never invokes matching.</summary>
        public async Task<GameDiscoveryDiagnosticDto> SynchronizeGameDescriptorAsync(
            string playniteId,
            string statusFilter,
            string platformFilter,
            string searchText)
        {
            var normalizedId = (playniteId ?? string.Empty).Trim();
            var live = TryGetPlayniteDescriptor(normalizedId)
                ?? throw new InvalidOperationException("Playnite 中找不到该游戏。请确认 ID 正确，已移除的游戏不会被重新同步。");
            await EnsureWorkerAsync().ConfigureAwait(false);
            await RequestAsync<object>(
                MessageTypes.SyncGameDescriptor,
                new GameDescriptorSyncRequestDto { Descriptor = live },
                TimeSpan.FromSeconds(15)).ConfigureAwait(false);
            return await GetGameDiscoveryDiagnosticAsync(normalizedId, statusFilter, platformFilter, searchText).ConfigureAwait(false);
        }

        /// <summary>Retries matching for exactly one already-synchronized Worker row.</summary>
        public async Task<GameDiscoveryDiagnosticDto> RetryGameMatchAsync(
            string playniteId,
            string statusFilter,
            string platformFilter,
            string searchText)
        {
            var normalizedId = (playniteId ?? string.Empty).Trim();
            var live = TryGetPlayniteDescriptor(normalizedId);
            await EnsureWorkerAsync().ConfigureAwait(false);
            var result = await RequestAsync<GameDiscoveryDiagnosticDto>(
                MessageTypes.RetryGameMatch,
                new GameMatchRetryRequestDto { PlayniteId = normalizedId },
                TimeSpan.FromMinutes(3)).ConfigureAwait(false);
            return OverlayLiveDiagnostic(result, live, normalizedId, statusFilter, platformFilter, searchText);
        }

        private GameDescriptorDto? TryGetPlayniteDescriptor(string playniteId)
        {
            if (string.IsNullOrWhiteSpace(playniteId)) return null;
            try
            {
                var game = PlayniteApi.Database.Games.FirstOrDefault(item =>
                    string.Equals(item.Id.ToString("D"), playniteId, StringComparison.OrdinalIgnoreCase));
                return game == null ? null : adapter.Convert(game);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                logger.Debug(ex, $"Could not read Playnite game {playniteId} for catalog diagnosis.");
                return null;
            }
        }

        private static GameDiscoveryDiagnosticDto OverlayLiveDiagnostic(
            GameDiscoveryDiagnosticDto result,
            GameDescriptorDto? live,
            string playniteId,
            string? statusFilter,
            string? platformFilter,
            string? searchText)
        {
            result.PlayniteId = playniteId;
            result.CurrentStatusFilter = statusFilter ?? "全部";
            result.CurrentPlatformFilter = platformFilter ?? "全部";
            result.CurrentSearchText = searchText ?? string.Empty;
            result.PlayniteExists = live != null;
            if (live != null)
            {
                result.Name = live.Name ?? string.Empty;
                result.Platform = live.Platform;
                result.PlayniteIsInstalled = live.PlayniteIsInstalled;
                result.IsInstalled = live.IsInstalled;
                result.InstallStateSource = live.InstallStateSource;
                result.HasInstallDirectoryConfigured = !string.IsNullOrWhiteSpace(live.InstallDirectory);
                result.InstallDirectoryPresent = PlayniteGameAdapter.IsInstallDirectoryPresent(live.InstallDirectory);
            }
            result.SourceMissing = !result.PlayniteExists && result.WorkerRecordExists;
            return result;
        }

        /// <summary>
        /// Reads Playnite's current runtime flags for page-activation selection. This is a
        /// read-only host query: it does not start a Worker session, process scan, backup, or
        /// any other automation. The Worker remains authoritative for durable session work.
        /// </summary>
        internal IReadOnlyCollection<Guid>? TryGetCurrentlyRunningPlayniteGameIds()
        {
            try
            {
                return PlayniteApi.Database.Games
                    .Where(game => game.IsRunning)
                    .Select(game => game.Id)
                    .ToArray();
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                logger.Debug(ex, "Could not read Playnite running-game state during dashboard activation.");
                return null;
            }
        }

        /// <summary>Starts a best-effort task-event listener for an open dashboard.</summary>
        public Task ListenForTaskEventsAsync(Func<TaskChangeEventDto, Task> onEvent, CancellationToken token)
            => client.ListenForTaskEventsAsync(onEvent, token);

        public void ShowError(string message)
        {
            logger.Error(message);
            if (!RaiseUiNotification("操作失败", message, UiNotificationKind.Error))
                AddNotification("Error", message, NotificationType.Error);
        }

        public void ShowInfo(string message)
        {
            logger.Info(message);
            if (!RaiseUiNotification("操作完成", message, UiNotificationKind.Success))
                AddNotification("Info", message, NotificationType.Info);
        }

        public void ShowCopySuccess(string message)
        {
            logger.Info(message);
            if (!RaiseUiNotification("复制成功", message, UiNotificationKind.Success, message, true))
                AddNotification("Copy", message, NotificationType.Info);
        }

        public void ShowCopyError(string message)
        {
            logger.Error(message);
            if (!RaiseUiNotification("复制失败", message, UiNotificationKind.Error, message, true))
                AddNotification("Copy.Error", message, NotificationType.Error);
        }

        public void ShowWarning(string message)
        {
            logger.Warn(message);
            if (!RaiseUiNotification("需要留意", message, UiNotificationKind.Warning))
                AddNotification("Warning", message, NotificationType.Info);
        }

        public async Task<bool> ConfirmAsync(string title, string message, string confirmText = "确认", string cancelText = "取消", bool isDangerous = false)
            => await ConfirmAsync(title, message, confirmText, cancelText, isDangerous, null).ConfigureAwait(false);

        internal async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText, bool isDangerous,
            RestoreConfirmationDetails? restoreDetails)
        {
            var args = new UiConfirmationEventArgs(title, message, confirmText, cancelText, isDangerous) { RestoreDetails = restoreDetails };
            if (!TryInvokeUi(() => UiConfirmationRequested?.Invoke(this, args), "confirmation request"))
            {
                // A destructive or restore action must never proceed when its confirmation UI
                // cannot be safely displayed during Playnite shutdown.
                return false;
            }
            if (args.Handled) return await args.Completion.Task.ConfigureAwait(false);

            // Game-stop and quick-action callbacks can enter this fallback from a Worker
            // continuation. Playnite's native dialog API belongs to the host UI thread just
            // like the embedded confirmation surface, so keep the fallback inside the same
            // dispatcher boundary instead of showing a modal window from a pool thread.
            var result = System.Windows.MessageBoxResult.No;
            if (restoreDetails != null)
                message += $"\n\n{restoreDetails.Changes}\n目标目录：{restoreDetails.Directories}";
            if (!TryInvokeUi(
                    () => result = PlayniteApi.Dialogs.ShowMessage(message, title, System.Windows.MessageBoxButton.YesNo),
                    "native confirmation"))
                return false;
            return result == System.Windows.MessageBoxResult.Yes;
        }

        public async Task<ProtectionPromptChoice?> ChooseAsync(string title, string message, string primaryText, string laterText, string neverText)
        {
            var args = new UiChoiceEventArgs(title, message, primaryText, laterText, neverText);
            if (!TryInvokeUi(() => UiChoiceRequested?.Invoke(this, args), "choice request"))
                return null;
            if (args.Handled) return await args.Completion.Task.ConfigureAwait(false);
            // The dashboard may be closed when a game stops. Playnite supports custom
            // response options, so keep the same choices available from its host dialog.
            var options = new ProtectionPromptOptions(args);
            global::Playnite.SDK.MessageBoxOption? selected = null;
            if (!TryInvokeUi(() => selected = PlayniteApi.Dialogs.ShowMessage(
                    args.Message, args.Title, MessageBoxImage.Question, options.Items), "native choice"))
                return null;
            return options.Resolve(selected);
        }

        public void ShowTaskNotification(TaskStatusDto task)
        {
            if (!Settings.EnableTaskNotifications || task == null) return;
            if (!taskNotificationDeduper.TryClaim(task)) return;
            notifiedTaskIds.TryAdd(task.TaskId);
            ShowTaskNotificationCore(task);
        }

        private void ShowTaskNotificationCore(TaskStatusDto task)
        {
            var game = string.IsNullOrWhiteSpace(task.GameName) ? "后台任务" : task.GameName;
            var text = task.State == TaskState.Failed
                ? $"{game} · {task.TaskTypeDisplay} 失败：{LimitNotificationText(task.DetailMessage)}"
                : task.State == TaskState.Cancelled
                    ? $"{game} · {task.TaskTypeDisplay} 已取消"
                    : $"{game} · {LimitNotificationText(task.DetailMessage)}";
            var kind = task.State == TaskState.Failed ? UiNotificationKind.Error
                : task.State == TaskState.Cancelled ? UiNotificationKind.Warning
                : UiNotificationKind.Success;
            var severity = task.State == TaskState.Failed ? NotificationSeverity.Error
                : task.State == TaskState.Cancelled ? NotificationSeverity.Warning
                : NotificationSeverity.Success;
            var taskId = task.TaskId ?? string.Empty;
            var gameId = task.GameId ?? string.Empty;
            var taskType = task.TaskType ?? string.Empty;
            var notificationIssueId = task.NotificationIssueId ?? string.Empty;
            var issueRoot = string.IsNullOrWhiteSpace(notificationIssueId)
                ? taskId
                : notificationIssueId;
            var tracksIssueFailure = task.State == TaskState.Failed && !string.IsNullOrWhiteSpace(issueRoot);
            var resolvesIssue = task.State == TaskState.Succeeded
                && !string.IsNullOrWhiteSpace(notificationIssueId)
                && !string.IsNullOrWhiteSpace(taskId);
            var issueKey = tracksIssueFailure || resolvesIssue
                ? NotificationRecordPolicy.CreateTaskIssueKey(taskType, gameId, issueRoot)
                : string.Empty;
            var notification = new NotificationRecordDto
            {
                DeduplicationKey = tracksIssueFailure || resolvesIssue
                    ? issueKey
                    : CreateNotificationDeduplicationKey("task", TaskNotificationFingerprint.Build(task)),
                TaskId = taskId,
                FirstTaskId = taskId,
                GameId = gameId,
                Source = task.TaskTypeDisplay,
                Severity = severity,
                Title = resolvesIssue ? "后台任务已恢复" : TaskNotificationTitle(task),
                Summary = resolvesIssue ? game + " · " + task.TaskTypeDisplay + " 重试成功，关联故障已恢复。" : text,
                CreatedUtc = task.FinishedUtc ?? DateTime.UtcNow,
                FirstOccurredUtc = task.FinishedUtc ?? DateTime.UtcNow,
                LastOccurredUtc = task.FinishedUtc ?? DateTime.UtcNow,
                LastError = task.State == TaskState.Failed
                    ? string.Join(": ", new[] { task.ErrorCode, string.IsNullOrWhiteSpace(task.ErrorMessage) ? task.DetailMessage : task.ErrorMessage }
                        .Where(value => !string.IsNullOrWhiteSpace(value)))
                    : string.Empty,
                IssueKey = issueKey,
                OccurrenceKey = tracksIssueFailure || resolvesIssue
                    ? NotificationRecordPolicy.CreateTaskOccurrenceKey(taskId, task.State == TaskState.Failed)
                    : string.Empty,
                OccurrenceCount = 1,
                IsResolved = resolvesIssue
            };
            FireAndForget(() => PersistNotificationRecordAsync(notification));
            if (!ShouldShowNotificationPopup(severity)) return;
            if (!RaiseUiNotification(TaskNotificationTitle(task), text, kind, BuildTaskNotificationDetail(task, game)))
                AddNotification("Task." + task.TaskId, text, task.State == TaskState.Failed ? NotificationType.Error : NotificationType.Info);
        }

        private async Task PersistNotificationRecordAsync(NotificationRecordDto notification)
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            try
            {
                await RequestAsync<bool>(
                    MessageTypes.AddNotificationRecord,
                    notification,
                    TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (lifetimeCancellation.IsCancellationRequested)
            {
                // A notification record is best-effort during host shutdown.
            }
            catch (Exception ex)
            {
                logger.Debug(ex, "Could not save a local notification record; the transient notification path remains active.");
            }
        }

        private static string CreateNotificationDeduplicationKey(string category, string identity)
        {
            using (var sha = SHA256.Create())
            {
                var input = Encoding.UTF8.GetBytes(category + ":" + (identity ?? string.Empty));
                var digest = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", string.Empty);
                return category + ":" + digest;
            }
        }

        private static string TaskNotificationTitle(TaskStatusDto task)
        {
            if (task.State == TaskState.Failed) return "后台任务失败";
            if (task.State == TaskState.Cancelled) return "后台任务已取消";
            return "后台任务完成";
        }

        private static string BuildTaskNotificationDetail(TaskStatusDto task, string game)
        {
            var builder = new StringBuilder();
            builder.AppendLine($"{game} · {task.TaskTypeDisplay}");
            builder.AppendLine($"状态：{task.StateDisplay}");
            if (!string.IsNullOrWhiteSpace(task.DetailMessage)) builder.AppendLine($"详情：{task.DetailMessage}");
            if (!string.IsNullOrWhiteSpace(task.ErrorCode)) builder.AppendLine($"错误码：{task.ErrorCode}");
            if (!string.IsNullOrWhiteSpace(task.TaskId)) builder.AppendLine($"任务 ID：{task.TaskId}");
            return builder.ToString().TrimEnd();
        }

        private bool RaiseUiNotification(string title, string message, UiNotificationKind kind, string? detailMessage = null, bool isCopyFeedback = false)
        {
            var handler = UiNotificationRequested;
            if (handler == null) return false;
            var summaryLength = kind == UiNotificationKind.Success || kind == UiNotificationKind.Information ? 180 : 320;
            var args = new UiNotificationEventArgs(title, LimitNotificationText(message, summaryLength), kind, detailMessage ?? message, isCopyFeedback);
            if (!TryInvokeUi(() => handler(this, args), "notification request")) return false;
            return args.Handled;
        }

        private bool ShouldShowNotificationPopup(NotificationSeverity severity)
        {
            var utcNow = DateTime.UtcNow;
            return NotificationPopupPolicy.ShouldShowPopup(
                severity,
                Settings.NotificationMutedUntilUtc,
                Settings.NotificationQuietHoursEnabled,
                Settings.NotificationQuietHoursStartMinute,
                Settings.NotificationQuietHoursEndMinute,
                utcNow,
                DateTime.Now);
        }

        private void AddNotification(string category, string message, NotificationType type)
        {
            TryInvokeUi(() => PlayniteApi.Notifications.Add($"GameSaveCenter.{category}", message, type), "Playnite notification");
        }

        private bool TryInvokeUi(Action action, string operation)
        {
            if (action == null) return false;
            var dispatcher = PlayniteApi.MainView.UIDispatcher;
            if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return false;
            try
            {
                if (dispatcher.CheckAccess())
                {
                    action();
                    return true;
                }

                dispatcher.Invoke(action, DispatcherPriority.DataBind);
                return true;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                // Notification/confirmation handlers belong to the visual layer. A stale
                // resource, closing window, or handler bug must never escape through
                // Playnite's shared dispatcher and become a generic extension crash.
                logger.Error(ex, $"GameSaveCenter skipped {operation} because the UI callback failed or the dispatcher is unavailable.");
                return false;
            }
        }

        private void StartTaskNotificationMonitor()
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            if (taskNotificationTimer != null || taskNotificationMonitorDeferred && !interactiveSurfaceOpened)
                return;

            // A large Playnite library commonly has another Ludusavi integration importing
            // hundreds of titles at the same time.  The task feed is a convenience channel,
            // not the source of truth, so do not even open a long-poll pipe until the user has
            // opened GameSaveCenter.  This avoids an otherwise idle extension competing with
            // Playnite's startup and the other Ludusavi plugin.
            if ((observedGameCount == 0 || observedGameCount >= LargeLibraryThreshold) && !interactiveSurfaceOpened)
            {
                taskNotificationMonitorDeferred = true;
                logger.Info($"Deferring task notification monitor until GameSaveCenter is opened ({observedGameCount} games observed; Playnite may still be importing the library).");
                return;
            }

            taskNotificationMonitorDeferred = false;
            taskNotificationMonitorStartedUtc = DateTime.UtcNow;
            // Do not compete with Playnite's library import or the Worker's first SQLite
            // initialization.  In a large library the first sync can legitimately take a
            // while; starting a long-poll request before the Worker has finished its first
            // health check only creates pipe timeouts and extra thread-pool work.  The
            // notification feed is a convenience channel; SQLite snapshots remain the source
            // of truth, so it is safe to wait longer on a 100+ game library.
            var observedCount = GetPlayniteGameCount("task monitor scheduling");
            var initialDelay = observedCount >= LargeLibraryThreshold || observedCount == 0
                ? TimeSpan.FromSeconds(60)
                : TimeSpan.FromSeconds(15);
            taskNotificationTimer = new Timer(_ => PollTaskNotifications(), null, initialDelay, TimeSpan.FromSeconds(2));
        }

        /// <summary>
        /// Stops the optional notification poll when the embedded dashboard is detached.
        /// SQLite snapshots and the dashboard's own event/poll path remain authoritative;
        /// keeping a hidden 900+ game page on a long-poll pipe only creates needless retries
        /// while Playnite is switching views or shutting down.
        /// </summary>
        public void StopTaskNotificationMonitor()
        {
            var timer = taskNotificationTimer;
            taskNotificationTimer = null;
            if (timer == null) return;
            try { timer.Dispose(); }
            catch (ObjectDisposedException) { }
        }

        private void PollTaskNotifications() => FireAndForget(PollTaskNotificationsAsync);

        private async Task PollTaskNotificationsAsync()
        {
            var gateEntered = false;
            try
            {
                if (lifetimeCancellation.IsCancellationRequested) return;
                // Do not reconnect to a starting/busy Worker every second. A full library
                // refresh can legitimately keep the pipe unavailable for a while; exponential
                // backoff prevents the notification timer from adding hundreds of failed pipe
                // connects to Playnite's UI log and thread pool.
                if (DateTime.UtcNow < taskNotificationRetryAfterUtc) return;
                if (!await taskNotificationPollGate.WaitAsync(0).ConfigureAwait(false)) return;
                gateEntered = true;
                if (lifetimeCancellation.IsCancellationRequested) return;
                if (!taskNotificationSnapshotInitialized)
                {
                    // Seed durable history once, then switch to the Worker's signalled change feed.
                    // This does not start a disabled Worker; connection failure is handled below.
                    var tasks = await RequestAsync<TaskStatusDto[]>(MessageTypes.GetTasks, new GameQueryDto { Limit = 200 }, TimeSpan.FromSeconds(4)).ConfigureAwait(false);
                    if (lifetimeCancellation.IsCancellationRequested) return;
                    foreach (var task in tasks)
                    {
                        if (lifetimeCancellation.IsCancellationRequested) return;
                        var terminal = task.State == TaskState.Succeeded || task.State == TaskState.Failed || task.State == TaskState.Cancelled;
                        if (!terminal) continue;
                        if (task.CreatedUtc < taskNotificationMonitorStartedUtc.AddSeconds(-5))
                            taskNotificationDeduper.TryClaim(task);
                        else if (Settings.EnableTaskNotifications) HandleTerminalTaskNotification(task);
                        else taskNotificationDeduper.TryClaim(task);
                    }
                    taskNotificationSnapshotInitialized = true;
                }

                if (lifetimeCancellation.IsCancellationRequested) return;
                var feed = await RequestAsync<TaskChangeFeedDto>(
                    MessageTypes.WaitForTaskChanges,
                    new TaskChangeRequestDto { AfterSequence = lastTaskNotificationSequence, Limit = 200, WaitSeconds = 20 },
                    TimeSpan.FromSeconds(25)).ConfigureAwait(false);
                if (lifetimeCancellation.IsCancellationRequested) return;
                if (feed.ResetRequired) lastTaskNotificationSequence = 0;
                foreach (var change in feed.Changes)
                {
                    if (lifetimeCancellation.IsCancellationRequested) return;
                    var task=change.Task;
                    var terminal=task.State==TaskState.Succeeded||task.State==TaskState.Failed||task.State==TaskState.Cancelled;
                    if (terminal)
                    {
                        if (Settings.EnableTaskNotifications) HandleTerminalTaskNotification(task);
                        else taskNotificationDeduper.TryClaim(task);
                    }
                    lastTaskNotificationSequence=Math.Max(lastTaskNotificationSequence,change.Sequence);
                }
                lastTaskNotificationSequence=Math.Max(lastTaskNotificationSequence,feed.LatestSequence);
                taskNotificationFailureCount = 0;
                taskNotificationRetryAfterUtc = DateTime.MinValue;
            }
            catch (Exception ex)
            {
                if (lifetimeCancellation.IsCancellationRequested) return;
                taskNotificationFailureCount = Math.Min(taskNotificationFailureCount + 1, 6);
                var delaySeconds = Math.Min(60, 5 * (1 << Math.Max(0, taskNotificationFailureCount - 1)));
                taskNotificationRetryAfterUtc = DateTime.UtcNow.AddSeconds(delaySeconds);
                // Keep the diagnostic useful without emitting one full stack trace every few
                // seconds while the Worker is still starting or has been stopped.
                if (DateTime.UtcNow - lastTaskNotificationFailureLogUtc >= TimeSpan.FromSeconds(30))
                {
                    lastTaskNotificationFailureLogUtc = DateTime.UtcNow;
                    logger.Debug(ex, $"Task notification poll is temporarily unavailable; retrying in {delaySeconds}s.");
                }
            }
            finally
            {
                if (gateEntered) taskNotificationPollGate.Release();
            }
        }

        private static string LimitNotificationText(string text, int maximumLength = 320)
        {
            if (string.IsNullOrWhiteSpace(text)) return "未知错误";
            if (maximumLength < 1) maximumLength = 1;
            return text.Length <= maximumLength ? text : text.Substring(0, maximumLength) + "…";
        }

        private void HandleTerminalTaskNotification(TaskStatusDto task)
        {
            // Progress changes never enter this method: only a terminal outcome can claim a
            // screen notification. Repeated terminal delivery with the same evidence is also
            // ignored, while a distinct later failure remains eligible.
            if (!taskNotificationDeduper.TryClaim(task)) return;
            if (!string.IsNullOrWhiteSpace(task.SessionId))
            {
                var sessionSummaryWasEmitted = emittedSessionNotificationIds.Contains(task.SessionId);
                var session = sessionNotifications.GetOrAdd(task.SessionId, _ => new SessionNotificationAccumulator(task.GameName));
                session.Add(task);
                var importantFailure = task.State == TaskState.Failed || task.State == TaskState.Cancelled;
                var shouldShowDetailedTask = Settings.NotificationLevel == NotificationLevel.Verbose
                    && NotificationLevelPolicy.ShouldEmitTask(Settings.NotificationLevel, task);
                var shouldShowNewImportantFailure = importantFailure
                    && (sessionSummaryWasEmitted
                        || Settings.NotificationLevel == NotificationLevel.ImportantOnly && !session.HasExpectedTaskCount);
                if (shouldShowDetailedTask || shouldShowNewImportantFailure)
                    ShowTaskNotificationCore(task);
                if (!session.HasExpectedTaskCount)
                    pendingSessionTasks.GetOrAdd(task.SessionId, _ => new ConcurrentDictionary<string, TaskStatusDto>(StringComparer.OrdinalIgnoreCase))[task.TaskId] = task;
                TryEmitSessionSummary(task.SessionId, session);
                return;
            }
            if (NotificationLevelPolicy.ShouldEmitTask(Settings.NotificationLevel, task))
                ShowTaskNotificationCore(task);
        }

        private void TryEmitSessionSummary(string sessionId, SessionNotificationAccumulator session)
        {
            if (!session.IsComplete || !session.TryMarkEmitted()) return;
            sessionNotifications.TryRemove(sessionId, out _);
            pendingSessionTasks.TryRemove(sessionId, out _);
            emittedSessionNotificationIds.TryAdd(sessionId);
            var summary = GameSaveCenter.Core.Services.GameSessionSummaryBuilder.Build(session.GameName, session.Tasks);
            if (NotificationLevelPolicy.ShouldEmitSessionSummary(Settings.NotificationLevel, summary))
            {
                var kind = summary.IsFailure ? UiNotificationKind.Error
                    : summary.IsWarning ? UiNotificationKind.Warning : UiNotificationKind.Success;
                var severity = summary.IsFailure ? NotificationSeverity.Error
                    : summary.IsWarning ? NotificationSeverity.Warning : NotificationSeverity.Success;
                var firstTask = session.Tasks.FirstOrDefault(task => !string.IsNullOrWhiteSpace(task.GameId));
                FireAndForget(() => PersistNotificationRecordAsync(new NotificationRecordDto
                {
                    DeduplicationKey = CreateNotificationDeduplicationKey("session", sessionId),
                    GameId = firstTask?.GameId ?? string.Empty,
                    Source = "游戏会话",
                    Severity = severity,
                    Title = "退出备份摘要",
                    Summary = summary.Message,
                    CreatedUtc = DateTime.UtcNow
                }));
                if (ShouldShowNotificationPopup(severity) && !RaiseUiNotification("退出备份摘要", summary.Message, kind))
                    AddNotification("Session." + sessionId, summary.Message, summary.IsFailure ? NotificationType.Error : NotificationType.Info);
            }
            foreach (var completed in session.Tasks) taskNotificationDeduper.TryClaim(completed);
        }

        private async Task ApplySettingsCoreAsync()
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            await RequestAsync<object>(MessageTypes.UpdateSettings, Settings.ToWorkerSettings());
        }

        public Task SynchronizeAsync()
        {
            if (lifetimeCancellation.IsCancellationRequested) return Task.CompletedTask;
            lock (synchronizationRequestGate)
            {
                if (lifetimeCancellation.IsCancellationRequested) return Task.CompletedTask;
                synchronizationRequested = true;
                if (synchronizationTask == null || synchronizationTask.IsCompleted)
                    synchronizationTask = SynchronizeLoopAsync();
                return synchronizationTask;
            }
        }

        /// <summary>
        /// Requests a catalog refresh from a dashboard without turning an already-running
        /// large-library startup refresh into a second back-to-back full refresh. The first
        /// dashboard instance is opened while Playnite may still be importing hundreds of
        /// games; joining the existing task keeps the UI cache-first and avoids re-queuing the
        /// same 900-game snapshot simply because the sidebar was clicked.
        /// </summary>
        public Task SynchronizeFromDashboardAsync()
        {
            if (lifetimeCancellation.IsCancellationRequested) return Task.CompletedTask;
            interactiveSurfaceOpened = true;
            lock (synchronizationRequestGate)
            {
                if (synchronizationTask != null && !synchronizationTask.IsCompleted)
                    return synchronizationTask;

                if (lastLibrarySynchronizationUtc != DateTime.MinValue
                    && DateTime.UtcNow - lastLibrarySynchronizationUtc < TimeSpan.FromMinutes(5))
                    return Task.CompletedTask;
            }

            return SynchronizeAsync();
        }

        private async Task SynchronizeLoopAsync()
        {
            while (true)
            {
                lock (synchronizationRequestGate) synchronizationRequested = false;

                // Playnite can raise several library callbacks while one importer is still
                // publishing games. Coalesce that burst before taking the expensive snapshot
                // and fingerprint; one request is enough for the final library state.
                await Task.Delay(TimeSpan.FromMilliseconds(180), lifetimeCancellation.Token).ConfigureAwait(false);
                await SynchronizeOnceAsync().ConfigureAwait(false);

                lock (synchronizationRequestGate)
                {
                    if (synchronizationRequested) continue;
                    synchronizationTask = null;
                    return;
                }
            }
        }

        internal static async Task<List<GameDescriptorDto>?> CaptureLibraryAsync(
            int? startupCount, Func<Task> waitForStartup, Func<List<GameDescriptorDto>> capture,
            CancellationToken cancellation)
        {
            // An unpopulated database has nothing to upsert. The startup readiness probe
            // and library callbacks will retry while the dashboard can read its cache now.
            if (startupCount == 0 || cancellation.IsCancellationRequested) return null;
            if (startupCount.HasValue)
            {
                // Keep the coalesced request alive so first-run libraries eventually synchronize
                // even if no further event arrives. Importers may change games during the wait.
                await waitForStartup().ConfigureAwait(false);
                if (cancellation.IsCancellationRequested) return null;
            }
            return capture();
        }

        private async Task SynchronizeOnceAsync()
        {
            if (lifetimeCancellation.IsCancellationRequested) return;
            var quietDelay = largeLibraryStartupSyncNotBeforeUtc - DateTime.UtcNow;
            int? startupCount = quietDelay > TimeSpan.Zero ? GetPlayniteGameCount("startup synchronization") : (int?)null;
            if (startupCount.HasValue) ObserveGameCount(startupCount.Value);
            async Task WaitForStartupAsync()
            {
                logger.Debug($"Waiting {quietDelay.TotalSeconds:F1}s for Playnite to settle before capturing its library.");
                await Task.Delay(quietDelay, lifetimeCancellation.Token).ConfigureAwait(false);
            }

            var games = await CaptureLibraryAsync(startupCount, WaitForStartupAsync,
                () => PlayniteApi.Database.Games.Select(adapter.Convert).ToList(), lifetimeCancellation.Token).ConfigureAwait(false);
            if (games == null || lifetimeCancellation.IsCancellationRequested) return;
            // The first library callback may still arrive after the extension was loaded while
            // the host is importing games.  Re-check the actual captured snapshot here: if it is
            // a very large library and the user has not opened GameSaveCenter, abort before
            // starting the Worker/IPC request.  This last gate is what protects against the
            // 0-game-at-startup race that caused 0.6.22 to launch hundreds of Ludusavi
            // processes despite the outer large-library check.
            ObserveGameCount(games.Count);
            if (games.Count >= LargeLibraryThreshold && !interactiveSurfaceOpened)
            {
                logger.Info($"Skipping automatic catalog synchronization for captured large library ({games.Count} games) before dashboard open; durable cache remains authoritative.");
                return;
            }
            var fingerprint = CreateLibraryFingerprint(games);
            // Avoid even starting Worker/IPC work for duplicate Playnite library events.  The
            // old order performed EnsureWorker and UpdateSettings before checking the fingerprint,
            // so a burst of import notifications still woke the Worker repeatedly.
            if (string.Equals(fingerprint, lastSynchronizedLibraryFingerprint, StringComparison.Ordinal)
                && DateTime.UtcNow - lastLibrarySynchronizationUtc < TimeSpan.FromMinutes(5))
            {
                return;
            }

            await synchronizationGate.WaitAsync(lifetimeCancellation.Token).ConfigureAwait(false);
            try
            {
                if (lifetimeCancellation.IsCancellationRequested) return;
                if (string.Equals(fingerprint, lastSynchronizedLibraryFingerprint, StringComparison.Ordinal)
                    && DateTime.UtcNow - lastLibrarySynchronizationUtc < TimeSpan.FromMinutes(5))
                {
                    return;
                }
                await EnsureWorkerAsync().ConfigureAwait(false);
                if (lifetimeCancellation.IsCancellationRequested) return;
                await ApplySettingsCoreAsync().ConfigureAwait(false);
                if (lifetimeCancellation.IsCancellationRequested) return;
                await RequestAsync<object>(MessageTypes.UpsertGames, games, TimeSpan.FromMinutes(5)).ConfigureAwait(false);
                if (lifetimeCancellation.IsCancellationRequested) return;
                lastSynchronizedLibraryFingerprint = fingerprint;
                lastLibrarySynchronizationUtc = DateTime.UtcNow;
            }
            finally
            {
                synchronizationGate.Release();
            }
        }

        private async Task StartWorkerAndScheduleSynchronizationAsync()
        {
            try
            {
                var gameCount = GetPlayniteGameCount("worker startup");
                // OnApplicationStarted can run before library providers have finished loading.
                // Never take the zero-game snapshot as evidence of a small library. Wait for
                // the host to publish its library, then re-evaluate the large-library gates.
                if (gameCount == 0)
                {
                    logger.Info("Skipping eager Worker startup because the Playnite library is still empty; waiting for a settled library snapshot.");
                    await Task.Delay(TimeSpan.FromSeconds(25), lifetimeCancellation.Token).ConfigureAwait(false);
                    gameCount = GetPlayniteGameCount("worker startup after readiness delay");
                    ObserveGameCount(gameCount);
                    if (gameCount == 0)
                    {
                        logger.Info("Playnite library is still empty after the startup grace period; leaving the Worker stopped until a game or the dashboard explicitly requires it.");
                        return;
                    }
                }
                var isLargeLibrary = gameCount >= LargeLibraryThreshold;
                // OnApplicationStarted normally establishes this before library callbacks can
                // run.  Keep the fallback for hosts that invoke this method directly (settings
                // repair/tests) without extending an already active quiet window.
                if (largeLibraryStartupSyncNotBeforeUtc == DateTime.MinValue)
                    ConfigureLargeLibraryStartupGate();

                // Start the Worker and apply settings promptly so process detection and task
                // handling are available, but do not submit hundreds of Ludusavi lookups while
                // Playnite is still importing a 900+ game library.
                await EnsureWorkerAsync().ConfigureAwait(false);
                await ApplySettingsCoreAsync().ConfigureAwait(false);
                if (isLargeLibrary)
                {
                    if (!interactiveSurfaceOpened)
                    {
                        logger.Info($"Detected a large Playnite library ({gameCount} games); catalog synchronization is deferred until GameSaveCenter is opened.");
                        return;
                    }

                    logger.Info($"Detected a large Playnite library ({gameCount} games); deferring initial catalog synchronization for 25 seconds.");
                    if (gameCount >= VeryLargeLibraryThreshold)
                    {
                        logger.Info($"Very large Playnite library ({gameCount} games); Worker is ready but automatic catalog synchronization stays disabled until an explicit refresh.");
                        return;
                    }
                    await Task.Delay(TimeSpan.FromSeconds(25), lifetimeCancellation.Token).ConfigureAwait(false);
                }

                await SynchronizeAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (lifetimeCancellation.IsCancellationRequested)
            {
                // Playnite is shutting down; do not surface the intentional delay cancellation
                // as an extension failure.
            }
        }

        private async Task WaitForLibraryReadyAndStartWorkerAsync()
        {
            try
            {
                // This path is intentionally conservative.  It is only used when Playnite
                // reported zero games during OnApplicationStarted; by the time this delay
                // expires the library providers have normally published their final snapshot.
                await Task.Delay(TimeSpan.FromSeconds(25), lifetimeCancellation.Token).ConfigureAwait(false);
                var gameCount = GetPlayniteGameCount("library readiness probe");
                ObserveGameCount(gameCount);
                if (gameCount >= LargeLibraryThreshold)
                {
                    ConfigureLargeLibraryStartupGate();
                    logger.Info($"Playnite library settled at {gameCount} games; prewarming Worker while keeping catalog synchronization deferred until explicit user intent.");
                    await StartWorkerAndScheduleSynchronizationAsync().ConfigureAwait(false);
                    return;
                }

                await StartWorkerAndScheduleSynchronizationAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (lifetimeCancellation.IsCancellationRequested)
            {
                // Playnite is shutting down; the deferred startup is intentionally cancelled.
            }
        }

        private void ConfigureLargeLibraryStartupGate()
        {
            var gameCount = GetPlayniteGameCount("startup gate");
            ObserveGameCount(gameCount);
            if (gameCount == 0 || observedGameCount >= LargeLibraryThreshold)
            {
                if (largeLibraryStartupSyncNotBeforeUtc == DateTime.MinValue
                    || largeLibraryStartupSyncNotBeforeUtc <= DateTime.UtcNow)
                    largeLibraryStartupSyncNotBeforeUtc = DateTime.UtcNow.AddSeconds(25);
            }
            else
            {
                largeLibraryStartupSyncNotBeforeUtc = DateTime.MinValue;
            }
        }

        private static string CreateLibraryFingerprint(IEnumerable<GameDescriptorDto> games)
        {
            var builder = new StringBuilder();
            foreach (var game in games.OrderBy(x => x.PlayniteId, StringComparer.OrdinalIgnoreCase))
            {
                builder.Append(game.PlayniteId).Append('\u001f')
                    .Append(game.Name).Append('\u001f')
                    .Append((int)game.Platform).Append('\u001f')
                    .Append(game.PlatformGameId).Append('\u001f')
                    .Append(game.InstallDirectory).Append('\u001f')
                    .Append(game.IsInstalled ? '1' : '0').Append('\n');
            }
            using (var sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()))).Replace("-", string.Empty);
            }
        }

        private void FireAndForget(Func<Task> operation)
        {
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (lifetimeCancellation.IsCancellationRequested) return;
            try
            {
                Observe(operation());
            }
            catch (Exception ex)
            {
                ReportBackgroundFailure(ex);
            }
        }

        private void Observe(Task operation)
        {
            _ = operation.ContinueWith(
                task => ReportBackgroundFailure(task.Exception?.GetBaseException() ?? new InvalidOperationException("未知后台任务错误。")),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }

        private void ReportBackgroundFailure(Exception exception)
        {
            if (exception is OperationCanceledException)
            {
                logger.Debug(exception, "GameSaveCenter background operation was cancelled.");
                return;
            }
            logger.Error(exception, "GameSaveCenter background operation failed.");
            try
            {
                ShowError(exception.Message);
            }
            catch (Exception reportingException)
            {
                // A broken notification surface must never turn a background operation failure
                // into an unhandled exception on Playnite's Dispatcher or a timer callback.
                logger.Error(reportingException, "GameSaveCenter failed to present a background operation error.");
            }
        }
    }
}
