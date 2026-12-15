using System.Collections.Generic;

namespace GameSaveCenter.Contracts;

public sealed class ManagedSaveRuleDto
{
    public string Path { get; set; } = string.Empty;
    public bool Recursive { get; set; }
    public bool Enabled { get; set; }
    public string State { get; set; } = "Draft";
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string Display => $"{(Recursive ? "含子目录" : "仅本层")} · " + (State switch
    {
        "Ready" => $"已启用，可备份 · {FileCount} 个文件 · {TotalBytes:N0} B",
        "NoData" => "已启用，暂无文件",
        "Disabled" => "已停用",
        "Error" => "核对失败：" + Detail,
        "Preview" => $"待确认 · {FileCount} 个文件 · {TotalBytes:N0} B",
        _ => "待核对，未启用"
    });
}

public sealed class ManagedSaveRuleRequestDto
{
    public string PlayniteId { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool Recursive { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Confirmation { get; set; } = string.Empty;
}

public sealed class ManagedSaveRuleResultDto
{
    public string PlayniteId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string Confirmation { get; set; } = string.Empty;
    public List<ManagedSaveRuleDto> Rules { get; set; } = new List<ManagedSaveRuleDto>();
}
