using System.Collections.Concurrent;
using BullMonitor.Common.Enums;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Thread-safe in-memory store for bulk sync progress, keyed by provider slug.
/// Registered as a singleton; import services write progress, the API reads it.
/// </summary>
public sealed class SyncProgressService
{
    private readonly ConcurrentDictionary<string, SyncProviderState>       _state  = new();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _tokens = new();

    /// <summary>
    /// Called by the endpoint layer only. Creates a fresh <see cref="CancellationTokenSource"/>
    /// for this key and resets progress state. Returns the token the background task should use.
    /// </summary>
    public CancellationToken Begin(string key)
    {
        // Cancel and dispose any previous run for this key before starting a new one.
        if (_tokens.TryRemove(key, out var old)) { old.Cancel(); old.Dispose(); }

        var cts = new CancellationTokenSource();
        _tokens[key] = cts;
        _state[key]  = new SyncProviderState(IsRunning: true, Completed: 0, Total: 0,
            Message: null, StartedAt: DateTime.UtcNow);
        return cts.Token;
    }

    /// <summary>
    /// Called by import services to record the total item count once it is known.
    /// Does NOT touch the <see cref="CancellationTokenSource"/>; the background task
    /// token stays valid.
    /// </summary>
    public void Start(string key, int total) =>
        _state.AddOrUpdate(
            key,
            _ => new SyncProviderState(IsRunning: true, Completed: 0, Total: total, Message: null, StartedAt: DateTime.UtcNow),
            (_, p) => p with { IsRunning = true, Completed = 0, Total = total });

    /// <summary>
    /// Cancels the running sync for <paramref name="key"/> and marks it as stopped.
    /// No-op if the key is not currently running.
    /// </summary>
    public bool Cancel(string key)
    {
        if (!_tokens.TryRemove(key, out var cts)) return false;
        cts.Cancel();
        cts.Dispose();
        Finish(key, "Cancelled");
        return true;
    }

    public void Tick(string key) =>
        _state.AddOrUpdate(
            key,
            _ => new SyncProviderState(IsRunning: true, Completed: 1, Total: 0, Message: null, StartedAt: DateTime.UtcNow),
            (_, p) => p is { IsRunning: true } && (p.Total == 0 || p.Completed < p.Total)
                ? p with { Completed = p.Completed + 1 }
                : p);

    public void Update(string key, int completed, int total) =>
        _state.AddOrUpdate(
            key,
            _ => new SyncProviderState(IsRunning: true, Completed: completed, Total: total, Message: null, StartedAt: DateTime.UtcNow),
            (_, p) => p with { IsRunning = true, Completed = completed, Total = total });

    public void Finish(string key, string message)
    {
        // Remove the CTS if it hasn't been removed already (e.g. by Cancel).
        if (_tokens.TryRemove(key, out var cts)) { cts.Cancel(); cts.Dispose(); }
        _state.AddOrUpdate(
            key,
            _ => new SyncProviderState(IsRunning: false, Completed: 0, Total: 0, Message: message, StartedAt: null),
            (_, p) => p with { IsRunning = false, Message = message });
    }

    public IReadOnlyDictionary<string, SyncProviderState> GetAll() =>
        new Dictionary<string, SyncProviderState>(_state);

    /// <summary>Maps a <see cref="ProviderName"/> to the slug the dashboard uses.</summary>
    public static string KeyFor(ProviderName provider) => provider switch
    {
        ProviderName.ZacksRank    => "zacks",
        ProviderName.TipRanks     => "tipranks",
        ProviderName.YahooFinance => "prices",
        _                         => provider.ToString().ToLowerInvariant(),
    };
}

public sealed record SyncProviderState(
    bool     IsRunning,
    int      Completed,
    int      Total,
    string?  Message,
    DateTime? StartedAt);
