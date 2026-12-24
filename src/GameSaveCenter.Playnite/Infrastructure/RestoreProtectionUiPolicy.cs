using System;
using System.Collections.Generic;
using System.Linq;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.Infrastructure
{
    internal static class RestoreProtectionUiPolicy
    {
        internal static bool HasUndoCandidate(string? selectedGameId, IEnumerable<BackupVersionDto> history)
            => !string.IsNullOrWhiteSpace(selectedGameId)
                && history.Any(version => string.Equals(version.PlayniteId, selectedGameId, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(version.BackupId)
                    && (version.IsPreRestore || (version.IsReusedRestoreProtection && version.IsLocked)));

        internal static bool HasReportTarget(RestoreReportDto? report)
            => report != null && report.HasVerifiedRestoreProtection
                && !string.IsNullOrWhiteSpace(report.PlayniteId)
                && !string.IsNullOrWhiteSpace(report.PreRestoreBackupId);

        internal static bool IsExactReportTarget(RestoreReportDto report, BackupVersionPageDto page)
            => HasReportTarget(report) && page.Items.Count == 1
                && string.Equals(page.Items[0].PlayniteId, report.PlayniteId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(page.Items[0].BackupId, report.PreRestoreBackupId, StringComparison.Ordinal);
    }
}
