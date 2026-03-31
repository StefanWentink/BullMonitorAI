using BullMonitor.Common.Enums;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Tracks and queries per-provider availability for a stock symbol.
/// A stock is considered "known" (requestable) by default; records are only created
/// when a provider signals the symbol is unavailable (404 / not-found).
/// </summary>
public interface IProviderAvailabilityService
{
    /// <summary>
    /// Fetches the current availability state for the stock at the given provider.
    /// Pass the returned status to <see cref="SetAvailability"/> to persist any change.
    /// </summary>
    Task<ProviderAvailabilityStatus> GetAvailability(int stockId, ProviderName provider, CancellationToken cancellationToken);

    /// <summary>
    /// Fetches all availability records for every stock at the given provider in a single query.
    /// Stocks with no record are not present in the dictionary; treat them as <see cref="ProviderAvailabilityStatus.IsKnown"/> = <see langword="true"/>.
    /// Use this before bulk loops to avoid N individual DB queries.
    /// </summary>
    Task<IReadOnlyDictionary<int, ProviderAvailabilityStatus>> GetAllAvailabilities(ProviderName provider, CancellationToken cancellationToken);

    /// <summary>
    /// Persists the new availability state.
    /// No-op when <paramref name="isAvailable"/> matches the current <see cref="ProviderAvailabilityStatus.IsKnown"/>.
    /// Inserts a new record when <see cref="ProviderAvailabilityStatus.Id"/> is <see langword="null"/>;
    /// updates the existing record otherwise.
    /// </summary>
    Task SetAvailability(ProviderAvailabilityStatus status, bool isAvailable, CancellationToken cancellationToken);
}
