using System.Collections.Concurrent;
using System.Text.Json;
using GameSaveCenter.Contracts;
using Microsoft.Data.Sqlite;

namespace GameSaveCenter.Worker.Persistence;

public sealed partial class SqliteStateStore
{
    // A read-only preview is not a new archive, task or database mutation. Evidence is
    // deliberately short-lived; on restart we still show verified historical timestamps.
    private readonly ConcurrentDictionary<string, RuleObservation> _ruleObservations = new(StringComparer.OrdinalIgnoreCase);
    internal sealed record RuleObservation(Guid Generation, DateTime Utc, string Tool,
        ProtectionRuleState State, string Reason);

    internal RuleObservation BeginProtectionEvidence(string id)
    {
        var pending = new RuleObservation(Guid.NewGuid(), DateTime.UtcNow, _options.LudusaviExecutable,
            ProtectionRuleState.Unverified, "正在核对备份范围。");
        _ruleObservations[id] = pending;
        return pending;
    }

    internal void InvalidateProtectionEvidence(string id) => _ruleObservations.TryRemove(id, out _);

    internal bool CompleteProtectionEvidence(string id, RuleObservation pending, ProtectionRuleState state, string reason)
        => _ruleObservations.TryUpdate(id, pending with { Utc = DateTime.UtcNow, State = state, Reason = reason }, pending);

    internal (ProtectionRuleState State, string Reason) GetProtectionEvidence(DashboardGameRecord game, bool toolAvailable)
    {
        if (!string.IsNullOrWhiteSpace(game.LudusaviName) && toolAvailable)
        {
            if (_ruleObservations.TryGetValue(game.Descriptor.PlayniteId, out var item)
                && item.Tool == _options.LudusaviExecutable && DateTime.UtcNow - item.Utc < TimeSpan.FromMinutes(15))
                return (item.State, item.Reason);
            return (ProtectionRuleState.Unverified, "规则已匹配，需预览当前可备份范围。");
        }
        if (game.HasSaveClues)
            return (ProtectionRuleState.DiscoveryOnly, "发现存档线索，请到“路径与校验”确认。");
        return (ProtectionRuleState.Missing, !toolAvailable ? "请先配置可用的 Ludusavi。" : "尚无可用规则，请到“路径与校验”扫描或配置。");
    }

    // The policy, the prompt decision and the audit must either all commit or all roll back.
    // Read the live policy inside the same transaction so unrelated settings survive.
    internal async Task<bool> EnableProtectionAsync(string id, bool batch, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using var connection = Open(SqliteCacheMode.Private);
            await connection.OpenAsync(token).ConfigureAwait(false);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$id", id);
            command.CommandText = @"SELECT COALESCE(p.policy_json,'') FROM games g
                LEFT JOIN game_policies p ON p.playnite_id=g.playnite_id WHERE g.playnite_id=$id;";
            if (await command.ExecuteScalarAsync(token).ConfigureAwait(false) is not string json) return false;
            var policy = string.IsNullOrWhiteSpace(json) ? CreateDefaultGamePolicy()
                : JsonSerializer.Deserialize<BackupPolicyDto>(json, _json) ?? throw new JsonException("Invalid policy.");
            policy.Enabled = true;
            policy.BackupOnGameStop = true;
            if (batch) policy.BackupDuringPlay = true;
            command.CommandText = @"
INSERT INTO game_policies(playnite_id,policy_json,updated_utc) VALUES($id,$policy,$utc)
ON CONFLICT(playnite_id) DO UPDATE SET policy_json=excluded.policy_json,updated_utc=excluded.updated_utc;
INSERT INTO protection_prompt_states(playnite_id,state,last_save_recognized,last_observed_utc,last_prompt_utc,updated_utc)
VALUES($id,$enabled,0,NULL,NULL,$utc)
ON CONFLICT(playnite_id) DO UPDATE SET state=$enabled,updated_utc=$utc
WHERE $batch=0 OR protection_prompt_states.state NOT IN ($deferred,$dismissed);
INSERT INTO audit_log(audit_id,category,message,detail_json,created_utc)
VALUES($audit,'Protection',$message,$details,$utc);";
            command.Parameters.AddWithValue("$policy", JsonSerializer.Serialize(policy, _json));
            command.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
            command.Parameters.AddWithValue("$enabled", (int)ProtectionPromptState.Enabled);
            command.Parameters.AddWithValue("$deferred", (int)ProtectionPromptState.Deferred);
            command.Parameters.AddWithValue("$dismissed", (int)ProtectionPromptState.Dismissed);
            command.Parameters.AddWithValue("$batch", batch ? 1 : 0);
            command.Parameters.AddWithValue("$audit", Guid.NewGuid().ToString("N"));
            command.Parameters.AddWithValue("$message", batch ? "已批量启用推荐自动保护策略" : "已从首次保护提示启用推荐策略");
            command.Parameters.AddWithValue("$details", JsonSerializer.Serialize(new { playniteId = id }));
            await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            await transaction.CommitAsync(token).ConfigureAwait(false);
            return true;
        }
        finally { _writeGate.Release(); }
    }
}
