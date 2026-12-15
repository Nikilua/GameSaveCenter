using System.Text.Json;
using GameSaveCenter.Contracts;
using Microsoft.Data.Sqlite;

namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    internal static string NormalizeCandidatePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var expanded = Environment.ExpandEnvironmentVariables(path);
        if (!Path.IsPathFullyQualified(expanded))
            throw new ArgumentException("存档候选必须是绝对路径。", nameof(path));
        // TrimEndingDirectorySeparator preserves drive roots (C:\ is not C:).
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded));
    }

    private static string CandidateKey(string path) => NormalizeCandidatePath(path).ToUpperInvariant();

    private sealed record LegacyCandidate(string Id, string Game, string Path, string Key, string Status);

    private static async Task EnsureSaveCandidateSchemaAsync(SqliteConnection connection, CancellationToken token)
    {
        await EnsureColumnAsync(connection, "save_candidates", "path_key", "TEXT", token).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM save_candidates WHERE path_key IS NULL);";
        if (Convert.ToInt64(await command.ExecuteScalarAsync(token).ConfigureAwait(false)) != 0)
        {
            // Historical scans changed created_utc too. The newest evidence is useful,
            // but its timestamp does not tell us which manual decision was last.
            var rows = new List<LegacyCandidate>();
            command.CommandText = @"SELECT candidate_id,playnite_id,path,status FROM save_candidates
                                    ORDER BY created_utc DESC, candidate_id DESC;";
            await using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(token).ConfigureAwait(false))
                {
                    var path = reader.GetString(2);
                    var status = reader.GetString(3).ToUpperInvariant() switch
                    {
                        "IGNORED" or "REJECTED" => "Rejected",
                        "ACCEPTED" => "Accepted",
                        "PENDING" => "Pending",
                        _ => "Review"
                    };
                    string key;
                    try
                    {
                        path = NormalizeCandidatePath(path);
                        key = path.ToUpperInvariant();
                    }
                    catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
                    {
                        // Do not resolve an old relative path against the Worker's working directory.
                        key = "unresolved:" + path.ToUpperInvariant();
                        status = "Review";
                    }
                    rows.Add(new(reader.GetString(0), reader.GetString(1), path, key, status));
                }
            }

            foreach (var group in rows.GroupBy(row => (row.Game.ToUpperInvariant(), row.Key)))
            {
                var latest = group.First();
                var decisions = group.Select(row => row.Status).Where(status => status != "Pending").Distinct().ToList();
                var decision = decisions.Count == 0 ? "Pending"
                    : decisions.Count == 1 && decisions[0] is "Accepted" or "Rejected" ? decisions[0] : "Review";
                // Keep the original rows for manual recovery of ambiguous legacy choices.
                if (group.Count() > 1 || decision == "Review")
                {
                    command.CommandText = @"CREATE TABLE IF NOT EXISTS save_candidate_legacy AS
                        SELECT * FROM save_candidates WHERE 0;";
                    await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    foreach (var row in group)
                    {
                        command.Parameters.Clear();
                        command.Parameters.AddWithValue("$id", row.Id);
                        command.CommandText = "INSERT INTO save_candidate_legacy SELECT * FROM save_candidates WHERE candidate_id=$id;";
                        if (row.Id != latest.Id) command.CommandText += "DELETE FROM save_candidates WHERE candidate_id=$id;";
                        await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    }
                }
                command.Parameters.Clear();
                command.CommandText = "UPDATE save_candidates SET path=$path,path_key=$key,status=$status WHERE candidate_id=$id;";
                command.Parameters.AddWithValue("$id", latest.Id);
                command.Parameters.AddWithValue("$path", latest.Path);
                command.Parameters.AddWithValue("$key", latest.Key);
                command.Parameters.AddWithValue("$status", decision);
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }
        }
        command.Parameters.Clear();
        command.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS ux_save_candidate_game_key ON save_candidates(playnite_id COLLATE NOCASE,path_key);";
        await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        transaction.Commit();
    }

    public sealed record CandidateWrite(string Status, bool IsNew);

    public async Task<CandidateWrite> AddSaveCandidateAsync(string playniteId, string path, double score, string reasonsJson, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playniteId);
        var normalized = NormalizeCandidatePath(path);
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var connection = Open(SqliteCacheMode.Private);
            await connection.OpenAsync(token).ConfigureAwait(false);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            // Competing Workers can only return one insert; an existing choice is never overwritten.
            command.CommandText = @"
INSERT INTO save_candidates(candidate_id,playnite_id,path,path_key,score,reasons_json,status,created_utc)
VALUES($id,$game,$path,$key,$score,$reasons,'Pending',$utc)
ON CONFLICT(playnite_id COLLATE NOCASE,path_key) DO UPDATE SET
 score=excluded.score, reasons_json=excluded.reasons_json, created_utc=excluded.created_utc
RETURNING status,candidate_id=$id;";
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
            command.Parameters.AddWithValue("$game", playniteId);
            command.Parameters.AddWithValue("$path", normalized);
            command.Parameters.AddWithValue("$key", normalized.ToUpperInvariant());
            command.Parameters.AddWithValue("$score", score);
            command.Parameters.AddWithValue("$reasons", reasonsJson);
            command.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
            CandidateWrite result;
            await using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
            {
                if (!await reader.ReadAsync(token).ConfigureAwait(false)) throw new InvalidOperationException("未能记录存档候选。");
                result = new(reader.GetString(0), reader.GetBoolean(1));
            }
            transaction.Commit();
            return result;
        }
        finally { _writeGate.Release(); }
    }

    public Task<bool> SetSaveCandidateStatusAsync(string playniteId, string path, string status, CancellationToken token)
        => ChangeCandidateDecisionAsync(playniteId, path, status, token, null);

    // Stage draft bytes before acquiring the writer lock. The publish operation
    // must not run when the user has since rejected or moved the candidate.
    internal async Task<bool> ChangeCandidateDecisionAsync(string playniteId, string path, string status,
        CancellationToken token, Action? publishDraft)
    {
        if (status is not ("Accepted" or "Rejected" or "Pending")) throw new ArgumentException(nameof(status));
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var connection = Open(SqliteCacheMode.Private);
            await connection.OpenAsync(token).ConfigureAwait(false);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"UPDATE save_candidates SET status=$status
                WHERE playnite_id=$game COLLATE NOCASE AND path_key=$key
                AND (($status='Pending' AND status='Rejected')
                  OR ($status<>'Pending' AND status IN ('Pending','Review')));";
            command.Parameters.AddWithValue("$game", playniteId);
            command.Parameters.AddWithValue("$key", CandidateKey(path));
            command.Parameters.AddWithValue("$status", status);
            if (await command.ExecuteNonQueryAsync(token).ConfigureAwait(false) != 1) return false;
            token.ThrowIfCancellationRequested();
            publishDraft?.Invoke();
            transaction.Commit();
            return true;
        }
        finally { _writeGate.Release(); }
    }

    internal async Task<HashSet<string>> GetKnownCandidatePathsAsync(string playniteId, CancellationToken token)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var connection = Open(SqliteCacheMode.Private);
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT path FROM save_candidates WHERE playnite_id=$game COLLATE NOCASE;";
        command.Parameters.AddWithValue("$game", playniteId);
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false)) result.Add(reader.GetString(0));
        return result;
    }

    public async Task<SaveCandidateCountsDto> GetSaveCandidateCountsAsync(string playniteId, CancellationToken token)
    {
        await using var connection = Open(SqliteCacheMode.Private);
        await connection.OpenAsync(token).ConfigureAwait(false);
        return await ReadCandidateCountsAsync(connection, null, playniteId, token).ConfigureAwait(false);
    }

    private static async Task<SaveCandidateCountsDto> ReadCandidateCountsAsync(SqliteConnection connection,
        SqliteTransaction? transaction, string game, CancellationToken token)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT COUNT(*) FILTER(WHERE status='Pending'), COUNT(*) FILTER(WHERE status='Review'),
            COUNT(*) FILTER(WHERE status='Accepted'), COUNT(*) FILTER(WHERE status='Rejected')
            FROM save_candidates WHERE playnite_id=$game COLLATE NOCASE;";
        command.Parameters.AddWithValue("$game", game);
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        await reader.ReadAsync(token).ConfigureAwait(false);
        return new() { Pending = reader.GetInt32(0), Review = reader.GetInt32(1), Accepted = reader.GetInt32(2), Rejected = reader.GetInt32(3) };
    }

    public async Task<List<SavePathCandidateDto>> GetSaveCandidatesAsync(string playniteId, CancellationToken token)
        => (await GetSaveCandidatePageAsync(new() { PlayniteId = playniteId }, token).ConfigureAwait(false)).Items;

    public async Task<SaveCandidatePageDto> GetSaveCandidatePageAsync(SaveCandidateQueryDto query, CancellationToken token)
    {
        await using var connection = Open(SqliteCacheMode.Private);
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction(deferred: true);
        var counts = await ReadCandidateCountsAsync(connection, transaction, query.PlayniteId, token).ConfigureAwait(false);
        // Preserve the established ignored scope even for mixed-version/ambiguous requests.
        var pendingOnly = query.PendingOnly && !query.IgnoredOnly;
        var total = query.IgnoredOnly ? counts.Rejected
            : pendingOnly ? counts.Pending + counts.Review
            : counts.Pending + counts.Review + counts.Accepted + counts.Rejected;
        var limit = Math.Clamp(query.Limit, 1, 100);
        var offset = Math.Clamp(query.Offset, 0, Math.Max(0, total - 1) / limit * limit);
        var page = new SaveCandidatePageDto
        {
            Counts = counts, Total = total, Offset = offset, IgnoredOnly = query.IgnoredOnly,
            SupportsPendingOnly = true, PendingOnly = pendingOnly
        };
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"SELECT path,score,reasons_json,status FROM save_candidates
            WHERE playnite_id=$game COLLATE NOCASE AND ($ignored=0 OR status='Rejected')
            AND ($pending=0 OR status IN ('Pending','Review'))
            ORDER BY CASE status WHEN 'Pending' THEN 0 WHEN 'Review' THEN 1 WHEN 'Accepted' THEN 2 ELSE 3 END,
                     score DESC,path_key LIMIT $limit OFFSET $offset;";
        command.Parameters.AddWithValue("$game", query.PlayniteId);
        command.Parameters.AddWithValue("$ignored", query.IgnoredOnly);
        command.Parameters.AddWithValue("$pending", pendingOnly);
        command.Parameters.AddWithValue("$limit", limit);
        command.Parameters.AddWithValue("$offset", offset);
        await using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(token).ConfigureAwait(false))
                page.Items.Add(new()
                {
                    PlayniteId = query.PlayniteId, Path = reader.GetString(0), Score = reader.GetDouble(1),
                    Reasons = JsonSerializer.Deserialize<List<string>>(reader.IsDBNull(2) ? "[]" : reader.GetString(2), _json) ?? new(),
                    Status = reader.GetString(3)
                });
        }
        transaction.Commit();
        return page;
    }
}
