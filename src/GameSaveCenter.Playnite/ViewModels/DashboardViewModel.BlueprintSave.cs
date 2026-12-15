using System.Windows.Input;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        private ICommand? retryBackupArtwork;

        // Reuse the version + game + read-generation guard; don't reload the whole
        // workspace and displace the player's current selection after an I/O failure.
        public ICommand RetryBackupArtworkCommand => retryBackupArtwork ??= new RelayCommand(
            _ => RefreshBackupCover(), _ => CanManageBackupCover && !IsWorkerOffline);
    }
}
