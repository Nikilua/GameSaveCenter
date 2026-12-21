using System.IO.Compression;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// A single Ludusavi mapping and its complete chain of full and differential payloads.
/// The Playnite display name never participates in resolving a directory. Only an exact
/// mapping/index agreement may authorize copying bytes, even on a manual retry.
/// </summary>
internal sealed record BackupCloudScope(
    string Folder, string Game, string Mapping, IReadOnlyList<string> Files, IReadOnlySet<string> Versions)
{
    internal int FullCount { get; private init; }
    internal int LargestUnlockedChain { get; private init; }
    internal const string Invalid = "CLOUD_BACKUP_SCOPE_UNSAFE";
    internal const string Paused = "CLOUD_POLICY_PAUSED";
    internal const string QueuePaused = "CLOUD_QUEUE_PAUSED";
    internal const string OutsideWindow = "CLOUD_OUTSIDE_ALLOWED_WINDOW";
    private Dictionary<string, Dictionary<string, long?>> ZipMembers { get; init; } = new(StringComparer.Ordinal);
    private readonly HashSet<string> nativeLocks = new(StringComparer.Ordinal);
    internal bool IsVersionNativelyLocked(string version) => nativeLocks.Contains(version);
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> fileOnlyFullZips = new(StringComparer.Ordinal);
    private const int MaxMappingLength = 8 * 1024 * 1024;

    internal IReadOnlyDictionary<string, string> GetFileOnlyFullZipPaths(string version)
        => fileOnlyFullZips.TryGetValue(version, out var files) && files.Count > 0
            ? files.ToDictionary(kv => kv.Key, kv => Path.IsPathFullyQualified(kv.Value)
                ? ManagedRuleScope.ExactPath(kv.Value) : throw new InvalidDataException("保护档原路径不明确。"), StringComparer.OrdinalIgnoreCase)
            : throw new InvalidDataException("复用只支持文件清单完整的独立 ZIP；不接受增量、简单目录或注册表。");

    private static WorkerOperationException Ambiguous(string detail) =>
        new(Invalid, "无法确认单游戏归档范围，已暂停云端操作。请核对匹配、映射和历史索引。", detail);

    internal static async Task<string> UniqueMatchAsync(SqliteStateStore store, string id, CancellationToken token)
    {
        var matches = await store.GetGameMatchesAsync(token).ConfigureAwait(false);
        if (!matches.TryGetValue(id, out var match) || string.IsNullOrWhiteSpace(match.Name) ||
            matches.Any(x => !x.Key.Equals(id, StringComparison.OrdinalIgnoreCase) &&
                             x.Value.Name.Equals(match.Name, StringComparison.OrdinalIgnoreCase)))
            throw Ambiguous("未匹配游戏或多个游戏共用同一 Ludusavi 规则。");
        return match.Name;
    }

    internal static void RequireGlobal(WorkerOptions options, RcloneClient rclone)
    {
        if (options.SafeModeEnabled || !options.EnableCloudUpload || !rclone.IsConfigured || !WorkerOptions.IsValidDeviceId(options.DeviceId))
            throw new WorkerOperationException(Paused, "云端上传已关闭、暂停或尚未配置。");
        if (!CloudUploadWindowPolicy.IsAllowed(DateTime.UtcNow, options.CloudUploadAllowedStartMinute, options.CloudUploadAllowedEndMinute))
            throw new WorkerOperationException(OutsideWindow, "当前不在云端允许上传时段，已延后。");
    }

    internal static async Task RequireAllowedAsync(SqliteStateStore store, WorkerOptions options,
        RcloneClient rclone, string id, CancellationToken token, bool background)
    {
        if (!(await store.GetPolicyAsync(id, token).ConfigureAwait(false)).UploadAfterBackup)
            throw new WorkerOperationException(Paused, "此游戏已关闭云端上传。");
        RequireGlobal(options, rclone);
        if (background && options.CloudUploadQueuePaused)
            throw new WorkerOperationException(QueuePaused, "后台重试已暂停，恢复后将继续。");
    }

    internal static async Task<ProcessResult> TransferAsync(SqliteStateStore store, WorkerOptions options,
        RcloneClient rclone, string id, bool verify, CancellationToken token,
        Func<string, string, CancellationToken, Task<ProcessResult>>? checkHook = null, bool background = false)
    {
        await RequireAllowedAsync(store, options, rclone, id, token, background).ConfigureAwait(false);
        var root = options.LudusaviBackupDirectory;
        var remote = Path.Combine(options.DeviceStorageKey, "Saves");
        var destination = options.RcloneDestination;
        try
        {
            var scope = await ResolveLocalAsync(store, id, root, token).ConfigureAwait(false);
            async Task RecheckAsync(CancellationToken ct)
            {
                var current = await UniqueMatchAsync(store, id, ct).ConfigureAwait(false);
                await RequireAllowedAsync(store, options, rclone, id, ct, background).ConfigureAwait(false);
                if (current != scope.Game || root != options.LudusaviBackupDirectory ||
                    destination != options.RcloneDestination || remote != Path.Combine(options.DeviceStorageKey, "Saves") ||
                    scope.Mapping != File.ReadAllText(SafeFile(root, scope.Files[0])))
                    throw Ambiguous("等待传输期间，映射、设备或存档路径发生变化。");
            }
            if (verify && checkHook != null)
            {
                await RecheckAsync(token).ConfigureAwait(false);
                return await checkHook(root, remote, token).ConfigureAwait(false);
            }
            return await rclone.TransferFilesAsync(root, remote, scope.Files, verify, token, RecheckAsync)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            throw Ambiguous(ex.Message);
        }
    }

    internal static async Task<BackupCloudScope> ResolveLocalAsync(SqliteStateStore store, string id, string root, CancellationToken token)
    {
        var game = await UniqueMatchAsync(store, id, token).ConfigureAwait(false);
        var rows = await store.GetBackupVersionsAsync(id, token).ConfigureAwait(false);
        if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root) || rows.Count == 0) throw Ambiguous("缺少本地归档索引。");
        string? folder = null;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.LudusaviName != game || !Path.IsPathFullyQualified(row.ArchivePath) || !names.Add(row.BackupId))
                throw Ambiguous("索引归属不明确。");
            var directory = row.BackupId == "." ? row.ArchivePath : Path.GetDirectoryName(row.ArchivePath);
            if (directory == null || (row.BackupId != "." && Path.GetFileName(row.ArchivePath) != row.BackupId))
                throw Ambiguous("版本标识与索引路径不符。");
            var key = Path.GetRelativePath(root, directory);
            RequireSegment(key);
            folder ??= key;
            if (folder != key) throw Ambiguous("同一游戏存在多个映射目录。");
        }
        if (await store.HasOtherBackupOwnerAsync(id, game, Path.Combine(root, folder!), token).ConfigureAwait(false))
            throw Ambiguous("其他游戏也索引了该存档目录。");
        var path = SafeFile(root, folder + "/mapping.yaml");
        if (new FileInfo(path).Length > MaxMappingLength) throw Ambiguous("映射文件过大。");
        var scope = Parse(folder!, await File.ReadAllTextAsync(path, token).ConfigureAwait(false));
        if (scope.Game != game || !scope.Versions.SetEquals(names)) throw Ambiguous("映射和本地历史版本不一致。");
        scope.ValidatePayloads(root, token);
        return scope;
    }

    // Central-directory membership and sizes are checked even for ZSTD zip files.
    // This is an ownership boundary, not a substitute for restore-time hash checks.
    internal void ValidatePayloads(string root, CancellationToken token)
    {
        foreach (var file in Files)
        {
            token.ThrowIfCancellationRequested();
            var path = SafeFile(root, file);
            if ((file.Count(c => c == '/') == 1 || file.Count(c => c == '/') == 2) &&
                file.EndsWith("/registry.reg", StringComparison.Ordinal) &&
                File.Exists(Path.ChangeExtension(path, ".yaml")))
                throw Ambiguous("新旧注册表文件共存，无法确认所属版本。");
            if (!ZipMembers.TryGetValue(file, out var expected)) continue;
            using var zip = ZipFile.OpenRead(path);
            var remaining = new Dictionary<string, long?>(expected, StringComparer.Ordinal);
            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (!remaining.Remove(entry.FullName, out var size) || (size.HasValue && entry.Length != size.Value) ||
                    ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 ||
                    (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                    throw Ambiguous("ZIP 成员、大小或类型与存档映射不符。");
            }
            if (remaining.Count != 0) throw Ambiguous("ZIP 缺少映射中的文件。");
        }
    }

    internal static string SafeFile(string root, string relative)
    {
        if (!Path.IsPathFullyQualified(root)) throw Ambiguous("必须使用绝对备份路径。");
        var current = Path.GetFullPath(root);
        for (var directory = new DirectoryInfo(current); directory != null; directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw Ambiguous("备份目录含重解析点。");
        foreach (var part in relative.Split('/'))
        {
            RequireSegment(part);
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw Ambiguous("备份路径含重解析点。");
        }
        if (!File.Exists(current)) throw Ambiguous("存档映射或依赖文件缺失。");
        return current;
    }

    internal static void RequireSegment(string part)
    {
        if (string.IsNullOrWhiteSpace(part) || part.Any(char.IsControl) ||
            part.IndexOfAny("<>:\"/\\|?*".ToCharArray()) >= 0 || part.EndsWith('.') || part.EndsWith(' '))
            throw Ambiguous("存档路径段无效。");
    }

    internal static BackupCloudScope Parse(string folder, string yaml)
    {
        RequireSegment(folder);
        if (yaml.Length > MaxMappingLength) throw Ambiguous("映射文件过大。");
        try
        {
            // Ludusavi writes plain, acyclic YAML. Reject references and pathological nesting
            // before loading the representation graph (also rejects duplicate mapping keys).
            var parser = new Parser(new StringReader(yaml));
            var depth = 0;
            while (parser.MoveNext())
            {
                if (parser.Current is AnchorAlias || parser.Current is NodeEvent node && !node.Anchor.IsEmpty)
                    throw Ambiguous("不接受 YAML 引用。");
                if ((parser.Current is MappingStart or SequenceStart) && ++depth > 20)
                    throw Ambiguous("映射层级过深。");
                if (parser.Current is MappingEnd or SequenceEnd) depth--;
            }
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode map ||
                Value(map, "backups") is not YamlSequenceNode backups || Value(map, "drives") is not YamlMappingNode drives)
                throw Ambiguous("无法解析 Ludusavi 映射。");
            var game = Text(Value(map, "name"));
            var versions = new HashSet<string>(StringComparer.Ordinal);
            var members = new Dictionary<string, Dictionary<string, long?>>(StringComparer.Ordinal);
            var locks = new HashSet<string>(StringComparer.Ordinal);
            var fileOnly = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            var files = new List<string> { folder + "/mapping.yaml" };
            var unique = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            void Add(string path)
            {
                foreach (var part in path.Split('/')) RequireSegment(part);
                if (!unique.Add(path)) throw Ambiguous("存在碰撞的相对路径。");
                files.Add(path);
            }

            void Payload(YamlMappingNode entry, bool full)
            {
                var version = Text(Value(entry, "name"));
                if (version != ".") RequireSegment(version);
                if ((!full && version == ".") || (version != "." && !version.StartsWith("backup-", StringComparison.Ordinal)) ||
                    !versions.Add(version) || Value(entry, "files") is not YamlMappingNode entries)
                    throw Ambiguous("版本或文件清单无效。");
                if (Value(entry, "locked") is YamlScalarNode { Value: "true" }) locks.Add(version);
                var zip = version.EndsWith(".zip", StringComparison.Ordinal);
                var prefix = version == "." ? folder : folder + "/" + version;
                var expected = new Dictionary<string, long?>(StringComparer.OrdinalIgnoreCase);
                var originals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var completeFileOnly = zip && full;
                if (zip)
                {
                    Add(prefix);
                    members.Add(prefix, expected);
                }
                void Include(string member, long? size)
                {
                    foreach (var part in member.Split('/')) RequireSegment(part);
                    if (zip)
                    {
                        if (!expected.TryAdd(member, size)) throw Ambiguous("压缩包内路径冲突。");
                    }
                    else Add(prefix + "/" + member);
                }
                foreach (var pair in entries.Children)
                {
                    if (pair.Value is YamlScalarNode deleted && IsNull(deleted))
                    {
                        completeFileOnly = false;
                        continue;
                    }
                    if (pair.Value is not YamlMappingNode metadata ||
                        !long.TryParse(Text(Value(metadata, "size")), System.Globalization.NumberStyles.None,
                            System.Globalization.CultureInfo.InvariantCulture, out var size))
                        throw Ambiguous("文件元数据无效。");
                    var original = Text(pair.Key).Replace('\\', '/');
                    var slash = original.IndexOf('/');
                    if (slash < 0 || original.StartsWith("//", StringComparison.Ordinal)) throw Ambiguous("无法拆分原始文件路径。");
                    var drive = original[..slash];
                    var matches = drives.Children.Where(x => x.Value is YamlScalarNode scalar &&
                        string.Equals(scalar.Value, drive, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (matches.Count != 1) throw Ambiguous("缺少唯一驱动器映射。");
                    var driveKey = Text(matches[0].Key);
                    RequireSegment(driveKey);
                    if (!driveKey.StartsWith("drive-", StringComparison.Ordinal)) throw Ambiguous("驱动器映射无效。");
                    var member = driveKey + "/" + original[(slash + 1)..];
                    Include(member, size);
                    if (completeFileOnly) originals.Add(member, original);
                }
                if (Value(entry, "registry") is YamlMappingNode registry &&
                    Value(registry, "hash") is YamlScalarNode hash && !IsNull(hash))
                {
                    // Ludusavi v0.31.0 writes registry.reg; never guess an older registry.yaml.
                    Include("registry.reg", null);
                    completeFileOnly = false;
                }
                var registryField = Value(entry, "registry");
                var isEmptyRegistry = registryField switch
                {
                    null => true,
                    YamlScalarNode empty => IsNull(empty),
                    YamlMappingNode state => state.Children.Count == 0 || state.Children.Count == 1
                        && Value(state, "hash") is YamlScalarNode registryHash && IsNull(registryHash),
                    _ => false
                };
                completeFileOnly &= isEmptyRegistry;
                if (completeFileOnly && originals.Count == expected.Count)
                    fileOnly.Add(version, originals);
            }
            var largestUnlockedChain = 0;
            foreach (var node in backups.Children)
            {
                if (node is not YamlMappingNode full || Value(full, "children") is not YamlSequenceNode children)
                    throw Ambiguous("无法确认增量依赖。");
                Payload(full, true);
                var unlocked = 0;
                foreach (var child in children.Children)
                {
                    if (child is not YamlMappingNode diff) throw Ambiguous("增量归档格式无效。");
                    Payload(diff, false);
                    if (Value(diff, "locked") is not YamlScalarNode { Value: "true" }) unlocked++;
                }
                largestUnlockedChain = Math.Max(largestUnlockedChain, unlocked);
            }
            if (files.Count < 2) throw Ambiguous("传输清单为空。");
            var result = new BackupCloudScope(folder, game, yaml, files, versions) { ZipMembers = members,
                FullCount = backups.Children.Count, LargestUnlockedChain = largestUnlockedChain };
            foreach (var verified in fileOnly) result.fileOnlyFullZips.Add(verified.Key, verified.Value);
            result.nativeLocks.UnionWith(locks);
            return result;
        }
        catch (Exception ex) when (ex is YamlException or ArgumentException or InvalidOperationException or FormatException)
        {
            throw Ambiguous(ex.Message);
        }
    }

    private static bool IsNull(YamlScalarNode node) => node.Style == ScalarStyle.Plain &&
        (node.Value is null or "" or "~" or "null" or "Null" or "NULL");
    private static YamlNode? Value(YamlMappingNode node, string key) =>
        node.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;
    private static string Text(YamlNode? node) =>
        node is YamlScalarNode scalar && !string.IsNullOrWhiteSpace(scalar.Value) ? scalar.Value : throw Ambiguous("映射字段缺失。");
}
