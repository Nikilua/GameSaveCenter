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
            if (terms.Length == 1)
                return items.Where(item => Matches(item, term)).ToArray();

            // The first result is selected for Enter. Keep existing phrase matches first
            // and preserve pinned/recent order within each group.
            var phrases = new List<CommandDirectoryItem>();
            var additional = new List<CommandDirectoryItem>();
            foreach (var item in items)
            {
                if (Matches(item, term)) phrases.Add(item);
                else if (terms.All(word => Matches(item, word))) additional.Add(item);
            }

            phrases.AddRange(additional);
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
