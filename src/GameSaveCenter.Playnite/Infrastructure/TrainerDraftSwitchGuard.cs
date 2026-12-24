using System;
using System.Threading.Tasks;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.Infrastructure
{
    internal enum TrainerDraftSwitchChoice
    {
        Cancel,
        Discard,
        Save
    }

    internal sealed class TrainerToolSwitchDraft
    {
        public TrainerToolSwitchDraft(GameToolDto tool, object values, string delayText, bool hasValidationError)
        {
            Tool = tool;
            GameId = tool.PlayniteId;
            ToolId = tool.ToolId;
            VersionId = tool.ActiveVersionId;
            Version = tool.Versions.Find(v => string.Equals(v.VersionId, VersionId, StringComparison.Ordinal)
                && string.Equals(v.ToolId, ToolId, StringComparison.Ordinal));
            Values = values;
            DelayText = delayText;
            HasValidationError = hasValidationError;
        }

        public GameToolDto Tool { get; }
        public string GameId { get; }
        public string ToolId { get; }
        public string VersionId { get; }
        private GameToolVersionDto? Version { get; }
        public object Values { get; }
        public string DelayText { get; }
        public bool HasValidationError { get; }

        public bool Matches(string? selectedGameId, GameToolDto? selectedTool)
            => ReferenceEquals(selectedTool, Tool)
                && !string.IsNullOrWhiteSpace(GameId) && !string.IsNullOrWhiteSpace(ToolId)
                && string.Equals(selectedGameId, GameId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Tool.PlayniteId, GameId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Tool.ToolId, ToolId, StringComparison.Ordinal);
        // Do not save an ActiveVersion fallback or an ID that escaped its parent tool.
        public bool HasOwnedVersion(GameToolVersionDto? selectedVersion)
            => Version != null && ReferenceEquals(selectedVersion, Version)
                && !string.IsNullOrWhiteSpace(VersionId)
                && string.Equals(Tool.ActiveVersionId, VersionId, StringComparison.Ordinal)
                && string.Equals(Version.VersionId, VersionId, StringComparison.Ordinal)
                && string.Equals(Version.ToolId, ToolId, StringComparison.Ordinal)
                && Tool.Versions.Contains(Version);
    }

    /// <summary>The native modal and the awaited Worker reply can both reenter the UI dispatcher.</summary>
    internal sealed class TrainerDraftSwitchGuard
    {
        public bool IsPending { get; private set; }

        public async Task<bool> TryAllowAsync(
            Func<bool> isCurrent, Func<TrainerDraftSwitchChoice> choose, Func<Task<bool>> save)
        {
            if (IsPending || !isCurrent()) return false;
            IsPending = true;
            try
            {
                var choice = choose();
                if (!isCurrent()) return false;
                switch (choice)
                {
                    case TrainerDraftSwitchChoice.Discard:
                        return true;
                    case TrainerDraftSwitchChoice.Save:
                        return await save().ConfigureAwait(true) && isCurrent();
                    default:
                        return false;
                }
            }
            finally
            {
                IsPending = false;
            }
        }
    }
}
