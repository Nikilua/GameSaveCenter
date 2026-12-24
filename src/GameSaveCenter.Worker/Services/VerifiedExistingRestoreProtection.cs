using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using static GameSaveCenter.Worker.Services.RestoreProtectionBytes;

namespace GameSaveCenter.Worker.Services;

/// <summary>A canonical version proven to contain precisely the current target bytes.
/// A disposable native ZIP is only evidence; no restore ever reads from it.</summary>
internal sealed record VerifiedExistingRestoreProtection(
    BackupVersionDto Version, string ProtectedZip, string ArchiveSha256, Dictionary<string, FileIdentity> Files,
    string TargetZip, string TargetSha256, Dictionary<string, FileIdentity> TargetFiles)
{
    internal static async Task<VerifiedExistingRestoreProtection> ProveAsync(LudusaviClient client,
        SqliteStateStore store, string gameId, string title, string targetId, IReadOnlyList<BackupVersionDto> before,
        JsonElement unchanged, JsonElement target, CancellationToken token)
    {
        var options = client.Options;
        var newest = before.OrderByDescending(row => row.CreatedUtc).First();
        if (newest.BackupId == targetId || before.Count(row => row.CreatedUtc == newest.CreatedUtc) != 1)
            throw new InvalidDataException("未找到明确不同于恢复目标的最新完整备份。");
        var root = options.LudusaviBackupDirectory;
        var scope = await BackupCloudScope.ResolveLocalAsync(store, gameId, root, token).ConfigureAwait(false);
        if (!scope.Versions.SetEquals(before.Select(row => row.BackupId)) || scope.Game != title)
            throw new InvalidDataException("当前备份索引与原有版本不符。");
        var protectedFiles = scope.GetFileOnlyFullZipPaths(newest.BackupId);
        var selectedFiles = scope.GetFileOnlyFullZipPaths(targetId);
        var livePaths = GetFilePaths(options, unchanged, title);
        var targetPaths = GetFilePaths(options, target, title);
        if (!livePaths.SetEquals(protectedFiles.Values) || !livePaths.SetEquals(targetPaths)
            || !targetPaths.SetEquals(selectedFiles.Values))
            throw new InvalidDataException("恢复范围和已有备份文件不完全一致；不会覆盖或创建未保护的存档。");

        var canonical = BackupCloudScope.SafeFile(root, scope.Folder + "/" + newest.BackupId);
        if (!MatchesArchivePath(canonical, newest.ArchivePath))
            throw new InvalidDataException("保护档不属于核对的已有游戏。");
        var targetZip = BackupCloudScope.SafeFile(root, scope.Folder + "/" + targetId);
        using var protectionRead = OpenArchiveReadGuard(canonical);
        using var targetRead = OpenArchiveReadGuard(targetZip);
        var targetDigest = await ArchiveDigestAsync(targetZip, token).ConfigureAwait(false);
        var exactTarget = await ReadZipAsync(targetZip, selectedFiles, token).ConfigureAwait(false);
        var nativeFiles = await ReadZipAsync(canonical, protectedFiles, token).ConfigureAwait(false);
        var live = await ReadLiveAsync(options, livePaths, token).ConfigureAwait(false);
        if (!Match(nativeFiles, live))
            throw new InvalidDataException("已有保护档内容与当前文件字节不一致。");

        var dataRoot = Path.GetFullPath(options.DataDirectory);
        CheckDirectoryAncestors(dataRoot);
        var scratch = Path.Combine(dataRoot, "RestoreReuseVerification-" + Guid.NewGuid().ToString("N"));
        if (Under(scratch, root) || Under(scratch, options.MediaArchiveDirectory))
            throw new InvalidDataException("验证目录不能位于正式备份或媒体归档目录内。");
        var free = options.RestoreReuseFreeSpace?.Invoke(dataRoot)
            ?? new DriveInfo(Path.GetPathRoot(dataRoot)!).AvailableFreeSpace;
        if (free < live.Values.Sum(file => file.Bytes) + 32L * 1024 * 1024)
            throw new IOException("工作盘空间不足，未能建立用于逐字节比对的验证备份。");
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(scratch);
        try
        {
            var fresh = await client.BackupGameToVerificationRootAsync(store, gameId, title, targetId, scratch, token).ConfigureAwait(false);
            if (!fresh.Success || !fresh.Json.HasValue || LudusaviResultParser.SomeGamesFailed(fresh.Json.Value)
                || !livePaths.SetEquals(GetFilePaths(options, fresh.Json.Value, title)))
                throw new InvalidDataException("隔离验证备份没有完整捕获已确认的现有文件。");
            var list = await client.ListBackupsFromPathAsync(scratch, new[] { title }, token).ConfigureAwait(false);
            if (!list.Success || !list.Json.HasValue || LudusaviResultParser.SomeGamesFailed(list.Json.Value)
                || LudusaviResultParser.GetReportedBackupCount(list.Json.Value, title) != 1)
                throw new InvalidDataException("隔离验证备份未产生唯一完整版本。");
            var snapshot = LudusaviResultParser.ParseBackupList(list.Json.Value, gameId, title).Single();
            var folder = Path.GetRelativePath(scratch, Path.GetDirectoryName(snapshot.ArchivePath)!);
            BackupCloudScope.RequireSegment(folder);
            var mapping = BackupCloudScope.SafeFile(scratch, folder + "/mapping.yaml");
            if (new FileInfo(mapping).Length > 8 * 1024 * 1024) throw new InvalidDataException("验证映射超过大小上限。");
            var freshScope = BackupCloudScope.Parse(folder, await File.ReadAllTextAsync(mapping, token).ConfigureAwait(false));
            if (freshScope.Game != title || !freshScope.Versions.SetEquals(new[] { snapshot.BackupId }))
                throw new InvalidDataException("独立验证备份与目标游戏不匹配。");
            freshScope.ValidatePayloads(scratch, token);
            var scratchFile = BackupCloudScope.SafeFile(scratch, folder + "/" + snapshot.BackupId);
            if (!MatchesArchivePath(scratchFile, snapshot.ArchivePath))
                throw new InvalidDataException("验证归档与独立备份清单的位置不一致。");
            var verified = await ReadZipAsync(scratchFile, freshScope.GetFileOnlyFullZipPaths(snapshot.BackupId), token).ConfigureAwait(false);
            if (!Match(live, verified)) throw new InvalidDataException("独立验证备份与现有保护档的文件字节不同。");

            // Check the canonical file and live state again after the external backup. Before
            // live writes a final verification will also check its actual native lock and bytes.
            if (!Match(nativeFiles, await ReadZipAsync(canonical, protectedFiles, token).ConfigureAwait(false))
                || !Match(live, await ReadLiveAsync(options, livePaths, token).ConfigureAwait(false)))
                throw new InvalidDataException("核对期间保护档或当前存档发生变化。");
            if (await ArchiveDigestAsync(targetZip, token).ConfigureAwait(false) != targetDigest)
                throw new InvalidDataException("核对期间目标档发生变化。");
            return new(newest, canonical, await ArchiveDigestAsync(canonical, token).ConfigureAwait(false), live,
                targetZip, targetDigest, exactTarget);
        }
        finally
        {
            // Generated local verification repository only. Never follow an unexpected link.
            try
            {
                CheckDirectoryAncestors(scratch);
                foreach (var child in Directory.EnumerateFileSystemEntries(scratch))
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("验证目录包含重解析点。");
                    if (!Directory.Exists(child)) continue;
                    foreach (var member in Directory.EnumerateFileSystemEntries(child))
                        if ((File.GetAttributes(member) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                            throw new IOException("验证仓库出现意外目录或链接。");
                }
                Directory.Delete(scratch, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { client.LogVerificationCleanupFailure(); }
        }
    }

    // Ludusavi renders Windows directories with '/'; .NET appends a native separator
    // and SafeFile builds from the configured root. Compare the absolute normalized
    // spellings, but open only the original SafeFile result. Do not equate different
    // path components, which can refer to distinct files in case-sensitive directories.
    internal static bool MatchesArchivePath(string checkedPath, string reportedPath)
    {
        if (!Path.IsPathFullyQualified(checkedPath) || !Path.IsPathFullyQualified(reportedPath))
            return false;
        try
        {
            return string.Equals(Normalize(checkedPath), Normalize(reportedPath), StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }

        static string Normalize(string path)
        {
            var full = Path.GetFullPath(path);
            // Drive letters are case-insensitive even where directory names are not.
            if (OperatingSystem.IsWindows() && full.Length >= 3 && full[1] == ':' && char.IsAsciiLetter(full[0]))
                full = char.ToUpperInvariant(full[0]) + full.Substring(1);
            return full;
        }
    }

    private static bool Under(string path, string root)
    {
        if (string.IsNullOrWhiteSpace(root)) return false;
        var prefix = Path.GetFullPath(root);
        if (!Path.EndsInDirectorySeparator(prefix)) prefix += Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task<string> ArchiveDigestAsync(string path, CancellationToken token)
    {
        await using var stream = OpenArchiveReadGuard(path);
        return (await HashAsync(stream, MaxPayloadBytes, token).ConfigureAwait(false)).Sha256;
    }

    internal static FileStream OpenArchiveReadGuard(string path)
    {
        CheckDirectoryAncestors(Path.GetDirectoryName(path)!);
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidDataException("保护档是目录或链接。");
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
    }

    internal static void CheckDirectoryAncestors(string path)
    {
        for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
        {
            if ((File.GetAttributes(directory.FullName) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new InvalidDataException("验证工作目录包含链接或不是本地目录。");
        }
    }

    internal static HashSet<string> GetFilePaths(WorkerOptions options, JsonElement root, string title)
    {
        if (!root.TryGetProperty("games", out var games) || games.ValueKind != JsonValueKind.Object
            || !games.TryGetProperty(title, out var game) || game.ValueKind != JsonValueKind.Object
            || (game.TryGetProperty("registry", out var registry) && (registry.ValueKind != JsonValueKind.Object || registry.EnumerateObject().Any()))
            || !game.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("未能核实纯文件恢复范围，暂不复用保护档。");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var scope = new ManagedRuleScope(options);
        foreach (var item in files.EnumerateObject())
        {
            if (!Path.IsPathFullyQualified(item.Name) || item.Value.ValueKind != JsonValueKind.Object
                || item.Value.TryGetProperty("originalPath", out _)
                || item.Value.TryGetProperty("redirectedPath", out _)
                || item.Value.TryGetProperty("failed", out var failed) && failed.ValueKind == JsonValueKind.True
                || item.Value.TryGetProperty("ignored", out var ignored) && ignored.ValueKind == JsonValueKind.True
                || item.Value.TryGetProperty("change", out var change) && change.ValueKind == JsonValueKind.String && change.GetString() == "Removed")
                throw new InvalidDataException("存在忽略、缺失或不明确的恢复文件。");
            var path = ManagedRuleScope.ExactPath(item.Name);
            if (!paths.Add(path)) throw new InvalidDataException("当前文件清单存在重复路径。");
            scope.IncludeCurrentRestoreTarget(path);
        }
        if (paths.Count == 0 || !paths.SetEquals(scope.Files)) throw new InvalidDataException("恢复目标包含不存在或无法访问的当前文件。");
        return paths;
    }

    internal static async Task<Dictionary<string, FileIdentity>> ReadLiveAsync(WorkerOptions options,
        IEnumerable<string> paths, CancellationToken token)
    {
        var validated = new ManagedRuleScope(options);
        var result = new Dictionary<string, FileIdentity>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var path in paths)
        {
            validated.IncludeCurrentRestoreTarget(path);
            if (!validated.Files.Contains(path)) throw new FileNotFoundException("保护前当前存档已消失。");
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            var digest = await HashAsync(file, MaxPayloadBytes - total, token).ConfigureAwait(false);
            total += digest.Bytes;
            result.Add(path, digest);
        }
        return result;
    }
}
