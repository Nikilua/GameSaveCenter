using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    // Called only inside the verified embedded hosted history fixture. Keep this
    // allowlist to navigation and view loading; never invoke business buttons,
    // start a tool, or visit the online catalog from the screenshot route.
    private static async Task CaptureHostedP2WorkspaceSamplesAsync(
        DashboardView dashboard, Window window, string outputRoot, string theme, Guid fixtureGame)
    {
        var dir = Path.Combine(outputRoot, "workspaces-p2-embedded");
        Directory.CreateDirectory(dir);
        var workspace = dashboard.ViewModelForAudit.CurrentWorkspace;
        var evidence = new List<object>();
        var elapsed = Stopwatch.StartNew();
        var progressPath = Path.Combine(dir, "workspace-progress.jsonl");
        var journalFailed = false;
        var journalEntries = 0;
        void Record(string route, int width, int height, string phase, FrameworkElement? view = null, object? mediaViewport = null)
        {
            // The one-shot synthetic run receives small, bounded progress breadcrumbs.
            if (journalFailed || journalEntries++ >= 1024) return;
            try
            {
                File.AppendAllText(progressPath, JsonConvert.SerializeObject(new
                {
                    Route = route, RequestedWidth = width, RequestedHeight = height, Phase = phase,
                    ObservedUtc = DateTime.UtcNow, ElapsedMs = elapsed.ElapsedMilliseconds, Theme = theme,
                    Workspace = dashboard.ViewModelForAudit.CurrentWorkspace.ToString(), FixtureGameSelected = HasFixtureGame(),
                    ActualWidth = dashboard.ActualWidth, ActualHeight = dashboard.ActualHeight,
                    ViewLoaded = view?.IsLoaded, ViewVisible = view?.IsVisible, MediaViewport = mediaViewport
                }) + Environment.NewLine);
            }
            catch (Exception exception)
            {
                journalFailed = true;
                Logger.Warn("Optional hosted workspace progress journal unavailable: " + exception.GetType().Name);
            }
        }
        try
        {
            if (!HasFixtureGame())
            {
                evidence.Add(new { Status = "synthetic-game-unverified" });
                return;
            }

            var routes = new (string Key, WorkspaceKind Workspace, Type View, (string Control, string Header)[] Tabs)[]
            {
                ("home", WorkspaceKind.Overview, typeof(OverviewView), Array.Empty<(string, string)>()),
                ("paths", WorkspaceKind.Saves, typeof(SaveCenterView), new[] { ("SaveWorkspaceTabs", "路径与校验") }),
                ("trainer", WorkspaceKind.Trainers, typeof(TrainerCenterView), new[] { ("TrainerWorkspaceTabs", "已绑定工具") }),
                ("media", WorkspaceKind.Media, typeof(MediaCenterView), new[] { ("MediaTabControl", "当前游戏媒体") }),
                ("inbox", WorkspaceKind.Media, typeof(MediaCenterView), new[] { ("MediaTabControl", "待归类") }),
                ("tasks", WorkspaceKind.Tasks, typeof(TaskCenterView), Array.Empty<(string, string)>()),
                ("maintenance-findings", WorkspaceKind.Maintenance, typeof(MaintenanceView),
                    new[] { ("MaintenanceTabControl", "诊断"), ("MaintenanceDiagnosticsSubTabs", "问题列表") }),
                ("maintenance-overview", WorkspaceKind.Maintenance, typeof(MaintenanceView),
                    new[] { ("MaintenanceTabControl", "诊断"), ("MaintenanceDiagnosticsSubTabs", "诊断概览") }),
                ("maintenance-process", WorkspaceKind.Maintenance, typeof(MaintenanceView), new[] { ("MaintenanceTabControl", "进程映射") }),
                ("maintenance-cloud-queue", WorkspaceKind.Maintenance, typeof(MaintenanceView), new[] { ("MaintenanceTabControl", "云端队列") }),
                // V3 baseline only: capture the real existing policy tab, without changing its settings.
                ("backup-policy", WorkspaceKind.Saves, typeof(SaveCenterView), new[] { ("SaveWorkspaceTabs", "备份策略") })
            };

            var mediaFixture = await ReadOptionalHostedMediaFixtureAsync(fixtureGame);
            // The caller already proved this is the hosted in-process Playnite fixture.
            var sizes = Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") == "after-wide"
                ? new[] { (Width: 1600, Height: 900), (Width: 1280, Height: 800) }
                : new[] { (Width: 980, Height: 640), (Width: 620, Height: 500) };
            foreach (var size in sizes)
            {
                window.WindowState = WindowState.Normal;
                window.SizeToContent = SizeToContent.Manual;
                for (var pass = 0; pass < 3; pass++)
                {
                    window.Width = Math.Max(window.MinWidth, window.ActualWidth + size.Width - dashboard.ActualWidth);
                    window.Height = Math.Max(window.MinHeight, window.ActualHeight + size.Height - dashboard.ActualHeight);
                    await WaitForRenderAsync(dashboard.Dispatcher);
                    if (Math.Abs(dashboard.ActualWidth - size.Width) <= 2 && Math.Abs(dashboard.ActualHeight - size.Height) <= 2)
                        break;
                }

                foreach (var route in routes)
                {
                    void Stage(string phase, FrameworkElement? element = null) => Record(route.Key, size.Width, size.Height, phase, element);
                    Stage("navigate");
                    dashboard.ApplyWorkspaceForAudit(route.Workspace);
                    var view = await WaitForP2ViewAsync(dashboard, route.View, route.Workspace);
                    Stage("workspace-observed", view);
                    var selections = new List<(TabControl Control, TabItem Expected, object Previous)>();
                    var settled = view != null;
                    string? image = null, hash = null;
                    bool MatchedSize() => Math.Abs(dashboard.ActualWidth - size.Width) <= 2 && Math.Abs(dashboard.ActualHeight - size.Height) <= 2;
                    bool MatchedRoute() => HasFixtureGame() && view?.IsLoaded == true && view.IsVisible
                        && dashboard.ViewModelForAudit.CurrentWorkspace == route.Workspace
                        && selections.All(item => item.Control.IsVisible && item.Expected.IsSelected
                            && ReferenceEquals(item.Control.SelectedItem, item.Expected));
                    void SaveVerifiedViewport()
                    {
                        Stage("save-original-viewport", view);
                        image = route.Key + "-" + size.Width + "x" + size.Height + "-requested.png";
                        var path = Path.Combine(dir, image);
                        UiDiagnosticsExporters.SavePng(dashboard, path, GetRenderScale(dashboard));
                        using var sha = SHA256.Create();
                        using var file = File.OpenRead(path);
                        hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty);
                        Stage("viewport-saved", view);
                    }
                    try
                    {
                        if (view != null)
                        {
                            foreach (var tab in route.Tabs)
                            {
                                var target = view.FindName(tab.Control) as TabControl;
                                if (target?.IsVisible != true)
                                    target = FindVisualChildren<TabControl>(view).FirstOrDefault(t => t.Name == tab.Control && t.IsVisible);
                                var item = target?.Items.OfType<TabItem>().FirstOrDefault(t =>
                                    t.Visibility == Visibility.Visible && ResolveTabHeaderName(t, target.Items.IndexOf(t)) == tab.Header);
                                if (target == null || item == null)
                                {
                                    settled = false;
                                    break;
                                }
                                selections.Add((target, item, target.SelectedItem));
                                target.SetCurrentValue(Selector.SelectedItemProperty, item);
                                await WaitForRenderAsync(dashboard.Dispatcher);
                            }
                        }
                        settled = settled && HasFixtureGame() && view?.IsVisible == true && view.IsLoaded
                            && dashboard.ViewModelForAudit.CurrentWorkspace == route.Workspace
                            && selections.All(item => item.Control.IsVisible && item.Expected.IsSelected
                                && ReferenceEquals(item.Control.SelectedItem, item.Expected)
                                && (item.Expected.Content is not FrameworkElement content || (content.IsLoaded && content.IsVisible)));
                        Stage(settled ? "route-selected" : "route-not-verified", view);
                        var mediaEvidence = settled && mediaFixture != null && (route.Key == "media" || route.Key == "inbox")
                            ? await ObserveHostedMediaRowsAsync(dashboard, view!, route.Key, fixtureGame, mediaFixture,
                                phase => Stage(phase, view), (phase, viewport) => Record(route.Key, size.Width, size.Height, phase, view, viewport), () =>
                                {
                                    if (!MatchedSize() || !MatchedRoute()) return false;
                                    SaveVerifiedViewport();
                                    return true;
                                })
                            : null;
                        if (mediaEvidence != null)
                            settled = HasFixtureGame() && view?.IsVisible == true
                                && dashboard.ViewModelForAudit.CurrentWorkspace == route.Workspace
                                && selections.All(item => item.Control.IsVisible && item.Expected.IsSelected
                                    && ReferenceEquals(item.Control.SelectedItem, item.Expected));
                        if (settled && image == null) SaveVerifiedViewport();

                        var dpi = VisualTreeHelper.GetDpi(dashboard);
                        var sizeMatched = MatchedSize();
                        // Independent from first-screen pixels and unrelated routes.
                        // Preserve the original PNG before any safe focus attempt.
                        object? homeFocus = null;
                        if (settled && sizeMatched && route.Key == "home" && view is OverviewView home)
                        {
                            Stage("home-focus-start", view);
                            try { homeFocus = await ObserveHostedHomeFocusAsync(dashboard, home, window, fixtureGame); }
                            catch (Exception exception)
                            {
                                homeFocus = new { Status = "probe-failed", Diagnostic = exception.GetType().Name };
                            }
                            Stage("home-focus-complete", view);
                        }
                        evidence.Add(new
                        {
                            Route = route.Key, Workspace = route.Workspace.ToString(), theme,
                            Requested = new { size.Width, size.Height },
                            Actual = new { dashboard.ActualWidth, dashboard.ActualHeight },
                            WindowActual = new { window.ActualWidth, window.ActualHeight },
                            PrimaryWorkArea = new { SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height },
                            DpiScale = new { dpi.DpiScaleX, dpi.DpiScaleY },
                            Selection = selections.Select(item => new
                            {
                                item.Control.Name, item.Control.SelectedIndex,
                                Header = (item.Control.SelectedItem as TabItem)?.Header?.ToString(),
                                Matched = item.Control.IsVisible && item.Expected.IsSelected && ReferenceEquals(item.Control.SelectedItem, item.Expected)
                            }).ToArray(),
                            MediaFixture = mediaEvidence, HomeFocus = homeFocus,
                            ViewType = view?.GetType().Name, SourceKind = "EmbeddedPlaynite-HostedSyntheticWorkspace",
                            VisibleGridCounts = view == null ? Array.Empty<object>() : FindVisualChildren<DataGrid>(view)
                                .Where(grid => grid.IsLoaded && grid.IsVisible)
                                .Select(grid => (object)new { grid.Name, Items = grid.Items.Count, Selected = grid.SelectedItems.Count }).ToArray(),
                            Status = !settled ? "route-or-tab-unverified" : sizeMatched ? "captured-exact-content-size" : "actual-size-differs",
                            FixtureGameSelected = HasFixtureGame(), Image = image, PngSha256 = hash,
                            Commit = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT")
                        });
                        // Separate behavioral evidence, not a condition for ordinary workspace screenshots.
                        if (settled && sizeMatched && size.Width == 980 && route.Key == "tasks"
                            && mediaFixture != null
                            && Environment.GetEnvironmentVariable("GSC_BLUEPRINT_STAGE") == "after")
                            await CaptureRound3TaskFiltersAsync(dashboard, view!, outputRoot,
                                (string?)mediaFixture["ImportTaskId"] ?? string.Empty);
                        Stage("route-complete", view);
                    }
                    finally
                    {
                        for (var i = selections.Count - 1; i >= 0; i--)
                            selections[i].Control.SetCurrentValue(Selector.SelectedItemProperty, selections[i].Previous);
                    }
                }
            }
            // Mutating synthetic inbox scenarios must run after all ordinary before-state
            // captures, and only on the guarded hosted fixture.
            if (mediaFixture != null && HasFixtureGame())
            {
                await CaptureRound3MediaInboxActionsAsync(dashboard, outputRoot, fixtureGame, mediaFixture);
                // Independent optional evidence, after the original empty Trainer and all P2/R6 captures.
                await CaptureHostedV6TrainerSampleAsync(dashboard, window, outputRoot, theme, fixtureGame, mediaFixture, sizes);
                await CaptureHostedV7RetentionPreviewAsync(dashboard, window, outputRoot, theme, fixtureGame, mediaFixture);
            }
        }
        catch (Exception exception)
        {
            Logger.Warn("Hosted P2 workspace capture was incomplete: " + exception);
            evidence.Add(new { Status = "host-workspace-capture-failed", Diagnostic = exception.GetType().Name });
        }
        finally
        {
            dashboard.ApplyWorkspaceForAudit(workspace);
            UiDiagnosticsExporters.WriteJson(evidence, Path.Combine(dir, "workspace-captures.json"));
        }

        bool HasFixtureGame() => Guid.TryParse(dashboard.ViewModelForAudit.SelectedGame?.PlayniteId, out var selected) && selected == fixtureGame;
    }

    private static async Task<UserControl?> WaitForP2ViewAsync(DashboardView dashboard, Type viewType, WorkspaceKind workspace)
    {
        for (var pass = 0; pass < 8; pass++)
        {
            await WaitForRenderAsync(dashboard.Dispatcher);
            if (dashboard.ViewModelForAudit.CurrentWorkspace != workspace)
                continue;
            var view = FindVisualChildren<UserControl>(dashboard)
                .FirstOrDefault(candidate => candidate.GetType() == viewType && candidate.IsLoaded && candidate.IsVisible);
            if (view != null)
                return view;
        }
        return null;
    }
}
