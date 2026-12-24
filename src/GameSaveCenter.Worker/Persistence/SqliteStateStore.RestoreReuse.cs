using Microsoft.Data.Sqlite;

namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    internal sealed record RestoreReuseEvent(string OperationId, string BackupId, string Digest, DateTime StartedUtc);

    internal const string ReusedProtectionPredicate = @"EXISTS(
        SELECT 1 FROM restore_reuse_events r WHERE r.playnite_id=backup_versions.playnite_id
        AND r.backup_id=backup_versions.backup_id AND r.state IN ('Writing','Applied'))";

    internal async Task<RestoreReuseEvent> ArmRestoreReuseAsync(string gameId, string backupId, string digest, CancellationToken token)
    {
        var registered = new RestoreReuseEvent(Guid.NewGuid().ToString("N"), backupId, digest, DateTime.UtcNow);
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await connection.OpenAsync(token).ConfigureAwait(false);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$backup", backupId);
            command.CommandText = "UPDATE backup_versions SET is_locked=1 WHERE playnite_id=$game AND backup_id=$backup;";
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                throw new InvalidDataException("保护档已经不在当前游戏的索引中。");
            command.Parameters.AddWithValue("$operation", registered.OperationId);
            command.Parameters.AddWithValue("$digest", digest);
            command.Parameters.AddWithValue("$utc", registered.StartedUtc.ToString("O"));
            command.CommandText = @"INSERT INTO restore_reuse_events(operation_id,playnite_id,backup_id,archive_sha,started_utc,state)
VALUES($operation,$game,$backup,$digest,$utc,'Writing');";
            await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            transaction.Commit();
            return registered;
        }
        finally { _writeGate.Release(); }
    }

    internal async Task FinishRestoreReuseAsync(RestoreReuseEvent active, bool applied, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await connection.OpenAsync(token).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE restore_reuse_events SET state=$state WHERE operation_id=$operation AND state='Writing';";
            command.Parameters.AddWithValue("$state", applied ? "Applied" : "RolledBack");
            command.Parameters.AddWithValue("$operation", active.OperationId);
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                throw new InvalidDataException("恢复保护的写入记录无法完成。");
        }
        finally { _writeGate.Release(); }
    }

    internal Task<RestoreReuseEvent?> GetLatestRestoreReuseAsync(string gameId, string? backupId, CancellationToken token)
        => ReadRestoreReuseAsync(gameId, backupId, token);

    private async Task<RestoreReuseEvent?> ReadRestoreReuseAsync(string gameId, string? backupId, CancellationToken token)
    {
        await using var connection = Open();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT operation_id,backup_id,archive_sha,started_utc FROM restore_reuse_events
WHERE playnite_id=$game AND ($backup IS NULL OR backup_id=$backup) AND state IN ('Writing','Applied')
ORDER BY started_utc DESC,operation_id DESC LIMIT 1;";
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$backup", backupId is null ? DBNull.Value : backupId);
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        return await reader.ReadAsync(token).ConfigureAwait(false)
            ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                DateTime.Parse(reader.GetString(3), null, System.Globalization.DateTimeStyles.RoundtripKind))
            : null;
    }
}
