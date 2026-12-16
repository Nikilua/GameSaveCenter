using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.ViewModels;

// Keep the 100-row display budget independent of scan, prompt and decision scope.
public sealed partial class DashboardViewModel
{
    private const int CandidatePageSize = 100;
    private SaveCandidatePageDto candidatePage = new SaveCandidatePageDto();
    private string candidatePageGameId = string.Empty;
    private bool CanPageCandidates => !IsBusy && !IsWorkerOffline && saveDetailsState != WorkspaceDataState.Loading
        && CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(candidatePageGameId);
    private bool CanChangeCandidate => CanPageCandidates && SelectedCandidate != null && IsSelectedGame(SelectedCandidate.PlayniteId);
    private bool CanDecideCandidate => CanChangeCandidate && SelectedCandidate.Status is "Pending" or "Review";

    public ICommand TogglePendingCandidatesCommand { get; }
    public ICommand ToggleIgnoredCandidatesCommand { get; }
    public ICommand RestoreIgnoredCandidateCommand { get; }
    public ICommand NextCandidatesCommand { get; }
    public ICommand PreviousCandidatesCommand { get; }

    public bool SupportsPendingCandidates => candidatePage?.SupportsPendingOnly == true;
    public string CandidatePendingFilterLabel => candidatePage.PendingOnly ? "查看全部"
        : $"查看待处理 ({candidatePage.Counts.Pending + candidatePage.Counts.Review})";
    public string CandidateFilterLabel => candidatePage.IgnoredOnly ? "查看全部" : $"查看已忽略 ({candidatePage.Counts.Rejected})";
    public string CandidatePageSummary => string.IsNullOrEmpty(candidatePageGameId) ? "尚未读取候选" :
        (candidatePage.PendingOnly ? "待处理 · " : candidatePage.IgnoredOnly ? "已忽略 · " : "全部 · ") +
        $"待确认 {candidatePage.Counts.Pending} · 待核对 {candidatePage.Counts.Review} · " +
        (candidatePage.Total == 0 ? "共 0 条" : $"{candidatePage.Offset + 1}–{candidatePage.Offset + candidatePage.Items.Count} / {candidatePage.Total}");

    public string SavePathNextStep
    {
        get
        {
            var game = gamePicker?.SelectedGame;
            var id = game?.PlayniteId;
            var hasCurrentIdentity = !string.IsNullOrWhiteSpace(id);
            var counts = hasCurrentIdentity && string.Equals(id, candidatePageGameId, StringComparison.OrdinalIgnoreCase)
                ? candidatePage?.Counts : null;
            var hasDrafts = hasCurrentIdentity && string.Equals(id, managedRulesGameId, StringComparison.OrdinalIgnoreCase)
                && ManagedRules.Any(rule => !rule.Enabled && string.Equals(rule.State, "Draft", StringComparison.OrdinalIgnoreCase));
            return SavePathWorkspaceGuidance.Describe(game, counts, hasDrafts);
        }
    }

    private void NotifySavePathSelectionDisplays()
    {
        OnPropertyChanged(nameof(SavePathNextStep));
        OnPropertyChanged(nameof(SaveCandidateEmptyText));
    }

    private Task<SaveCandidatePageDto> RequestCandidatePageAsync(string gameId, int offset, bool ignoredOnly, bool pendingOnly, CancellationToken token)
        => plugin.RequestAsync<SaveCandidatePageDto>(MessageTypes.ListSaveCandidatePage, new SaveCandidateQueryDto
        {
            PlayniteId = gameId, IgnoredOnly = ignoredOnly, PendingOnly = pendingOnly,
            Offset = Math.Max(0, offset), Limit = CandidatePageSize
        }, cancellationToken: token);

    private void ResetCandidatePage()
    {
        candidatePage = new SaveCandidatePageDto();
        candidatePageGameId = string.Empty;
        NotifyCandidatePage();
    }

    private void ApplyCandidatePage(string gameId, SaveCandidatePageDto page)
    {
        candidatePage = page;
        candidatePageGameId = gameId;
        Replace(SaveCandidates, page.Items, SnapshotComparers.SaveCandidate);
        NotifyCandidatePage();
    }

    private void NotifyCandidatePage()
    {
        OnPropertyChanged(nameof(SupportsPendingCandidates));
        OnPropertyChanged(nameof(CandidatePendingFilterLabel));
        OnPropertyChanged(nameof(CandidateFilterLabel));
        OnPropertyChanged(nameof(CandidatePageSummary));
        NotifySavePathSelectionDisplays();
    }

    private async Task NavigateCandidatesAsync(int offset, bool ignoredOnly, bool pendingOnly)
    {
        var id = candidatePageGameId;
        var generation = Interlocked.Read(ref detailsLoadGeneration);
        var page = await RequestCandidatePageAsync(id, offset, ignoredOnly, pendingOnly, CancellationToken.None);
        ApplyOnUi(() =>
        {
            if (!IsCurrentDetailsLoad(id, CancellationToken.None, generation, WorkspaceKind.Saves)) return;
            var previous = SelectedCandidate;
            ApplyCandidatePage(id, page);
            SelectedCandidate = RestoreSaveCandidateSelection(SaveCandidates, previous)!;
            // Paging a candidate list cannot clear a stale backup-history error.
            if (saveDetailsState is WorkspaceDataState.Ready or WorkspaceDataState.Empty)
                CompleteSaveDetailsLoad();
            RaiseCommandStates();
        });
    }

    private Task RestoreIgnoredCandidateAsync()
        => ChangeCandidateStatusAsync(MessageTypes.RestoreIgnoredSavePath, "已撤销忽略，候选回到待确认，不会自动启用备份。");

    private async Task ChangeCandidateStatusAsync(string message, string confirmation)
    {
        var candidate = SelectedCandidate;
        if (candidate == null || !IsSelectedGame(candidate.PlayniteId)) return;
        await plugin.RequestAsync<object>(message, new AcceptSavePathRequestDto
        {
            PlayniteId = candidate.PlayniteId, Path = candidate.Path
        });
        if (!IsSelectedGame(candidate.PlayniteId) || CurrentWorkspace != WorkspaceKind.Saves) return;
        await ReloadAfterCandidateChangeAsync(candidate.PlayniteId, confirmation);
    }

    private async Task ReloadAfterCandidateChangeAsync(string gameId, string confirmation)
    {
        // Scans/decisions can finish without a task-feed event. Update the unpaged home
        // count even when the user has turned off dashboard polling.
        ConfirmSuccess(confirmation);
        if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(gameId))
            await LoadDetailsAsync(expectedGameId: gameId);
        try
        {
            await RefreshDashboardAsync(false, false);
            if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(gameId))
                StatusMessage = confirmation;
        }
        catch (OperationCanceledException) { /* A newer dashboard request owns the snapshot. */ }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Candidate decision succeeded but the library snapshot could not be refreshed.");
            if (CurrentWorkspace == WorkspaceKind.Saves && IsSelectedGame(gameId))
                StatusMessage = confirmation + "；全库概览尚未更新。";
        }
    }
}
