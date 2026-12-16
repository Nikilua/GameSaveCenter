using System;

namespace GameSaveCenter.Playnite.HostAuditSeeder;

/// <summary>Classifies what the hosted audit observed, never authorizing production restore.</summary>
public static class BackupSmokeRestoreConfirmationGate
{
    public enum Observation
    {
        DialogNotReady,
        WrongDialog,
        SelectionChanged,
        TargetControlNotReady,
        TargetNotBound,
        WorkerPreviewUnknown,
        TargetMismatch,
        ExactTarget
    }

    public static Observation Observe(bool buttonsReady, string? title, string? buttonLabel, bool selectionMatches,
        bool targetControlReady, string? displayedPath, string expectedPath)
    {
        if (!buttonsReady) return Observation.DialogNotReady;
        if (title != "GameSaveCenter 安全恢复" || buttonLabel != "开始安全恢复") return Observation.WrongDialog;
        if (!selectionMatches) return Observation.SelectionChanged;
        if (!targetControlReady) return Observation.TargetControlNotReady;
        if (string.IsNullOrWhiteSpace(displayedPath)) return Observation.TargetNotBound;
        var normalized = displayedPath!.Trim().Replace('/', '\\').TrimEnd('\\');
        if (normalized == "目标目录未知") return Observation.WorkerPreviewUnknown;
        return string.Equals(normalized, expectedPath, StringComparison.OrdinalIgnoreCase)
            ? Observation.ExactTarget : Observation.TargetMismatch;
    }
}
