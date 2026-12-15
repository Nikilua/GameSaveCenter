using System;
using System.Collections.Generic;
using GameSaveCenter.Contracts;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.Infrastructure
{
    internal sealed class ProtectionPromptOptions
    {
        private readonly MessageBoxOption enable;
        private readonly MessageBoxOption later;
        private readonly MessageBoxOption never;

        public ProtectionPromptOptions(UiChoiceEventArgs request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            enable = new MessageBoxOption(request.PrimaryText, false, false);
            later = new MessageBoxOption(request.LaterText, true, true);
            never = new MessageBoxOption(request.NeverText, false, false);
            Items = new List<MessageBoxOption> { enable, later, never };
        }

        public List<MessageBoxOption> Items { get; }

        public ProtectionPromptChoice? Resolve(MessageBoxOption? selected)
        {
            if (selected == null) return null;
            // Some hosts may return a copy of the selected option.
            var matches = Items.FindAll(item => string.Equals(item.Title, selected.Title, StringComparison.Ordinal));
            if (matches.Count != 1) return null;
            if (ReferenceEquals(matches[0], enable)) return ProtectionPromptChoice.EnableRecommended;
            if (ReferenceEquals(matches[0], later)) return ProtectionPromptChoice.Later;
            if (ReferenceEquals(matches[0], never)) return ProtectionPromptChoice.NeverRemind;
            return null;
        }
    }
}
