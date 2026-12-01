using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GameSaveCenter.Playnite.Converters;
using GameSaveCenter.Playnite.Infrastructure;
using Microsoft.Win32;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private readonly LatestRequestCoordinator progressRecapRequests = new LatestRequestCoordinator();
        private readonly ProgressRecapSelectionOrder progressRecapSelectionOrder = new ProgressRecapSelectionOrder();
        private bool progressRecapKeepMissing = true;
        private bool progressRecapSaving;
        private BitmapSource? progressRecapPreview;
        private string progressRecapStatus = string.Empty;
        private ReadWaitFeedback? progressRecapWait;
        private LatestRequestCoordinator.RequestScope? progressRecapFeedbackScope;

        internal event EventHandler<ProgressRecapOrderMoveStartingEventArgs>? ProgressRecapOrderMoveStarting;
        internal event EventHandler<ProgressRecapOrderRemovalStartingEventArgs>? ProgressRecapOrderRemovalStarting;
        event EventHandler<ProgressRecapOrderMoveStartingEventArgs>? IProgressRecapOrderInteractionSource.ProgressRecapOrderMoveStarting
        {
            add => ProgressRecapOrderMoveStarting += value;
            remove => ProgressRecapOrderMoveStarting -= value;
        }
        event EventHandler<ProgressRecapOrderRemovalStartingEventArgs>? IProgressRecapOrderInteractionSource.ProgressRecapOrderRemovalStarting
        {
            add => ProgressRecapOrderRemovalStarting += value;
            remove => ProgressRecapOrderRemovalStarting -= value;
        }

        public bool ProgressRecapKeepMissing
        {
            get => progressRecapKeepMissing;
            set
            {
                if (progressRecapKeepMissing == value) return;
                SetValue(ref progressRecapKeepMissing, value);
                InvalidateProgressRecap();
            }
        }

        private int SelectedProgressRecapCount => progressRecapSelectionOrder?.Count ?? 0;
        public string ProgressRecapSelectionLabel => $"已选 {SelectedProgressRecapCount}/9 个进度";
        public bool HasProgressRecapItems => SelectedProgressRecapCount > 0;
        public System.Collections.ObjectModel.ObservableCollection<ProgressRecapOrderItemViewModel> ProgressRecapOrderItems
            => progressRecapSelectionOrder.Items;
        public BitmapSource? ProgressRecapPreview => progressRecapPreview;
        public string ProgressRecapStatus => progressRecapWait is { Text.Length: > 0 } ? progressRecapWait.Text : progressRecapStatus;
        public ReadWaitFeedback ProgressRecapWait => progressRecapWait ??= new ReadWaitFeedback(
            () => OnPropertyChanged(nameof(ProgressRecapStatus)));
        public ICommand PreviewProgressRecapCommand { get; private set; } = null!;
        public ICommand SaveProgressRecapCommand { get; private set; } = null!;
        public ICommand MoveProgressRecapItemUpCommand { get; private set; } = null!;
        public ICommand MoveProgressRecapItemDownCommand { get; private set; } = null!;
        public ICommand RemoveProgressRecapItemCommand { get; private set; } = null!;

        private void InitializeProgressRecapCommands()
        {
            PreviewProgressRecapCommand = new RelayCommand(
                _ => Observe(PreviewProgressRecapAsync()), _ => CanUseBackupGallery && SelectedProgressRecapCount >= 2);
            SaveProgressRecapCommand = new RelayCommand(
                _ =>
                {
                    var preview = progressRecapPreview;
                    if (preview != null) Observe(SaveProgressRecapAsync(preview));
                },
                _ => CanUseBackupGallery && !progressRecapSaving && progressRecapPreview != null);
            MoveProgressRecapItemUpCommand = new RelayCommand(
                item => MoveProgressRecapItem(item, -1),
                item => CanMoveProgressRecapItem(item, -1));
            MoveProgressRecapItemDownCommand = new RelayCommand(
                item => MoveProgressRecapItem(item, 1),
                item => CanMoveProgressRecapItem(item, 1));
            RemoveProgressRecapItemCommand = new RelayCommand(
                RemoveProgressRecapItem,
                item => CanUseBackupGallery && item is ProgressRecapOrderItemViewModel);
        }

        private bool CanMoveProgressRecapItem(object? value, int direction)
            => CanUseBackupGallery && value is ProgressRecapOrderItemViewModel item
                && progressRecapSelectionOrder.CanMove(item, direction);

        private void MoveProgressRecapItem(object? value, int direction)
        {
            if (value is not ProgressRecapOrderItemViewModel item
                || !progressRecapSelectionOrder.CanMove(item, direction)) return;
            var currentIndex = progressRecapSelectionOrder.Items.IndexOf(item);
            var adjacent = progressRecapSelectionOrder.Items[currentIndex + direction];
            ProgressRecapOrderMoveStarting?.Invoke(this,
                new ProgressRecapOrderMoveStartingEventArgs(item, adjacent, direction));
            if (!progressRecapSelectionOrder.Move(item, direction)) return;
            InvalidateProgressRecap();
        }

        private void RemoveProgressRecapItem(object? value)
        {
            if (value is not ProgressRecapOrderItemViewModel item) return;
            var currentIndex = progressRecapSelectionOrder.Items.IndexOf(item);
            if (currentIndex < 0) return;
            var focusTarget = currentIndex + 1 < progressRecapSelectionOrder.Count
                ? progressRecapSelectionOrder.Items[currentIndex + 1]
                : currentIndex > 0 ? progressRecapSelectionOrder.Items[currentIndex - 1] : null;
            ProgressRecapOrderRemovalStarting?.Invoke(this,
                new ProgressRecapOrderRemovalStartingEventArgs(item, focusTarget));

            var card = BackupGalleryItems.FirstOrDefault(candidate =>
                ProgressRecapIdentity.From(candidate.Backup).Equals(item.Identity));
            if (card?.IsSelected == true)
            {
                card.IsSelected = false;
                return;
            }

            if (!progressRecapSelectionOrder.Remove(item.Identity)) return;
            foreach (var visibleCard in BackupGalleryItems) visibleCard.NotifyRecapAvailability();
            InvalidateProgressRecap();
        }

        private void OnBackupGalleryCardSelectionChanged(BackupGalleryCardViewModel card)
        {
            if (card.IsSelected) progressRecapSelectionOrder.Add(card);
            else progressRecapSelectionOrder.Remove(ProgressRecapIdentity.From(card.Backup));
            foreach (var visibleCard in BackupGalleryItems) visibleCard.NotifyRecapAvailability();
            InvalidateProgressRecap();
        }

        private void InvalidateProgressRecap()
        {
            progressRecapRequests?.Cancel();
            progressRecapFeedbackScope = null;
            progressRecapWait?.Reset();
            progressRecapPreview = null;
            progressRecapStatus = string.Empty;
            NotifyProgressRecapChanged();
        }

        private void CancelPendingProgressRecapPreview()
        {
            var pending = progressRecapRequests?.CancelIfActive() == true || progressRecapFeedbackScope != null;
            progressRecapFeedbackScope = null;
            progressRecapWait?.Reset();
            if (!pending) return;
            progressRecapStatus = string.Empty;
            OnPropertyChanged(nameof(ProgressRecapStatus));
        }

        private async Task PreviewProgressRecapAsync()
        {
            var selected = progressRecapSelectionOrder.Items.ToArray();
            if (selected.Length < 2 || selected.Length > 9) return;
            var keepMissing = ProgressRecapKeepMissing;
            var culture = CultureInfo.CurrentUICulture;
            var request = progressRecapRequests.Begin();
            progressRecapFeedbackScope = request;
            progressRecapPreview = null;
            progressRecapStatus = string.Empty;
            ProgressRecapWait.Begin("正在生成回顾图预览…", "已取消回顾图预览，保留所选进度。",
                () => progressRecapRequests.Cancel());
            NotifyProgressRecapChanged();
            try
            {
                var cards = await Task.WhenAll(selected.Select(async item =>
                {
                    var photo = string.IsNullOrEmpty(item.Cover.ArchivePath) ? null :
                        await AsyncThumbnailLoader.LoadAsync(item.Cover.ArchivePath, 460, request.Token).ConfigureAwait(false);
                    var time = item.Backup.CreatedUtc;
                    var date = time == DateTime.MinValue ? "日期未知" : time.ToLocalTime().ToString("yyyy-MM-dd");
                    return new ProgressRecapCard(photo, date, item.Backup.Comment);
                })).ConfigureAwait(false);
                var visible = keepMissing ? cards : cards.Where(card => card.Picture != null).ToArray();
                BitmapSource? preview = null;
                if (visible.Length >= 2)
                {
                    preview = await ProgressRecapRenderer.RenderOnStaThreadAsync(visible, culture, request.Token)
                        .ConfigureAwait(false);
                }

                ApplyOnUi(() =>
                {
                    if (!progressRecapRequests.IsCurrent(request) || !CanUseBackupGallery) return;
                    if (preview == null)
                    {
                        progressRecapStatus = "可用截图少于 2 张。请多选进度或保留缺图占位。";
                    }
                    else
                    {
                        progressRecapPreview = preview;
                        progressRecapStatus = $"预览包含 {visible.Length} 个进度";
                    }
                    progressRecapRequests.End(request);
                    FinishProgressRecapRead(request);
                    NotifyProgressRecapChanged();
                });
            }
            catch (OperationCanceledException) when (request.Token.IsCancellationRequested) { }
            catch (Exception)
            {
                ApplyOnUi(() =>
                {
                    if (!progressRecapRequests.IsCurrent(request)) return;
                    progressRecapStatus = "无法生成回顾图预览";
                    progressRecapRequests.End(request);
                    FinishProgressRecapRead(request);
                    NotifyProgressRecapChanged();
                });
            }
            finally
            {
                progressRecapRequests.End(request);
                ApplyOnUi(() => FinishProgressRecapRead(request));
            }
        }

        private void FinishProgressRecapRead(LatestRequestCoordinator.RequestScope request)
        {
            if (!ReferenceEquals(progressRecapFeedbackScope, request)) return;
            progressRecapFeedbackScope = null;
            progressRecapWait?.End();
        }

        private async Task SaveProgressRecapAsync(BitmapSource preview)
        {
            if (progressRecapSaving) return;
            progressRecapSaving = true;
            RaiseCommandStates();
            try
            {
                var dialog = new SaveFileDialog
                {
                    FileName = $"游玩进度-{DateTime.Today:yyyy-MM-dd}",
                    Filter = "PNG 图片 (*.png)|*.png",
                    DefaultExt = ".png",
                    AddExtension = true,
                    OverwritePrompt = true
                };
                if (dialog.ShowDialog() != true) return;
                var destination = dialog.FileName;
                await Task.Run(() => ProgressRecapRenderer.SavePng(preview, destination)).ConfigureAwait(false);
                ApplyOnUi(() =>
                {
                    if (!ReferenceEquals(preview, progressRecapPreview)) return;
                    progressRecapStatus = "回顾图已保存";
                    NotifyProgressRecapChanged();
                });
            }
            catch (Exception error)
            {
                ApplyOnUi(() =>
                {
                    if (!ReferenceEquals(preview, progressRecapPreview)) return;
                    progressRecapStatus = DescribeProgressRecapSaveFailure(error);
                    NotifyProgressRecapChanged();
                });
            }
            finally
            {
                ApplyOnUi(() =>
                {
                    progressRecapSaving = false;
                    RaiseCommandStates();
                });
            }
        }

        internal static string DescribeProgressRecapSaveFailure(Exception error)
        {
            for (var cause = error; cause != null; cause = cause.InnerException)
            {
                if (cause.HResult == unchecked((int)0x80070070) || cause.HResult == unchecked((int)0x80070027))
                    return "目标磁盘空间不足。请释放空间，或选择其他目录再保存。";
            }
            return "无法保存回顾图";
        }

        private void NotifyProgressRecapChanged()
        {
            OnPropertyChanged(nameof(ProgressRecapSelectionLabel));
            OnPropertyChanged(nameof(HasProgressRecapItems));
            OnPropertyChanged(nameof(ProgressRecapStatus));
            OnPropertyChanged(nameof(ProgressRecapPreview));
            RaiseCommandStates();
        }
    }
}
