using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private const int MediaPageSize = 200;
        private const int MediaComparisonClassificationHandoffLimit = 200;
        private bool mediaComparisonWorkspaceOpen;
        private int mediaComparisonCandidateDirection = 1;
        private string mediaComparisonHandoffStatus = "比较意见仅供本次会话使用；需显式生成归类预览。关闭比较不会执行操作。";
        private MediaComparisonOpinionTracker mediaComparisonOpinionTracker = new MediaComparisonOpinionTracker();
        private MediaComparisonOpinionTracker MediaComparisonOpinions
            => mediaComparisonOpinionTracker ?? (mediaComparisonOpinionTracker = new MediaComparisonOpinionTracker());

        public ObservableCollection<MediaItemDto> MediaComparisonItems => mediaComparisonSelection.Items;
        public string MediaComparisonSummary => mediaComparisonSelection.Summary;
        public string MediaComparisonStatus => mediaComparisonSelection.Status;
        public string MediaComparisonOpinionSummary => MediaComparisonOpinions.Summary;
        public string MediaComparisonHandoffStatus => mediaComparisonHandoffStatus;
        public string MediaComparisonFirstOpinionDisplay => GetMediaComparisonOpinionDisplay(0);
        public string MediaComparisonSecondOpinionDisplay => GetMediaComparisonOpinionDisplay(1);
        public bool MediaComparisonWorkspaceOpen => mediaComparisonWorkspaceOpen;
        public string MediaComparisonWorkspaceToggleLabel => mediaComparisonWorkspaceOpen ? "收起对比" : "展开对比";
        public bool CanNavigatePreviousMediaComparisonCandidate => CanNavigateMediaComparisonCandidate(-1);
        public bool CanNavigateNextMediaComparisonCandidate => CanNavigateMediaComparisonCandidate(1);
        public string MediaComparisonCandidateNavigationDisplay
        {
            get
            {
                if (mediaComparisonSelection.Items.Count != MediaComparisonSelection.MaximumItems)
                    return "先加入两张截图，再切换右侧候选。";

                var candidates = GetLoadedMediaComparisonResults();
                var referenceId = mediaComparisonSelection.Items[0].MediaId;
                var rightId = mediaComparisonSelection.Items[1].MediaId;
                var navigableOrder = candidates.Where(item => item.Kind == MediaKind.Screenshot
                    && !string.Equals(item.MediaId, referenceId, StringComparison.OrdinalIgnoreCase)).ToList();
                var index = navigableOrder.FindIndex(item => string.Equals(item.MediaId, rightId, StringComparison.OrdinalIgnoreCase));
                var count = mediaComparisonCandidateNavigator.CountCandidates(candidates, referenceId);
                return index >= 0
                    ? $"当前筛选结果 · {index + 1} / {navigableOrder.Count}"
                    : count > 0
                        ? $"当前 B 不在筛选结果 · {count} 张候选"
                        : "当前筛选结果没有其他可用截图";
            }
        }

        private void AddSelectedMediaToComparison(object? value)
        {
            var selected = (value as IList)?
                .Cast<object>()
                .OfType<MediaItemDto>()
                .Cast<MediaItemDto?>()
                .ToArray();

            mediaComparisonSelection.Add(selected);
            mediaComparisonCandidateNavigator.ResetUnavailable();
            if (mediaComparisonSelection.Items.Count == MediaComparisonSelection.MaximumItems)
                mediaComparisonWorkspaceOpen = true;
            OnPropertyChanged(nameof(MediaComparisonSummary));
            OnPropertyChanged(nameof(MediaComparisonStatus));
            OnPropertyChanged(nameof(MediaComparisonWorkspaceOpen));
            OnPropertyChanged(nameof(MediaComparisonWorkspaceToggleLabel));
            RaiseMediaComparisonCandidateStateChanged();
            RaiseCommandStates();
        }

        private void ClearMediaComparison()
        {
            mediaComparisonSelection.Clear();
            mediaComparisonCandidateNavigator.ResetUnavailable();
            MediaComparisonOpinions.Reset();
            mediaComparisonHandoffStatus = "比较已清空；本次意见已清除，没有执行归类或忽略。";
            mediaComparisonSelection.SetStatus(mediaComparisonHandoffStatus);
            mediaComparisonWorkspaceOpen = false;
            OnPropertyChanged(nameof(MediaComparisonSummary));
            OnPropertyChanged(nameof(MediaComparisonStatus));
            OnPropertyChanged(nameof(MediaComparisonWorkspaceOpen));
            OnPropertyChanged(nameof(MediaComparisonWorkspaceToggleLabel));
            RaiseMediaComparisonCandidateStateChanged();
            RaiseCommandStates();
        }

        private bool CanNavigateMediaComparisonCandidate(int direction)
            => mediaComparisonSelection.Items.Count == MediaComparisonSelection.MaximumItems
                && mediaComparisonCandidateNavigator.CanMove(
                    GetLoadedMediaComparisonResults(),
                    mediaComparisonSelection.Items[1].MediaId,
                    mediaComparisonSelection.Items[0].MediaId,
                    direction);

        private void NavigateMediaComparisonCandidate(int direction)
        {
            if (mediaComparisonSelection.Items.Count != MediaComparisonSelection.MaximumItems)
                return;

            var candidates = GetLoadedMediaComparisonResults();
            var reference = mediaComparisonSelection.Items[0];
            var current = mediaComparisonSelection.Items[1];
            if (!TryReplaceMediaComparisonCandidate(candidates, current.MediaId, reference.MediaId, direction, out var candidate, out var skipped))
            {
                mediaComparisonSelection.SetStatus(skipped > 0
                    ? $"已跳过 {skipped} 张缺失或失效图片；当前筛选结果没有更多可切换候选。"
                    : direction > 0 ? "已到当前筛选结果末尾。" : "已到当前筛选结果开头。");
                OnPropertyChanged(nameof(MediaComparisonStatus));
                RaiseMediaComparisonCandidateStateChanged();
                return;
            }

            var selectedCandidate = candidate!;
            var status = skipped > 0
                ? $"已跳过 {skipped} 张缺失或失效图片；右侧已切换为 {selectedCandidate.FileName}，左侧参考图保持不变。"
                : null;
            if (status != null) mediaComparisonSelection.SetStatus(status);
            mediaComparisonCandidateDirection = direction;
            OnPropertyChanged(nameof(MediaComparisonStatus));
            RaiseMediaComparisonCandidateStateChanged();
        }

        internal void HandleMediaComparisonCandidatePreviewFailure(string? failedMediaId)
        {
            if (mediaComparisonSelection.Items.Count != MediaComparisonSelection.MaximumItems
                || string.IsNullOrWhiteSpace(failedMediaId)
                || !string.Equals(mediaComparisonSelection.Items[1].MediaId, failedMediaId, StringComparison.OrdinalIgnoreCase))
                return;

            var failed = mediaComparisonSelection.Items[1];
            var reference = mediaComparisonSelection.Items[0];
            mediaComparisonCandidateNavigator.MarkUnavailable(failedMediaId);
            var candidates = GetLoadedMediaComparisonResults();
            var replaced = TryReplaceMediaComparisonCandidate(
                candidates, failedMediaId, reference.MediaId, mediaComparisonCandidateDirection, out var replacement, out _);
            var fallbackDirection = mediaComparisonCandidateDirection > 0 ? -1 : 1;
            if (!replaced)
                replaced = TryReplaceMediaComparisonCandidate(candidates, failedMediaId, reference.MediaId, fallbackDirection, out replacement, out _);

            if (replaced && replacement != null)
            {
                var message = $"右侧候选 {failed.FileName} 载入失败，已跳过并切换到 {replacement.FileName}；左侧参考图保持不变。";
                mediaComparisonSelection.SetStatus(message);
            }
            else
            {
                mediaComparisonSelection.SetStatus($"右侧候选 {failed.FileName} 载入失败，当前已加载筛选结果中没有其他可用截图。左侧参考图保持不变。可以调整筛选或重新加载媒体列表后继续。");
            }

            OnPropertyChanged(nameof(MediaComparisonStatus));
            RaiseMediaComparisonCandidateStateChanged();
        }

        private bool TryReplaceMediaComparisonCandidate(
            IReadOnlyList<MediaItemDto> results,
            string? currentMediaId,
            string? referenceMediaId,
            int direction,
            out MediaItemDto? candidate,
            out int skippedUnavailable)
        {
            candidate = null;
            skippedUnavailable = 0;
            for (var attempt = 0; attempt <= results.Count; attempt++)
            {
                var next = mediaComparisonCandidateNavigator.FindAdjacent(
                    results, currentMediaId, referenceMediaId, direction, File.Exists, out skippedUnavailable);
                if (next == null)
                    return false;
                if (mediaComparisonSelection.ReplaceSecond(next, File.Exists))
                {
                    candidate = next;
                    return true;
                }

                // The file may disappear between the availability probe and replacement.
                // Exclude it and re-evaluate inside this same bounded result window.
                mediaComparisonCandidateNavigator.MarkUnavailable(next.MediaId);
            }

            return false;
        }

        private List<MediaItemDto> GetLoadedMediaComparisonResults()
        {
            if (MediaView != null)
                return MediaView.Cast<object>().OfType<MediaItemDto>().ToList();
            return Media?.ToList() ?? new List<MediaItemDto>();
        }

        private void RaiseMediaComparisonCandidateStateChanged()
        {
            OnPropertyChanged(nameof(CanNavigatePreviousMediaComparisonCandidate));
            OnPropertyChanged(nameof(CanNavigateNextMediaComparisonCandidate));
            OnPropertyChanged(nameof(MediaComparisonCandidateNavigationDisplay));
            RaiseMediaComparisonOpinionProperties();
            RaiseCommandStates();
        }

        private string GetMediaComparisonOpinionDisplay(int index)
        {
            if (index < 0 || index >= mediaComparisonSelection.Items.Count)
                return "未标记";

            var opinion = MediaComparisonOpinions.Get(mediaComparisonSelection.Items[index].MediaId);
            return opinion == MediaComparisonOpinionKind.Keep
                ? "人工意见：待保留"
                : opinion == MediaComparisonOpinionKind.Review
                    ? "人工意见：待检查"
                    : "未标记";
        }

        private void SetMediaComparisonOpinion(object? value, MediaComparisonOpinionKind opinion)
        {
            if (!(value is MediaItemDto item)
                || item.Kind != MediaKind.Screenshot
                || string.IsNullOrWhiteSpace(item.MediaId)
                || !mediaComparisonSelection.Items.Any(candidate =>
                    string.Equals(candidate.MediaId, item.MediaId, StringComparison.OrdinalIgnoreCase)))
                return;

            MediaComparisonOpinions.Set(item.MediaId, opinion);
            mediaComparisonHandoffStatus = "意见已更新；生成归类预览会重新核对当前待归类状态，预览需另行复核。";
            RaiseMediaComparisonOpinionProperties();
            RaiseCommandStates();
        }

        private void ClearMediaComparisonOpinion(object? value)
        {
            if (!(value is MediaItemDto item)
                || string.IsNullOrWhiteSpace(item.MediaId)
                || !mediaComparisonSelection.Items.Any(candidate =>
                    string.Equals(candidate.MediaId, item.MediaId, StringComparison.OrdinalIgnoreCase)))
                return;

            if (MediaComparisonOpinions.Clear(item.MediaId))
            {
                mediaComparisonHandoffStatus = "意见已撤销；关闭比较不会执行媒体操作。";
                RaiseMediaComparisonOpinionProperties();
                RaiseCommandStates();
            }
        }

        private bool CanSetMediaComparisonOpinion(object? value)
            => value is MediaItemDto item
                && item.Kind == MediaKind.Screenshot
                && !string.IsNullOrWhiteSpace(item.MediaId)
                && mediaComparisonSelection.Items.Any(candidate =>
                    string.Equals(candidate.MediaId, item.MediaId, StringComparison.OrdinalIgnoreCase));

        private bool CanClearMediaComparisonOpinion(object? value)
            => CanSetMediaComparisonOpinion(value)
                && value is MediaItemDto item
                && MediaComparisonOpinions.Get(item.MediaId) != null;

        private void RaiseMediaComparisonOpinionProperties()
        {
            OnPropertyChanged(nameof(MediaComparisonOpinionSummary));
            OnPropertyChanged(nameof(MediaComparisonHandoffStatus));
            OnPropertyChanged(nameof(CanCreateMediaComparisonClassificationPreview));
            OnPropertyChanged(nameof(MediaComparisonFirstOpinionDisplay));
            OnPropertyChanged(nameof(MediaComparisonSecondOpinionDisplay));
        }

        public bool CanCreateMediaComparisonClassificationPreview => !IsBusy && MediaComparisonOpinions.MarkedCount > 0;

        private async Task CreateMediaComparisonClassificationPreviewFromOpinionsAsync()
        {
            var markedIds = MediaComparisonOpinions.GetMarkedMediaIds();
            if (markedIds.Count == 0)
                throw new InvalidOperationException("请先在图片比较卡片中标记待保留或待检查项目。");

            var requestIds = markedIds.Take(MediaComparisonClassificationHandoffLimit).ToList();
            mediaComparisonHandoffStatus = "正在按本次比较记录的稳定媒体 ID 生成预览；Worker 会重新读取对象状态。";
            OnPropertyChanged(nameof(MediaComparisonHandoffStatus));

            var preview = await plugin.RequestAsync<MediaClassificationPreviewDto>(MessageTypes.PreviewMediaClassification,
                new MediaClassificationPreviewRequestDto
                {
                    MediaIds = requestIds,
                    Limit = requestIds.Count
                }, TimeSpan.FromMinutes(3));

            MediaClassificationPreview = preview;
            mediaClassificationStatus = preview.SummaryDisplay;
            OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
            await LoadMediaClassificationHistoryAsync(true);
            ApplyOnUi(() => SelectedMediaClassificationBatch = MediaClassificationHistoryItems.FirstOrDefault(x => x.BatchId == preview.BatchId));

            var includedCount = preview.Items?.Count ?? 0;
            var skippedCount = Math.Max(0, requestIds.Count - includedCount);
            var beyondLimitCount = markedIds.Count - requestIds.Count;
            var opinionCounts = $"待保留 {MediaComparisonOpinions.CountToKeep} 项、待检查 {MediaComparisonOpinions.CountToReview} 项";
            mediaComparisonHandoffStatus = $"已将 {opinionCounts}（共 {markedIds.Count} 项）交给归类预览；本次提交 {requestIds.Count} 个稳定 ID，当前进入预览 {includedCount} 项" +
                (skippedCount > 0 ? $"，{skippedCount} 项已不在待归类收件箱或状态已变化" : string.Empty) +
                (beyondLimitCount > 0 ? $"；另有 {beyondLimitCount} 项超过单次 200 项上限" : string.Empty) +
                "。请在待归类页逐项复核；生成或关闭比较都不会应用建议。";
            mediaComparisonSelection.SetStatus(mediaComparisonHandoffStatus);
            OnPropertyChanged(nameof(MediaComparisonHandoffStatus));
            OnPropertyChanged(nameof(MediaComparisonStatus));

            if (!string.Equals(MediaInboxMode, "待归类", StringComparison.Ordinal))
                MediaInboxMode = "待归类";
            MediaTabIndex = 0;
            ConfirmSuccess($"已按 {requestIds.Count} 个稳定媒体 ID 生成归类预览，当前进入预览 {includedCount} 项。");
        }

        private void ToggleMediaComparisonWorkspace()
        {
            if (mediaComparisonSelection.Items.Count != MediaComparisonSelection.MaximumItems)
                return;

            SetMediaComparisonWorkspaceOpen(!mediaComparisonWorkspaceOpen);
        }

        internal void SetMediaComparisonWorkspaceOpen(bool isOpen)
        {
            if (isOpen && mediaComparisonSelection.Items.Count != MediaComparisonSelection.MaximumItems)
                return;
            if (mediaComparisonWorkspaceOpen == isOpen)
                return;

            mediaComparisonWorkspaceOpen = isOpen;
            OnPropertyChanged(nameof(MediaComparisonWorkspaceOpen));
            OnPropertyChanged(nameof(MediaComparisonWorkspaceToggleLabel));
        }

        private sealed class MediaInboxBatchSelection
        {
            public MediaInboxBatchSelection(IReadOnlyList<MediaItemDto> items, int rawCount, int duplicateCount, int invalidCount)
            {
                Items = items;
                MediaIds = items.Select(x => x.MediaId).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                RawCount = rawCount;
                DuplicateCount = duplicateCount;
                InvalidCount = invalidCount;
            }

            public IReadOnlyList<MediaItemDto> Items { get; }
            public IReadOnlyList<string> MediaIds { get; }
            public int RawCount { get; }
            public int DuplicateCount { get; }
            public int InvalidCount { get; }
            public int UniqueCount => MediaIds.Count;
            public int PreSubmitSkippedCount => DuplicateCount + InvalidCount;

            public string SelectionSummary(string action)
                => $"操作：{action}\n选择记录 {RawCount} 项，实际提交 {UniqueCount} 项；提交前跳过 {PreSubmitSkippedCount} 项（重复 {DuplicateCount}，无稳定 ID {InvalidCount}）。\n确认后将按本次捕获的媒体 ID 执行，即使列表选择随后变化也不会改用新选择。";
        }

        private MediaPageAccumulator CurrentMediaInboxAccumulator => MediaInboxMode == "已忽略"
            ? ignoredMediaPageAccumulator
            : unassignedMediaPageAccumulator;

        public MediaClassificationPreviewDto? MediaClassificationPreview
        {
            get => mediaClassificationPreview;
            private set
            {
                if (mediaClassificationPreview != null)
                    foreach (var item in mediaClassificationPreview.Items)
                        item.PropertyChanged -= OnMediaClassificationSuggestionChanged;
                SetValue(ref mediaClassificationPreview, value);
                if (mediaClassificationPreview != null)
                    foreach (var item in mediaClassificationPreview.Items)
                        item.PropertyChanged += OnMediaClassificationSuggestionChanged;
                OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
                RaiseCommandStates();
            }
        }

        private void OnMediaClassificationSuggestionChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(MediaClassificationSuggestionDto.IsIncluded)
                or nameof(MediaClassificationSuggestionDto.TargetPlayniteId)
                or nameof(MediaClassificationSuggestionDto.CanApply))
            {
                OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
                RaiseCommandStates();
            }
        }

        public string MediaClassificationPreviewSummary => MediaClassificationPreview == null
            ? mediaClassificationStatus
            : $"{MediaClassificationPreview.SummaryDisplay} {MediaClassificationPreview.SelectionSummaryDisplay} 预览有效期至 {MediaClassificationPreview.ExpiresRelativeDisplay}。低/中置信项目保持未归类。";

        public bool HasMediaInboxBatchFailures => MediaInboxBatchFailures.Count > 0;
        public string MediaInboxBatchFailureSummary => MediaInboxBatchFailures.Count == 0
            ? string.Empty
            : $"上次批量{mediaInboxBatchOperation}有 {MediaInboxBatchFailures.Count} 项失败；成功项不会再次执行。";

        public string LastMediaClassificationBatchId
        {
            get => lastMediaClassificationBatchId;
            private set
            {
                SetValue(ref lastMediaClassificationBatchId, value ?? string.Empty);
                RaiseCommandStates();
            }
        }

        private async Task LoadMediaWorkspaceAsync()
        {
            await LoadInboxAsync();
            await LoadMediaClassificationHistoryAsync(true);
            if (MediaInboxMode == "已忽略") await LoadIgnoredMediaAsync();
            if (SelectedGame != null) await LoadDetailsAsync();
        }

        private void StartQueuedMediaInboxLoad()
        {
            if (IsBusy || string.IsNullOrWhiteSpace(pendingMediaInboxLoadMode)) return;
            if (!string.Equals(MediaInboxMode, pendingMediaInboxLoadMode, StringComparison.Ordinal))
            {
                pendingMediaInboxLoadMode = null;
                return;
            }

            var requestedMode = pendingMediaInboxLoadMode;
            var requestGeneration = Interlocked.Read(ref mediaInboxLoadGeneration);
            pendingMediaInboxLoadMode = null;
            Run(() => LoadMediaInboxModeAsync(requestedMode!, requestGeneration));
        }

        private Task LoadMediaInboxModeAsync(string mode, long requestGeneration)
            => string.Equals(mode, "已忽略", StringComparison.Ordinal)
                ? LoadIgnoredMediaAsync(requestGeneration)
                : LoadInboxAsync(requestGeneration);

        private Task LoadInboxAsync()
            => LoadInboxAsync(Interlocked.Read(ref mediaInboxLoadGeneration));

        private async Task LoadInboxAsync(long requestGeneration)
        {
            BeginMediaInboxLoad("待归类", requestGeneration);
            try
            {
                var selectedId = SelectedInboxMedia?.MediaId;
                var inbox = await RequestMediaInboxPageAsync(true, ignored: false, requestGeneration: requestGeneration);
                if (inbox == null) return;
                ApplyOnUi(() =>
                {
                    if (requestGeneration != Interlocked.Read(ref mediaInboxLoadGeneration))
                        return;

                    ApplyMediaInboxPage(inbox, reset: true, collectionMode: "待归类", selectedId: selectedId);
                    CompleteMediaInboxLoad("待归类", requestGeneration);
                });
            }
            catch (OperationCanceledException)
            {
                ApplyOnUi(() => CancelMediaInboxLoad("待归类", requestGeneration));
                throw;
            }
            catch (Exception ex)
            {
                ApplyOnUi(() => FailMediaInboxLoad("待归类", ex, requestGeneration));
                throw;
            }
        }

        private Task LoadIgnoredMediaAsync()
            => LoadIgnoredMediaAsync(Interlocked.Read(ref mediaInboxLoadGeneration));

        private async Task LoadIgnoredMediaAsync(long requestGeneration)
        {
            BeginMediaInboxLoad("已忽略", requestGeneration);
            try
            {
                var selectedId = SelectedInboxMedia?.MediaId;
                var ignored = await RequestMediaInboxPageAsync(true, ignored: true, requestGeneration: requestGeneration);
                if (ignored == null) return;
                ApplyOnUi(() =>
                {
                    if (requestGeneration != Interlocked.Read(ref mediaInboxLoadGeneration))
                        return;

                    ApplyMediaInboxPage(ignored, reset: true, collectionMode: "已忽略", selectedId: selectedId);
                    CompleteMediaInboxLoad("已忽略", requestGeneration);
                });
            }
            catch (OperationCanceledException)
            {
                ApplyOnUi(() => CancelMediaInboxLoad("已忽略", requestGeneration));
                throw;
            }
            catch (Exception ex)
            {
                ApplyOnUi(() => FailMediaInboxLoad("已忽略", ex, requestGeneration));
                throw;
            }
        }

        private async Task LoadMoreMediaInboxPageAsync()
        {
            var requestGeneration = Interlocked.Read(ref mediaInboxLoadGeneration);
            var requestMode = MediaInboxMode;
            try
            {
                var selectedId = SelectedInboxMedia?.MediaId;
                var page = await RequestMediaInboxPageAsync(false, ignored: requestMode == "已忽略", requestGeneration: requestGeneration);
                if (page == null) return;
                ApplyOnUi(() =>
                {
                    if (!string.Equals(MediaInboxMode, requestMode, StringComparison.Ordinal)
                        || requestGeneration != Interlocked.Read(ref mediaInboxLoadGeneration))
                        return;
                    ApplyMediaInboxPage(page, reset: false, collectionMode: requestMode, selectedId: selectedId);
                    CompleteMediaInboxLoad(requestMode, requestGeneration);
                });
            }
            catch (OperationCanceledException)
            {
                ApplyOnUi(() => CancelMediaInboxLoad(requestMode, requestGeneration));
                throw;
            }
            catch (Exception ex)
            {
                ApplyOnUi(() => FailMediaInboxLoad(requestMode, ex, requestGeneration));
                throw;
            }
        }

        private async Task<MediaPageDto?> RequestMediaInboxPageAsync(bool reset, bool ignored, long requestGeneration)
        {
            if (requestGeneration != Interlocked.Read(ref mediaInboxLoadGeneration)) return null;
            var messageType = ignored
                ? MessageTypes.ListIgnoredMediaPage
                : MessageTypes.ListUnassignedMediaPage;
            var requestCancellation = BeginMediaInboxRequest();
            try
            {
                if (requestGeneration != Interlocked.Read(ref mediaInboxLoadGeneration)) return null;
                return await plugin.RequestAsync<MediaPageDto>(messageType, new MediaQueryDto
                {
                    Limit = MediaPageSize,
                    Cursor = reset
                        ? string.Empty
                        : ignored ? ignoredMediaPageCursor : unassignedMediaPageCursor
                }, cancellationToken: requestCancellation.Token).ConfigureAwait(false);
            }
            finally
            {
                EndMediaInboxRequest(requestCancellation);
            }
        }

        private void ApplyMediaInboxPage(MediaPageDto page, bool reset, string collectionMode, string? selectedId)
        {
            var ignored = string.Equals(collectionMode, "已忽略", StringComparison.Ordinal);
            var incoming = page.Items ?? new List<MediaItemDto>();
            var accumulator = ignored ? ignoredMediaPageAccumulator : unassignedMediaPageAccumulator;
            var previousSelectedIndex = string.Equals(MediaInboxMode, collectionMode, StringComparison.Ordinal)
                && SelectedInboxMedia != null
                ? MediaInboxItems.IndexOf(SelectedInboxMedia)
                : -1;
            if (reset)
                accumulator.ReplaceFirstPage(incoming, selectedId);
            else
                accumulator.AppendPage(incoming, selectedId);
            if (ignored)
            {
                ignoredMediaPageCursor = page.NextCursor ?? string.Empty;
                ignoredMediaPageTotalCount = Math.Max(0, page.TotalCount);
                ignoredMediaPageHasMore = page.HasMore;
            }
            else
            {
                unassignedMediaPageCursor = page.NextCursor ?? string.Empty;
                unassignedMediaPageTotalCount = Math.Max(0, page.TotalCount);
                unassignedMediaPageHasMore = page.HasMore;
            }

            if (!string.Equals(MediaInboxMode, collectionMode, StringComparison.Ordinal))
                return;

            OnPropertyChanged(nameof(MediaInboxPageHasMore));
            OnPropertyChanged(nameof(MediaInboxLoadedSummary));

            var currentSelectedId = SelectedInboxMedia?.MediaId;
            var keepSelectedId = string.Equals(currentSelectedId, selectedId, StringComparison.OrdinalIgnoreCase)
                ? selectedId
                : currentSelectedId;
            ApplyMediaInboxMode(keepSelectedId, previousSelectedIndex);
            OnPropertyChanged(nameof(MediaInboxLoadedSummary));
            RaiseCommandStates();
        }

        private Task ReloadMediaDuplicateGroupsAsync()
            => SelectedGame == null
                ? Task.CompletedTask
                : LoadMediaDuplicateGroupsAsync(SelectedGame.PlayniteId, CancellationToken.None);

        private async Task LoadMediaDuplicateGroupsAsync(string playniteId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(playniteId)) return;
            var generation = Interlocked.Increment(ref mediaDuplicateLoadGeneration);
            try
            {
                var inspection = await plugin.RequestAsync<MediaDuplicateInspectionDto>(
                    MessageTypes.ListMediaDuplicateGroups,
                    new MediaDuplicateQueryDto { PlayniteId = playniteId, MaxGroups = 100, ScanLimit = 5000 },
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                if (generation != Interlocked.Read(ref mediaDuplicateLoadGeneration)
                    || !IsSelectedGame(playniteId)) return;

                ApplyOnUi(() =>
                {
                    if (generation != Interlocked.Read(ref mediaDuplicateLoadGeneration)
                        || !IsSelectedGame(playniteId)) return;
                    var selectedId = SelectedMediaDuplicateGroup?.GroupId;
                    MediaDuplicateInspection = inspection ?? new MediaDuplicateInspectionDto();
                    SelectedMediaDuplicateGroup = MediaDuplicateInspection.Groups.FirstOrDefault(
                        group => string.Equals(group.GroupId, selectedId, StringComparison.OrdinalIgnoreCase))
                        ?? MediaDuplicateInspection.Groups.FirstOrDefault();
                    RaiseCommandStates();
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Could not load media duplicate groups for " + playniteId);
                if (generation != Interlocked.Read(ref mediaDuplicateLoadGeneration)
                    || !IsSelectedGame(playniteId)) return;
                ApplyOnUi(() =>
                {
                    MediaDuplicateInspection = new MediaDuplicateInspectionDto
                    {
                        ScannedItemCount = 0,
                        ScanTruncated = false
                    };
                    SelectedMediaDuplicateGroup = null;
                    OnPropertyChanged(nameof(MediaDuplicateGroupsSummary));
                });
            }
        }

        private async Task LoadFilteredMediaPageAsync()
        {
            if (SelectedGame == null || CurrentWorkspace != WorkspaceKind.Media) return;
            await LoadMediaPageAsync(true, SelectedGame.PlayniteId);
        }

        private async Task LoadMoreMediaPageAsync()
        {
            if (SelectedGame == null || CurrentWorkspace != WorkspaceKind.Media) return;
            await LoadMediaPageAsync(false, SelectedGame.PlayniteId);
        }

        private async Task ReloadMediaWindowAsync()
        {
            if (SelectedGame == null || CurrentWorkspace != WorkspaceKind.Media) return;
            await LoadMediaPageAsync(true, SelectedGame.PlayniteId);
        }

        private async Task ReloadMediaInboxWindowAsync()
        {
            if (CurrentWorkspace != WorkspaceKind.Media) return;

            var requestGeneration = Interlocked.Increment(ref mediaInboxLoadGeneration);
            var mode = MediaInboxMode;
            await LoadMediaInboxModeAsync(mode, requestGeneration);
        }

        private async Task LoadMediaPageAsync(bool reset, string playniteId)
        {
            var requestGeneration = reset
                ? Interlocked.Increment(ref mediaPageGeneration)
                : Interlocked.Read(ref mediaPageGeneration);
            if (reset) BeginMediaDetailsLoad(requestGeneration);
            var requestCancellation = BeginMediaPageRequest();
            MediaPageDto? page;
            try
            {
                if (requestGeneration != Interlocked.Read(ref mediaPageGeneration)) return;
                page = await plugin.RequestAsync<MediaPageDto>(MessageTypes.ListMediaPage, BuildMediaQuery(
                    playniteId,
                    reset ? string.Empty : mediaPageCursor), cancellationToken: requestCancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                if (reset) ApplyOnUi(() =>
                {
                    CancelMediaDetailsLoad(requestGeneration);
                    if (CurrentWorkspace != WorkspaceKind.Media || !IsSelectedGame(playniteId))
                        ClearPendingWorklistMediaContinuation();
                });
                throw;
            }
            catch (Exception ex)
            {
                if (reset) ApplyOnUi(() =>
                {
                    FailMediaDetailsLoad(ex, requestGeneration);
                    ClearPendingWorklistMediaContinuation();
                });
                throw;
            }
            finally
            {
                EndMediaPageRequest(requestCancellation);
            }
            if (requestGeneration != Interlocked.Read(ref mediaPageGeneration)
                || CurrentWorkspace != WorkspaceKind.Media
                || !IsSelectedGame(playniteId)) return;

            var worklistMediaId = reset ? pendingWorklistMediaId : null;
            var selectedId = !string.IsNullOrWhiteSpace(worklistMediaId)
                ? worklistMediaId
                : SelectedMedia?.MediaId;
            ApplyOnUi(() =>
            {
                if (requestGeneration != Interlocked.Read(ref mediaPageGeneration)
                    || CurrentWorkspace != WorkspaceKind.Media
                    || !IsSelectedGame(playniteId)) return;
                ApplyMediaPage(page ?? new MediaPageDto(), reset, selectedId);
                if (!string.IsNullOrWhiteSpace(worklistMediaId))
                {
                    SelectedMedia = Media.FirstOrDefault(item =>
                        string.Equals(item.MediaId, worklistMediaId, StringComparison.OrdinalIgnoreCase))!;
                    pendingWorklistMediaId = null;
                    StatusMessage = SelectedMedia == null
                        ? $"待办媒体“{worklistMediaId}”已不在当前游戏的媒体结果中；没有选择相邻项目。可返回清单刷新或移除引用。"
                        : $"已从待办续接媒体“{worklistMediaId}”；只打开详情，没有修改文件。";
                }
                if (reset) CompleteMediaDetailsLoad(requestGeneration);
            });
        }

        private void ApplyMediaPage(MediaPageDto page, bool reset, string? selectedId)
        {
            var incoming = page.Items ?? new List<MediaItemDto>();
            var previousSelectedIndex = SelectedMedia == null ? -1 : Media.IndexOf(SelectedMedia);
            if (reset)
            {
                mediaPageAccumulator.ReplaceFirstPage(incoming, selectedId);
                mediaComparisonCandidateNavigator.ResetUnavailable();
            }
            else
                mediaPageAccumulator.AppendPage(incoming, selectedId);
            mediaPageCursor = page.NextCursor ?? string.Empty;
            mediaPageTotalCount = Math.Max(0, page.TotalCount);
            mediaPageHasMore = page.HasMore;
            OnPropertyChanged(nameof(MediaPageHasMore));
            OnPropertyChanged(nameof(MediaLoadedSummary));
            SelectedMedia = SelectionAnchorResolver.Restore(Media, selectedId, previousSelectedIndex, item => item.MediaId)!;
            MediaView.Refresh();
            OnPropertyChanged(nameof(CanNavigatePreviousMedia));
            OnPropertyChanged(nameof(CanNavigateNextMedia));
            OnPropertyChanged(nameof(MediaDetailNavigationDisplay));
            RaiseMediaComparisonCandidateStateChanged();
            RaiseCommandStates();
        }

        public bool CanNavigatePreviousMedia => GetSelectedMediaIndex() > 0;

        public bool CanNavigateNextMedia
            => GetSelectedMediaIndex() >= 0 && GetSelectedMediaIndex() < Media.Count - 1;

        public string MediaDetailNavigationDisplay
        {
            get
            {
                var index = GetSelectedMediaIndex();
                return index < 0 ? "未选择媒体" : $"{index + 1} / {Media.Count}";
            }
        }

        private int GetSelectedMediaIndex()
            => SelectedMedia == null ? -1 : Media.IndexOf(SelectedMedia);

        private void SelectAdjacentMedia(int delta)
        {
            var index = GetSelectedMediaIndex();
            var targetIndex = index + delta;
            if (index < 0 || targetIndex < 0 || targetIndex >= Media.Count)
                return;

            SelectedMedia = Media[targetIndex];
        }

        private MediaQueryDto BuildMediaQuery(string playniteId, string cursor)
        {
            var query = new MediaQueryDto
            {
                PlayniteId = playniteId,
                Search = MediaSearchText,
                Limit = MediaPageSize,
                Cursor = cursor ?? string.Empty
            };
            if (string.Equals(MediaFilter, "截图", StringComparison.Ordinal))
                query.Kind = MediaKind.Screenshot;
            else if (string.Equals(MediaFilter, "录像", StringComparison.Ordinal))
                query.Kind = MediaKind.VideoClip;
            else if (string.Equals(MediaFilter, "收藏", StringComparison.Ordinal))
                query.FavoriteOnly = true;
            return query;
        }

        private void ScheduleMediaPageQuery()
        {
            if (CurrentWorkspace == WorkspaceKind.Media && SelectedGame != null)
                mediaPageQueryRefresh.Schedule();
        }

        private void ClearMediaFilters()
        {
            mediaSearchRefresh.Cancel();
            mediaPageQueryRefresh.Cancel();
            var changed = !string.IsNullOrWhiteSpace(mediaSearchText)
                          || !string.Equals(mediaFilter, "全部", StringComparison.Ordinal);
            mediaSearchText = string.Empty;
            mediaFilter = "全部";
            if (changed) InvalidateMediaDetailsContext();
            OnPropertyChanged(nameof(MediaSearchText));
            OnPropertyChanged(nameof(MediaFilter));
            OnPropertyChanged(nameof(MediaHasActiveFilters));
            OnPropertyChanged(nameof(MediaActiveFiltersSummary));
            NotifyMediaDetailsStateChanged();
            MediaView.Refresh();
            RaiseMediaComparisonCandidateStateChanged();
            uiStateSave?.Schedule();
            if (changed) ScheduleMediaPageQuery();
        }

        private void ResetMediaPageState()
        {
            mediaPageCursor = string.Empty;
            mediaPageTotalCount = 0;
            mediaPageHasMore = false;
            OnPropertyChanged(nameof(MediaPageHasMore));
            OnPropertyChanged(nameof(MediaLoadedSummary));
            RaiseCommandStates();
        }

        private void ResetMediaInboxPageState()
        {
            if (MediaInboxMode == "已忽略")
            {
                ignoredMediaPageCursor = string.Empty;
                ignoredMediaPageTotalCount = 0;
                ignoredMediaPageHasMore = false;
            }
            else
            {
                unassignedMediaPageCursor = string.Empty;
                unassignedMediaPageTotalCount = 0;
                unassignedMediaPageHasMore = false;
            }
            OnPropertyChanged(nameof(MediaInboxPageHasMore));
            OnPropertyChanged(nameof(MediaInboxLoadedSummary));
            RaiseCommandStates();
        }

        private void ApplyMediaInboxMode(string? selectedId = null, int previousSelectedIndex = -1)
        {
            var keepId = selectedId ?? SelectedInboxMedia?.MediaId;
            MediaInboxItems = MediaInboxMode == "已忽略" ? IgnoredMedia : UnassignedMedia;
            SelectedInboxMedia = SelectionAnchorResolver.Restore(MediaInboxItems, keepId, previousSelectedIndex, item => item.MediaId)!;
            RaiseCommandStates();
        }

        private static bool InboxEquals(IReadOnlyList<MediaItemDto> current, IReadOnlyList<MediaItemDto> incoming)
        {
            if (current.Count != incoming.Count)
                return false;

            for (var index = 0; index < current.Count; index++)
            {
                var left = current[index];
                var right = incoming[index];
                if (!string.Equals(left.MediaId, right.MediaId, StringComparison.OrdinalIgnoreCase)
                    || left.CapturedUtc != right.CapturedUtc
                    || !string.Equals(left.ClassificationReason, right.ClassificationReason, StringComparison.Ordinal)
                    || !string.Equals(left.OriginalPath, right.OriginalPath, StringComparison.Ordinal)
                    || left.SizeBytes != right.SizeBytes)
                    return false;
            }

            return true;
        }

        private async Task SyncMediaAsync()
        {
            if (!plugin.Settings.EnableMediaSync)
            {
                StatusMessage = "全局媒体归档已关闭；请在插件设置中启用后再同步。";
                return;
            }

            var ids = SelectedGame == null ? new string[0] : new[] { SelectedGame.PlayniteId };
            var request = new MediaSyncRequestDto { UploadAfterSync = plugin.Settings.EnableCloudUpload };
            foreach (var id in ids) request.PlayniteIds.Add(id);
            var tasks = await plugin.RequestAsync<TaskStatusDto[]>(MessageTypes.SyncMedia, request, TimeSpan.FromMinutes(60));
            await RefreshCoreAsync(false);
            NotifyTaskResults(tasks);
        }

        private async Task ReassignMediaAsync()
        {
            var media = SelectedMedia ?? throw new InvalidOperationException("请先选择媒体。");
            var sourceGameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            var target = MediaTargetGame ?? throw new InvalidOperationException("请选择目标游戏。");
            var mediaId = media.MediaId;
            var targetName = target.Name;
            await plugin.RequestAsync<MediaItemDto>(MessageTypes.ReassignMedia, new ReassignMediaRequestDto { MediaId = mediaId, TargetPlayniteId = target.PlayniteId });
            ConfirmSuccess($"媒体已重新归类到 {targetName}");
            if (CurrentWorkspace == WorkspaceKind.Media && IsSelectedGame(sourceGameId))
                await LoadDetailsAsync();
            await LoadInboxAsync();
        }

        private async Task UpdateMediaMetadataAsync()
        {
            var selected=SelectedMedia??throw new InvalidOperationException("请先选择媒体。");
            var gameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            var mediaId = selected.MediaId;
            var favorite = MediaFavorite;
            var comment = MediaComment;
            var updated=await plugin.RequestAsync<MediaItemDto>(MessageTypes.UpdateMediaMetadata,new MediaMetadataUpdateDto
            {
                MediaId=mediaId,
                IsFavorite=favorite,
                Comment=comment
            });
            if (CurrentWorkspace == WorkspaceKind.Media && IsSelectedGame(gameId))
            {
                var index = Media.ToList().FindIndex(x => string.Equals(x.MediaId, mediaId, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) Media[index] = updated;
                if (string.Equals(SelectedMedia?.MediaId, mediaId, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(MediaComment, comment, StringComparison.Ordinal)) mediaCommentDirty = false;
                    if (MediaFavorite == favorite) mediaFavoriteDirty = false;
                    SelectedMedia = updated;
                }
                MediaView.Refresh();
                var summary = await plugin.RequestAsync<MediaStorageSummaryDto>(MessageTypes.GetMediaSummary,new GameQueryDto{PlayniteId=gameId});
                if (CurrentWorkspace == WorkspaceKind.Media && IsSelectedGame(gameId))
                    MediaSummary = summary;
            }
            ConfirmSuccess("媒体备注与收藏状态已保存");
        }

        private async Task UpdateMediaMetadataBatchAsync(object? value,bool? favorite,bool updateComment)
        {
            var selected=(value as IList)?.Cast<object>().OfType<MediaItemDto>()
                .GroupBy(x=>x.MediaId,StringComparer.OrdinalIgnoreCase)
                .Select(x=>x.First())
                .ToList()??new List<MediaItemDto>();
            if(selected.Count==0)throw new InvalidOperationException("请先在媒体列表中选择一个或多个项目。");
            var gameId = SelectedGame?.PlayniteId ?? throw new InvalidOperationException("请先选择游戏。");
            var comment = MediaComment;
            var mediaIds = selected.Select(x=>x.MediaId).ToList();
            var updated=await plugin.RequestAsync<MediaItemDto[]>(MessageTypes.UpdateMediaMetadataBatch,new MediaMetadataBatchUpdateDto
            {
                MediaIds=mediaIds,
                IsFavorite=favorite,
                UpdateComment=updateComment,
                Comment=comment
            });
            var byId=updated.ToDictionary(x=>x.MediaId,StringComparer.OrdinalIgnoreCase);
            if (CurrentWorkspace == WorkspaceKind.Media && IsSelectedGame(gameId))
            {
                for(var index=0;index<Media.Count;index++)
                    if(byId.TryGetValue(Media[index].MediaId,out var replacement))Media[index]=replacement;
                MediaView.Refresh();
                if(SelectedMedia!=null&&byId.TryGetValue(SelectedMedia.MediaId,out var selectedReplacement))
                {
                    if (updateComment && string.Equals(MediaComment, comment, StringComparison.Ordinal)) mediaCommentDirty = false;
                    if (favorite.HasValue && MediaFavorite == favorite.Value) mediaFavoriteDirty = false;
                    SelectedMedia=selectedReplacement;
                }
                var summary = await plugin.RequestAsync<MediaStorageSummaryDto>(MessageTypes.GetMediaSummary,new GameQueryDto{PlayniteId=gameId});
                if (CurrentWorkspace == WorkspaceKind.Media && IsSelectedGame(gameId))
                    MediaSummary = summary;
            }
            ConfirmSuccess(updateComment?$"已为 {updated.Length} 个媒体文件更新备注":favorite==true?$"已收藏 {updated.Length} 个媒体文件":$"已取消收藏 {updated.Length} 个媒体文件");
        }

        private void OpenSelectedMedia()
        {
            var path=SelectedMedia?.ArchivePath;
            if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))throw new FileNotFoundException("归档媒体文件不存在。",path);
            Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true});
        }

        private async Task AssignInboxMediaAsync()
        {
            var media = SelectedInboxMedia ?? throw new InvalidOperationException("请先选择待归类媒体。");
            var target = SelectedGame ?? throw new InvalidOperationException("请先在页面顶部选择目标游戏。");
            var targetId = target.PlayniteId;
            var targetName = target.Name;
            await plugin.RequestAsync<MediaItemDto>(MessageTypes.ReassignMedia, new ReassignMediaRequestDto { MediaId = media.MediaId, TargetPlayniteId = targetId });
            ConfirmSuccess($"已将 {media.FileName} 归类到 {targetName}");
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
            if (SelectedGame != null && string.Equals(SelectedGame.PlayniteId, targetId, StringComparison.OrdinalIgnoreCase))
                await LoadDetailsAsync();
        }

        private async Task IgnoreInboxMediaAsync()
        {
            var media = SelectedInboxMedia ?? throw new InvalidOperationException("请先选择待归类媒体。");
            if (!await plugin.ConfirmAsync(
                    "忽略待归类媒体",
                    $"确认忽略“{media.FileName}”？\n\n归档副本仍会保留在媒体目录中。",
                    "忽略并保留副本",
                    "取消")) return;
            await plugin.RequestAsync<MediaItemDto>(MessageTypes.IgnoreMedia, new IgnoreMediaRequestDto { MediaId = media.MediaId });
            ConfirmSuccess($"已忽略 {media.FileName}；归档副本仍保留在媒体目录");
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
        }

        private async Task AssignInboxMediaBatchAsync(object? value)
        {
            var selection = CaptureInboxMediaSelection(value);
            if (selection.UniqueCount == 0) throw new InvalidOperationException("请先在收件箱中选择一个或多个有效媒体。");

            var target = SelectedGame ?? throw new InvalidOperationException("请先在页面顶部选择目标游戏。");
            var targetId = target.PlayniteId;
            var targetName = target.Name;
            if (!await plugin.ConfirmAsync(
                    "批量归类媒体",
                    $"{selection.SelectionSummary("归类")}\n\n目标游戏：{targetName}（{targetId}）\n归档副本仍会保留。",
                    "归类所选",
                    "取消"))
            {
                StatusMessage = "已取消批量归类。";
                return;
            }
            // A modal confirmation can pump the dispatcher. Do not silently use a
            // different target or reinterpret a pending selection as ignored media.
            if (string.IsNullOrWhiteSpace(targetId) || !IsSelectedGame(targetId) || MediaInboxMode != "待归类")
                throw new InvalidOperationException("目标游戏或收件箱视图已更改。请核对所选媒体和目标游戏后重新确认。");
            var result=await ProcessInboxBatchAsync(MessageTypes.ReassignMediaBatch,selection.MediaIds.ToList(),targetId);
            RememberMediaInboxBatchResult(MessageTypes.ReassignMediaBatch, "归类", targetId, targetName, result);
            ReportInboxBatchResult("归类",result,targetName,selection);
            await RefreshDashboardAsync(false,false);
            await LoadInboxAsync();
            if(SelectedGame!=null&&string.Equals(SelectedGame.PlayniteId,targetId,StringComparison.OrdinalIgnoreCase))
                await LoadDetailsAsync();
        }

        private async Task IgnoreInboxMediaBatchAsync(object? value)
        {
            var selection = CaptureInboxMediaSelection(value);
            if (selection.UniqueCount == 0) throw new InvalidOperationException("请先在收件箱中选择一个或多个有效媒体。");

            if(!await plugin.ConfirmAsync(
                    "忽略所选待归类媒体",
                    $"{selection.SelectionSummary("忽略")}\n\n所有归档副本仍会保留在媒体目录中。",
                    "忽略并保留副本",
                    "取消")) return;

            var result=await ProcessInboxBatchAsync(MessageTypes.IgnoreMediaBatch,selection.MediaIds.ToList());
            RememberMediaInboxBatchResult(MessageTypes.IgnoreMediaBatch, "忽略", string.Empty, string.Empty, result);
            ReportInboxBatchResult("忽略",result,selection: selection);
            await RefreshDashboardAsync(false,false);
            await LoadInboxAsync();
        }

        private async Task RestoreIgnoredMediaBatchAsync(object? value)
        {
            var selection = CaptureInboxMediaSelection(value);
            if (selection.UniqueCount == 0) throw new InvalidOperationException("请先在已忽略列表中选择一个或多个有效媒体。");

            if (!await plugin.ConfirmAsync(
                    "恢复已忽略媒体",
                    $"{selection.SelectionSummary("恢复到待归类")}\n\n文件会移动回待归类归档目录，原始截图/录像不会被删除。",
                    "恢复到待归类",
                    "取消")) return;

            var result = await ProcessInboxBatchAsync(MessageTypes.RestoreIgnoredMediaBatch, selection.MediaIds.ToList());
            RememberMediaInboxBatchResult(MessageTypes.RestoreIgnoredMediaBatch, "恢复到待归类", string.Empty, string.Empty, result);
            ReportInboxBatchResult("恢复到待归类", result, selection: selection);
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
            await LoadIgnoredMediaAsync();
        }

        private async Task PreviewMediaClassificationAsync(object? value)
        {
            var selection = CaptureInboxMediaSelection(value);
            if (selection.UniqueCount == 0) throw new InvalidOperationException("请先在待归类收件箱中选择一个或多个有效媒体。");

            var preview = await plugin.RequestAsync<MediaClassificationPreviewDto>(MessageTypes.PreviewMediaClassification,
                new MediaClassificationPreviewRequestDto
                {
                    MediaIds = selection.MediaIds.ToList(),
                    Limit = Math.Min(200, selection.UniqueCount)
            }, TimeSpan.FromMinutes(3));
            MediaClassificationPreview = preview;
            mediaClassificationStatus = preview.SummaryDisplay;
            OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
            await LoadMediaClassificationHistoryAsync(true);
            ApplyOnUi(() => SelectedMediaClassificationBatch = MediaClassificationHistoryItems.FirstOrDefault(x => x.BatchId == preview.BatchId));
            ConfirmSuccess($"已生成媒体归类预览：{preview.SummaryDisplay}");
        }

        private async Task ApplyMediaClassificationAsync()
        {
            var preview = MediaClassificationPreview ?? throw new InvalidOperationException("请先生成媒体归类预览。");
            var previewBatchId = preview.BatchId;
            var previewIds = preview.Items
                .Where(x => x.CanApply && !string.IsNullOrWhiteSpace(x.MediaId))
                .Select(x => x.MediaId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var targetOverrides = preview.Items
                .Where(x => x.CanApply && x.IsTargetOverridden && !string.IsNullOrWhiteSpace(x.MediaId))
                .Select(x => new MediaClassificationTargetOverrideDto
                {
                    MediaId = x.MediaId,
                    TargetPlayniteId = x.TargetPlayniteId
                })
                .ToList();
            if (preview.SelectedHighConfidenceCount <= 0 || previewIds.Count == 0) throw new InvalidOperationException("当前预览没有可安全确认的高置信建议。");
            if (!await plugin.ConfirmAsync(
                    "应用媒体归类建议",
                    $"操作：应用归类建议\n预览批次 {previewBatchId}，纳入 {preview.SelectedCount} 项，可提交高置信 {preview.SelectedHighConfidenceCount} 项，实际提交 {previewIds.Count} 项；排除 {preview.ExcludedCount} 项，中/低置信 {preview.MediumConfidenceCount + preview.LowConfidenceCount} 项跳过。\n确认后将按本次捕获的批次 ID、媒体 ID 和目标覆盖执行，即使收件箱选择随后变化也不会改用新选择。\n\n只会处理预览后未发生变化的项目；冲突项目会继续留在待归类收件箱。原始截图/录像不会被删除。",
                    "应用高置信建议",
                    "取消")) return;

            var result = await plugin.RequestAsync<MediaClassificationBatchResultDto>(MessageTypes.ApplyMediaClassification,
                new MediaClassificationApplyRequestDto
                {
                    BatchId = previewBatchId,
                    MediaIds = previewIds,
                    TargetOverrides = targetOverrides,
                    HighConfidenceOnly = true
            }, TimeSpan.FromMinutes(10));
            MediaClassificationPreview = null;
            LastMediaClassificationBatchId = result.AppliedCount > 0 ? result.BatchId : string.Empty;
            mediaClassificationStatus = $"{result.State}：{result.SummaryDisplay}。如需回退，可撤销本次建议批次。";
            OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
            await LoadMediaClassificationHistoryAsync(true);
            ApplyOnUi(() => SelectedMediaClassificationBatch = MediaClassificationHistoryItems.FirstOrDefault(x => x.BatchId == result.BatchId));
            if (SelectedGame != null) await LoadDetailsAsync();
            ReportMediaClassificationResult("应用媒体归类建议", result, previewIds.Count);
        }

        private async Task UndoMediaClassificationAsync()
        {
            var batchId = GetMediaClassificationUndoBatchId();
            if (string.IsNullOrWhiteSpace(batchId)) throw new InvalidOperationException("没有可撤销的媒体归类建议批次。");
            if (!await plugin.ConfirmAsync(
                    "撤销媒体归类建议",
                    "确认撤销最近一批已应用的媒体归类建议？\n\n只有应用后未被再次修改的项目会被恢复；发生冲突的项目会保留当前状态，不会覆盖用户后续修改。",
                    "撤销建议批次",
                    "取消")) return;

            var result = await plugin.RequestAsync<MediaClassificationBatchResultDto>(MessageTypes.UndoMediaClassification,
                new MediaClassificationUndoRequestDto { BatchId = batchId }, TimeSpan.FromMinutes(10));
            LastMediaClassificationBatchId = result.ConflictCount > 0 ? result.BatchId : string.Empty;
            mediaClassificationStatus = $"{result.State}：{result.SummaryDisplay}。冲突项目已保留当前状态。";
            OnPropertyChanged(nameof(MediaClassificationPreviewSummary));
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
            await LoadMediaClassificationHistoryAsync(true);
            ApplyOnUi(() => SelectedMediaClassificationBatch = MediaClassificationHistoryItems.FirstOrDefault(x => x.BatchId == result.BatchId));
            if (SelectedGame != null) await LoadDetailsAsync();
            ReportMediaClassificationResult("撤销媒体归类建议", result, result.Items?.Count ?? 0);
        }

        private async Task<MediaInboxBatchResultDto> ProcessInboxBatchAsync(string messageType,List<string> mediaIds,string targetPlayniteId="")
        {
            if(mediaIds.Count==0)throw new InvalidOperationException("请先在收件箱中选择一个或多个媒体。");

            var result=new MediaInboxBatchResultDto();
            for(var offset=0;offset<mediaIds.Count;offset+=MediaInboxBatchSize)
            {
                var request=new MediaInboxBatchRequestDto
                {
                    MediaIds=mediaIds.Skip(offset).Take(MediaInboxBatchSize).ToList(),
                    TargetPlayniteId=targetPlayniteId
                };
                var chunk=await plugin.RequestAsync<MediaInboxBatchResultDto>(messageType,request,TimeSpan.FromMinutes(30));
                if(chunk==null)continue;
                if(chunk.UpdatedItems!=null)result.UpdatedItems.AddRange(chunk.UpdatedItems);
                if(chunk.Failures!=null)result.Failures.AddRange(chunk.Failures);
            }
            return result;
        }

        private void RememberMediaInboxBatchResult(string messageType, string operation, string targetPlayniteId,
            string targetName, MediaInboxBatchResultDto result)
        {
            mediaInboxBatchMessageType = messageType;
            mediaInboxBatchOperation = operation;
            mediaInboxBatchTargetPlayniteId = targetPlayniteId;
            mediaInboxBatchTargetName = targetName;
            MediaInboxBatchFailures.Clear();
            foreach (var failure in (result.Failures ?? new List<MediaInboxBatchFailureDto>())
                .Where(x => !string.IsNullOrWhiteSpace(x.MediaId))
                .GroupBy(x => x.MediaId, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Last()))
            {
                MediaInboxBatchFailures.Add(failure);
            }
            OnPropertyChanged(nameof(HasMediaInboxBatchFailures));
            OnPropertyChanged(nameof(MediaInboxBatchFailureSummary));
            RaiseCommandStates();
        }

        private async Task RetryFailedMediaInboxBatchAsync()
        {
            var failures = MediaInboxBatchFailures
                .Where(x => !string.IsNullOrWhiteSpace(x.MediaId))
                .GroupBy(x => x.MediaId, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Last())
                .ToList();
            if (failures.Count == 0 || string.IsNullOrWhiteSpace(mediaInboxBatchMessageType))
                throw new InvalidOperationException("没有可重试的媒体失败项。");

            var operation = mediaInboxBatchOperation;
            var messageType = mediaInboxBatchMessageType;
            var targetId = mediaInboxBatchTargetPlayniteId;
            var targetName = mediaInboxBatchTargetName;
            var isAssignment = messageType == MessageTypes.ReassignMediaBatch;
            if (isAssignment && (string.IsNullOrWhiteSpace(targetId) || !IsSelectedGame(targetId)))
                throw new InvalidOperationException($"请在顶部切回上次归类的目标游戏：{targetName}（{targetId}），再重试失败项。");
            var target = isAssignment ? $"目标游戏：{targetName}（{targetId}）\n" : string.Empty;
            var detail = string.Join("\n", failures.Take(6).Select(x => $"{x.MediaId}：{x.ErrorMessage}"));
            if (!await plugin.ConfirmAsync(
                    "仅重试媒体失败项",
                    $"{target}操作：仅重试上次批量{operation}失败的 {failures.Count} 项。成功项不会再次执行。\n\n{detail}",
                    "重试失败项",
                    "取消")) return;

            if (messageType != mediaInboxBatchMessageType || targetId != mediaInboxBatchTargetPlayniteId
                || (isAssignment && !IsSelectedGame(targetId)))
                throw new InvalidOperationException("重试目标已更改，请重新核对失败项和目标游戏。");
            var result = await ProcessInboxBatchAsync(
                messageType,
                failures.Select(x => x.MediaId).ToList(),
                targetId);
            RememberMediaInboxBatchResult(
                messageType,
                operation,
                targetId,
                targetName,
                result);
            ReportInboxBatchResult("重试失败项", result, targetName);
            await RefreshDashboardAsync(false, false);
            await LoadInboxAsync();
            if (MediaInboxMode == "已忽略") await LoadIgnoredMediaAsync();
            if (SelectedGame != null && !string.IsNullOrWhiteSpace(targetId)
                && string.Equals(SelectedGame.PlayniteId, targetId, StringComparison.OrdinalIgnoreCase))
                await LoadDetailsAsync();
        }

        private void ReportInboxBatchResult(string operation,MediaInboxBatchResultDto result,string targetName="",MediaInboxBatchSelection? selection=null)
        {
            var succeeded = result.UpdatedItems?
                .Select(x => x.MediaId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() ?? 0;
            var failed = result.Failures?
                .Select(x => x.MediaId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() ?? 0;
            var submitted = selection?.UniqueCount ?? succeeded + failed;
            var unreported = Math.Max(0, submitted - succeeded - failed);
            var targetSuffix=string.IsNullOrWhiteSpace(targetName)?string.Empty:$"到 {targetName}";
            if(failed==0 && unreported==0 && succeeded==submitted)
            {
                ConfirmSuccess($"已{operation} {succeeded} 项媒体{targetSuffix}。提交前重复/无效项：{selection?.PreSubmitSkippedCount ?? 0} 项。");
                return;
            }

            var firstFailure=result.Failures?.FirstOrDefault()?.ErrorMessage??"未知错误";
            var skipped = (selection?.PreSubmitSkippedCount ?? 0) + unreported;
            StatusMessage=$"批量{operation}完成：计划 {submitted} 项，成功 {succeeded} 项，失败 {failed} 项，跳过/未返回 {skipped} 项。{firstFailure}";
            plugin.ShowError(StatusMessage);
        }

        private void ReportMediaClassificationResult(string operation, MediaClassificationBatchResultDto result, int requestedCount)
        {
            var conflict = Math.Max(0, result.ConflictCount);
            var skipped = Math.Max(0, result.SkippedCount);
            var completed = result.Items?.Count(x => string.Equals(x.State, "Applied", StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.State, "Undone", StringComparison.OrdinalIgnoreCase)) ?? 0;
            var unreported = Math.Max(0, requestedCount - completed - conflict - skipped);
            if (conflict == 0 && skipped == 0 && unreported == 0)
            {
                ConfirmSuccess($"{operation}完成：{result.SummaryDisplay}");
                return;
            }

            StatusMessage = $"{operation}完成但存在部分结果：已处理 {completed} 项，冲突 {conflict} 项，跳过 {skipped + unreported} 项。";
            var detail = result.Items?.FirstOrDefault(x => string.Equals(x.State, "Conflict", StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.State, "Skipped", StringComparison.OrdinalIgnoreCase))?.Message;
            plugin.ShowWarning(StatusMessage + (string.IsNullOrWhiteSpace(detail) ? string.Empty : $"\n{detail}"));
        }

        private static MediaInboxBatchSelection CaptureInboxMediaSelection(object? value)
        {
            var raw = (value as IList)?.Cast<object>().OfType<MediaItemDto>().ToList() ?? new List<MediaItemDto>();
            var invalidCount = raw.Count(x => string.IsNullOrWhiteSpace(x.MediaId));
            var items = raw
                .Where(x => !string.IsNullOrWhiteSpace(x.MediaId))
                .GroupBy(x => x.MediaId, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.First())
                .ToList();
            return new MediaInboxBatchSelection(items, raw.Count, raw.Count - invalidCount - items.Count, invalidCount);
        }

        private static List<MediaItemDto> GetSelectedInboxMedia(object? value)
            => CaptureInboxMediaSelection(value).Items.ToList();

        private bool FilterMedia(object value)
        {
            if(value is not MediaItemDto item)return false;
            if(string.Equals(MediaFilter,"截图",StringComparison.Ordinal)&&item.Kind!=MediaKind.Screenshot)return false;
            if(string.Equals(MediaFilter,"录像",StringComparison.Ordinal)&&item.Kind!=MediaKind.VideoClip)return false;
            if(string.Equals(MediaFilter,"收藏",StringComparison.Ordinal)&&!item.IsFavorite)return false;
            if(string.IsNullOrWhiteSpace(MediaSearchText))return true;
            return (item.MediaId ?? string.Empty).IndexOf(MediaSearchText, StringComparison.OrdinalIgnoreCase) >= 0
                   || (item.FileName??string.Empty).IndexOf(MediaSearchText,StringComparison.OrdinalIgnoreCase)>=0
                   || (item.Comment??string.Empty).IndexOf(MediaSearchText,StringComparison.OrdinalIgnoreCase)>=0
                   || (item.SourceDisplay??string.Empty).IndexOf(MediaSearchText,StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
}
