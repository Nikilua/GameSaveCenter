using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Ipc;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace GameSaveCenter.Worker.Tests;

public sealed partial class ManagedSaveRuleTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("gsc-managed-").FullName;
    private readonly WorkerOptions options;
    private readonly string profile;
    private readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    private readonly CancellationToken token = CancellationToken.None;
    private IHost host = null!;
    private SqliteStateStore store = null!;
    private NamedPipeServerService server = null!;
    private const string Id = "game-one";

    private readonly ITestOutputHelper output;

    public ManagedSaveRuleTests(ITestOutputHelper output)
    {
        this.output = output;
        profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        options = new()
        {
            DataDirectory = Path.Combine(root, "data"), MediaArchiveDirectory = Path.Combine(root, "media"),
            LudusaviBackupDirectory = Path.Combine(root, "archive"), EnableCloudUpload = false,
            Compression = "deflate", DifferentialBackupLimit = 0, FullBackupLimit = 10,
            EnableMediaSync = false, EnableSessionSavePathDetection = false, EnableProcessDetection = false
        };
        File.WriteAllText(Path.Combine(profile, "config.yaml"), "{\"release\":{\"check\":false}}");
        File.WriteAllText(Path.Combine(profile, "manifest.yaml"), "{}");
    }

    private async Task StartAsync(bool real = false)
    {
        server?.Dispose();
        host?.Dispose();
        options.LudusaviExecutable = real ? Environment.GetEnvironmentVariable("GSC_RULE_TEST_LUDUSAVI")! : "";
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        Program.ConfigureServices(builder, options);
        builder.Services.AddSingleton(provider => new LudusaviClient(options,
            provider.GetRequiredService<ExternalProcessRunner>(), NullLogger<LudusaviClient>.Instance) { ProfileDirectory = profile });
        // Discovery in this fixture must never enumerate a developer's real user profile.
        builder.Services.AddSingleton(provider => new SavePathDetectionService(options,
            provider.GetRequiredService<GameCatalogService>(), provider.GetRequiredService<SqliteStateStore>(),
            NullLogger<SavePathDetectionService>.Instance) { IncludeProfileRoots = false });
        host = builder.Build();
        store = host.Services.GetRequiredService<SqliteStateStore>();
        await store.InitializeAsync(token);
        server = ActivatorUtilities.CreateInstance<NamedPipeServerService>(host.Services);
        if (await store.GetGameAsync(Id, token) == null)
            await store.UpsertGamesAsync(new[] { new GameDescriptorDto { PlayniteId = Id, Name = "Synthetic" } }, token);
    }

    private string Save(string folder, string name, string text)
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(root, folder)).FullName, name);
        File.WriteAllText(path, text);
        return path;
    }

    private async Task<T> Call<T>(string type, object payload)
    {
        var result = await server.DispatchClientRequestAsync(new IpcEnvelope { Type = type, RequestId = Guid.NewGuid().ToString("N"),
            PayloadJson = JsonSerializer.Serialize(payload, json) }, token);
        Assert.True(result.Success, result.ErrorMessage);
        return JsonSerializer.Deserialize<T>(result.PayloadJson, json)!;
    }

    private Task<ManagedSaveRuleResultDto> Rules(string action, string path = "", bool recursive = false, string confirmation = "")
        => Call<ManagedSaveRuleResultDto>(action is "List" or "Preview" ? MessageTypes.InspectSaveRules : MessageTypes.ChangeSaveRule,
            new ManagedSaveRuleRequestDto { PlayniteId = Id, Path = path, Recursive = recursive, Action = action, Confirmation = confirmation });

    private async Task Enable(string file, bool recursive = false)
    {
        var path = Path.GetDirectoryName(file)!;
        var check = await Rules("Preview", path, recursive);
        Assert.True(check.Success, check.Summary);
        var enabled = await Rules("Enable", path, recursive, check.Confirmation);
        Assert.True(enabled.Success, enabled.Summary);
    }

    private Task<BackupPreviewDto> Preview() => Call<BackupPreviewDto>(MessageTypes.PreviewBackup,
        new BackupRequestDto { PlayniteIds = { Id }, Force = true });

    private async Task Backup()
    {
        var task = Assert.Single(await Call<List<TaskStatusDto>>(MessageTypes.BackupGame,
            new BackupRequestDto { PlayniteIds = { Id }, Force = true, Reason = "Manual" }));
        Assert.True(task.State == TaskState.Succeeded, task.ErrorCode + task.ErrorMessage);
    }

    [Fact]
    public async Task LegacyAcceptedAndDraftAreHintsOnlyAndInvalidScopesCannotBeEnabled()
    {
        await StartAsync();
        var folder = Path.GetDirectoryName(Save("first", "a", "1"))!;
        var second = Path.GetDirectoryName(Save("second", "b", "2"))!;
        await store.AddSaveCandidateAsync(Id, folder, 1, "[]", token);
        await store.SetSaveCandidateStatusAsync(Id, folder, "Accepted", token);
        Save(Path.Combine("data", "CustomRuleDrafts"), "title-" + Id + ".json", JsonSerializer.Serialize(new
            { playniteId = Id, path = second, includeSubdirectories = true }));
        var list = await Rules("List");
        Assert.Equal(2, list.Rules.Count);
        Assert.All(list.Rules, x => Assert.Equal("Draft", x.State));
        Assert.False((await Rules("Enable", second)).Success);
        foreach (var path in new[] { Path.GetPathRoot(root)!, root, options.LudusaviBackupDirectory, "relative", folder + "*" })
            Assert.False((await Rules("Preview", path)).Success);
        Assert.Null(await store.GetManagedRulesAsync(Id, token));
        Assert.Empty(await store.GetBackupVersionsAsync(Id, token));
    }

    [Fact]
    public async Task CommitRollsBackOnStaleOrRejectedCandidate()
    {
        await StartAsync();
        var folder = Path.GetDirectoryName(Save("test", "f", "test"))!;
        var set = new ManagedRuleSet(Id, "GSC", true, 0, new());
        var change = new ManagedSaveRuleRequestDto { Action = "Enable", Path = folder };
        await store.AddSaveCandidateAsync(Id, folder, 1, "[]", token);
        await store.SetSaveCandidateStatusAsync(Id, folder, "Rejected", token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitManagedRuleAsync(set, change, token));
        Assert.Null(await store.GetManagedRulesAsync(Id, token));
        await store.SetSaveCandidateStatusAsync(Id, folder, "Pending", token);
        await store.CommitManagedRuleAsync(set, change, token);
        var latest = await store.GetManagedRulesAsync(Id, token);
        await store.CommitManagedRuleAsync(latest!, change, token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitManagedRuleAsync(latest!, change, token));
        Assert.Single((await store.GetManagedRulesAsync(Id, token))!.Rules);
    }

    [Fact]
    public void ManagedMissingFilesNeverBypassProtectedRootsOrAncestorChecks()
    {
        var scope = new ManagedRuleScope(options);
        scope.IncludeCurrentRestoreTarget(Path.Combine(root, "safe", "missing", "slot.sav"));
        Assert.Empty(scope.Files);
        Assert.False(Directory.Exists(Path.Combine(root, "safe")));
        foreach (var target in new[] { options.DataDirectory, options.MediaArchiveDirectory, options.LudusaviBackupDirectory })
            Assert.Throws<InvalidOperationException>(() => scope.IncludeCurrentRestoreTarget(Path.Combine(target, "new", "slot.sav")));
        var plain = Save("safe", "plain", "not a directory");
        Assert.Throws<InvalidOperationException>(() => scope.IncludeCurrentRestoreTarget(Path.Combine(plain, "slot.sav")));
        if (OperatingSystem.IsWindows()) return; // Windows CI may lack symlink creation privileges.
        var link = Directory.CreateSymbolicLink(Path.Combine(root, "link"), Path.Combine(root, "safe"));
        Assert.Throws<InvalidOperationException>(() => scope.IncludeCurrentRestoreTarget(Path.Combine(link.FullName, "new", "slot.sav")));
        var broken = File.CreateSymbolicLink(Path.Combine(root, "safe", "broken.sav"), Path.Combine(root, "absent"));
        Assert.Throws<InvalidOperationException>(() => scope.IncludeCurrentRestoreTarget(broken.FullName));
    }

    [RealCli]
    public async Task IgnoredCandidateToDeferredBackupAndFreshRestoreKeepsTheOriginalScope()
    {
        await StartAsync(true);
        var first = Save("一号", "first.sav", "synthetic-first");
        var second = Save("second", "old.sav", "synthetic-second");
        var outside = Save("outside", "excluded.dat", "not in either rule");
        var a = Path.GetDirectoryName(first)!;
        var b = Path.GetDirectoryName(second)!;
        var decision = new AcceptSavePathRequestDto { PlayniteId = Id, Path = a + Path.DirectorySeparatorChar };
        Task<SaveCandidateScanDto> Scan() => Call<SaveCandidateScanDto>(MessageTypes.ScanSaveCandidates,
            new DetectionRequestDto { PlayniteId = Id, AdditionalRoots = new() { a, decision.Path } });
        Task<BackupVersionPageDto> History() => Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });

        // Enough recent files to meet the real detector's threshold even under Windows Temp.
        var probes = Enumerable.Range(1, 10).Select(i => Save("一号", $"{i}.sav", "probe")).ToArray();
        Assert.Equal(a, Assert.Single((await Scan()).Candidates).Path);
        await Call<JsonElement>(MessageTypes.RejectSavePath, decision);
        for (var i = 0; i < 2; i++)
        {
            var scan = await Scan();
            Assert.Equal((1, 0, 0), (scan.HitCount, scan.NewCount, scan.PendingCount));
            Assert.Empty(scan.Candidates);
        }
        await StartAsync(true);
        var ignored = await Call<SaveCandidatePageDto>(MessageTypes.ListSaveCandidatePage,
            new SaveCandidateQueryDto { PlayniteId = Id, IgnoredOnly = true });
        Assert.Equal(a, Assert.Single(ignored.Items).Path);
        await Call<JsonElement>(MessageTypes.RestoreIgnoredSavePath, decision);
        Assert.Equal(a, Assert.Single((await Scan()).Candidates).Path);
        foreach (var probe in probes) File.Move(probe, Path.Combine(root, Path.GetFileName(probe)));

        // No "Enable" after the first preview, and no "Backup" after enabling.
        var cancelled = await Rules("Preview", a);
        Assert.True(cancelled.Success, cancelled.Summary);
        Assert.Null(await store.GetManagedRulesAsync(Id, token));
        Assert.Equal("Pending", Assert.Single(await store.GetSaveCandidatesAsync(Id, token)).Status);
        await Enable(first);
        await StartAsync(true);
        Assert.Equal("Accepted", Assert.Single(await store.GetSaveCandidatesAsync(Id, token)).Status);
        Assert.Equal("Ready", Assert.Single((await Rules("List")).Rules).State);
        Assert.Empty((await History()).Items);

        // A rename keeps the byte count but invalidates the consented list.
        var stale = await Rules("Preview", b);
        Assert.True(stale.Success, stale.Summary);
        var renamed = Path.Combine(b, "second.sav");
        File.Move(second, renamed);
        Assert.False((await Rules("Enable", b, false, stale.Confirmation)).Success);
        Assert.Equal(first, Path.GetFullPath(Assert.Single((await Preview()).Paths).Path));
        await Enable(renamed);
        var enabled = (await Rules("List")).Rules;
        Assert.Equal(2, enabled.Count);
        Assert.All(enabled, rule => Assert.Equal("Ready", rule.State));
        Assert.Empty((await History()).Items);

        var hashes = new[] { first, renamed, outside }.Select(Digest).ToArray();
        await Backup();
        await StartAsync(true);
        var version = Assert.Single((await History()).Items);
        var archiveHash = Digest(version.ArchivePath);
        static Dictionary<string, string> ArchiveEntries(string path)
        {
            using var zip = ZipFile.OpenRead(path);
            return zip.Entries.Where(x => x.Name.Length != 0).ToDictionary(x => x.Name, x =>
            {
                using var stream = x.Open();
                return Convert.ToHexString(SHA256.HashData(stream));
            });
        }
        var entries = ArchiveEntries(version.ArchivePath);
        Assert.Equal(2, entries.Count);
        Assert.Equal(hashes[0], entries["first.sav"]);
        Assert.Equal(hashes[1], entries["second.sav"]);

        Assert.True((await Rules("Disable", b)).Success);
        Assert.Equal(first, Path.GetFullPath(Assert.Single((await Preview()).Paths).Path));
        // Retain both source trees untouched. Re-create the mapped paths as new isolated targets.
        Directory.Move(a, Path.Combine(root, "original-a"));
        Directory.Move(b, Path.Combine(root, "original-b"));
        Save("一号", "first.sav", "target-a");
        Save("second", "second.sav", "target-b");
        var targetHashes = new[] { first, renamed }.Select(Digest).ToArray();
        var restored = await Call<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
        { PlayniteId = Id, BackupId = version.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.True(restored.State == TaskState.Succeeded, restored.ErrorCode + restored.ErrorMessage);
        Assert.Equal(hashes, new[] { first, renamed, outside }.Select(Digest));
        Assert.Equal(hashes[0], Digest(Path.Combine(root, "original-a", "first.sav")));
        Assert.Equal(hashes[1], Digest(Path.Combine(root, "original-b", "second.sav")));
        Assert.Equal(archiveHash, Digest(version.ArchivePath));
        var safety = Assert.Single((await History()).Items, v => v.IsPreRestore && v.IsLocked);
        var protectedEntries = ArchiveEntries(safety.ArchivePath);
        Assert.Equal(2, protectedEntries.Count);
        Assert.Equal(targetHashes[0], protectedEntries["first.sav"]);
        Assert.Equal(targetHashes[1], protectedEntries["second.sav"]);
        Assert.Equal(first, Assert.Single(Directory.GetFiles(a)));
        Assert.Equal(renamed, Assert.Single(Directory.GetFiles(b)));
        output.WriteLine($"Game={Id}; version={version.BackupId}; locked={safety.BackupId}; archive={archiveHash}");
        output.WriteLine($"Original = restored SHA-256: first.sav={hashes[0]}, second.sav={hashes[1]}; excluded.dat unchanged={hashes[2]}");
    }

    [RealCli]
    public async Task ManagedMissingFileRestoreWithExistingSiblingRechecksScopeAndLock()
    {
        await StartAsync(true);
        var first = Save("existing", "first.sav", "old first");
        var second = Save("absent", "second.sav", "old second");
        await Enable(first);
        await Enable(second);
        await Backup();
        var version = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        var digest = Digest(version.ArchivePath);
        var folder = Path.GetDirectoryName(second)!;
        File.WriteAllText(first, "protect this");
        File.Delete(second);
        Directory.Delete(folder);
        async Task<TaskStatusDto> Restore() => await Call<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
        { PlayniteId = Id, BackupId = version.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        if (!OperatingSystem.IsWindows())
        {
            var other = Directory.CreateDirectory(Path.Combine(root, "outside"));
            var link = Directory.CreateSymbolicLink(folder, other.FullName);
            var denied = await Restore();
            Assert.Equal(TaskState.Failed, denied.State);
            Assert.Equal("RESTORE_PRERESTORE_FAILED", denied.ErrorCode);
            Assert.Empty(other.GetFiles());
            Assert.Equal("protect this", File.ReadAllText(first));
            Assert.Single(await store.GetBackupVersionsAsync(Id, token));
            link.Delete();
        }
        var result = await Restore();
        Assert.True(result.State == TaskState.Succeeded, result.ErrorCode + result.ErrorMessage);
        Assert.Equal("old first", File.ReadAllText(first));
        Assert.Equal("old second", File.ReadAllText(second));
        Assert.Equal(digest, Digest(version.ArchivePath));
        var page = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        var protective = Assert.Single(page.Items, x => x.IsPreRestore && x.IsLocked);
        using var zip = ZipFile.OpenRead(protective.ArchivePath);
        using var reader = new StreamReader(Assert.Single(zip.Entries, x => x.Name == "first.sav").Open());
        Assert.Equal("protect this", reader.ReadToEnd());
    }

    [RealCli]
    public async Task TwoScopesThroughIpcToRealArchiveDashboardCalendarAndRestoreAfterRemoval()
    {
        await StartAsync(true);
        var first = Save("一号", "first.sav", "one");
        var second = Save(Path.Combine("second", "nested"), "second.sav", "two");
        var other = Save(Path.Combine("一号", "outside"), "excluded.dat", "untouched");
        var expected = new[] { first, second, other }.Select(Digest).ToArray();
        var a = Path.GetDirectoryName(first)!;
        var b = Path.Combine(root, "second");
        var cancelled = await Rules("Preview", a);
        Assert.True(cancelled.Success, cancelled.Summary);
        Assert.Null(await store.GetManagedRulesAsync(Id, token));
        await Enable(first);
        await Enable(first);
        var check = await Rules("Preview", b, true);
        Assert.True(check.Success, check.Summary);
        Assert.True((await Rules("Enable", b, true, check.Confirmation)).Success);
        Assert.Equal(2, (await Rules("List")).Rules.Count);
        Assert.Empty((await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true })).Items);
        var preview = await Preview();
        Assert.True(preview.State == "Ready", preview.Detail + preview.Summary);
        Assert.Equal(2, preview.PathCount);
        Assert.Equal(6, preview.TotalBytes);
        Assert.Equal(new[] { first, second }.Order(), preview.Paths.Select(x => Path.GetFullPath(x.Path)).Order());
        Assert.Empty(Directory.GetFiles(options.LudusaviBackupDirectory, "*", SearchOption.AllDirectories));
        await Backup();
        var version = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        Assert.Contains(Assert.Single(await store.GetRecentTasksAsync(5, token)).SourceReferences,
            reference => reference.Kind == TaskSourceReferenceKind.BackupVersion && reference.StableId == version.BackupId);
        Assert.Equal(Path.GetFileName(version.ArchivePath), version.BackupId);
        using (var zip = ZipFile.OpenRead(version.ArchivePath))
        {
            var hashes = zip.Entries.Where(x => x.Name.Length != 0).Select(x =>
            { using var stream = x.Open(); return Convert.ToHexString(SHA256.HashData(stream)); });
            Assert.Equal(expected.Take(2).Order(), hashes.Order());
        }
        await StartAsync(true);
        var page = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage, new BackupHistoryPageQueryDto { PlayniteId = Id });
        Assert.Equal(version.BackupId, Assert.Single(page.Items).BackupId);
        var calendar = await Call<List<BackupCalendarDayDto>>(MessageTypes.GetBackupCalendar, new BackupCalendarQueryDto
        { PlayniteId = Id, UtcDayBoundaries = Enumerable.Range(0, 29).Select(day => version.CreatedUtc.Date.AddDays(day)).ToList() });
        Assert.Equal(1, Assert.Single(calendar).Count);
        var dashboard = await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { });
        Assert.Equal(1, dashboard.MatchedGames);
        Assert.True(Assert.Single(dashboard.Games).LudusaviMatched);
        Assert.Equal(1, Assert.Single(dashboard.Games).BackupVersionCount);
        Assert.Contains(dashboard.RecentTasks, x => x.GameId == Id && x.State == TaskState.Succeeded);
        Assert.Equal(0, (await host.Services.GetRequiredService<RepositoryRebuildService>().PreviewAsync(token)).UnassignedArchives);
        await Backup();
        Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(1100);
        File.WriteAllText(first, "manually changed");
        await Backup();
        Assert.Equal(2, (await store.GetBackupVersionsAsync(Id, token)).Count);
        Assert.True((await Rules("Disable", b)).Success);
        Assert.Equal(1, (await Preview()).PathCount);
        Assert.True((await Rules("Remove", b)).Success);
        Assert.True((await Rules("Remove", a)).Success);
        Assert.NotEqual("Ready", (await Preview()).State);
        await Task.Delay(1100);
        File.WriteAllText(first, "restore over this");
        File.WriteAllText(second, "also changed");
        var target = await Call<RestoreMappingPreviewDto>(MessageTypes.RestorePreview, new RestoreMappingPreviewRequestDto
            { PlayniteId = Id, BackupId = version.BackupId });
        Assert.Equal(2, target.FileCount);
        Assert.NotEqual(expected[0], Digest(first));
        var restored = await Call<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
        { PlayniteId = Id, BackupId = version.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.True(restored.State == TaskState.Succeeded, restored.ErrorCode + restored.ErrorMessage);
        Assert.Equal(expected, new[] { first, second, other }.Select(Digest));
        var protective = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.IsPreRestore && row.IsLocked);
        var reloaded = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        Assert.Contains(reloaded.Items, x => x.BackupId == protective.BackupId && x.IsLocked);
        await Task.Delay(1100);
        var undo = await Call<TaskStatusDto>(MessageTypes.UndoRestore, new GameQueryDto { PlayniteId = Id });
        Assert.True(undo.State == TaskState.Succeeded, undo.ErrorCode + undo.ErrorMessage);
        Assert.Equal("restore over this", File.ReadAllText(first));
        Assert.Equal("also changed", File.ReadAllText(second));
        Assert.Equal(expected[2], Digest(other));
        Assert.Empty(Directory.GetDirectories(Path.Combine(options.DataDirectory, "RuleSessions")));
    }

    [RealCli]
    public async Task ConfirmedChangesInvalidateReadyBeforeAnotherPreviewWithoutLosingHistory()
    {
        await StartAsync(true);
        var first = Save("first", "a.sav", "first");
        var second = Save("second", "b.sav", "second");
        await Enable(first);
        await Enable(second);
        await Backup();
        var original = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        var digest = Digest(original.ArchivePath);

        async Task<GameStatusDto> Dashboard() =>
            Assert.Single((await Call<DashboardSnapshotDto>(MessageTypes.GetDashboard, new { })).Games);

        // A remaining active rule keeps the match visible. Only invalidating the old
        // evidence (not hiding an unmatched title) can downgrade this intermediate state.
        foreach (var action in new[] { "Disable", "Remove" })
        {
            if (action == "Remove") await Enable(second);
            Assert.Equal(2, (await Preview()).PathCount);
            Assert.Equal(ProtectionRuleState.Ready, (await Dashboard()).ProtectionRule);
            var change = await Rules(action, Path.GetDirectoryName(second)!);
            Assert.True(change.Success, change.Summary);
            var after = await Dashboard(); // no intervening preview or Worker restart
            Assert.True(after.LudusaviMatched);
            Assert.Equal(ProtectionRuleState.Unverified, after.ProtectionRule);
            Assert.Equal(1, after.BackupVersionCount);
            Assert.Equal(original.CreatedUtc, after.LastBackupUtc);
            Assert.Equal(first, Path.GetFullPath(Assert.Single((await Preview()).Paths).Path));
            Assert.Equal(ProtectionRuleState.Ready, (await Dashboard()).ProtectionRule);
        }

        Assert.True((await Rules("Remove", Path.GetDirectoryName(first)!)).Success);
        Assert.NotEqual(ProtectionRuleState.Ready, (await Dashboard()).ProtectionRule);
        await StartAsync(true);
        var reloaded = await Dashboard();
        Assert.NotEqual(ProtectionRuleState.Ready, reloaded.ProtectionRule);
        Assert.Equal(1, reloaded.BackupVersionCount);
        var page = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        Assert.Equal(original.BackupId, Assert.Single(page.Items).BackupId);
        Assert.Equal(digest, Digest(original.ArchivePath));
    }

    [RealCli]
    public async Task BuiltInAndUserRulesSurviveExtensionWithoutRewritingTheProfile()
    {
        await StartAsync(true);
        var builtin = Save("builtin", "original.sav", "builtin");
        var user = Save("user", "user.sav", "user");
        var extra = Save("extra", "extra.sav", "extra");
        var manifest = Save("profile", "manifest.yaml", JsonSerializer.Serialize(new Dictionary<string, object>
        { ["Synthetic"] = new { files = new Dictionary<string, object> { [builtin] = new { } } } }));
        var config = Save("profile", "config.yaml", JsonSerializer.Serialize(new
        { customGames = new[] { new { name = "Synthetic", integration = "extend", files = new[] { user } } }, release = new { check = false } }));
        var before = new[] { Digest(config), Digest(manifest) };
        await store.SetGameMatchAsync(Id, "Synthetic", 1, "test", token);
        await Enable(extra);
        var preview = await Preview();
        Assert.True(preview.PathCount == 3, preview.Detail + preview.Summary);
        Assert.Equal(before, new[] { Digest(config), Digest(manifest) });
        Directory.Move(Path.GetDirectoryName(extra)!, Path.Combine(root, "moved"));
        Assert.Equal("Error", (await Preview()).State);
        Assert.Empty(await store.GetBackupVersionsAsync(Id, token));
    }

    [RealCli]
    public async Task EmptyDirectoryStalePreviewAndFailedWriteDoNotCollectUnexpectedFiles()
    {
        await StartAsync(true);
        var directory = Directory.CreateDirectory(Path.Combine(root, "empty")).FullName;
        var check = await Rules("Preview", directory);
        Assert.True(check.Success, check.Summary);
        Assert.True((await Rules("Enable", directory, false, check.Confirmation)).Success);
        Assert.Equal("NoData", (await Preview()).State);
        var recursive = await Rules("Preview", directory, true);
        Save(Path.Combine("empty", "child"), "new", "outside");
        Assert.False((await Rules("Enable", directory, true, recursive.Confirmation)).Success);
        Assert.False(Assert.Single((await store.GetManagedRulesAsync(Id, token))!.Rules).Recursive);
        Assert.Empty(await store.GetBackupVersionsAsync(Id, token));
        var sessions = Path.Combine(options.DataDirectory, "RuleSessions");
        Directory.Move(sessions, sessions + "-old");
        File.WriteAllText(sessions, "file-not-folder");
        Assert.False((await Rules("Preview", directory, true)).Success);
        Assert.False(Assert.Single((await store.GetManagedRulesAsync(Id, token))!.Rules).Recursive);
    }

    [RealCli]
    public async Task SessionTimerAndGameStopProtectRealChangedFiles()
    {
        await StartAsync(true);
        var first = Save("first", "a.sav", "initial");
        var second = Save("second", "b.sav", "second");
        await Enable(first);
        await Enable(second);
        await Backup();
        await store.SetPolicyAsync(Id, new BackupPolicyDto
        {
            Enabled = true, BackupDuringPlay = true, BackupOnGameStop = true, DuringPlayIntervalMinutes = 1,
            SyncMediaDuringPlay = false, SyncMediaOnGameStop = false, UploadAfterBackup = false
        }, token);
        var session = await Call<GameSessionEventDto>(MessageTypes.GameSessionStarted,
            new GameSessionEventDto { PlayniteId = Id, GameName = "Synthetic" });
        var coordinator = (IHostedService)host.Services.GetRequiredService<GameSessionCoordinator>();
        await coordinator.StartAsync(token);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(110));
        try
        {
            File.WriteAllText(first, "timed");
            await WaitForVersions(2);
            await Task.Delay(1100, limit.Token);
            File.WriteAllText(second, "stopped");
            var stopped = await Call<GameSessionStopResultDto>(MessageTypes.GameSessionStopped, session);
            Assert.Equal(1, stopped.ExpectedTaskCount);
            await WaitForVersions(3);
        }
        finally { await coordinator.StopAsync(token); }

        async Task WaitForVersions(int count)
        {
            while ((await store.GetRecentTasksAsync(10, token)).Count(x => x.State == TaskState.Succeeded && x.GameId == Id) < count)
                await Task.Delay(200, limit.Token);
            var versions = await store.GetBackupVersionsAsync(Id, token);
            Assert.Equal(count, versions.Count);
            using var zip = ZipFile.OpenRead(versions.First().ArchivePath);
            var hashes = zip.Entries.Where(x => x.Name.Length != 0).Select(x =>
            { using var stream = x.Open(); return Convert.ToHexString(SHA256.HashData(stream)); });
            Assert.Equal(new[] { Digest(first), Digest(second) }.Order(), hashes.Order());
        }
    }

    [Fact]
    public async Task ProtectiveBackupBlocksOnMappingDriftFutureTimestampsAndCancellation()
    {
        var path = Save("game", "mapping.yaml", "first");
        var plan = new PreRestoreRetention(root, new BackupCloudScope(
            "game", "test", "first", new[] { "game/mapping.yaml" }, new HashSet<string>()));
        await plan.RecheckAsync(root, token);
        File.WriteAllText(path, "changed");
        await Assert.ThrowsAsync<InvalidOperationException>(() => plan.RecheckAsync(root, token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PreRestoreRetention.WaitForAvailableTimestampAsync(
            new[] { "backup-29991231T235959Z-diff.zip" }, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PreRestoreRetention.WaitForAvailableTimestampAsync(
            new[] { $"backup-{DateTime.UtcNow:yyyyMMddTHHmmssZ}.zip" }, new CancellationToken(true)));
    }

    [RealCli]
    public async Task PreRestoreRetainsMixedChainAfterTheUserReducesOrdinaryLimits()
    {
        await StartAsync(true);
        var source = Save("mixed", "slot.sav", "base");
        await Enable(source);
        options.DifferentialBackupLimit = 5;
        await Backup();
        Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        await Task.Delay(1100);
        File.WriteAllText(source, "locked");
        await Backup();
        var locked = (await store.GetBackupVersionsAsync(Id, token)).First();
        Assert.EndsWith("-diff.zip", locked.BackupId);
        var client = host.Services.GetRequiredService<LudusaviClient>();
        Assert.True((await client.EditBackupAsync(locked.LudusaviName, locked.BackupId, "keep", true, token)).Success);
        await Task.Delay(1100);
        File.WriteAllText(source, "ordinary");
        await Backup();
        var before = (await store.GetBackupVersionsAsync(Id, token)).ToDictionary(x => x.BackupId, x => Digest(x.ArchivePath));
        Assert.Equal(3, before.Count);
        Assert.Equal(2, before.Keys.Count(x => x.EndsWith("-diff.zip", StringComparison.Ordinal)));
        await Task.Delay(1100);
        File.WriteAllText(source, "base");
        options.FullBackupLimit = 1;
        options.DifferentialBackupLimit = 0;
        var restore = await Call<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
        { PlayniteId = Id, BackupId = locked.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        var history = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        var after = history.Items.ToDictionary(x => x.BackupId, x => Digest(x.ArchivePath));
        foreach (var item in before)
            Assert.True(after.TryGetValue(item.Key, out var hash) && item.Value == hash, "Lost or modified archive: " + item.Key);
        Assert.True(restore.State == TaskState.Succeeded, restore.ErrorCode + restore.ErrorMessage);
        Assert.Equal("locked", File.ReadAllText(source));
        Assert.True(history.Items.Single(x => x.BackupId == locked.BackupId).IsLocked);
        Assert.True(Assert.Single(history.Items, x => !before.ContainsKey(x.BackupId)).IsLocked);
        Assert.Equal(1, options.FullBackupLimit);
        Assert.Equal(0, options.DifferentialBackupLimit);
    }

    [RealCli]
    public async Task OrdinaryPreRestoreHistoryReportsProtectedPayload() => await VerifyProtectionPayloadAsync(managed: false);

    [RealCli]
    public async Task ManagedPreRestoreHistoryReportsProtectedPayload() => await VerifyProtectionPayloadAsync(managed: true);

    private async Task VerifyProtectionPayloadAsync(bool managed)
    {
        await StartAsync(true);
        var first = Save("source-one", "slot1.sav", "archive one");
        var second = managed ? Save("source-two", "slot2.sav", "archive two") : null;
        var outside = Save("not-managed", "outside.sav", "not a restore target");
        var outsideHash = Digest(outside);
        if (managed)
        {
            await Enable(first);
            await Enable(second!);
        }
        else
        {
            Save("profile", "manifest.yaml", JsonSerializer.Serialize(new Dictionary<string, object>
                { ["Synthetic"] = new { files = new Dictionary<string, object> { [first] = new { } } } }));
            await store.SetGameMatchAsync(Id, "Synthetic", 1, "test", token);
        }

        await Backup();
        var original = Assert.Single(await store.GetBackupVersionsAsync(Id, token));
        var originalHash = Digest(original.ArchivePath);
        var originalFirst = Digest(first);
        var originalSecond = second == null ? null : Digest(second);
        await Task.Delay(1100);
        File.WriteAllText(first, "fresh synthetic data before restoration");
        // Even a zero-byte live file is a protected file, not an absent directory.
        if (second != null) File.WriteAllBytes(second, Array.Empty<byte>());
        var targets = second == null ? new[] { first } : new[] { first, second };
        var current = targets.ToDictionary(x => x, x => (Bytes: new FileInfo(x).Length, Hash: Digest(x)));

        var task = await Call<TaskStatusDto>(MessageTypes.RestoreExecute, new RestoreRequestDto
        { PlayniteId = Id, BackupId = original.BackupId, ConfirmedCurrentSnapshot = true, ConfirmedGameClosed = true });
        Assert.True(task.State == TaskState.Succeeded, task.ErrorCode + task.ErrorMessage);
        Assert.Equal(originalFirst, Digest(first));
        if (second != null) Assert.Equal(originalSecond, Digest(second));
        Assert.Equal(outsideHash, Digest(outside));
        Assert.Equal(originalHash, Digest(original.ArchivePath));

        var protection = Assert.Single(await store.GetBackupVersionsAsync(Id, token), row => row.IsPreRestore && row.IsLocked);
        using (var zip = ZipFile.OpenRead(protection.ArchivePath))
        {
            var entries = zip.Entries.Where(x => x.Name.Length != 0).ToDictionary(x => x.Name);
            Assert.Equal(targets.Length, entries.Count);
            foreach (var target in targets)
            {
                var member = entries[Path.GetFileName(target)];
                using var contents = member.Open();
                Assert.Equal(current[target].Bytes, member.Length);
                Assert.Equal(current[target].Hash, Convert.ToHexString(SHA256.HashData(contents)));
            }
        }

        Assert.Equal(targets.Length, protection.FileCount);
        Assert.Equal(current.Values.Sum(x => x.Bytes), protection.TotalBytes);
        await StartAsync(true);
        var history = await Call<BackupVersionPageDto>(MessageTypes.ListBackupHistoryPage,
            new BackupHistoryPageQueryDto { PlayniteId = Id, ForceRefresh = true });
        var reopened = Assert.Single(history.Items, row => row.IsPreRestore && row.IsLocked);
        Assert.Equal(protection.BackupId, reopened.BackupId);
        Assert.Equal(protection.FileCount, reopened.FileCount);
        Assert.Equal(protection.TotalBytes, reopened.TotalBytes);
        Assert.Contains(history.Items, row => row.BackupId == original.BackupId);
        using (var manifest = JsonDocument.Parse(await store.GetBackupManifestAsync(Id, reopened.BackupId, token)))
        {
            var entries = manifest.RootElement.EnumerateArray().ToDictionary(
                row => Path.GetFullPath(row.GetProperty("RelativePath").GetString()!), row => row.GetProperty("SizeBytes").GetInt64());
            Assert.Equal(targets.Length, entries.Count);
            foreach (var target in targets) Assert.Equal(current[target].Bytes, entries[target]);
        }

        output.WriteLine($"Managed={managed}; version={reopened.BackupId}; locked={reopened.IsLocked}; files={reopened.FileCount}; bytes={reopened.TotalBytes}; protection ZIP SHA-256={Digest(reopened.ArchivePath)}");
    }

    private static string Digest(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private sealed class RealCliAttribute : FactAttribute
    {
        public RealCliAttribute()
        {
            if (!File.Exists(Environment.GetEnvironmentVariable("GSC_RULE_TEST_LUDUSAVI")))
                Skip = "Set GSC_RULE_TEST_LUDUSAVI to a trusted Ludusavi 0.31.0 executable to run isolated CLI tests.";
        }
    }

    public void Dispose()
    {
        server?.Dispose();
        host?.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(root, true); } catch (IOException) { }
    }
}
