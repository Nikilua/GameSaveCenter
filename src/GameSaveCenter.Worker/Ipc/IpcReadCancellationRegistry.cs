using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GameSaveCenter.Worker.Ipc;

/// <summary>Tracks only safe read requests that the client may abandon.</summary>
public sealed class IpcReadCancellationRegistry
{
    private const int MaximumPendingRequests = 256;
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromSeconds(2);
    private readonly object gate = new();
    private readonly Dictionary<string, CancellationTokenSource> active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> pending = new(StringComparer.Ordinal);

    public bool TryRegister(string requestId, CancellationTokenSource cancellation)
    {
        if (string.IsNullOrWhiteSpace(requestId)) return false;
        var cancelImmediately = false;
        lock (gate)
        {
            PrunePending(DateTime.UtcNow);
            if (active.ContainsKey(requestId)) return false;
            active.Add(requestId, cancellation);
            cancelImmediately = pending.Remove(requestId);
        }

        if (cancelImmediately) TryCancel(cancellation);
        return true;
    }

    public bool Cancel(string requestId)
    {
        if (!Guid.TryParse(requestId, out _)) return false;
        CancellationTokenSource? cancellation = null;
        lock (gate)
        {
            var now = DateTime.UtcNow;
            PrunePending(now);
            if (active.TryGetValue(requestId, out cancellation))
            {
                // Cancel outside the registry lock so callbacks cannot block registration.
            }
            else
            {
                if (pending.Count >= MaximumPendingRequests) return false;
                pending[requestId] = now + PendingLifetime;
                return true;
            }
        }

        return cancellation != null && TryCancel(cancellation);
    }

    public void Remove(string requestId, CancellationTokenSource cancellation)
    {
        lock (gate)
        {
            if (active.TryGetValue(requestId, out var current) && ReferenceEquals(current, cancellation))
                active.Remove(requestId);
        }
    }

    private void PrunePending(DateTime now)
    {
        foreach (var requestId in pending.Where(entry => entry.Value <= now).Select(entry => entry.Key).ToArray())
            pending.Remove(requestId);
    }

    private static bool TryCancel(CancellationTokenSource cancellation)
    {
        try
        {
            cancellation.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }
}
