namespace GameSaveCenter.Contracts;

/// <summary>Requests best-effort cancellation of one safe, read-only IPC request.</summary>
public sealed class CancelReadRequestDto
{
    public string RequestId { get; set; } = string.Empty;
}

public sealed class CancelReadRequestResultDto
{
    /// <summary>True when cancellation reached an active or just-arriving safe read.</summary>
    public bool Accepted { get; set; }
}
