using System.Security.Cryptography;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;
using Microsoft.Extensions.Logging;

namespace GameSaveCenter.Worker.Services;

/// <summary>
/// Batch path migration: rewrites stored absolute path prefixes in SQLite and Worker
/// settings when backup/media/game-tool roots move. It never moves or deletes files.
/// </summary>
public sealed class PathRemapService
{
    private readonly WorkerOptions _options;
    private readonly SqliteStateStore _store;
    private readonly MetadataBackupService _metadataBackup;
    private readonly ILogger<PathRemapService> _logger;

    public PathRemapService(WorkerOptions options, SqliteStateStore store, MetadataBackupService metadataBackup, ILogger<PathRemapService> logger)
    {
        _options = options;
        _store = store;
        _metadataBackup = metadataBackup;
        _logger = logger;
    }

    public async Task<PathRemapPreviewDto> PreviewAsync(PathRemapRequestDto request, CancellationToken token)
    {
        var oldRoot = NormalizeRoot(request.OldRoot);
        var newRoot = NormalizeRoot(request.NewRoot);
        ValidateRoots(oldRoot, newRoot);
        var rows = await _store.PreviewRemapPathsAsync(oldRoot, newRoot, token).ConfigureAwait(false);
        return BuildPreview(oldRoot, newRoot, rows, token);
    }

    private PathRemapPreviewDto BuildPreview(string oldRoot, string newRoot, List<SqliteStateStore.RemapRow> rows, CancellationToken token)
    {
        CheckDrafts(oldRoot, newRoot, token);
        var items = new List<PathRemapPreviewItemDto>();
        var missing = 0;
        using var fingerprint = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        fingerprint.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { oldRoot, newRoot }));
        void Include(long id, string category, string path, string target, bool directory)
        {
            token.ThrowIfCancellationRequested();
            var exists = Directory.Exists(target) || (!directory && File.Exists(target));
            if (!exists) missing++;
            fingerprint.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { id, category, path, target, exists }));
            items.Add(new PathRemapPreviewItemDto
            {
                Category = category, OldPath = path, NewPath = target, TargetExists = exists
            });
        }
        foreach (var row in rows) Include(row.RowId, row.Category, row.OldPath, row.NewPath, false);
        void IncludeSetting(string category, string path)
        {
            if (SqliteStateStore.RemapPath(path, oldRoot, newRoot) is { } target)
                Include(0, category, path, target, true);
        }
        IncludeSetting("存档目录设置", _options.LudusaviBackupDirectory);
        IncludeSetting("媒体目录设置", _options.MediaArchiveDirectory);
        var sample = items.OrderBy(x => x.TargetExists).Take(500).ToList();
        return new PathRemapPreviewDto
        {
            Items = sample,
            AffectedRowCount = items.Count,
            MissingTargetCount = missing,
            PreviewFingerprint = Convert.ToHexString(fingerprint.GetHashAndReset()),
            Summary = $"预览到 {items.Count} 条路径需要迁移（含 {items.Count - rows.Count} 项目录设置），其中 {missing} 条目标路径当前不存在。" +
                      (sample.Count < items.Count ? "明细优先展示缺失目标，最多显示 500 条。确认将作用于全部路径。" : "")
        };
    }

    private void CheckDrafts(string oldRoot, string newRoot, CancellationToken token)
    {
        var directory = Path.Combine(_options.DataDirectory, "CustomRuleDrafts");
        if (!Directory.Exists(directory)) return;
        try
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                token.ThrowIfCancellationRequested();
                var info = new FileInfo(file);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > 1024 * 1024)
                    throw new InvalidDataException();
                using var draft = JsonDocument.Parse(File.ReadAllText(file));
                if (!draft.RootElement.TryGetProperty("path", out var path) || !Path.IsPathFullyQualified(path.GetString() ?? ""))
                    throw new InvalidDataException();
                if (SqliteStateStore.RemapPath(path.GetString(), oldRoot, newRoot) != null)
                    throw new WorkerOperationException("PATH_REMAP_RULE_CONFLICT", "迁移涉及已有规则草稿，请先核对草稿路径。");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or InvalidOperationException)
        {
            throw new WorkerOperationException("PATH_REMAP_RULE_CONFLICT", "无法核对规则草稿，未执行迁移。", ex.Message);
        }
    }

    public async Task<PathRemapResultDto> RemapAsync(PathRemapRequestDto request, CancellationToken token)
    {
        if (!request.Confirmed)
            throw new WorkerOperationException("PATH_REMAP_NOT_CONFIRMED", "路径迁移需要用户明确确认。", "Confirmed=false");
        if (_options.SafeModeEnabled)
            throw new WorkerOperationException("PATH_REMAP_SAFE_MODE", "安全模式下只允许预览路径迁移。");
        var oldRoot = NormalizeRoot(request.OldRoot);
        var newRoot = NormalizeRoot(request.NewRoot);
        var preview = await PreviewAsync(request, token).ConfigureAwait(false);
        void ValidatePreview(PathRemapPreviewDto actual, string expected)
        {
            if (!string.IsNullOrEmpty(expected) && expected != actual.PreviewFingerprint)
                throw new WorkerOperationException("PATH_REMAP_STALE", "路径、归档或目标状态已变化，请重新预览。");
            if (actual.MissingTargetCount > 0 && !request.ApplyMissingTargets)
                throw new WorkerOperationException(
                    "PATH_REMAP_TARGET_MISSING",
                    $"存在 {actual.MissingTargetCount} 条目标路径不存在，已按默认策略跳过本次迁移。",
                    string.Join("；", actual.Items.Where(x => !x.TargetExists).Take(20).Select(x => x.NewPath)));
        }
        ValidatePreview(preview, request.PreviewFingerprint);
        var metadataBackup = await _metadataBackup.CreateAsync(new MetadataBackupCreateRequestDto(), token).ConfigureAwait(false);
        _logger.LogInformation("Path remap created metadata backup before apply: {PackagePath}", metadataBackup.PackagePath);
        var oldSave = _options.LudusaviBackupDirectory;
        var oldMedia = _options.MediaArchiveDirectory;
        var newSave = SqliteStateStore.RemapPath(oldSave, oldRoot, newRoot) ?? oldSave;
        var newMedia = SqliteStateStore.RemapPath(oldMedia, oldRoot, newRoot) ?? oldMedia;
        var affectedRows = await _store.RemapStoredPathsAsync(oldRoot, newRoot, token,
            rows => ValidatePreview(BuildPreview(oldRoot, newRoot, rows, token), preview.PreviewFingerprint),
            commit => _options.CommitRemappedPaths(oldSave, oldMedia, newSave, newMedia, commit)).ConfigureAwait(false);
        var updatedSettings = new List<string>();
        if (oldSave != newSave) updatedSettings.Add("存档目录");
        if (oldMedia != newMedia) updatedSettings.Add("媒体目录");
        var summary = $"路径迁移完成：{oldRoot} -> {newRoot}，更新 {affectedRows} 条数据库路径" +
                      (updatedSettings.Count > 0 ? "，同步 " + string.Join("、", updatedSettings) : "") + "。";
        _logger.LogInformation("Path remap completed: {AffectedRows} rows, settings {Settings}", affectedRows, string.Join(",", updatedSettings));
        return new PathRemapResultDto
        {
            OldRoot = oldRoot,
            NewRoot = newRoot,
            SaveDirectoryChange = oldSave == newSave ? null : new() { OldPath = oldSave, NewPath = newSave },
            MediaDirectoryChange = oldMedia == newMedia ? null : new() { OldPath = oldMedia, NewPath = newMedia },
            AffectedRows = affectedRows,
            UpdatedSettings = updatedSettings,
            Summary = summary
        };
    }

    private static void ValidateRoots(string oldRoot, string newRoot)
    {
        if (string.IsNullOrWhiteSpace(oldRoot) || string.IsNullOrWhiteSpace(newRoot))
            throw new WorkerOperationException("PATH_REMAP_EMPTY", "旧路径和新路径都不能为空。", oldRoot + " -> " + newRoot);
        if (string.Equals(oldRoot, newRoot, StringComparison.OrdinalIgnoreCase))
            throw new WorkerOperationException("PATH_REMAP_SAME", "旧路径和新路径相同，无需迁移。", oldRoot);
    }

    private static string NormalizeRoot(string value)
    {
        var expanded = Environment.ExpandEnvironmentVariables(value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(expanded)) return string.Empty;
        if (!Path.IsPathFullyQualified(expanded))
            throw new WorkerOperationException("PATH_REMAP_NOT_ABSOLUTE", "路径迁移只接受绝对路径。");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded));
    }
}
