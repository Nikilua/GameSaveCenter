using System.Buffers;
using System.Security.Cryptography;
using SharpZip = SharpCompress.Archives.Zip.ZipArchive;

namespace GameSaveCenter.Worker.Services;

/// <summary>Reads payload bytes; does not extract or execute any ZIP entry.</summary>
internal static class RestoreProtectionBytes
{
    internal const long MaxPayloadBytes = 32L * 1024 * 1024 * 1024;
    internal readonly record struct FileIdentity(long Bytes, string Sha256);

    internal static async Task<FileIdentity> HashAsync(Stream stream, long maxBytes, CancellationToken token)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        long total = 0;
        try
        {
            for (int got; (got = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) != 0;)
            {
                if (got > maxBytes - total) throw new InvalidDataException("保护档内容超过声明大小或验证上限。");
                total += got;
                sha.AppendData(buffer, 0, got);
            }
            return new(total, Convert.ToHexString(sha.GetHashAndReset()));
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    internal static async Task<Dictionary<string, FileIdentity>> ReadZipAsync(string path,
        IReadOnlyDictionary<string, string> expected, CancellationToken token)
    {
        // Central-directory membership/type was already checked against a complete native full
        // mapping. SharpCompress is needed for Ludusavi's supported Zstandard ZIPs too.
        if (expected.Count == 0 || expected.Count > ManagedRuleScope.MaximumFiles)
            throw new InvalidDataException("保护档没有可确认的完整文件清单。");
        using var archive = SharpZip.OpenArchive(path);
        var result = new Dictionary<string, FileIdentity>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long expanded = 0;
        foreach (var member in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            var name = member.Key;
            if (member.IsDirectory || name == null || !names.Add(name) || !expected.TryGetValue(name, out var original)
                || member.Size < 0 || member.Size > MaxPayloadBytes - expanded)
                throw new InvalidDataException("保护档含重复、未知或超出大小上限的条目。");
            using var content = member.OpenEntryStream();
            var digest = await HashAsync(content, member.Size, token).ConfigureAwait(false);
            if (digest.Bytes != member.Size || !result.TryAdd(original, digest))
                throw new InvalidDataException("保护档声明大小或原始文件清单不一致。");
            expanded += digest.Bytes;
        }
        if (result.Count != expected.Count) throw new InvalidDataException("保护档缺少有效文件。");
        return result;
    }

    internal static bool Match(IReadOnlyDictionary<string, FileIdentity> a, IReadOnlyDictionary<string, FileIdentity> b)
        => a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out var actual) && actual == pair.Value);
}
