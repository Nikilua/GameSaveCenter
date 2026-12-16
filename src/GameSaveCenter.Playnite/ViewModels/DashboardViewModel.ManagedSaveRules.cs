using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.ViewModels;

public sealed partial class DashboardViewModel
{
    private string managedRulesGameId = string.Empty;
    private ManagedSaveRuleDto? managedRule;
    private bool includeRuleChildren;
    private bool includeCandidateChildren;
    private string managedRuleStatus = "展开后刷新，核对已启用的目录和历史草稿。";
    public IReadOnlyList<ManagedSaveRuleDto> ManagedRules { get; private set; } = Array.Empty<ManagedSaveRuleDto>();
    public ManagedSaveRuleDto? SelectedManagedRule
    {
        get => managedRule;
        set
        {
            SetValue(ref managedRule, value);
            IncludeRuleChildren = value?.Recursive == true;
            RaiseCommandStates();
        }
    }

    public string ManagedRuleStatus { get => managedRuleStatus; private set => SetValue(ref managedRuleStatus, value); }
    public bool IncludeRuleChildren { get => includeRuleChildren; set => SetValue(ref includeRuleChildren, value); }
    public bool IncludeCandidateChildren { get => includeCandidateChildren; set => SetValue(ref includeCandidateChildren, value); }
    public ICommand AddManagedRuleCommand { get; private set; } = null!;
    public ICommand RefreshManagedRulesCommand { get; private set; } = null!;
    public ICommand EnableManagedRuleCommand { get; private set; } = null!;
    public ICommand DisableManagedRuleCommand { get; private set; } = null!;
    public ICommand RemoveManagedRuleCommand { get; private set; } = null!;

    private bool CanEditManagedRule => CanPageCandidates && IsSelectedGame(managedRulesGameId) && SelectedManagedRule != null;
    private void InitializeManagedRuleCommands()
    {
        AddManagedRuleCommand = new RelayCommand(_ => Run(AddManagedRuleAsync), _ => CanPageCandidates);
        RefreshManagedRulesCommand = new RelayCommand(_ => Run(RefreshManagedRulesAsync), _ => CanPageCandidates);
        EnableManagedRuleCommand = new RelayCommand(_ => Run(() => ReviewRuleAsync(managedRulesGameId,
            SelectedManagedRule!.Path, IncludeRuleChildren)), _ => CanEditManagedRule);
        DisableManagedRuleCommand = new RelayCommand(_ => Run(() => StopRuleAsync("Disable")),
            _ => CanEditManagedRule && SelectedManagedRule!.Enabled);
        RemoveManagedRuleCommand = new RelayCommand(_ => Run(() => StopRuleAsync("Remove")),
            _ => CanEditManagedRule && SelectedManagedRule!.State != "Draft");
    }

    private void ClearManagedRules()
    {
        managedRulesGameId = string.Empty;
        ManagedRules = Array.Empty<ManagedSaveRuleDto>();
        OnPropertyChanged(nameof(ManagedRules));
        OnPropertyChanged(nameof(SavePathNextStep));
        SelectedManagedRule = null;
        IncludeCandidateChildren = false;
        ManagedRuleStatus = "刷新查看当前游戏的规则和待核对草稿。";
    }

    private async Task RefreshManagedRulesAsync()
    {
        var id = SelectedGame?.PlayniteId ?? string.Empty;
        if (id.Length == 0) return;
        var generation = Interlocked.Read(ref detailsLoadGeneration);
        var list = await plugin.RequestAsync<ManagedSaveRuleResultDto>(MessageTypes.InspectSaveRules,
            new ManagedSaveRuleRequestDto { PlayniteId = id, Action = "List" }, TimeSpan.FromMinutes(15));
        ApplyOnUi(() =>
        {
            if (!IsCurrentDetailsLoad(id, CancellationToken.None, generation, WorkspaceKind.Saves) || list.PlayniteId != id) return;
            var prior = SelectedManagedRule?.Path;
            managedRulesGameId = id;
            ManagedRules = list.Rules;
            OnPropertyChanged(nameof(ManagedRules));
            OnPropertyChanged(nameof(SavePathNextStep));
            SelectedManagedRule = ManagedRules.FirstOrDefault(x => string.Equals(x.Path, prior, StringComparison.OrdinalIgnoreCase))
                ?? ManagedRules.FirstOrDefault();
            ManagedRuleStatus = list.Summary.Length > 0 ? list.Summary : ManagedRules.Count == 0
                ? "尚无自定义规则。选择候选目录，预览后确认启用。" : $"共 {ManagedRules.Count} 条。旧草稿需核对后才能启用。";
        });
    }

    private Task AddManagedRuleAsync()
    {
        var id = SelectedGame?.PlayniteId ?? string.Empty;
        var generation = Interlocked.Read(ref detailsLoadGeneration);
        var folder = plugin.PlayniteApi.Dialogs.SelectFolder();
        return string.IsNullOrWhiteSpace(folder) || !IsCurrentDetailsLoad(id, CancellationToken.None, generation, WorkspaceKind.Saves)
            ? Task.CompletedTask : ReviewRuleAsync(id, folder, IncludeRuleChildren);
    }

    private Task AcceptCandidateAsync()
    {
        var candidate = SelectedCandidate;
        return candidate == null || !IsSelectedGame(candidate.PlayniteId) ? Task.CompletedTask
            : ReviewRuleAsync(candidate.PlayniteId, candidate.Path, IncludeCandidateChildren);
    }

    private async Task ReviewRuleAsync(string id, string path, bool recursive)
    {
        var generation = Interlocked.Read(ref detailsLoadGeneration);
        bool Current() => IsCurrentDetailsLoad(id, CancellationToken.None, generation, WorkspaceKind.Saves);
        var request = new ManagedSaveRuleRequestDto { PlayniteId = id, Path = path, Recursive = recursive, Action = "Preview" };
        var preview = await plugin.RequestAsync<ManagedSaveRuleResultDto>(MessageTypes.InspectSaveRules, request, TimeSpan.FromMinutes(15));
        if (!Current() || preview.PlayniteId != id) return;
        if (!preview.Success) { StatusMessage = ManagedRuleStatus = preview.Summary; return; }
        var rule = preview.Rules.Single(x => x.State == "Preview");
        if (!await plugin.ConfirmAsync("确认启用自定义存档规则",
            $"{SelectedGame.Name}\n{rule.Path}\n{rule.Display}\n\n{preview.Summary}", "启用规则", "取消") || !Current()) return;
        request.Action = "Enable";
        request.Confirmation = preview.Confirmation;
        var saved = await plugin.RequestAsync<ManagedSaveRuleResultDto>(MessageTypes.ChangeSaveRule, request, TimeSpan.FromMinutes(15));
        if (!Current() || saved.PlayniteId != id) return;
        if (!saved.Success) { StatusMessage = ManagedRuleStatus = saved.Summary; return; }
        BackupPreview = new BackupPreviewDto();
        var run = rule.FileCount > 0 && await plugin.ConfirmAsync("规则已启用",
            $"现在备份“{SelectedGame.Name}”吗？将重新扫描全部有效规则。选择“暂不备份”会保留规则，不创建本次版本。",
            "立即备份", "暂不备份");
        if (!Current()) return;
        if (run) await BackupSelectedAsync();
        else
        {
            await RefreshCoreAsync(false);
            if (!IsSelectedGame(id) || CurrentWorkspace != WorkspaceKind.Saves) return;
            await LoadDetailsAsync(expectedGameId: id);
            if (IsSelectedGame(id)) StatusMessage = "已保留规则，未创建本次备份。";
        }
        if (IsSelectedGame(id) && CurrentWorkspace == WorkspaceKind.Saves) await RefreshManagedRulesAsync();
    }

    private async Task StopRuleAsync(string action)
    {
        var id = managedRulesGameId;
        var rule = SelectedManagedRule;
        var generation = Interlocked.Read(ref detailsLoadGeneration);
        bool Current() => IsCurrentDetailsLoad(id, CancellationToken.None, generation, WorkspaceKind.Saves);
        if (rule == null || !Current()) return;
        var label = action == "Disable" ? "停用" : "移除";
        if (!await plugin.ConfirmAsync(label + "自定义规则", $"{rule.Path}\n仅停止该规则的后续采集，不删除存档或历史版本。其他规则仍可能包含此路径。", label, "取消") || !Current()) return;
        var result = await plugin.RequestAsync<ManagedSaveRuleResultDto>(MessageTypes.ChangeSaveRule,
            new ManagedSaveRuleRequestDto { PlayniteId = id, Path = rule.Path, Action = action });
        if (!Current() || result.PlayniteId != id) return;
        if (!result.Success) { StatusMessage = ManagedRuleStatus = result.Summary; return; }
        BackupPreview = new BackupPreviewDto();
        await RefreshCoreAsync(false);
        if (!IsSelectedGame(id) || CurrentWorkspace != WorkspaceKind.Saves) return;
        await RefreshManagedRulesAsync();
        if (IsSelectedGame(id)) StatusMessage = result.Summary;
    }
}
