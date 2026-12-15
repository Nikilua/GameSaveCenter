using System.Collections.Generic;

namespace GameSaveCenter.Contracts
{
    // Match names, drafts, prompt decisions, automation and restore readiness are independent.
    public enum ProtectionRuleState
    {
        Unverified,
        Missing,
        DiscoveryOnly,
        Ready,
        NoData,
        Failed
    }

    public sealed class ApplyRecommendedProtectionResultDto
    {
        // Preserve the original wire fields. Count means committed policies, never backups.
        public bool Updated { get; set; }
        public int Count { get; set; }
        public int FailedCount { get; set; }
        public int SkippedCount { get; set; }
        public List<string> AppliedIds { get; set; } = new List<string>();
        public List<ProtectionFailureDto> Failures { get; set; } = new List<ProtectionFailureDto>();
    }

    public sealed class ProtectionFailureDto
    {
        public string PlayniteId { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }
}
