using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Infrastructure;
using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Services;

internal sealed class ManagedSaveRuleService(WorkerOptions options, SqliteStateStore store,
    LudusaviClient ludusavi, GameOperationLock gameLock)
{
    internal async Task<ManagedSaveRuleResultDto> ExecuteAsync(ManagedSaveRuleRequestDto request,
        bool mutate, CancellationToken token)
    {
        var result = new ManagedSaveRuleResultDto { PlayniteId = request.PlayniteId };
        try
        {
            var id = request.PlayniteId;
            using var lease = await gameLock.AcquireAsync(id, TimeSpan.FromSeconds(10), token).ConfigureAwait(false)
                ?? throw new InvalidOperationException("该游戏正在操作中，请稍后重试。");
            var game = await store.GetGameAsync(id, token).ConfigureAwait(false) ?? throw new InvalidOperationException("未找到游戏。");
            var set = await store.GetManagedRulesAsync(id, token).ConfigureAwait(false);
            var matches = await store.GetGameMatchesAsync(token).ConfigureAwait(false);
            if (set == null)
            {
                var title = matches.GetValueOrDefault(id).Name;
                var synthetic = string.IsNullOrWhiteSpace(title);
                if (synthetic) title = "GameSaveCenter-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(game.PlayniteId)));
                set = new(game.PlayniteId, title, synthetic, 0, new());
            }
            result.Rules = set.Rules;
            if (!mutate && request.Action == "List")
            {
                await ReadStatusAsync(set, result, token).ConfigureAwait(false);
                result.Success = true;
                return result;
            }
            request.Path = ManagedRuleScope.ExactPath(request.Path);
            var previous = set.Rules.FirstOrDefault(x => string.Equals(x.Path, request.Path, StringComparison.OrdinalIgnoreCase));
            if (mutate && request.Action is "Disable" or "Remove")
            {
                if (previous == null) throw new InvalidOperationException("规则不存在，请刷新。");
                await store.CommitManagedRuleAsync(set, request, token).ConfigureAwait(false);
                if (request.Action == "Remove") set.Rules.Remove(previous);
                else { previous.Enabled = false; previous.State = "Disabled"; }
                result.Success = true;
                result.Summary = "已停止该规则的后续采集。原生规则和历史版本不受影响。";
                return result;
            }
            if (request.Action != (mutate ? "Enable" : "Preview"))
                throw new InvalidOperationException("请先预览，再确认启用。");
            if (set.Title.StartsWith('-') || matches.Any(x => !string.Equals(x.Key, id, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Value.Name, set.Title, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("匹配名称存在归属冲突，无法安全启用。");
            if (previous != null) set.Rules.Remove(previous);
            if (set.Rules.Count >= 100) throw new InvalidOperationException("每款游戏最多保留 100 条规则。");
            var proposed = new ManagedSaveRuleDto { Path = request.Path, Recursive = request.Recursive, Enabled = true };
            set.Rules.Add(proposed);
            var scope = new ManagedRuleScope(options);
            foreach (var rule in set.Rules.Where(x => x.Enabled)) scope.Add(rule, token);
            var operation = await ludusavi.RunManagedBackupAsync(set, scope, true, true, token).ConfigureAwait(false);
            if (!operation.Success) throw new InvalidOperationException(operation.ErrorMessage);
            var signature = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            {
                set.GameId, set.Title, set.Revision, request.Path, request.Recursive, proposed.TotalBytes,
                files = scope.Files.OrderBy(path => path, StringComparer.Ordinal).ToArray()
            })));
            if (!mutate)
            {
                proposed.Enabled = false;
                proposed.State = "Preview";
                result.Confirmation = signature;
                result.Summary = "将采集该范围内的所有文件，包括非存档及以后新增的文件。原有规则继续生效；自动备份与上传沿用游戏策略。";
            }
            else
            {
                if (!string.Equals(signature, request.Confirmation, StringComparison.Ordinal))
                    throw new InvalidOperationException("待确认的文件范围或规则已变化，请重新预览。");
                await store.CommitManagedRuleAsync(set, request, token).ConfigureAwait(false);
                result.Summary = proposed.FileCount == 0 ? "规则已启用，目录中暂无文件。" : "规则已启用，可立即备份。";
            }
            result.Success = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result.Summary = "未更改规则：" + ex.Message;
            foreach (var rule in result.Rules.Where(x => x.Enabled))
            {
                rule.State = "Error";
                rule.Detail = result.Summary;
            }
        }
        return result;
    }

    private async Task ReadStatusAsync(ManagedRuleSet set, ManagedSaveRuleResultDto result, CancellationToken token)
    {
        var scope = new ManagedRuleScope(options);
        foreach (var rule in set.Rules.Where(x => x.Enabled))
        {
            try { scope.Add(rule, token); }
            catch (Exception ex) when (ex is not OperationCanceledException) { rule.State = "Error"; rule.Detail = ex.Message; }
        }
        if (set.Rules.Any(x => x.Enabled))
        {
            var error = set.Rules.Any(x => x.State == "Error") ? "存在失效路径，请修正或停用后重试。" : "";
            if (error.Length == 0)
            {
                var preview = await ludusavi.RunManagedBackupAsync(set, scope, true, true, token).ConfigureAwait(false);
                if (!preview.Success) error = preview.ErrorMessage;
            }
            if (error.Length > 0)
            {
                result.Summary = error;
                foreach (var rule in set.Rules.Where(x => x.Enabled && x.State != "Error"))
                { rule.State = "Error"; rule.Detail = error; }
            }
        }

        // Old decisions and old per-title JSON exports are hints, not authority to collect.
        var known = set.Rules.Select(x => x.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var directory = Path.Combine(options.DataDirectory, "CustomRuleDrafts");
        if (Directory.Exists(directory))
        {
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*.json").Where(f =>
                f.Name.EndsWith("-" + set.GameId + ".json", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 65536) continue;
                    using var json = JsonDocument.Parse(await File.ReadAllTextAsync(file.FullName, token).ConfigureAwait(false));
                    var root = json.RootElement;
                    if (!string.Equals(root.GetProperty("playniteId").GetString(), set.GameId, StringComparison.OrdinalIgnoreCase)) continue;
                    var path = SqliteStateStore.NormalizeCandidatePath(root.GetProperty("path").GetString()!);
                    if (known.Add(path)) set.Rules.Add(new() { Path = path, Recursive = root.TryGetProperty("includeSubdirectories", out var value) && value.ValueKind == JsonValueKind.True });
                }
                catch (Exception ex) when (ex is not OperationCanceledException) { result.Summary = "部分历史草稿不可读，未自动启用。"; }
            }
        }
        foreach (var path in await store.GetAcceptedPathsAsync(set.GameId, token).ConfigureAwait(false))
            if (known.Add(path)) set.Rules.Add(new() { Path = path });
    }
}
