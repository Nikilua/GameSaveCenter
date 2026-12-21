using System.Text;
using Microsoft.Extensions.Logging;
using GameSaveCenter.Worker.Persistence;
using GameSaveCenter.Worker.Services;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace GameSaveCenter.Worker.Infrastructure;

public sealed partial class LudusaviClient
{
    internal async Task<LudusaviCommandResult> BackupGameAsync(SqliteStateStore store, string gameId, string title,
        bool force, bool preview, CancellationToken token, string? restoreVersion = null, string? restoreRepository = null,
        IReadOnlySet<string>? beforeIds = null, string? verificationRoot = null)
    {
        var set = await store.GetManagedRulesAsync(gameId, token).ConfigureAwait(false);
        try
        {
            var protection = restoreVersion == null || verificationRoot != null ? null : await PreRestoreRetention.CreateAsync(store, gameId,
                _options.LudusaviBackupDirectory, beforeIds ?? throw new InvalidOperationException("缺少保护快照前版本清单。"), token).ConfigureAwait(false);
            if (set == null) return await BackupCoreAsync(new[] { title }, force, preview, token, protection, verificationRoot).ConfigureAwait(false);
            if (set.Title != title || (await store.GetGameMatchesAsync(token).ConfigureAwait(false)).Any(x =>
                !string.Equals(x.Key, gameId, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Value.Name, title, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("规则归属已变化或存在重名冲突，请重新核对。");
            var scope = new ManagedRuleScope(_options);
            if (restoreVersion == null)
            {
                if (!set.Rules.Any(x => x.Enabled))
                {
                    if (set.Synthetic) return LudusaviCommandResult.Failure("MANAGED_RULE_DISABLED", "该游戏没有启用的自定义规则。");
                    return await BackupAsync(new[] { title }, force, preview, token).ConfigureAwait(false);
                }
                foreach (var rule in set.Rules.Where(x => x.Enabled)) scope.Add(rule, token);
            }
            else
            {
                // Capture only current files targeted by this explicitly confirmed restore.
                // This covers removed rules without turning them on for future backups.
                var target = await RestoreFromPathAsync(restoreRepository ?? _options.LudusaviBackupDirectory, title,
                    restoreVersion, true, token).ConfigureAwait(false);
                if (!target.Success || !target.Json.HasValue || LudusaviResultParser.SomeGamesFailed(target.Json.Value))
                    throw new InvalidOperationException("无法核对恢复前快照范围。");
                IncludeRestoreTargets(scope, target.Json.Value, title, restoreVersion);
            }
            return await RunManagedBackupAsync(set, scope, force, preview, token, protection, verificationRoot).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { return LudusaviCommandResult.Failure("MANAGED_RULE_INVALID", ex.Message); }
    }

    internal Task<LudusaviCommandResult> BackupGameToVerificationRootAsync(SqliteStateStore store, string gameId, string title,
        string restoreVersion, string verificationRoot, CancellationToken token)
    {
        var root = Path.GetFullPath(verificationRoot);
        if (!string.Equals(Path.GetDirectoryName(root), Path.GetFullPath(_options.DataDirectory), StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(root).StartsWith("RestoreReuseVerification-", StringComparison.Ordinal)
            || Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidOperationException("不允许在未知目录生成恢复保护验证备份。");
        VerifiedExistingRestoreProtection.CheckDirectoryAncestors(root);
        return BackupGameAsync(store, gameId, title, true, false, token, restoreVersion, verificationRoot: root);
    }

    private static void IncludeRestoreTargets(ManagedRuleScope scope, System.Text.Json.JsonElement preview, string title, string version)
    {
        var current = LudusaviResultParser.ParseOperationSnapshot(preview, title, version, DateTime.UtcNow);
        if (current.Files.Count == 0) throw new InvalidOperationException("恢复版本没有可核对的文件。");
        foreach (var file in current.Files) scope.IncludeCurrentRestoreTarget(file.RelativePath);
    }

    internal async Task RecheckManagedRestoreAsync(SqliteStateStore store, string gameId, string title, string version,
        System.Text.Json.JsonElement preview, System.Text.Json.JsonElement protection, CancellationToken token)
    {
        if (await store.GetManagedRulesAsync(gameId, token).ConfigureAwait(false) == null) return;
        var scope = new ManagedRuleScope(_options);
        IncludeRestoreTargets(scope, preview, title, version);
        var captured = LudusaviResultParser.ParseOperationSnapshot(protection, title, "PreRestore", DateTime.UtcNow);
        if (!scope.Files.IsSubsetOf(captured.Files.Select(x => Path.GetFullPath(x.RelativePath))))
            throw new WorkerOperationException("RESTORE_PRERESTORE_FAILED", "恢复目标出现未保护的现有文件，已停止写入。");
    }

    internal async Task<LudusaviCommandResult> RunManagedBackupAsync(ManagedRuleSet set, ManagedRuleScope scope,
        bool force, bool preview, CancellationToken token, PreRestoreRetention? protection = null, string? verificationRoot = null)
    {
        if (!IsAvailable) return LudusaviCommandResult.Failure("LUDUSAVI_NOT_CONFIGURED", "Ludusavi 尚未配置。");
        var folder = Path.Combine(_options.DataDirectory, "RuleSessions", Guid.NewGuid().ToString("N"));
        try
        {
            var sessions = Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
            if ((sessions.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("私有规则目录不能是链接。");
            Directory.CreateDirectory(folder);
            var expected = await WritePrivateProfileAsync(folder, set, scope, token).ConfigureAwait(false);
            var isolated = new LudusaviClient(_options, _runner, _logger) { ProfileDirectory = folder };
            var target = new[] { set.Title };
            var probe = await isolated.BackupAsync(target, force, true, token).ConfigureAwait(false);
            if (!probe.Success || !probe.Json.HasValue || LudusaviResultParser.SomeGamesFailed(probe.Json.Value))
                return LudusaviCommandResult.Failure("MANAGED_RULE_PREVIEW", "自定义规则预览失败。" + probe.ErrorMessage);
            var snapshot = LudusaviResultParser.ParseOperationSnapshot(probe.Json.Value, set.Title, "preview", DateTime.UtcNow);
            var reported = snapshot.Files.Select(file => Path.GetFullPath(file.RelativePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!reported.SetEquals(expected))
                return LudusaviCommandResult.Failure("MANAGED_RULE_SCOPE", "实际预览与已确认文件范围不符，请检查排除项、重定向及规则。");
            if (preview) return probe;
            if (reported.Count == 0) return LudusaviCommandResult.Failure("MANAGED_RULE_EMPTY", "已启用的规则暂无可备份文件。");
            return await isolated.BackupCoreAsync(target, force, false, token, protection, verificationRoot).ConfigureAwait(false);
        }
        finally
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { _logger.LogWarning("未能清理本次私有规则目录。"); }
        }
    }

    // Only the disposable copy is ever written. Preserve native filters, roots,
    // redirects, custom integration mode and built-in entries for a matched title.
    private async Task<HashSet<string>> WritePrivateProfileAsync(string folder, ManagedRuleSet set, ManagedRuleScope scope, CancellationToken token)
    {
        var expected = new HashSet<string>(scope.Files, StringComparer.OrdinalIgnoreCase);
        var config = new YamlMappingNode();
        var manifest = Path.Combine(folder, "manifest.yaml");
        if (!set.Synthetic)
        {
            var source = ProfileDirectory;
            if (source == null)
            {
                var path = await _runner.RunAsync(_options.LudusaviExecutable, new[] { "--no-manifest-update", "config", "path" },
                    null, TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
                var configFile = path.StandardOutput.Trim();
                if (!path.Success || !Path.IsPathFullyQualified(configFile) || Path.GetFileName(configFile) != "config.yaml")
                    throw new InvalidOperationException("无法确认 Ludusavi 配置位置。");
                source = Path.GetDirectoryName(configFile)!;
            }
            var input = Path.Combine(source, "config.yaml");
            if (File.Exists(input))
            {
                var yaml = new YamlStream();
                yaml.Load(new StringReader(await File.ReadAllTextAsync(input, token).ConfigureAwait(false)));
                config = yaml.Documents.Single().RootNode as YamlMappingNode ?? throw new InvalidDataException("原配置不可读。");
            }
            var native = Path.Combine(source, "manifest.yaml");
            if (File.Exists(native)) File.Copy(native, manifest);
            else await File.WriteAllTextAsync(manifest, "{}", token).ConfigureAwait(false);
            // Verify that the copy can still resolve the original title before extending it.
            // Compare the union, not only the new paths: malformed overlays must not drop
            // existing user or built-in files, or silently broaden the scope.
            if (File.Exists(input)) File.Copy(input, Path.Combine(folder, "config.yaml"));
            var original = new LudusaviClient(_options, _runner, _logger) { ProfileDirectory = folder };
            var before = await original.BackupAsync(new[] { set.Title }, true, true, token).ConfigureAwait(false);
            if (!before.Success || !before.Json.HasValue || LudusaviResultParser.SomeGamesFailed(before.Json.Value))
                throw new InvalidOperationException("无法在副本中验证原有匹配，未启用新规则。");
            foreach (var file in LudusaviResultParser.ParseOperationSnapshot(before.Json.Value, set.Title, "preview", DateTime.UtcNow).Files)
                expected.Add(Path.GetFullPath(file.RelativePath));
        }
        if (!File.Exists(manifest)) await File.WriteAllTextAsync(manifest, "{}", token).ConfigureAwait(false);
        config.Children["release"] = new YamlMappingNode { { "check", "false" } };
        if (!config.Children.ContainsKey("customGames")) config.Add("customGames", new YamlSequenceNode());
        var games = (YamlSequenceNode)config.Children["customGames"];
        var game = games.Children.Cast<YamlMappingNode>().SingleOrDefault(item =>
            item.Children.TryGetValue("name", out var name) && string.Equals(((YamlScalarNode)name).Value, set.Title, StringComparison.OrdinalIgnoreCase));
        if (game == null)
        {
            if (!set.Synthetic && new FileInfo(manifest).Length <= 2)
                throw new InvalidOperationException("缺少原始 Ludusavi 清单，不能以自定义规则取代已有匹配。");
            game = new YamlMappingNode { { "name", Literal(set.Title) }, { "integration", "extend" } };
            games.Add(game);
        }
        if (!game.Children.ContainsKey("files")) game.Add("files", new YamlSequenceNode());
        var files = (YamlSequenceNode)game.Children["files"];
        foreach (var path in scope.Files) files.Add(Literal(path.Replace('\\', '/')));
        var output = new YamlStream(new YamlDocument(config));
        using var buffer = new StringWriter();
        output.Save(buffer, assignAnchors: false);
        await File.WriteAllTextAsync(Path.Combine(folder, "config.yaml"), buffer.ToString(), new UTF8Encoding(false), token).ConfigureAwait(false);

        return expected;

        static YamlScalarNode Literal(string value) => new(value) { Style = ScalarStyle.DoubleQuoted };
    }
}
