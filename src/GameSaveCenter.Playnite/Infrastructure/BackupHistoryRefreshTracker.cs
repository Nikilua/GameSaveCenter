using System;
using System.Collections.Generic;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.Infrastructure
{
    /// <summary>Keeps a history refresh pending until the matching game has applied it.</summary>
    internal sealed class BackupHistoryRefreshTracker
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, long> pending = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private long revision;

        internal static long NextTaskSequence(TaskChangeFeedDto feed)
            => feed.ResetRequired || feed.Changes.Count == 0
                ? feed.LatestSequence
                : feed.Changes[feed.Changes.Count - 1].Sequence;

        internal void Request(string gameId)
        {
            if (string.IsNullOrWhiteSpace(gameId)) return;
            lock (gate) pending[gameId] = ++revision;
        }

        internal long Capture(string gameId)
        {
            lock (gate) return pending.TryGetValue(gameId, out var value) ? value : 0;
        }

        internal void Complete(string gameId, long capturedRevision)
        {
            if (capturedRevision == 0) return;
            lock (gate)
            {
                if (pending.TryGetValue(gameId, out var current) && current == capturedRevision)
                    pending.Remove(gameId);
            }
        }
    }
}
