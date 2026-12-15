using System.Collections.Generic;

namespace GameSaveCenter.Contracts;

/// <summary>Totals across all pages; Review is a legacy conflict, not a new scan hit.</summary>
public sealed class SaveCandidateCountsDto
{
    public int Pending { get; set; }
    public int Accepted { get; set; }
    public int Rejected { get; set; }
    public int Review { get; set; }
}

public sealed class SaveCandidateQueryDto
{
    public string PlayniteId { get; set; } = string.Empty;
    public bool IgnoredOnly { get; set; }
    /// <summary>Undecided Pending and legacy Review rows; never implies an enabled rule.</summary>
    public bool PendingOnly { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; } = 100;
}

public sealed class SaveCandidatePageDto
{
    // Old Workers ignore the request flag and return all rows. Never label that page as filtered.
    public bool SupportsPendingOnly { get; set; }
    public SaveCandidateCountsDto Counts { get; set; } = new SaveCandidateCountsDto();
    public bool IgnoredOnly { get; set; }
    /// <summary>Undecided Pending and legacy Review rows; never implies an enabled rule.</summary>
    public bool PendingOnly { get; set; }
    public int Offset { get; set; }
    public int Total { get; set; }
    public List<SavePathCandidateDto> Items { get; set; } = new List<SavePathCandidateDto>();
}

public sealed class SaveCandidateScanDto
{
    public int HitCount { get; set; }
    public int NewCount { get; set; }
    public int PendingCount { get; set; }
    public List<SavePathCandidateDto> Candidates { get; set; } = new List<SavePathCandidateDto>();
}
