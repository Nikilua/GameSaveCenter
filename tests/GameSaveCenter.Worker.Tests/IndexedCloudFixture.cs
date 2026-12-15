using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Tests;

internal static class IndexedCloudFixture
{
    internal static void WriteZip(string path)
    {
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        using var stream = zip.CreateEntry("drive-C/s/test.dat").Open();
        stream.WriteByte(1);
    }

    internal static async Task<string> CreateAsync(SqliteStateStore store, WorkerOptions options, string id)
    {
        const string archive = "backup-20261215T000000Z.zip";
        var path = Directory.CreateDirectory(Path.Combine(options.LudusaviBackupDirectory, "opaque")).FullName;
        await File.WriteAllTextAsync(Path.Combine(path, "mapping.yaml"), """
            name: Synthetic
            drives: {drive-C: "C:"}
            backups:
              - name: backup-20261215T000000Z.zip
                when: "2026-12-15T00:00:00Z"
                files:
                  C:/s/test.dat: {hash: a, size: 1}
                registry: {hash: ~}
                children: []
            """);
        var file = Path.Combine(path, archive);
        WriteZip(file);
        await store.SetGameMatchAsync(id, "Synthetic", 1, "key", CancellationToken.None);
        await store.SetPolicyAsync(id, new BackupPolicyDto { UploadAfterBackup = true }, CancellationToken.None);
        await store.AddBackupVersionAsync(new BackupVersionDto
        {
            PlayniteId = id, LudusaviName = "Synthetic", BackupId = archive,
            ArchivePath = file, CreatedUtc = DateTime.UtcNow
        }, "{}", CancellationToken.None);
        return file;
    }
}
