namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    // An old claim on a vault must survive a later catalogue rematch. Check both the
    // canonical rule and the persisted archive path, not display names or ID prefixes.
    internal async Task<bool> HasOtherBackupOwnerAsync(string id, string name, string folder, CancellationToken token)
    {
        await using var connection = Open();
        await connection.OpenAsync(token).ConfigureAwait(false);
        var command = connection.CreateCommand();
        command.CommandText = @"SELECT DISTINCT ludusavi_name, archive_path FROM backup_versions
                                WHERE playnite_id <> $id;";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
        {
            if (string.Equals(name, reader.GetString(0), StringComparison.OrdinalIgnoreCase)) return true;
            if (reader.IsDBNull(1) || !Path.IsPathFullyQualified(reader.GetString(1))) continue;
            var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(reader.GetString(1)));
            if (path.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
