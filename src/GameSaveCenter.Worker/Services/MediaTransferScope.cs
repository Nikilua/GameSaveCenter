using System.Security.Cryptography;
using System.Text;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// A title is never an ownership key. New captures use stable IDs; legacy files stay at
/// their recorded paths and are selected individually, including after a rename.
/// Never scan an archive directory to infer ownership or copy an unfiltered directory.
/// </summary>
internal static class MediaTransferScope
{
    internal const string InvalidScope = "MEDIA_SCOPE_UNCERTAIN";
    internal const string Deferred = "MEDIA_UPLOAD_DEFERRED";
    internal const string PolicyPaused = "MEDIA_POLICY_PAUSED";

    private static string Key(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw Uncertain("缺少游戏标识。");
        return Guid.TryParse(id, out var guid) ? guid.ToString("N")
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id))).ToLowerInvariant();
    }

    internal static string LocalRoot(string root, string id) => Path.Combine(root, "_ById", Key(id));
    internal static string RemoteRoot(string id) => Path.Combine(Environment.MachineName, "Media", "_ById", Key(id));

    internal static async Task RequirePermissionAsync(WorkerOptions options, SqliteStateStore store,
        RcloneClient client, string id, CancellationToken token, bool automaticRetry, bool respectWindow)
    {
        var policy = await store.GetPolicyAsync(id, token).ConfigureAwait(false);
        if (!policy.UploadAfterBackup || !options.EnableCloudUpload || options.SafeModeEnabled
            || !client.IsConfigured)
            throw new WorkerOperationException(PolicyPaused, "媒体云端传输已暂停，请核对游戏上传策略、云端设置与安全模式。");
        if ((automaticRetry && options.CloudUploadQueuePaused) || (respectWindow && !CloudUploadWindowPolicy.IsAllowed(
                DateTime.UtcNow, options.CloudUploadAllowedStartMinute, options.CloudUploadAllowedEndMinute)))
            throw new WorkerOperationException(Deferred, "等待云端队列恢复或进入允许时段。");
    }

    internal static async Task<ProcessResult> TransferAsync(WorkerOptions options, SqliteStateStore store,
        RcloneClient client, string id, bool verify, CancellationToken token, bool automaticRetry = false, bool respectWindow = false)
    {
        await RequirePermissionAsync(options, store, client, id, token, automaticRetry, respectWindow).ConfigureAwait(false);
        if (!Path.IsPathFullyQualified(options.MediaArchiveDirectory)) throw Uncertain("未配置完整的媒体归档路径。");
        var root = Path.GetFullPath(options.MediaArchiveDirectory);
        var ownedRoot = LocalRoot(root, id);
        var remote = RemoteRoot(id);
        var files = await store.GetMediaTransferFilesAsync(id, token).ConfigureAwait(false);
        if (files.Count == 0) throw Uncertain("没有可确认归属的媒体记录。");
        var current = new List<string>();
        var legacy = new List<string>();
        var handles = new List<FileStream>();
        try
        {
            foreach (var item in files)
            {
                token.ThrowIfCancellationRequested();
                if (item.Owners != 1 || !Path.IsPathFullyQualified(item.Path)) throw Uncertain("归档路径不唯一或不完整。");
                var full = Path.GetFullPath(item.Path);
                var relative = Path.GetRelativePath(root, full);
                var parts = relative.Split(Path.DirectorySeparatorChar);
                if (parts.Length < 2 || parts[0] == ".." || Path.IsPathRooted(relative)
                    || parts[0].Equals("_Inbox", StringComparison.OrdinalIgnoreCase))
                    throw Uncertain("媒体不在已归类的归档范围内。");
                if (parts[0].Equals("_ById", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts.Length < 4 || !parts[1].Equals(Key(id), StringComparison.OrdinalIgnoreCase)
                        || parts[2] is not ("Screenshots" or "Clips"))
                        throw Uncertain("媒体目录与游戏标识不符。");
                    current.Add(Path.GetRelativePath(ownedRoot, full));
                }
                else legacy.Add(relative);

                // Do not hash through a link. Hold read-only handles until rclone exits;
                // on Windows this also prevents replacement, deletion or a concurrent writer.
                for (var path = full; path != null; path = Path.GetDirectoryName(path))
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        throw Uncertain("媒体路径包含重解析点。");
                var file = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read,
                    65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                handles.Add(file);
                if (file.Length != item.Size || !string.Equals(
                    Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false)),
                    item.Hash, StringComparison.OrdinalIgnoreCase))
                    throw Uncertain("媒体内容与归档索引不符。");
            }

            async Task Recheck(CancellationToken ct)
            {
                if (!files.SequenceEqual(await store.GetMediaTransferFilesAsync(id, ct).ConfigureAwait(false))
                    || !string.Equals(root, Path.GetFullPath(options.MediaArchiveDirectory), StringComparison.Ordinal))
                    throw Uncertain("传输准备期间媒体归属或归档目录已改变。");
                await RequirePermissionAsync(options, store, client, id, ct, automaticRetry, respectWindow).ConfigureAwait(false);
            }

            ProcessResult? result = null;
            if (legacy.Count > 0)
            {
                result = await client.TransferFilesAsync(root, Path.Combine(remote, "Legacy"), legacy,
                    verify, token, Recheck).ConfigureAwait(false);
                if (!result.Success) return result;
            }
            if (current.Count > 0)
                result = await client.TransferFilesAsync(ownedRoot, remote, current, verify, token, Recheck).ConfigureAwait(false);
            if (result == null) throw Uncertain("媒体清单为空。");
            if (result.Success && !files.SequenceEqual(await store.GetMediaTransferFilesAsync(id, token).ConfigureAwait(false)))
                throw Uncertain("传输期间媒体归属已改变，未提升云端状态。");
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidDataException)
        {
            throw new WorkerOperationException(InvalidScope, "无法确认媒体归档范围，已暂停传输并保留原件。", ex.Message, ex);
        }
        finally
        {
            foreach (var file in handles) await file.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static WorkerOperationException Uncertain(string reason) =>
        new(InvalidScope, "无法确认媒体归档范围，已暂停传输并保留原件。" + reason);
}
