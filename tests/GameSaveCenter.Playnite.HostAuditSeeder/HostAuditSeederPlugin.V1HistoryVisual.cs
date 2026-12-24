using System;
using System.Collections.Generic;
using System.IO;
using Playnite.SDK.Models;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

public sealed partial class HostAuditSeederPlugin
{
    private string? PrepareHistoryArtwork(string directory, bool historyFixture, GameMetadata game)
    {
        var mode = Environment.GetEnvironmentVariable("GSC_UI_AUDIT_HISTORY_VISUAL_ART");
        if (string.IsNullOrEmpty(mode))
            return null;

        var workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? "";
        var profile = Path.GetFullPath(PlayniteApi.Paths.ConfigurationPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        Require(historyFixture && (mode is "none" or "cover-only" or "full")
            && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
            && Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
            && Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") == "Nikilua/GameSaveCenter"
            && Environment.GetEnvironmentVariable("GITHUB_HEAD_REF") == "dot/ui-blueprint-20261215"
            && Path.IsPathRooted(workspace) && IsChild(profile, Path.Combine(workspace, ".tmp"))
            && Eq(directory, Path.Combine(profile, "audit-fixtures")), "Unexpected hosted history artwork profile.");

        RejectReparse(directory);
        var markerPath = Path.Combine(profile, ".gsc-playnite-audit-profile.json");
        RejectReparse(markerPath);
        using var stream = File.OpenRead(markerPath);
        var marker = (Dictionary<string, object>)Json().ReadObject(stream);
        Require(Convert.ToInt32(marker["SchemaVersion"]) == 2 && Equals(marker["CreatedBy"], "blueprint-host-ci")
            && Eq((string)marker["ProfilePath"], profile) && Eq((string)marker["RepositoryRoot"], workspace)
            && Guid.TryParse((string)marker["ProfileId"], out _), "Wrong history artwork isolation marker.");

        if (mode != "none")
            game.CoverImage = Read("v1-game-cover.png");
        if (mode == "full")
            game.BackgroundImage = Read("v1-game-background.png");
        return mode;

        MetadataFile Read(string file)
        {
            var path = Path.Combine(directory, file);
            RejectReparse(path);
            Require(new FileInfo(path).Length is > 8 and < 1024 * 1024, "Unexpected history artwork fixture size.");
            return new MetadataFile(file, File.ReadAllBytes(path));
        }
    }

    private string ConfirmHistoryArtwork(string? reference, bool expected, string fixture, string directory)
    {
        Require(expected == !string.IsNullOrWhiteSpace(reference), "Unexpected Playnite SDK artwork reference.");
        if (!expected)
            return string.Empty;
        var path = PlayniteApi.Database.GetFullFilePath(reference!);
        var profile = Path.GetFullPath(PlayniteApi.Paths.ConfigurationPath);
        Require(!Path.IsPathRooted(reference!) && IsChild(path, Path.Combine(profile, "library", "files")),
            "The SDK artwork was not imported into the isolated library files.");
        RejectReparse(path);
        var expectedPath = Path.Combine(directory, fixture);
        RejectReparse(expectedPath);
        var digest = Digest(path);
        Require(Eq(digest, Digest(expectedPath)), "Playnite SDK artwork bytes did not match the fixture.");
        return digest;
    }
}
