using System;
using System.Linq;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.ViewModels;

public sealed partial class DashboardViewModel
{
    private string? retentionPreviewGameId;
    private bool RetentionPreviewMatchesSelection
        => retentionPreviewGameId is string id && IsSelectedGame(id);

    public string SavePolicySourceDisplay => SelectedGame switch
    {
        null => "请先选择游戏",
        { HasExplicitBackupPolicy: true } => "此游戏单独设置",
        { HasExplicitBackupPolicy: false } => "使用默认设置 · 备份间隔跟随全局",
        _ => "策略来源尚未核实"
    };

    // The form edits a draft in SelectedGame.Policy; the heading describes what
    // the Worker already uses, not settings that have yet to be saved.
    public string SavePolicyEffectiveAnomalyDisplay => selectedGamePolicyBaseline?.AnomalyProtectionLevel is BackupAnomalyProtectionLevel level
        ? "异常保护 · " + (BackupAnomalyProtectionOptions.FirstOrDefault(x => x.Value == level)?.Display ?? "未知")
        : "异常保护尚未读取";

    public string SavePolicyLastStartedDisplay => SelectedGame?.LastStartedBackupUtc is DateTime time
        ? $"最近开始的备份任务 · {time.ToLocalTime():yyyy-MM-dd HH:mm} · {SavePolicyTaskStateDisplay(SelectedGame.LastStartedBackupState)}"
        : "最近开始的备份任务 · 暂无可显示的执行记录";

    public string SavePolicyLastStartedHelp => SelectedGame?.LastStartedBackupUtc is DateTime time
        ? TimeDisplayFormatter.Full(time) + " · " + SavePolicyTaskStateDisplay(SelectedGame.LastStartedBackupState)
        : "只统计当前游戏开始过的备份任务，包括开始后检查失败的任务；不是成功写出版本的时间。";

    public bool SavePolicyHasUnreadyAutomaticProtection => SelectedGame is { ProtectionSuspended: false }
        && selectedGamePolicyBaseline is { Enabled: true } saved
        && (saved.BackupOnGameStop || saved.BackupDuringPlay)
        && SelectedGame.ProtectionRule != ProtectionRuleState.Ready;

    public string SavePolicyLibraryReleaseDisplay => string.IsNullOrWhiteSpace(RetentionSimulation.PreviewId)
        ? "—" : RetentionSimulation.EstimatedReleaseDisplay;

    private void NotifyV3SavePolicyContext()
    {
        OnPropertyChanged(nameof(SavePolicySourceDisplay));
        OnPropertyChanged(nameof(SavePolicyEffectiveAnomalyDisplay));
        OnPropertyChanged(nameof(SavePolicyLastStartedDisplay));
        OnPropertyChanged(nameof(SavePolicyLastStartedHelp));
        OnPropertyChanged(nameof(SavePolicyHasUnreadyAutomaticProtection));
        NotifyV3SavePolicyRetention();
    }

    private void NotifyV3SavePolicyRetention()
    {
        OnPropertyChanged(nameof(LastRetentionPreview));
        OnPropertyChanged(nameof(RetentionSummary));
    }

    private static string SavePolicyTaskStateDisplay(TaskState? state) => state switch
    {
        TaskState.Running => "执行中",
        TaskState.Succeeded => "成功",
        TaskState.Failed => "失败",
        TaskState.Cancelled => "已取消",
        TaskState.WaitingForUser => "等待确认",
        TaskState.Queued => "等待中",
        _ => "状态未知"
    };
}
