using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Newtonsoft.Json.Linq;

namespace GameSaveCenter.Playnite.Diagnostics;

internal static partial class RealHostUiAuditService
{
    private static async Task CaptureHostedHistoryFixturesAsync(DashboardView dashboard, string outputRoot, string theme)
    {
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"), out var requested)
            || !Guid.TryParse(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID"), out var seederRun)
            || requested != seederRun
            || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted")
            return;

        var directory = Path.Combine(outputRoot, "history-fixture-embedded");
        Directory.CreateDirectory(directory);
        var results = new List<object>();
        try
        {
            var window = Window.GetWindow(dashboard);
            using var process = Process.GetCurrentProcess();
            if (window == null || !IsGenuinelyEmbeddedDashboard(dashboard)
                || !ReferenceEquals(window, Application.Current?.MainWindow)
                || !string.Equals(process.ProcessName, "Playnite.DesktopApp", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The selected window is not the embedded in-process Playnite desktop.");

            var games = await ReadHostedHistoryFixturesAsync(requested);
            if (!Guid.TryParse((string?)games["A1"], out var a) || !Guid.TryParse((string?)games["B7"], out var b) || a == Guid.Empty || b == Guid.Empty || a == b)
                throw new InvalidOperationException("The fixture manifest does not declare two distinct game IDs.");
            var model = dashboard.ViewModelForAudit;
            var oldGame = model.SelectedGame;
            var oldTab = model.SaveTabIndex;
            var oldState = window.WindowState;
            var oldSizeToContent = window.SizeToContent;
            var oldWidth = window.Width;
            var oldHeight = window.Height;
            try
            {
                dashboard.ApplyWorkspaceForAudit(WorkspaceKind.Saves);
                model.SaveTabIndex = 0;
                foreach (var target in new[] { (Label: "A1", Id: a, Count: 1), (Label: "B7", Id: b, Count: 7) })
                {
                    if (!await SelectHostedHistoryFixtureAsync(dashboard, target.Id, target.Count))
                    {
                        results.Add(new { target.Label, target.Id, target.Count, Status = "history-count-or-selection-not-verified" });
                        continue;
                    }

                    foreach (var size in new[] { (1600d, 900d), (1280d, 800d), (980d, 640d), (620d, 500d) })
                    {
                        window.WindowState = WindowState.Normal;
                        window.SizeToContent = SizeToContent.Manual;
                        await WaitForRenderAsync(dashboard.Dispatcher);
                        for (var pass = 0; pass < 3; pass++)
                        {
                            window.Width = Math.Max(window.MinWidth, window.ActualWidth + size.Item1 - dashboard.ActualWidth);
                            window.Height = Math.Max(window.MinHeight, window.ActualHeight + size.Item2 - dashboard.ActualHeight);
                            await WaitForRenderAsync(dashboard.Dispatcher);
                            dashboard.UpdateLayout();
                            if (Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2)
                                break;
                        }

                        var dimensionMatch = Math.Abs(dashboard.ActualWidth - size.Item1) <= 2 && Math.Abs(dashboard.ActualHeight - size.Item2) <= 2;
                        if (!HostedHistoryMatches(dashboard, target.Id, target.Count))
                        {
                            results.Add(new { target.Label, target.Id, target.Count, Width = size.Item1, Height = size.Item2, Status = "invalidated-after-resize" });
                            continue;
                        }
                        var png = Path.Combine(directory, $"{target.Label}-{size.Item1:0}x{size.Item2:0}-requested.png");
                        var scale = GetRenderScale(dashboard);
                        UiDiagnosticsExporters.SavePng(dashboard, png, scale);
                        HistoryFirstScreenProbe.Write(dashboard, Path.ChangeExtension(png, ".history.json"),
                            "EmbeddedPlaynite-HostedSyntheticHistory", scale, target.Label,
                            Environment.GetEnvironmentVariable("GSC_UI_AUDIT_COMMIT"));
                        results.Add(new { target.Label, target.Id, target.Count, Width = size.Item1, Height = size.Item2,
                            ActualWidth = dashboard.ActualWidth, ActualHeight = dashboard.ActualHeight, theme,
                            Image = Path.GetFileName(png), Status = dimensionMatch ? "measured-exact-content-size" : "actual-size-differs" });
                    }
                }
            }
            finally
            {
                window.Width = oldWidth;
                window.Height = oldHeight;
                window.SizeToContent = oldSizeToContent;
                window.WindowState = oldState;
                model.SelectedGame = oldGame!;
                model.SaveTabIndex = oldTab;
            }
        }
        catch (Exception exception)
        {
            Logger.Warn("Hosted history fixture capture was incomplete: " + exception);
            results.Add(new { Status = "fixture-or-host-unverified", Diagnostic = exception.GetType().Name });
        }
        finally
        {
            UiDiagnosticsExporters.WriteJson(results, Path.Combine(directory, "fixture-captures.json"));
        }
    }

    private static async Task<JObject> ReadHostedHistoryFixturesAsync(Guid run)
    {
        var seedDirectory = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
        if (string.IsNullOrWhiteSpace(seedDirectory))
            throw new InvalidOperationException("The fixture must come from an isolated seeder run.");

        var manifest = Path.Combine(seedDirectory, "history-fixture.json");
        var deadline = DateTime.UtcNow.AddSeconds(65);
        do
        {
            if (File.Exists(manifest))
            {
                var document = JObject.Parse(File.ReadAllText(manifest));
                if (!Guid.TryParse((string?)document["runId"], out var actual) || actual != run
                    || !string.Equals((string?)document["status"], "seeded", StringComparison.Ordinal))
                    throw new InvalidOperationException("The fixture manifest run was not verified.");
                return document["games"] as JObject ?? throw new InvalidOperationException("The fixture manifest has no games.");
            }
            await Task.Delay(150);
        } while (DateTime.UtcNow < deadline);
        throw new TimeoutException("The isolated Worker fixture manifest was not produced.");
    }

    private static async Task<bool> SelectHostedHistoryFixtureAsync(DashboardView dashboard, Guid id, int expected)
    {
        var model = dashboard.ViewModelForAudit;
        var selected = false;
        var refreshed = false;
        var deadline = DateTime.UtcNow.AddSeconds(20);
        do
        {
            var item = model.GamePicker.Items.FirstOrDefault(candidate =>
                Guid.TryParse(candidate.Game.PlayniteId, out var guid) && guid == id);
            if (!selected && item != null)
            {
                model.SaveTabIndex = 0;
                model.SelectedGame = item.Game;
                selected = true;
            }
            await WaitForRenderAsync(dashboard.Dispatcher);
            if (selected && HostedHistoryMatches(dashboard, id, expected))
                return true;
            if (selected && !refreshed && model.BackupHistoryTotalCount != expected
                && model.LoadDetailsCommand.CanExecute(null))
            {
                model.LoadDetailsCommand.Execute(null);
                refreshed = true;
            }
            await Task.Delay(125);
        } while (DateTime.UtcNow < deadline);
        return false;
    }

    private static bool HostedHistoryMatches(DashboardView dashboard, Guid id, int expected)
    {
        var vm = dashboard.ViewModelForAudit;
        if (!Guid.TryParse(vm.SelectedGame?.PlayniteId, out var selected) || selected != id
            || vm.IsBusy || vm.BackupHistoryHasActiveFilters || vm.BackupHistoryTotalCount != expected)
            return false;
        var saves = FindVisualChildren<SaveCenterView>(dashboard).FirstOrDefault(view => view.IsVisible);
        return saves?.FindName("SaveHistoryGrid") is DataGrid grid && grid.Items.Count == expected
            && grid.Items.OfType<BackupVersionDto>().Count(row => Guid.TryParse(row.PlayniteId, out var rowId) && rowId == id) == expected
            && (grid.SelectedItem == null ||
                (grid.SelectedItem is BackupVersionDto selectedRow && Guid.TryParse(selectedRow.PlayniteId, out var selectedRowId) && selectedRowId == id));
    }
}
