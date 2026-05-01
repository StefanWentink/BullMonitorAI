using System.Collections.Concurrent;
using BullMonitor.Common.Enums;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Thread-safe in-memory store for bulk sync progress, keyed by provider slug.
/// Registered as a singleton; import services write progress, the API reads it.
/// </summary>
public sealed class SyncProgressService
{
    private readonly ConcurrentDictionary<string, SyncProviderState> _state = new();

    public void Start(string key, int total) =>
        _state[key] = new SyncProviderState(IsRunning: true, Completed: 0, Total: total,
            Message: null, StartedAt: DateTime.UtcNow);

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

    public void Finish(string key, string message) =>
        _state.AddOrUpdate(
            key,
            _ => new SyncProviderState(IsRunning: false, Completed: 0, Total: 0, Message: message, StartedAt: null),
            (_, p) => p with { IsRunning = false, Message = message });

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
