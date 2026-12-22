using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin : GenericPlugin
{
    private static readonly Guid PluginId = Guid.Parse("9466c3cb-4c5d-4909-8334-21c608eeb309");
    private const string ManifestFileName = "synthetic-library-manifest.json";

    public HostAuditSeederPlugin(IPlayniteAPI api) : base(api)
    {
        Properties = new GenericPluginProperties { HasSettings = false };
    }

    public override Guid Id => PluginId;

    public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
    {
        var directory = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_DIRECTORY");
        var runId = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_RUN_ID");
        if (string.IsNullOrWhiteSpace(directory) || !Guid.TryParse(runId, out _))
        {
            return;
        }

        var countText = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_SEED_COUNT");
        var count = int.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedCount)
            ? parsedCount
            : 64;
        var manifestPath = Path.Combine(directory, ManifestFileName);

        var smoke = string.Equals(Environment.GetEnvironmentVariable("GSC_BACKUP_SMOKE_RUN"), runId, StringComparison.Ordinal);
        if (smoke)
        {
            try { AssertBackupSmokeProfile(directory, runId!, PlayniteApi.Paths.ConfigurationPath, out _); }
            catch (Exception exception)
            {
                LogManager.GetLogger().Warn("Backup smoke was not authorized to seed this profile: " + exception.Message);
                return;
            }
        }

        var settingsPhase = Environment.GetEnvironmentVariable("GSC_ROUND3_SETTINGS_PHASE");
        if (!string.IsNullOrEmpty(settingsPhase))
        {
            PlayniteApi.MainView.UIDispatcher.BeginInvoke(new Action(() => RunRound3Settings(directory, runId!, smoke, settingsPhase)));
            return;
        }

        var pathPhase = Environment.GetEnvironmentVariable("GSC_ROUND3_SAVE_PHASE");
        if (!string.IsNullOrEmpty(pathPhase))
        {
            PlayniteApi.MainView.UIDispatcher.BeginInvoke(new Action(() => RunRound3SavePaths(directory, runId!, count, smoke, pathPhase)));
            return;
        }

        try
        {
            Directory.CreateDirectory(directory);
            var catalog = SyntheticGameCatalog.Create(count);
            var historyFixture = string.Equals(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"), runId, StringComparison.Ordinal);
            var equalPhase = Environment.GetEnvironmentVariable("GSC_ROUND4_EQUAL_RESTORE_PHASE");
            var equal = !string.IsNullOrEmpty(equalPhase);
            if (historyFixture || equal)
            {
                if (catalog.Count < 2)
                    throw new InvalidOperationException("The same-name comparison requires two games.");
                catalog[1].Name = catalog[0].Name;
                if (equal)
                {
                    // Same visible title, different source identity. The pinned blank manifest
                    // cannot resolve this synthetic Steam ID back to A's native archive.
                    catalog[1].GameId = "2147483647";
                    catalog[1].Source = new MetadataNameProperty("Steam (synthetic only)");
                }
            }
            var before = PlayniteApi.Database.Games.ToList();
            var coldPhase = Environment.GetEnvironmentVariable("GSC_ROUND3_COLD_PHASE");
            var cold = !string.IsNullOrEmpty(coldPhase);
            if (cold && (!smoke || "012345".IndexOf(coldPhase!, StringComparison.Ordinal) < 0 || coldPhase!.Length != 1
                || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
                || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
                || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main"
                || (coldPhase == "0" ? before.Count != 0 : before.Count != 2 || catalog.Any(expected =>
                    before.Count(game => game.GameId == expected.GameId && game.Name == expected.Name) != 1))))
                throw new InvalidOperationException("The cold-process probe requires the exact two-game private profile and trusted PR.");
            if (equal && (!smoke || (equalPhase != "before" && equalPhase != "after") || historyFixture || cold
                || Environment.GetEnvironmentVariable("GSC_ROUND3_DUAL_RESTORE_RUN") != runId
                || Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") != "pull_request"
                || Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"
                || Environment.GetEnvironmentVariable("GITHUB_BASE_REF") != "main"
                || (equalPhase == "before" ? before.Count != 0 : before.Count != 2 || catalog.Any(expected =>
                    before.Count(game => game.GameId == expected.GameId && game.Name == expected.Name) != 1))))
                throw new InvalidOperationException("Equal-current restore requires a trusted PR and exact same-name synthetic game identities.");
            if (smoke && ((!cold && !equal && before.Count != 0) || count != 2 || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_FIXTURE"))
                || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
                || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted"
                || Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"))
                throw new InvalidOperationException("The backup smoke requires a fresh two-game library on an ephemeral runner.");
            if (historyFixture && before.Count != 0)
                throw new InvalidOperationException("The history comparison requires a new synthetic game library.");
            var artMode = PrepareHistoryArtwork(directory, historyFixture, catalog.Count >= 2 ? catalog[1] : catalog[0]);
            var knownIds = new HashSet<string>(before.Select(game => game.GameId).Where(value => !string.IsNullOrWhiteSpace(value))!, StringComparer.OrdinalIgnoreCase);
            var knownNames = new HashSet<string>(before.Select(game => game.Name).Where(value => !string.IsNullOrWhiteSpace(value))!, StringComparer.OrdinalIgnoreCase);
            var addedCount = 0;

            foreach (var metadata in catalog)
            {
                if (knownIds.Contains(metadata.GameId) || (!historyFixture && !equal && knownNames.Contains(metadata.Name)))
                {
                    continue;
                }

                PlayniteApi.Database.ImportGame(metadata);
                knownIds.Add(metadata.GameId);
                knownNames.Add(metadata.Name);
                addedCount++;
            }

            var after = PlayniteApi.Database.Games.ToList();
            var presentIds = new HashSet<string>(after.Select(game => game.GameId).Where(value => !string.IsNullOrWhiteSpace(value))!, StringComparer.OrdinalIgnoreCase);
            var presentNames = new HashSet<string>(after.Select(game => game.Name).Where(value => !string.IsNullOrWhiteSpace(value))!, StringComparer.OrdinalIgnoreCase);
            var presentCount = catalog.Count(item => presentIds.Contains(item.GameId) || (!historyFixture && presentNames.Contains(item.Name)));
            var sameNames = historyFixture || equal;
            var first = sameNames ? after.Single(game => game.GameId == catalog[0].GameId) : null;
            var second = sameNames ? after.Single(game => game.GameId == catalog[1].GameId) : null;
            if (sameNames && (first!.Id == second!.Id || first.Name != second.Name))
                throw new InvalidOperationException("The history comparison requires same-name games with distinct Playnite IDs.");
            if (equal && (second?.Source?.Name != "Steam (synthetic only)" || second.GameId != "2147483647"))
                throw new InvalidOperationException("The same-name B must have its distinct synthetic platform source.");
            if (artMode != null)
                Require(string.IsNullOrEmpty(first!.CoverImage) && string.IsNullOrEmpty(first.BackgroundImage),
                    "A1 must stay the separate same-name no-art control.");
            WriteManifest(manifestPath, new SeedManifest
            {
                Status = presentCount == catalog.Count ? "seeded" : "partial",
                RunId = runId!,
                RequestedCount = catalog.Count,
                PresentCount = presentCount,
                AddedCount = addedCount,
                GameIds = catalog.Where(item => presentIds.Contains(item.GameId) || presentNames.Contains(item.Name))
                    .Select(item => item.GameId).ToArray(),
                AssemblyIdentity = typeof(HostAuditSeederPlugin).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                HistoryGameA = first?.Id.ToString("D") ?? string.Empty,
                HistoryGameB = second?.Id.ToString("D") ?? string.Empty,
                HistoryArtMode = artMode ?? string.Empty,
                HistoryGameBCover = artMode != null ? second!.CoverImage ?? string.Empty : string.Empty,
                HistoryGameBBackground = artMode != null ? second!.BackgroundImage ?? string.Empty : string.Empty,
                HistoryGameBCoverSha256 = artMode != null ? ConfirmHistoryArtwork(second!.CoverImage, artMode != "none", "v1-game-cover.png", directory) : string.Empty,
                HistoryGameBBackgroundSha256 = artMode != null ? ConfirmHistoryArtwork(second!.BackgroundImage, artMode == "full", "v1-game-background.png", directory) : string.Empty,
                CompletedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            });
            if (smoke && presentCount == 2 && addedCount == ((cold && coldPhase != "0") || (equal && equalPhase == "after") ? 0 : 2) && after.Count == 2)
            {
                var a = after.Single(game => game.GameId == catalog[0].GameId).Id;
                var b = after.Single(game => game.GameId == catalog[1].GameId).Id;
                PlayniteApi.MainView.UIDispatcher.BeginInvoke(new Action(() => RunBackupSmoke(directory, runId!, a, b, PlayniteApi.Paths.ConfigurationPath)));
            }
        }
        catch (Exception exception)
        {
            try
            {
                Directory.CreateDirectory(directory);
                WriteManifest(manifestPath, new SeedManifest
                {
                    Status = "failed",
                    RunId = runId!,
                    RequestedCount = count,
                    ErrorType = exception.GetType().FullName ?? exception.GetType().Name,
                    AssemblyIdentity = typeof(HostAuditSeederPlugin).Assembly
                        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                    CompletedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)
                });
            }
            catch
            {
                // The runner treats a missing marker as not observed; this plugin never
                // turns an audit-only seed failure into a Playnite startup failure.
            }
        }
    }

    private static void WriteManifest(string path, SeedManifest manifest)
    {
        var json = new StringBuilder();
        json.Append('{')
            .Append("\"status\":\"").Append(Escape(manifest.Status)).Append("\",")
            .Append("\"runId\":\"").Append(Escape(manifest.RunId)).Append("\",")
            .Append("\"historyGameA\":\"").Append(Escape(manifest.HistoryGameA)).Append("\",")
            .Append("\"historyGameB\":\"").Append(Escape(manifest.HistoryGameB)).Append("\",")
            .Append("\"historyArtMode\":\"").Append(Escape(manifest.HistoryArtMode)).Append("\",")
            .Append("\"historyGameBCover\":\"").Append(Escape(manifest.HistoryGameBCover)).Append("\",")
            .Append("\"historyGameBBackground\":\"").Append(Escape(manifest.HistoryGameBBackground)).Append("\",")
            .Append("\"historyGameBCoverSha256\":\"").Append(Escape(manifest.HistoryGameBCoverSha256)).Append("\",")
            .Append("\"historyGameBBackgroundSha256\":\"").Append(Escape(manifest.HistoryGameBBackgroundSha256)).Append("\",")
            .Append("\"requestedCount\":").Append(manifest.RequestedCount).Append(',')
            .Append("\"presentCount\":").Append(manifest.PresentCount).Append(',')
            .Append("\"addedCount\":").Append(manifest.AddedCount).Append(',')
            .Append("\"assemblyIdentity\":\"").Append(Escape(manifest.AssemblyIdentity)).Append("\",")
            .Append("\"completedUtc\":\"").Append(Escape(manifest.CompletedUtc)).Append("\",")
            .Append("\"errorType\":\"").Append(Escape(manifest.ErrorType)).Append("\",")
            .Append("\"gameIds\":[")
            .Append(string.Join(",", manifest.GameIds.Select(id => "\"" + Escape(id) + "\"")))
            .Append("]}");
        File.WriteAllText(path, json.ToString(), new UTF8Encoding(false));
    }

    private static string Escape(string? value)
        => (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", "\\r").Replace("\n", "\\n");

    private sealed class SeedManifest
    {
        public string Status { get; set; } = string.Empty;
        public string RunId { get; set; } = string.Empty;
        public int RequestedCount { get; set; }
        public int PresentCount { get; set; }
        public int AddedCount { get; set; }
        public string HistoryGameA { get; set; } = string.Empty;
        public string HistoryGameB { get; set; } = string.Empty;
        public string HistoryArtMode { get; set; } = string.Empty;
        public string HistoryGameBCover { get; set; } = string.Empty;
        public string HistoryGameBBackground { get; set; } = string.Empty;
        public string HistoryGameBCoverSha256 { get; set; } = string.Empty;
        public string HistoryGameBBackgroundSha256 { get; set; } = string.Empty;
        public string[] GameIds { get; set; } = Array.Empty<string>();
        public string AssemblyIdentity { get; set; } = string.Empty;
        public string CompletedUtc { get; set; } = string.Empty;
        public string ErrorType { get; set; } = string.Empty;
    }
}
