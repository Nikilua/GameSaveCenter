using GameSaveCenter.Contracts;

namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    // One statement gives all four tiles the same SQLite read snapshot. Keep the candidate
    // count independent: joining paths to versions would multiply both totals.
    public async Task<LibraryBackupTotalsDto> GetLibraryBackupTotalsAsync(CancellationToken token)
    {
        await using var connection = Open();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT COUNT(DISTINCT b.playnite_id COLLATE NOCASE), COUNT(*), COALESCE(SUM(b.total_bytes), 0),
       (SELECT COUNT(*) FROM save_candidates s
        WHERE s.status IN ('Pending', 'Review')
          AND EXISTS (SELECT 1 FROM games g WHERE g.playnite_id = s.playnite_id))
FROM backup_versions b
WHERE EXISTS (SELECT 1 FROM games g WHERE g.playnite_id = b.playnite_id);";
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        await reader.ReadAsync(token).ConfigureAwait(false);
        return new LibraryBackupTotalsDto
        {
            BackedUpGames = reader.GetInt64(0),
            Versions = reader.GetInt64(1),
            IndexedBytes = reader.GetInt64(2),
            CandidatesToReview = reader.GetInt64(3)
        };
    }
}
