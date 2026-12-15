using GameSaveCenter.Contracts;
using Microsoft.Data.Sqlite;

namespace GameSaveCenter.Worker.Persistence;

// Keep the archive title after removing the last source. Restore and history
// must not switch to a new title on the next descriptor refresh or game rename.
internal sealed record ManagedRuleSet(string GameId, string Title, bool Synthetic, long Revision,
    List<ManagedSaveRuleDto> Rules);

public sealed partial class SqliteStateStore
{
    internal async Task<ManagedRuleSet?> GetManagedRulesAsync(string gameId, CancellationToken token)
    {
        await using var db = Open();
        await db.OpenAsync(token).ConfigureAwait(false);
        using var command = db.CreateCommand();
        command.CommandText = @"SELECT g.title,g.synthetic,g.revision,r.path,r.recursive,r.enabled
            FROM managed_save_games g LEFT JOIN managed_save_rules r ON r.playnite_id=g.playnite_id
            WHERE g.playnite_id=$id ORDER BY r.path_key;";
        command.Parameters.AddWithValue("$id", gameId);
        using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        ManagedRuleSet? set = null;
        while (await reader.ReadAsync(token).ConfigureAwait(false))
        {
            set ??= new(gameId, reader.GetString(0), reader.GetBoolean(1), reader.GetInt64(2), new());
            if (!reader.IsDBNull(3)) set.Rules.Add(new()
            {
                Path = reader.GetString(3), Recursive = reader.GetBoolean(4), Enabled = reader.GetBoolean(5),
                State = reader.GetBoolean(5) ? "Enabled" : "Disabled"
            });
        }
        return set;
    }

    internal async Task<List<string>> GetAcceptedPathsAsync(string gameId, CancellationToken token)
    {
        await using var db = Open();
        await db.OpenAsync(token).ConfigureAwait(false);
        using var command = db.CreateCommand();
        command.CommandText = @"SELECT path FROM save_candidates WHERE playnite_id=$id COLLATE NOCASE AND status='Accepted' ORDER BY path_key;";
        command.Parameters.AddWithValue("$id", gameId);
        var paths = new List<string>();
        using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false)) paths.Add(reader.GetString(0));
        return paths;
    }

    internal async Task CommitManagedRuleAsync(ManagedRuleSet set, ManagedSaveRuleRequestDto change, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var db = Open(SqliteCacheMode.Private);
            await db.OpenAsync(token).ConfigureAwait(false);
            using var transaction = db.BeginTransaction();
            using var command = db.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$id", set.GameId);
            command.Parameters.AddWithValue("$title", set.Title);
            command.Parameters.AddWithValue("$revision", set.Revision);
            command.Parameters.AddWithValue("$synthetic", set.Synthetic);
            command.Parameters.AddWithValue("$path", change.Path);
            command.Parameters.AddWithValue("$key", CandidateKey(change.Path));
            command.Parameters.AddWithValue("$recursive", change.Recursive);
            command.CommandText = set.Revision == 0
                ? @"INSERT INTO managed_save_games(playnite_id,title,synthetic,revision)
                    SELECT $id,$title,$synthetic,1 FROM games WHERE playnite_id=$id
                    AND COALESCE(ludusavi_name,'')=CASE WHEN $synthetic THEN '' ELSE $title END;"
                : @"UPDATE managed_save_games SET revision=revision+1 WHERE playnite_id=$id AND revision=$revision AND title=$title;";
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                throw new InvalidOperationException("游戏匹配或规则已变化，请重新核对。");

            command.CommandText = change.Action switch
            {
                "Enable" => @"INSERT INTO managed_save_rules(playnite_id,path,path_key,recursive,enabled)
                    SELECT $id,$path,$key,$recursive,1 WHERE NOT EXISTS(
                        SELECT 1 FROM save_candidates WHERE playnite_id=$id COLLATE NOCASE AND path_key=$key AND status='Rejected')
                    ON CONFLICT(playnite_id,path_key) DO UPDATE SET recursive=excluded.recursive,enabled=1,path=excluded.path;",
                "Disable" => "UPDATE managed_save_rules SET enabled=0 WHERE playnite_id=$id AND path_key=$key;",
                "Remove" => "DELETE FROM managed_save_rules WHERE playnite_id=$id AND path_key=$key;",
                _ => throw new ArgumentException("未知规则操作。")
            };
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1)
                throw new InvalidOperationException("规则已变更或候选已被忽略，请刷新。");
            if (change.Action == "Enable")
            {
                command.CommandText = @"UPDATE save_candidates SET status='Accepted' WHERE playnite_id=$id COLLATE NOCASE
                    AND path_key=$key AND status IN ('Pending','Review');";
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            transaction.Commit();
            InvalidateProtectionEvidence(set.GameId);
        }
        finally { _writeGate.Release(); }
    }
}
