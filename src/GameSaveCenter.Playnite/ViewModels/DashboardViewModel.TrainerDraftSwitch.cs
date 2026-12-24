using System;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using Newtonsoft.Json.Linq;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed partial class DashboardViewModel
    {
        internal TrainerDraftSwitchChoice AskTrainerDraftSwitch(TrainerToolSwitchDraft draft, GameStatusDto target)
        {
            var save = new MessageBoxOption("保存并切换", false, false);
            var discard = new MessageBoxOption("放弃并切换", false, false);
            var cancel = new MessageBoxOption("取消", true, true);
            var message = $"当前游戏“{SelectedGame.Name}”的工具“{draft.Tool.DisplayName}”有未保存的设置。切换到“{target.Name}”前要怎么处理？";
            try
            {
                var answer = plugin.PlayniteApi.Dialogs.ShowMessage(message, "切换游戏", System.Windows.MessageBoxImage.Question,
                    new System.Collections.Generic.List<MessageBoxOption> { save, discard, cancel });
                if (string.Equals(answer?.Title, save.Title, StringComparison.Ordinal)) return TrainerDraftSwitchChoice.Save;
                if (string.Equals(answer?.Title, discard.Title, StringComparison.Ordinal)) return TrainerDraftSwitchChoice.Discard;
            }
            catch (Exception ex)
            {
                ReportDashboardFailure(ex, true);
            }
            return TrainerDraftSwitchChoice.Cancel;
        }

        internal void ReportTrainerDraftSwitchFailure(Exception error) => ReportDashboardFailure(error, true);

        internal async Task<bool> SaveTrainerDraftForGameSwitchAsync(TrainerToolSwitchDraft draft, Func<bool> stillCurrent)
        {
            if (draft.HasValidationError)
            {
                StatusMessage = "启动延迟无效：请修正为 0–300 秒后再保存设置并切换游戏。";
                return false;
            }

            if (IsBusy)
            {
                StatusMessage = "当前有操作正在进行，请稍后再保存设置并切换游戏。";
                return false;
            }
            if (!draft.Matches(SelectedGame?.PlayniteId, SelectedGameTool) || !stillCurrent()) return false;
            if (!draft.HasOwnedVersion(SelectedGameToolVersion))
            {
                StatusMessage = "无法确认设置属于原工具的当前版本，未保存或切换游戏。";
                return false;
            }
            // Snapshot the original tool and options before preparing the Worker. Neither
            // the new candidate nor a later SelectedGameTool is used for this write.
            var request = CreateGameToolSettingsUpdate(draft.Tool);
            if (string.IsNullOrWhiteSpace(request.DisplayName))
            {
                StatusMessage = "工具名称不能为空，未保存或切换游戏。";
                return false;
            }

            var acknowledged = false;
            await RunAsync(async () =>
            {
                if (!draft.Matches(SelectedGame?.PlayniteId, SelectedGameTool) || !stillCurrent()) return;
                if (!draft.HasOwnedVersion(SelectedGameToolVersion)) return;
                var result = await plugin.RequestAsync<JObject>(MessageTypes.UpdateGameTool, request);
                var updated = result?["updated"];
                if (updated?.Type != JTokenType.Boolean || !updated.Value<bool>())
                    throw new InvalidOperationException("没有收到工具设置已保存的确认，当前游戏未切换。");
                acknowledged = true;
                StatusMessage = "已保存原游戏的工具设置。";
            }).ConfigureAwait(true);
            return acknowledged;
        }

        private static UpdateGameToolRequestDto CreateGameToolSettingsUpdate(GameToolDto tool) => new()
        {
            ToolId = tool.ToolId, Enabled = tool.Enabled, AutoStart = tool.AutoStart, LaunchTiming = tool.LaunchTiming,
            LaunchDelaySeconds = Math.Max(0, Math.Min(300, tool.LaunchDelaySeconds)),
            CloseOnGameExit = tool.CanTrackProcess && tool.CloseOnGameExit,
            RequiresAdmin = tool.LaunchKind != GameToolLaunchKind.ShellDocument && tool.RequiresAdmin,
            ActiveVersionId = tool.ActiveVersionId, IfAlreadyRunning = tool.IfAlreadyRunning,
            RiskCategory = tool.RiskCategory, AllowUnknownToolWithAntiCheat = tool.AllowUnknownToolWithAntiCheat,
            DisplayName = tool.DisplayName?.Trim() ?? string.Empty,
            WorkingDirectory = tool.ActiveVersion.WorkingDirectory ?? string.Empty,
            Arguments = tool.ActiveVersion.Arguments ?? string.Empty
        };
    }
}
