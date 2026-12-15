using GameSaveCenter.Worker.Services;
using Microsoft.Data.Sqlite;

namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    private static readonly (string Category, string Table, string Column)[] RemapColumns =
    {
        ("备份归档", "backup_versions", "archive_path"),
        ("媒体归档", "media", "archive_path"),
        ("媒体原始路径", "media", "original_path"),
        ("媒体来源", "media_sources", "root_path"),
        ("游戏工具入口", "game_tool_versions", "entry_path"),
        ("游戏工具工作目录", "game_tool_versions", "working_directory"),
        ("游戏工具解析目标", "game_tool_versions", "resolved_target_path"),
        ("存档候选", "save_candidates", "path")
    };

    internal sealed record RemapRow(long RowId, string Category, string OldPath, string NewPath);

    internal static string? RemapPath(string? path, string oldRoot, string newRoot)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return null;
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!normalized.StartsWith(oldRoot, StringComparison.OrdinalIgnoreCase)) return null;
        if (normalized.Length == oldRoot.Length) return newRoot;
        if (!Path.EndsInDirectorySeparator(oldRoot) && normalized[oldRoot.Length] is not ('/' or '\\')) return null;
        var suffix = normalized[oldRoot.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Path.Combine(newRoot, suffix);
    }

    internal async Task<List<RemapRow>> PreviewRemapPathsAsync(string oldRoot, string newRoot, CancellationToken token)
    {
        await using var connection = Open();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction(deferred: true);
        return await ReadRemapAsync(connection, transaction, oldRoot, newRoot, token).ConfigureAwait(false);
    }

    private static async Task<List<RemapRow>> ReadRemapAsync(SqliteConnection connection, SqliteTransaction transaction,
        string oldRoot, string newRoot, CancellationToken token)
    {
        var result = new List<RemapRow>();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        // Rule activation is an independent, explicitly confirmed operation. Never
        // change its source path indirectly, including disabled managed rules.
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name='managed_save_rules');";
        if ((long)(await command.ExecuteScalarAsync(token).ConfigureAwait(false))! != 0)
        {
            command.CommandText = "SELECT path FROM managed_save_rules;";
            await using var rules = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            while (await rules.ReadAsync(token).ConfigureAwait(false))
                if (RemapPath(rules.GetString(0), oldRoot, newRoot) != null)
                    throw new WorkerOperationException("PATH_REMAP_RULE_CONFLICT", "迁移涉及已保存的存档规则，请先单独核对规则路径。");
        }
        // A pending recovery cannot follow a new vault root without a second,
        // explicit reconciliation decision. Never orphan the only remaining copy.
        command.CommandText = "SELECT original_path, quarantine_path, state FROM retention_quarantine_entries WHERE state<>'Deleted';";
        await using (var pending = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            while (await pending.ReadAsync(token).ConfigureAwait(false))
            {
                var original = pending.GetString(0);
                var quarantine = pending.GetString(1);
                if (RemapPath(original, oldRoot, newRoot) == null && RemapPath(quarantine, oldRoot, newRoot) == null) continue;
                if (pending.GetString(2) == "RecoveryRequired" && File.Exists(original) && !File.Exists(quarantine)) continue;
                throw new WorkerOperationException("PATH_REMAP_QUARANTINE_CONFLICT", "迁移涉及尚未处理的隔离归档，请先核对隔离账本。");
            }
        }
        foreach (var column in RemapColumns)
        {
            command.CommandText = $"SELECT rowid, {column.Column} FROM {column.Table} WHERE {column.Column} IS NOT NULL ORDER BY rowid;";
            await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
            while (await reader.ReadAsync(token).ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();
                var path = reader.GetString(1);
                var next = RemapPath(path, oldRoot, newRoot);
                if (next == null) continue;
                if (result.Count >= 100_000)
                    throw new WorkerOperationException("PATH_REMAP_TOO_LARGE", "超过十万条路径，请缩小迁移范围。本次未迁移。");
                result.Add(new RemapRow(reader.GetInt64(0), column.Category, path, next));
            }
        }
        return result;
    }

    public Task<int> RemapStoredPathsAsync(string oldRoot, string newRoot, CancellationToken token)
        => RemapStoredPathsAsync(oldRoot, newRoot, token, null, null);

    // Rebuild the plan while holding the SQLite writer lock. The exact reviewed
    // rows are the only rows updated; a collision or persistence failure rolls back.
    internal async Task<int> RemapStoredPathsAsync(string oldRoot, string newRoot, CancellationToken token,
        Action<List<RemapRow>>? validate, Action<Action>? commitSettings)
    {
        await using var connection = Open();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction();
        var rows = await ReadRemapAsync(connection, transaction, oldRoot, newRoot, token).ConfigureAwait(false);
        validate?.Invoke(rows);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        foreach (var group in rows.GroupBy(x => x.Category))
        {
            var column = RemapColumns.Single(c => c.Category == group.Key);
            var candidate = column.Table == "save_candidates";
            command.CommandText = $"UPDATE {column.Table} SET {column.Column}=$path" +
                (candidate ? ",path_key=$key" : "") +
                " WHERE rowid=$id;";
            command.Parameters.Clear();
            var path = command.Parameters.Add("$path", SqliteType.Text);
            var id = command.Parameters.Add("$id", SqliteType.Integer);
            var key = candidate ? command.Parameters.Add("$key", SqliteType.Text) : null;
            foreach (var row in group)
            {
                token.ThrowIfCancellationRequested();
                path.Value = row.NewPath;
                id.Value = row.RowId;
                if (key != null) key.Value = CandidateKey(row.NewPath);
                if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                    throw new WorkerOperationException("PATH_REMAP_STALE", "迁移范围已变化，请重新预览。");
            }
        }
        command.Parameters.Clear();
        command.CommandText = """
            INSERT INTO audit_log(audit_id,category,message,detail_json,created_utc)
            VALUES($id,'PathRemap',$summary,$detail,$utc);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$summary", $"路径迁移完成：更新 {rows.Count} 条数据库路径。");
        command.Parameters.AddWithValue("$detail", System.Text.Json.JsonSerializer.Serialize(new { oldRoot, newRoot, affectedRows = rows.Count }));
        command.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (commitSettings == null) transaction.Commit();
        else commitSettings(transaction.Commit);
        return rows.Count;
    }
}
