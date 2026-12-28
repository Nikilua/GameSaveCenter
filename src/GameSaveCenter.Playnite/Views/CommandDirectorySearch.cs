using System;
using System.Collections.Generic;
using System.Linq;

namespace GameSaveCenter.Playnite.Views
{
    internal static class CommandDirectorySearch
    {
        public const int EmptyQueryResultLimit = 8;

        public static IReadOnlyList<CommandDirectoryItem> Filter(
            IEnumerable<CommandDirectoryItem> items,
            string? query)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));

            if (string.IsNullOrWhiteSpace(query))
                return items.Take(EmptyQueryResultLimit).ToArray();

            var term = query!.Trim();
            var terms = term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            // The first result is selected for Enter. Keep existing phrase matches first
            // and preserve pinned/recent order within each group.
            var phrases = new List<CommandDirectoryItem>();
            var additional = new List<CommandDirectoryItem>();
            var contextual = new List<CommandDirectoryItem>();
            foreach (var item in items)
            {
                if (Matches(item, term)) phrases.Add(item);
                else if (terms.Length > 1 && terms.All(word => Matches(item, word))) additional.Add(item);
                else if (item.Scope == CommandDirectoryScope.CurrentGame ||
                         item.Scope == CommandDirectoryScope.SelectedTask)
                {
                    var target = item.TargetDisplay;
                    if (terms.All(word => target.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          Matches(item, word)))
                        contextual.Add(item);
                }
            }

            phrases.AddRange(additional);
            phrases.AddRange(contextual);
            return phrases;
        }

        private static bool Matches(CommandDirectoryItem item, string term)
        {
            if (item.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                || item.Category.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return item.Aliases.Any(alias => alias.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
