using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// Ludusavi applies retention during backup, before the new protection can be
/// locked. A blanket zero differential limit prunes unrelated unlocked children.
/// Use a per-call floor derived from the verified live mapping, never a setting.
/// </summary>
internal sealed record PreRestoreRetention(string Root, BackupCloudScope? Scope)
{
    internal int DifferentialLimit => Scope?.LargestUnlockedChain ?? 255;

    internal static async Task<PreRestoreRetention> CreateAsync(SqliteStateStore store, string gameId, string root,
        IReadOnlySet<string> versions, CancellationToken token)
    {
        if (versions.Count == 0 && (await store.GetBackupVersionsAsync(gameId, token).ConfigureAwait(false)).Count == 0)
            return new(root, null);
        var scope = await BackupCloudScope.ResolveLocalAsync(store, gameId, root, token).ConfigureAwait(false);
        if (!scope.Versions.SetEquals(versions) || scope.FullCount >= 255 || scope.LargestUnlockedChain >= 255)
            throw new InvalidOperationException("版本清单不一致或已到保留上限，无法保证保护快照不会影响原有版本。");
        return new(root, scope);
    }

    internal async Task RecheckAsync(string root, CancellationToken token)
    {
        if (root != Root) throw new InvalidOperationException("备份目录已变化，请重新预览。");
        if (Scope == null) return;
        await WaitForAvailableTimestampAsync(Scope.Versions, token).ConfigureAwait(false);
        var mapping = BackupCloudScope.SafeFile(root, Scope.Folder + "/mapping.yaml");
        if (Scope.Mapping != await File.ReadAllTextAsync(mapping, token).ConfigureAwait(false))
            throw new InvalidOperationException("核对后备份映射已变化，请刷新历史再重试。");
    }

    internal static async Task WaitForAvailableTimestampAsync(IEnumerable<string> ids, CancellationToken token)
    {
        // The CLI uses UTC seconds in version names and can overwrite an old ZIP
        // before reporting that no new ID exists. Avoid occupied and future slots.
        var now = DateTime.UtcNow;
        foreach (var id in ids)
        {
            if (!id.StartsWith("backup-", StringComparison.Ordinal) || id.Length < 23
                || !DateTime.TryParseExact(id.Substring(7, 16), "yyyyMMdd'T'HHmmss'Z'",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var timestamp)) continue;
            if (timestamp > now) throw new InvalidOperationException("已有未来时间的备份，请先核对设备时钟。");
            if (timestamp.AddSeconds(1) > now)
                await Task.Delay(timestamp.AddSeconds(1) - now + TimeSpan.FromMilliseconds(50), token).ConfigureAwait(false);
        }
        token.ThrowIfCancellationRequested();
    }
}
