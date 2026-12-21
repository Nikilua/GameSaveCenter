using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace GameSaveCenter.Worker.Configuration;

/// <summary>
/// Validated Worker settings. Runtime values supplied by the Playnite plugin are
/// persisted locally so a Worker restart never silently loses the Ludusavi path.
/// Secrets remain in Rclone's own configuration.
/// </summary>
public sealed class WorkerOptions
{
    private readonly object _persistenceGate = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string DataDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameSaveCenter");
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N");
    public string WorkerSessionId { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>
    /// Request pipe name. The production default is fixed; an isolated name is useful for
    /// process-level recovery tests without competing with the user's running Worker.
    /// </summary>
    public string PipeName { get; set; } = ProtocolConstants.PipeName;
    /// <summary>Event pipe paired with <see cref="PipeName"/> for isolated Worker instances.</summary>
    public string EventPipeName { get; set; } = ProtocolConstants.EventPipeName;
    public bool SafeModeEnabled { get; set; }
    public bool SafeModeRequested { get; set; }
    public string LudusaviExecutable { get; set; } = string.Empty;
    public string LudusaviBackupDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GameSaveCenter", "Saves");
    public string RcloneExecutable { get; set; } = string.Empty;
    public string RcloneDestination { get; set; } = string.Empty;
    public string MediaArchiveDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "GameSaveCenter");
    public bool EnableLocalMirror { get; set; }
    public string LocalMirrorPath { get; set; } = string.Empty;
    public int ProcessPollingSeconds { get; set; } = 5;
    public int DefaultBackupIntervalMinutes { get; set; } = 30;
    public bool EnableProcessDetection { get; set; } = true;
    public bool EnableSessionSavePathDetection { get; set; } = true;
    // Startup-only scope for an isolated host, never persisted or set over IPC.
    public string IsolatedSavePathScanRoot { get; set; } = string.Empty;
    public bool EnableMediaSync { get; set; } = true;
    public bool EnableSteamMedia { get; set; } = true;
    public bool EnableXboxGameBarMedia { get; set; } = true;
    public bool EnableWindowsScreenshotMedia { get; set; } = true;
    public bool EnablePlatformAdjacentMedia { get; set; } = true;
    public bool EnableCustomMedia { get; set; } = true;
    public bool EnableCloudUpload { get; set; }
    public bool CloudUploadQueuePaused { get; set; }
    public int CloudUploadAllowedStartMinute { get; set; }
    public int CloudUploadAllowedEndMinute { get; set; } = 1440;
    public BackupStorageFormat BackupFormat { get; set; } = BackupStorageFormat.Zip;
    public string Compression { get; set; } = "zstd";
    public int CompressionLevel { get; set; } = 3;
    public int FullBackupLimit { get; set; } = 3;
    public int DifferentialBackupLimit { get; set; } = 5;
    public bool HealthInspectionEnabled { get; set; } = true;
    public int HealthInspectionIntervalMinutes { get; set; } = 1440;
    public int HealthInspectionStaleAfterDays { get; set; } = 30;
    public int HealthInspectionMaxDurationSeconds { get; set; } = 300;

    // Tests can simulate a full verification disk without filling a real volume.
    internal Func<string, long>? RestoreReuseFreeSpace { get; set; }
    public string DatabasePath => Path.Combine(DataDirectory, "gamesavecenter.db");
    public string LogDirectory => Path.Combine(DataDirectory, "Logs");
    public string DetectionSnapshotDirectory => Path.Combine(DataDirectory, "DetectionSnapshots");
    public string GameToolsDirectory => Path.Combine(DataDirectory, "GameTools");
    public string DownloadDirectory => Path.Combine(DataDirectory, "Downloads");
    public string RemoteBackupStagingDirectory => Path.Combine(DataDirectory, "RemoteBackups");
    public string RestoreReadinessDirectory => Path.Combine(DataDirectory, "RestoreReadiness");
    public string RuntimeSettingsPath => Path.Combine(DataDirectory, "worker-settings.json");
    public string StartupFailureCountPath => Path.Combine(DataDirectory, "startup-failure-count");
    public string InstanceMutexName => GetInstanceMutexName(PipeName);

    public static string ResolvePipeName(string? value)
        => NormalizeIpcName(value, ProtocolConstants.PipeName);

    public static string GetInstanceMutexName(string? pipeName)
        => "Local\\GameSaveCenter.Worker." + ResolvePipeName(pipeName);

    public static WorkerOptions Load(IConfiguration configuration)
    {
        var options = configuration.GetSection("GameSaveCenter").Get<WorkerOptions>() ?? new WorkerOptions();
        options.Normalize();
        options.LoadPersistedSettings();
        return options;
    }

    public void Apply(WorkerSettingsDto settings, bool persist = false)
    {
        lock (_persistenceGate) ApplyCore(settings, persist);
    }

    // Hold the same gate as settings.update. Publish the new file before committing
    // the SQLite transaction, and only then expose the new roots to live consumers.
    internal void CommitRemappedPaths(string oldSave, string oldMedia, string newSave, string newMedia, Action commit)
    {
        lock (_persistenceGate)
        {
            if (LudusaviBackupDirectory != oldSave || MediaArchiveDirectory != oldMedia || SafeModeEnabled)
                throw new Services.WorkerOperationException("PATH_REMAP_STALE", "目录设置或安全模式已变化，请重新预览。");
            if (oldSave == newSave && oldMedia == newMedia)
            {
                commit();
                return;
            }
            var settings = ToDto();
            settings.LudusaviBackupDirectory = newSave;
            settings.MediaArchiveDirectory = newMedia;
            var previous = File.Exists(RuntimeSettingsPath) ? File.ReadAllText(RuntimeSettingsPath) : null;
            AtomicFileWriter.WriteAllText(RuntimeSettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
            try { commit(); }
            catch
            {
                if (previous == null) File.Delete(RuntimeSettingsPath);
                else AtomicFileWriter.WriteAllText(RuntimeSettingsPath, previous);
                throw;
            }
            LudusaviBackupDirectory = newSave;
            MediaArchiveDirectory = newMedia;
        }
    }

    private void ApplyCore(WorkerSettingsDto settings, bool persist)
    {
        if (IsValidDeviceId(settings.DeviceId)) DeviceId = settings.DeviceId.ToLowerInvariant();
        SafeModeEnabled = settings.SafeModeEnabled;
        SafeModeRequested = settings.SafeModeRequested;
        LudusaviExecutable = Expand(settings.LudusaviExecutable);
        LudusaviBackupDirectory = Expand(settings.LudusaviBackupDirectory);
        RcloneExecutable = Expand(settings.RcloneExecutable);
        RcloneDestination = settings.RcloneDestination ?? string.Empty;
        MediaArchiveDirectory = Expand(settings.MediaArchiveDirectory);
        EnableLocalMirror = settings.EnableLocalMirror;
        LocalMirrorPath = Expand(settings.LocalMirrorPath);
        ProcessPollingSeconds = Math.Clamp(settings.ProcessPollingSeconds, 2, 60);
        DefaultBackupIntervalMinutes = Math.Clamp(settings.DefaultBackupIntervalMinutes, 1, 1440);
        EnableProcessDetection = settings.EnableProcessDetection;
        EnableSessionSavePathDetection = settings.EnableSessionSavePathDetection;
        EnableMediaSync = settings.EnableMediaSync;
        EnableSteamMedia = settings.EnableSteamMedia;
        EnableXboxGameBarMedia = settings.EnableXboxGameBarMedia;
        EnableWindowsScreenshotMedia = settings.EnableWindowsScreenshotMedia;
        EnablePlatformAdjacentMedia = settings.EnablePlatformAdjacentMedia;
        EnableCustomMedia = settings.EnableCustomMedia;
        EnableCloudUpload = settings.EnableCloudUpload;
        CloudUploadQueuePaused = settings.CloudUploadQueuePaused;
        CloudUploadAllowedStartMinute = Math.Clamp(settings.CloudUploadAllowedStartMinute, 0, 1439);
        CloudUploadAllowedEndMinute = Math.Clamp(settings.CloudUploadAllowedEndMinute, 1, 1440);
        BackupFormat = settings.BackupFormat;
        Compression = NormalizeCompression(settings.Compression);
        CompressionLevel = Math.Clamp(settings.CompressionLevel, -7, 22);
        FullBackupLimit = Math.Clamp(settings.FullBackupLimit, 1, 255);
        DifferentialBackupLimit = Math.Clamp(settings.DifferentialBackupLimit, 0, 255);
        HealthInspectionEnabled = settings.HealthInspectionEnabled;
        HealthInspectionIntervalMinutes = Math.Clamp(settings.HealthInspectionIntervalMinutes, 15, 10080);
        HealthInspectionStaleAfterDays = Math.Clamp(settings.HealthInspectionStaleAfterDays, 1, 3650);
        Normalize();
        if (persist) Persist();
    }

    public WorkerSettingsDto ToDto() => new()
    {
        DeviceId = DeviceId,
        SafeModeEnabled = SafeModeEnabled,
        SafeModeRequested = SafeModeRequested,
        LudusaviExecutable = LudusaviExecutable,
        LudusaviBackupDirectory = LudusaviBackupDirectory,
        RcloneExecutable = RcloneExecutable,
        RcloneDestination = RcloneDestination,
        MediaArchiveDirectory = MediaArchiveDirectory,
        EnableLocalMirror = EnableLocalMirror,
        LocalMirrorPath = LocalMirrorPath,
        ProcessPollingSeconds = ProcessPollingSeconds,
        DefaultBackupIntervalMinutes = DefaultBackupIntervalMinutes,
        EnableProcessDetection = EnableProcessDetection,
        EnableSessionSavePathDetection = EnableSessionSavePathDetection,
        EnableMediaSync = EnableMediaSync,
        EnableSteamMedia = EnableSteamMedia,
        EnableXboxGameBarMedia = EnableXboxGameBarMedia,
        EnableWindowsScreenshotMedia = EnableWindowsScreenshotMedia,
        EnablePlatformAdjacentMedia = EnablePlatformAdjacentMedia,
        EnableCustomMedia = EnableCustomMedia,
        EnableCloudUpload = EnableCloudUpload,
        CloudUploadQueuePaused = CloudUploadQueuePaused,
        CloudUploadAllowedStartMinute = CloudUploadAllowedStartMinute,
        CloudUploadAllowedEndMinute = CloudUploadAllowedEndMinute,
        BackupFormat = BackupFormat,
        Compression = Compression,
        CompressionLevel = CompressionLevel,
        FullBackupLimit = FullBackupLimit,
        DifferentialBackupLimit = DifferentialBackupLimit,
        HealthInspectionEnabled = HealthInspectionEnabled,
        HealthInspectionIntervalMinutes = HealthInspectionIntervalMinutes,
        HealthInspectionStaleAfterDays = HealthInspectionStaleAfterDays
    };

    public void RecordStartupFailure()
    {
        var count = 0;
        if (File.Exists(StartupFailureCountPath) && int.TryParse(File.ReadAllText(StartupFailureCountPath), out var parsed))
            count = parsed;
        count = Math.Min(10, count + 1);
        AtomicFileWriter.WriteAllText(StartupFailureCountPath, count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (count >= 3)
        {
            SafeModeRequested = true;
            Persist();
        }
    }

    public void RecordStartupSuccess()
    {
        try { if (File.Exists(StartupFailureCountPath)) File.Delete(StartupFailureCountPath); } catch { }
    }

    public void PersistNow() => Persist();

    public void ReloadPersistedSettings() => LoadPersistedSettings();

    private void Normalize()
    {
        if (!IsValidDeviceId(DeviceId)) DeviceId = Guid.NewGuid().ToString("N");
        PipeName = ResolvePipeName(PipeName);
        EventPipeName = NormalizeIpcName(EventPipeName, ProtocolConstants.EventPipeName);
        DataDirectory = Expand(DataDirectory);
        LudusaviExecutable = Expand(LudusaviExecutable);
        LudusaviBackupDirectory = Expand(LudusaviBackupDirectory);
        RcloneExecutable = Expand(RcloneExecutable);
        RcloneDestination = Environment.ExpandEnvironmentVariables(RcloneDestination ?? string.Empty);
        MediaArchiveDirectory = Expand(MediaArchiveDirectory);
        LocalMirrorPath = Expand(LocalMirrorPath);
        ProcessPollingSeconds = Math.Clamp(ProcessPollingSeconds, 2, 60);
        DefaultBackupIntervalMinutes = Math.Clamp(DefaultBackupIntervalMinutes, 1, 1440);
        Compression = NormalizeCompression(Compression);
        CompressionLevel = Math.Clamp(CompressionLevel, -7, 22);
        FullBackupLimit = Math.Clamp(FullBackupLimit, 1, 255);
        DifferentialBackupLimit = Math.Clamp(DifferentialBackupLimit, 0, 255);
        HealthInspectionIntervalMinutes = Math.Clamp(HealthInspectionIntervalMinutes, 15, 10080);
        HealthInspectionStaleAfterDays = Math.Clamp(HealthInspectionStaleAfterDays, 1, 3650);
        HealthInspectionMaxDurationSeconds = Math.Clamp(HealthInspectionMaxDurationSeconds, 30, 1800);
        CloudUploadAllowedStartMinute = Math.Clamp(CloudUploadAllowedStartMinute, 0, 1439);
        CloudUploadAllowedEndMinute = Math.Clamp(CloudUploadAllowedEndMinute, 1, 1440);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(GameToolsDirectory);
        Directory.CreateDirectory(DownloadDirectory);
        if (!string.IsNullOrWhiteSpace(LudusaviBackupDirectory)) Directory.CreateDirectory(LudusaviBackupDirectory);
        if (!string.IsNullOrWhiteSpace(MediaArchiveDirectory)) Directory.CreateDirectory(MediaArchiveDirectory);
    }

    private void LoadPersistedSettings()
    {
        try
        {
            if (!File.Exists(RuntimeSettingsPath)) return;
            var persisted = JsonSerializer.Deserialize<WorkerSettingsDto>(File.ReadAllText(RuntimeSettingsPath), JsonOptions);
            if (persisted != null) Apply(persisted, false);
        }
        catch
        {
            // Invalid runtime settings must not prevent the Worker from starting.
            // The next settings.update call will replace the damaged file atomically.
        }
    }

    private void Persist()
    {
        lock (_persistenceGate)
        {
            AtomicFileWriter.WriteAllText(RuntimeSettingsPath, JsonSerializer.Serialize(ToDto(), JsonOptions));
        }
    }

    private static string NormalizeCompression(string? value)
    {
        var normalized = (value ?? "zstd").Trim().ToLowerInvariant();
        return normalized is "none" or "deflate" or "bzip2" or "zstd" ? normalized : "zstd";
    }

    private static string Expand(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(value));
    }

    public string DeviceStorageKey => DeviceId;

    public static bool IsValidDeviceId(string? value)
        => value?.Length == 32 && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F');

    private static string NormalizeIpcName(string? value, string fallback)
    {
        var normalized = (value ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 240)
            return fallback;
        return normalized.All(c => c is >= 'a' and <= 'z'
            or >= 'A' and <= 'Z'
            or >= '0' and <= '9'
            or '.' or '-' or '_')
            ? normalized
            : fallback;
    }
}
