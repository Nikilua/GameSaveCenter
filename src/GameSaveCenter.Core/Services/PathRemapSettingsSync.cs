using System;
using System.IO;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Core.Services;

/// <summary>Merge only committed Worker root changes into the current plugin settings.</summary>
public static class PathRemapSettingsSync
{
    // Do not undo a directory edit made while the migration was running. If
    // persistence fails, keep the amended in-memory roots so a quick action
    // cannot send the pre-migration settings back to the Worker.
    public static bool Apply(PathRemapResultDto result, WorkerSettingsDto current,
        Action<string> setSave, Action<string> setMedia, Action persist)
    {
        var changed = false;
        var skipped = false;
        void Merge(PathRemapDirectoryChangeDto? change, string path, Action<string> set)
        {
            if (change == null) return;
            if (Same(path, change.NewPath)) return;
            if (string.IsNullOrWhiteSpace(change.NewPath) || !Same(path, change.OldPath))
            {
                skipped = true;
                return;
            }
            set(change.NewPath);
            changed = true;
        }

        Merge(result.SaveDirectoryChange, current.LudusaviBackupDirectory, setSave);
        Merge(result.MediaDirectoryChange, current.MediaArchiveDirectory, setMedia);
        if (changed) persist();
        return !skipped;
    }

    private static bool Same(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second)) return false;
        string Normalize(string value) => Path.GetFullPath(Environment.ExpandEnvironmentVariables(value))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(Normalize(first), Normalize(second), StringComparison.OrdinalIgnoreCase);
    }
}
