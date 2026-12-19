using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameSaveCenter.Worker.Tests;

public sealed class IsolatedSavePathScopeTests
{
    [Fact]
    public async Task HostedScopeRejectsOtherLocationsAndNeverFallsBackWhenUnavailable()
    {
        var temporary = Directory.CreateTempSubdirectory("gsc-scoped-scan-").FullName;
        try
        {
            // Path.GetTempPath can itself be behind a symlink (e.g. /var on macOS).
            var parent = new DirectoryInfo(temporary).Parent;
            while (parent != null && (parent.Attributes & FileAttributes.ReparsePoint) == 0) parent = parent.Parent;
            if (parent != null)
                temporary = Path.GetFullPath(Path.Combine(parent.ResolveLinkTarget(true)!.FullName,
                    Path.GetRelativePath(parent.FullName, temporary)));
            var owned = Directory.CreateDirectory(Path.Combine(temporary, "owned")).FullName;
            var outside = Directory.CreateDirectory(Path.Combine(temporary, "outside")).FullName;
            foreach (var folder in new[] { owned, outside })
                for (var i = 0; i < 10; i++)
                    await File.WriteAllTextAsync(Path.Combine(folder, $"{i}.sav"), folder == owned ? "owned" : "not owned");

            if (!OperatingSystem.IsWindows()) // Windows agents need not allow creating symlinks.
            {
                Directory.CreateSymbolicLink(Path.Combine(owned, "linked-directory"), outside);
                var linkedFiles = Directory.CreateDirectory(Path.Combine(owned, "linked-files")).FullName;
                for (var i = 0; i < 10; i++)
                    File.CreateSymbolicLink(Path.Combine(linkedFiles, $"{i}.sav"), Path.Combine(outside, $"{i}.sav"));
            }
            const string Target = "synthetic-owned";
            const string Other = "synthetic-other";
            var options = new WorkerOptions
            {
                DataDirectory = Path.Combine(temporary, "data"),
                LudusaviBackupDirectory = Path.Combine(temporary, "saves"),
                MediaArchiveDirectory = Path.Combine(temporary, "media"),
                IsolatedSavePathScanRoot = owned,
            };
            var store = new SqliteStateStore(options, NullLogger<SqliteStateStore>.Instance);
            var token = CancellationToken.None;
            await store.InitializeAsync(token);
            await store.UpsertGamesAsync(new[]
            {
                new GameDescriptorDto { PlayniteId = Target, Name = "Synthetic", InstallDirectory = owned },
                new GameDescriptorDto { PlayniteId = Other, Name = "Synthetic", InstallDirectory = outside },
            }, token);
            var catalog = new GameCatalogService(store,
                new LudusaviClient(options, new ExternalProcessRunner(NullLogger<ExternalProcessRunner>.Instance), NullLogger<LudusaviClient>.Instance),
                NullLogger<GameCatalogService>.Instance);
            var detector = new SavePathDetectionService(options, catalog, store, NullLogger<SavePathDetectionService>.Instance);
            DetectionRequestDto Request(string id) => new() { PlayniteId = id, AdditionalRoots = new() { outside } };

            var found = await detector.ScanAsync(Request(Target), token);
            Assert.Equal((1, 1, 1), (found.HitCount, found.NewCount, found.PendingCount));
            Assert.Equal(owned, Assert.Single(found.Candidates).Path);
            Assert.Equal(0, (await detector.ScanAsync(Request(Other), token)).HitCount);
            Assert.Empty(await store.GetSaveCandidatesAsync(Other, token));

            Directory.Move(owned, Path.Combine(temporary, "moved"));
            Assert.Equal(0, (await detector.ScanAsync(Request(Target), token)).HitCount);
            Assert.Equal(owned, Assert.Single(await store.GetSaveCandidatesAsync(Target, token)).Path);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(temporary, recursive: true);
        }
    }
}
