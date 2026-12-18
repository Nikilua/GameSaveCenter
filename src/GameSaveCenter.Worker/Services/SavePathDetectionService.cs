using System.Collections.Concurrent;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Core.Services;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// Finds save-path candidates through bounded recent-change scans and optional game-session
/// before/after snapshots. Candidates are never activated until the user confirms them.
/// </summary>
public sealed class SavePathDetectionService
{
    private static readonly HashSet<string> SaveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".sav", ".save", ".dat", ".bin", ".slot", ".profile", ".json", ".xml",
        ".ini", ".cfg", ".db", ".sqlite", ".vdf"
    };

    private static readonly HashSet<string> IgnoredExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".log", ".tmp", ".cache", ".dmp", ".shader", ".etl", ".evtx"
    };

    private static readonly string[] IgnoredDirectoryNames =
    {
        "Cache", "Caches", "Temp", "Logs", "Crash", "Crashes", "ShaderCache", "GPUCache",
        "Code Cache", "node_modules", ".git", "Screenshots", "Video", "Videos"
    };

    private const int MaximumSnapshotFiles = 12000;
    private const int MaximumDirectories = 4500;
    private readonly WorkerOptions _options;
    private readonly GameCatalogService _catalog;
    private readonly SqliteStateStore _store;
    private readonly ILogger<SavePathDetectionService> _logger;
    private readonly IHostApplicationLifetime? _lifetime;
    private readonly SaveCandidateScorer _scorer = new();
    private readonly ConcurrentDictionary<string, Task> _captureTasks = new(StringComparer.OrdinalIgnoreCase);
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public SavePathDetectionService(
        WorkerOptions options,
        GameCatalogService catalog,
        SqliteStateStore store,
        ILogger<SavePathDetectionService> logger,
        IHostApplicationLifetime? lifetime = null)
    {
        _options = options;
        _catalog = catalog;
        _store = store;
        _logger = logger;
        _lifetime = lifetime;
    }

    // Integration tests and isolated hosts can restrict discovery to their own
    // installation/additional directories; this is never supplied over IPC.
    internal bool IncludeProfileRoots { get; init; } = true;

    public async Task<List<SavePathCandidateDto>> DetectAsync(DetectionRequestDto request, CancellationToken token)
        => (await ScanAsync(request, token).ConfigureAwait(false)).Candidates;

    public async Task<SaveCandidateScanDto> ScanAsync(DetectionRequestDto request, CancellationToken token)
    {
        var game = await _catalog.GetGameAsync(request.PlayniteId, token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Game not found.");
        var hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var scan = new SaveCandidateScanDto();
        foreach (var root in CandidateRoots(game, request))
        {
            token.ThrowIfCancellationRequested();
            var scanRoot = ResolveScanRoot(root);
            if (scanRoot == null) continue;
            foreach (var directory in EnumerateBoundedDirectories(scanRoot, root.Depth, root.Required))
            {
                var files = ReadDirectoryFiles(directory, 500, root.Required, root.SkipReparseFiles)
                    .Where(x => x.Exists && x.LastWriteTimeUtc > DateTime.UtcNow.AddDays(-14))
                    .ToList();
                if (files.Count == 0) continue;
                var changedFiles = files.Where(x => x.LastWriteTimeUtc > DateTime.UtcNow.AddHours(-8)).Select(x => x.FullName).ToList();
                if (changedFiles.Count == 0) continue;
                var candidate = _scorer.Score(
                    directory,
                    changedFiles,
                    files.Any(x => x.LastWriteTimeUtc > DateTime.UtcNow.AddMinutes(-15)),
                    false,
                    IsXboxWgs(directory));
                if (candidate.Score < 0.35) continue;
                var normalized = SqliteStateStore.NormalizeCandidatePath(directory);
                if (!hits.Add(normalized)) continue;
                var result = await _store.AddSaveCandidateAsync(game.PlayniteId, normalized, candidate.Score,
                    JsonSerializer.Serialize(candidate.Reasons), token).ConfigureAwait(false);
                if (result.IsNew) scan.NewCount++;
                if (result.Status != "Pending") continue;
                scan.Candidates.Add(new SavePathCandidateDto
                {
                    PlayniteId = game.PlayniteId,
                    Path = normalized,
                    Score = candidate.Score,
                    Reasons = candidate.Reasons
                });
            }
        }
        scan.HitCount = hits.Count;
        scan.PendingCount = (await _store.GetSaveCandidateCountsAsync(game.PlayniteId, token).ConfigureAwait(false)).Pending;
        scan.Candidates = scan.Candidates.OrderByDescending(x => x.Score).ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Take(50).ToList();
        return scan;
    }

    /// <summary>Starts a non-blocking snapshot for an unmatched game session.</summary>
    public void BeginSessionCapture(GameSessionEventDto session)
    {
        if (!_options.EnableSessionSavePathDetection || string.IsNullOrWhiteSpace(session.SessionId)) return;
        // The capture is intentionally detached from the short-lived IPC request, but it
        // must still stop with the Worker. Otherwise a host shutdown can dispose SQLite while
        // this scan is still trying to persist its snapshot.
        var task = CaptureSessionStartAsync(session, _lifetime?.ApplicationStopping ?? CancellationToken.None);
        _captureTasks[session.SessionId] = task;
        _ = task.ContinueWith(
            completed =>
            {
                _captureTasks.TryRemove(session.SessionId, out _);
                if (completed.Exception != null)
                    _logger.LogWarning(completed.Exception, "Session save-path snapshot failed for {Game}", session.GameName);
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public async Task<int> AnalyzeSessionStopAsync(GameSessionEventDto session, CancellationToken token)
    {
        if (!_options.EnableSessionSavePathDetection || string.IsNullOrWhiteSpace(session.SessionId)) return 0;
        if (_captureTasks.TryGetValue(session.SessionId, out var capture))
        {
            try { await capture.WaitAsync(TimeSpan.FromMinutes(2), token).ConfigureAwait(false); }
            catch (TimeoutException) { _logger.LogWarning("Session snapshot capture timed out for {Game}", session.GameName); }
        }

        var snapshotPath = SnapshotPath(session.SessionId);
        if (!File.Exists(snapshotPath)) return 0;
        SessionSnapshot? before;
        try
        {
            before = JsonSerializer.Deserialize<SessionSnapshot>(await File.ReadAllTextAsync(snapshotPath, token).ConfigureAwait(false), _json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read session snapshot {Snapshot}", snapshotPath);
            return 0;
        }
        if (before == null) return 0;

        var game = await _catalog.GetGameAsync(session.PlayniteId, token).ConfigureAwait(false);
        if (game == null) return 0;
        var after = await CaptureAsync(game, session.SessionId, token).ConfigureAwait(false);
        var changed = after.Files.Values
            .Where(file => !before.Files.TryGetValue(file.Path, out var old)
                           || old.Length != file.Length
                           || old.LastWriteUtcTicks != file.LastWriteUtcTicks)
            .Where(file => file.LastWriteUtcTicks >= before.CapturedUtc.AddMinutes(-2).Ticks)
            .ToList();

        var existing = await _store.GetKnownCandidatePathsAsync(game.PlayniteId, token).ConfigureAwait(false);
        var hits = 0;
        var created = 0;
        foreach (var group in changed.GroupBy(x => Path.GetDirectoryName(x.Path) ?? string.Empty, StringComparer.OrdinalIgnoreCase).Where(x => x.Key.Length > 0))
        {
            token.ThrowIfCancellationRequested();
            var paths = group.Select(x => x.Path).Take(200).ToList();
            var repeated = existing.Contains(SqliteStateStore.NormalizeCandidatePath(group.Key));
            var nearEnd = group.Any(x => new DateTime(x.LastWriteUtcTicks, DateTimeKind.Utc) >= (session.StoppedUtc ?? DateTime.UtcNow).AddMinutes(-10));
            var candidate = _scorer.Score(group.Key, paths, nearEnd, repeated, IsXboxWgs(group.Key));
            if (candidate.Score < 0.35) continue;
            var newCount = group.Count(x => !before.Files.ContainsKey(x.Path));
            var modifiedCount = group.Count() - newCount;
            candidate.Reasons.Insert(0, $"会话前后快照发现新增 {newCount}、修改 {modifiedCount} 个文件");
            hits++;
            var result = await _store.AddSaveCandidateAsync(game.PlayniteId, group.Key, candidate.Score,
                JsonSerializer.Serialize(candidate.Reasons), token).ConfigureAwait(false);
            if (result.IsNew && result.Status == "Pending") created++;
        }

        var pending = (await _store.GetSaveCandidateCountsAsync(game.PlayniteId, token).ConfigureAwait(false)).Pending;
        TryDelete(snapshotPath);
        await _store.AppendAuditAsync(
            "Detection",
            $"游戏退出后命中 {hits} 个存档路径，本次新增 {created} 个，当前待确认 {pending} 个",
            JsonSerializer.Serialize(new { session.SessionId, session.PlayniteId, changedFiles = changed.Count, hits, candidates = created, pending }),
            token).ConfigureAwait(false);
        return created;
    }

    public async Task<object> AcceptAsync(AcceptSavePathRequestDto request, CancellationToken token)
    {
        var game = await _catalog.GetGameAsync(request.PlayniteId, token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Game not found.");
        var fullPath = SqliteStateStore.NormalizeCandidatePath(request.Path);
        if (!Directory.Exists(fullPath)) throw new DirectoryNotFoundException(fullPath);
        var drafts = Path.Combine(_options.DataDirectory, "CustomRuleDrafts");
        Directory.CreateDirectory(drafts);
        var safeName = string.Concat(game.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        var draftPath = Path.Combine(drafts, $"{safeName}-{game.PlayniteId}.json");
        var draft = new
        {
            game = game.Name,
            playniteId = game.PlayniteId,
            path = fullPath,
            includeSubdirectories = request.IncludeSubdirectories,
            note = "Review and import into Ludusavi custom games. GameSaveCenter does not silently alter Ludusavi configuration."
        };
        var staged = draftPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(staged, JsonSerializer.Serialize(draft, new JsonSerializerOptions { WriteIndented = true }), token).ConfigureAwait(false);
            if (!await _store.ChangeCandidateDecisionAsync(game.PlayniteId, fullPath, "Accepted", token,
                    () => File.Move(staged, draftPath, overwrite: true)).ConfigureAwait(false))
                throw new InvalidOperationException("候选已变更，请刷新后再确认。");
        }
        finally { TryDelete(staged); }
        await _store.AppendAuditAsync("Detection", "Accepted save path", JsonSerializer.Serialize(new { game.PlayniteId, fullPath, draftPath }), token).ConfigureAwait(false);
        return new { accepted = true, draftPath };
    }

    public async Task<object> RejectAsync(AcceptSavePathRequestDto request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.PlayniteId)) throw new ArgumentException("PlayniteId is required.");
        if (string.IsNullOrWhiteSpace(request.Path)) throw new ArgumentException("Candidate path is required.");
        var normalized = SqliteStateStore.NormalizeCandidatePath(request.Path);
        if (!await _store.SetSaveCandidateStatusAsync(request.PlayniteId, normalized, "Rejected", token).ConfigureAwait(false))
            throw new InvalidOperationException("候选已变更，请刷新后再忽略。");
        await _store.AppendAuditAsync(
            "Detection",
            "Rejected save path candidate",
            JsonSerializer.Serialize(new { request.PlayniteId, path = normalized }),
            token).ConfigureAwait(false);
        return new { rejected = true };
    }

    public async Task<object> RestoreIgnoredAsync(AcceptSavePathRequestDto request, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.PlayniteId);
        var path = SqliteStateStore.NormalizeCandidatePath(request.Path);
        if (!await _store.SetSaveCandidateStatusAsync(request.PlayniteId, path, "Pending", token).ConfigureAwait(false))
            throw new InvalidOperationException("该候选已不在忽略列表，请刷新后重试。");
        await _store.AppendAuditAsync("Detection", "已撤销忽略存档路径候选",
            JsonSerializer.Serialize(new { request.PlayniteId, path }), token).ConfigureAwait(false);
        return new { restored = true };
    }

    public Task CleanupExpiredSnapshotsAsync(CancellationToken token)
        => Task.Run(() =>
        {
            if (!Directory.Exists(_options.DetectionSnapshotDirectory)) return;
            foreach (var file in Directory.EnumerateFiles(_options.DetectionSnapshotDirectory, "*.json", SearchOption.TopDirectoryOnly))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-2)) File.Delete(file);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Could not remove expired detection snapshot {Snapshot}", file);
                }
            }
        }, token);

    private async Task CaptureSessionStartAsync(GameSessionEventDto session, CancellationToken token)
    {
        var matches = await _catalog.GetMatchesAsync(token).ConfigureAwait(false);
        if (matches.TryGetValue(session.PlayniteId, out var match) && !string.IsNullOrWhiteSpace(match.Name)) return;
        var game = await _catalog.GetGameAsync(session.PlayniteId, token).ConfigureAwait(false);
        if (game == null) return;
        var snapshot = await CaptureAsync(game, session.SessionId, token).ConfigureAwait(false);
        Directory.CreateDirectory(_options.DetectionSnapshotDirectory);
        var path = SnapshotPath(session.SessionId);
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(snapshot, _json), token).ConfigureAwait(false);
        File.Move(temporary, path, true);
        await _store.AppendAuditAsync(
            "Detection",
            "已记录未匹配游戏的会话前文件快照",
            JsonSerializer.Serialize(new { session.SessionId, session.PlayniteId, files = snapshot.Files.Count }),
            token).ConfigureAwait(false);
    }

    private Task<SessionSnapshot> CaptureAsync(GameDescriptorDto game, string sessionId, CancellationToken token)
        => Task.Run(() =>
        {
            var snapshot = new SessionSnapshot
            {
                SessionId = sessionId,
                PlayniteId = game.PlayniteId,
                CapturedUtc = DateTime.UtcNow
            };
            foreach (var root in CandidateRoots(game, new DetectionRequestDto { PlayniteId = game.PlayniteId, IncludeXboxWgs = true }))
            {
                if (!Directory.Exists(root.Path)) continue;
                foreach (var directory in EnumerateBoundedDirectories(root.Path, root.Depth))
                {
                    token.ThrowIfCancellationRequested();
                    foreach (var file in ReadDirectoryFiles(directory, 300, skipReparseFiles: root.SkipReparseFiles))
                    {
                        if (snapshot.Files.Count >= MaximumSnapshotFiles) return snapshot;
                        if (!IsPotentialSaveFile(file, root.IsInstallRoot, IsXboxWgs(directory))) continue;
                        snapshot.Files[file.FullName] = new SnapshotFile
                        {
                            Path = file.FullName,
                            Length = file.Length,
                            LastWriteUtcTicks = file.LastWriteTimeUtc.Ticks
                        };
                    }
                }
            }
            return snapshot;
        }, token);

    private IEnumerable<RootSpec> CandidateRoots(GameDescriptorDto game, DetectionRequestDto request)
    {
        if (!string.IsNullOrEmpty(_options.IsolatedSavePathScanRoot))
        {
            // In an isolated host, a stale descriptor or unexpected request must not
            // fall back to a real user directory, even when the scope is unavailable.
            var scope = _options.IsolatedSavePathScanRoot;
            if (!Path.IsPathFullyQualified(scope) || !Directory.Exists(scope))
                yield break;
            var canonical = Path.GetFullPath(scope);
            if (!string.Equals(scope, canonical, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(game.InstallDirectory, canonical, StringComparison.OrdinalIgnoreCase))
                yield break;
            for (var ancestor = new DirectoryInfo(canonical); ancestor != null; ancestor = ancestor.Parent)
            {
                if ((ancestor.Attributes & FileAttributes.ReparsePoint) != 0)
                    yield break;
            }
            yield return new RootSpec(canonical, 4, true, true, SkipReparseFiles: true);
            yield break;
        }

        foreach (var root in request.AdditionalRoots.Where(x => !string.IsNullOrWhiteSpace(x)))
            yield return new RootSpec(Environment.ExpandEnvironmentVariables(root), 4, false, true);

        if (!IncludeProfileRoots)
        {
            if (!string.IsNullOrWhiteSpace(game.InstallDirectory)) yield return new RootSpec(game.InstallDirectory, 4, true);
            yield break;
        }
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return new RootSpec(Path.Combine(profile, "Saved Games"), 4, false);
        yield return new RootSpec(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), 3, false);
        yield return new RootSpec(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), 3, false);
        yield return new RootSpec(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 3, false);
        if (!string.IsNullOrWhiteSpace(game.InstallDirectory)) yield return new RootSpec(game.InstallDirectory, 4, true);
        if (request.IncludeXboxWgs && game.Platform == GamePlatformKind.Xbox)
            yield return new RootSpec(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages"), 6, false);
    }

    private static string? ResolveScanRoot(RootSpec root)
    {
        var expanded = Environment.ExpandEnvironmentVariables(root.Path ?? string.Empty);
        try
        {
            var fullPath = Path.GetFullPath(expanded);
            if (!Directory.Exists(fullPath))
            {
                if (root.Required) throw new DirectoryNotFoundException(fullPath);
                return null;
            }

            if (root.Required)
            {
                using var entries = Directory.EnumerateFileSystemEntries(fullPath, "*", SearchOption.TopDirectoryOnly).GetEnumerator();
                _ = entries.MoveNext();
            }
            return fullPath;
        }
        catch (Exception ex) when (root.Required && (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException))
        {
            throw new WorkerOperationException("SAVE_PATH_ROOT_UNAVAILABLE", "指定的存档扫描目录不可访问或已经消失。", expanded, ex);
        }
        catch (Exception) when (!root.Required)
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateBoundedDirectories(string root, int depth, bool failOnAccess = false)
    {
        var queue = new Queue<(string Path, int Depth)>();
        var visitedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        queue.Enqueue((Path.GetFullPath(root), 0));
        var visited = 0;
        while (queue.Count > 0 && visited < MaximumDirectories)
        {
            var item = queue.Dequeue();
            if (!visitedPaths.Add(item.Path)) continue;
            visited++;
            yield return item.Path;
            if (item.Depth >= depth) continue;
            IEnumerable<string> children;
            try { children = Directory.EnumerateDirectories(item.Path).Take(300).ToList(); }
            catch (Exception ex)
            {
                if (failOnAccess) throw new WorkerOperationException("SAVE_PATH_ROOT_UNAVAILABLE", "存档扫描目录的子目录不可访问。", item.Path, ex);
                continue;
            }
            foreach (var child in children)
            {
                if (IgnoredDirectoryNames.Any(x => string.Equals(Path.GetFileName(child), x, StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch { continue; }
                queue.Enqueue((child, item.Depth + 1));
            }
        }
    }

    private static IEnumerable<FileInfo> ReadDirectoryFiles(
        string directory, int limit, bool failOnAccess = false, bool skipReparseFiles = false)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                .Take(limit).Select(x => new FileInfo(x))
                .Where(x => (!skipReparseFiles || (x.Attributes & FileAttributes.ReparsePoint) == 0) && x.Exists)
                .ToList();
        }
        catch (Exception ex)
        {
            if (failOnAccess) throw new WorkerOperationException("SAVE_PATH_ROOT_UNAVAILABLE", "存档扫描目录不可读取。", directory, ex);
            return Array.Empty<FileInfo>();
        }
    }

    private static bool IsPotentialSaveFile(FileInfo file, bool installRoot, bool xboxWgs)
    {
        if (file.Length < 0 || file.Length > 512L * 1024 * 1024) return false;
        var extension = file.Extension;
        if (IgnoredExtensions.Contains(extension)) return false;
        if (xboxWgs || SaveExtensions.Contains(extension)) return true;
        if (installRoot && file.Length <= 64L * 1024 * 1024) return true;
        return string.IsNullOrWhiteSpace(extension) && file.Length <= 64L * 1024 * 1024;
    }

    private string SnapshotPath(string sessionId) => Path.Combine(_options.DetectionSnapshotDirectory, sessionId + ".json");
    private static bool IsXboxWgs(string path) => path.Contains("SystemAppData", StringComparison.OrdinalIgnoreCase) && path.Contains("wgs", StringComparison.OrdinalIgnoreCase);
    private static void TryDelete(string path) { try { File.Delete(path); } catch { } }

    private sealed record RootSpec(string Path, int Depth, bool IsInstallRoot, bool Required = false, bool SkipReparseFiles = false);

    private sealed class SessionSnapshot
    {
        public string SessionId { get; set; } = string.Empty;
        public string PlayniteId { get; set; } = string.Empty;
        public DateTime CapturedUtc { get; set; }
        public Dictionary<string, SnapshotFile> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class SnapshotFile
    {
        public string Path { get; set; } = string.Empty;
        public long Length { get; set; }
        public long LastWriteUtcTicks { get; set; }
    }
}
