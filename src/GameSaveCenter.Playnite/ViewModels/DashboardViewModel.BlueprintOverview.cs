using System;
using System.Linq;
using System.Windows.Input;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private bool libraryRefreshFailed;
        public bool IsLibrarySnapshotStale => libraryRefreshFailed || (IsDashboardSnapshotLoaded && IsWorkerOffline);
        public string LibrarySnapshotTime => IsLibrarySnapshotStale
            ? (IsDashboardSnapshotLoaded ? $"显示上次快照 · {OverviewSnapshotUpdatedDisplay}" : "尚未取得快照")
            : IsDashboardSnapshotLoaded ? OverviewSnapshotUpdatedDisplay : "正在读取…";

        public string LibrarySnapshotCompactTime => OverviewSnapshotDisplay.LibraryHeading(
            IsDashboardSnapshotLoaded, IsLibrarySnapshotStale, Snapshot.GeneratedUtc);

        private void UpdateLibraryRefreshState(bool failed)
        {
            libraryRefreshFailed = failed;
            OnPropertyChanged(nameof(IsLibrarySnapshotStale));
            OnPropertyChanged(nameof(LibrarySnapshotTime));
            OnPropertyChanged(nameof(LibrarySnapshotCompactTime));
            if (failed) NotifyOverviewPriorityChanged();
        }

        private ICommand? selectRecentGame;
        private ICommand? browseRecentGames;
        private ICommand? findCurrentGamePaths;

        public ICommand SelectRecentGameCommand => selectRecentGame ??= new RelayCommand(id =>
        {
            var game = Games.FirstOrDefault(row => string.Equals(row.PlayniteId, id as string, StringComparison.OrdinalIgnoreCase));
            if (game != null) SelectedGame = game;
            else StatusMessage = "此游戏已不在当前库中，请刷新后重试。";
        }, id => !IsBusy && !string.IsNullOrWhiteSpace(id as string));

        public ICommand BrowseRecentGamesCommand => browseRecentGames ??= new RelayCommand(_ =>
        {
            GamePicker.ClearFiltersCommand.Execute(null);
            GamePicker.SortMode = "最近游玩";
            GamePickerRequested?.Invoke(this, EventArgs.Empty);
        });

        public ICommand FindCurrentGamePathsCommand => findCurrentGamePaths ??= new RelayCommand(_ =>
        {
            SaveTabIndex = 1;
            CurrentWorkspace = WorkspaceKind.Saves;
            RequestWorkspaceLoad();
        }, _ => !IsBusy && gamePicker?.SelectedGame != null);

        // Only resolve SDK references on the dispatcher. Existence checks, metadata and
        // decoding belong to the bounded thumbnail loader. Never fetch network artwork.
        internal string? GetLibraryArtwork(string playniteId, bool cover)
        {
            if (!Guid.TryParse(playniteId, out var gameId)) return null;
            try
            {
                var database = plugin.PlayniteApi.Database;
                var game = database.Games.Get(gameId);
                var reference = cover ? game?.CoverImage : game?.BackgroundImage;
                if (string.IsNullOrWhiteSpace(reference)) return null;
                if (Uri.TryCreate(reference, UriKind.Absolute, out var original) && (!original.IsFile || original.IsUnc))
                    return null;
                var path = database.GetFullFilePath(reference!);
                return Uri.TryCreate(path, UriKind.Absolute, out var file) && file.IsFile && !file.IsUnc
                    ? file.LocalPath : null;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
            {
                // Metadata may disappear as Playnite updates its library. Fall back to the
                // cover or themed surface, not another game's last successful image.
                return null;
            }
        }
    }
}
