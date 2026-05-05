using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Provides the earliest-known snapshot per stock for each provider.
/// Used as a fallback when the main bounded-window query returns no data for a provider slot —
/// ensures historical backfill and cross-date comparisons always have a baseline to score against.
/// Results are cached in memory (invalidates only when a stock receives its first-ever import).
/// </summary>
public interface IProviderBaselineCache
{
    /// <summary>Returns the earliest TipRanksRating per stock (keyed by StockId).</summary>
    Task<Dictionary<int, TipRanksRating>> GetAllEarliestTipRanksAsync(CancellationToken cancellationToken);

    /// <summary>Returns the earliest ZacksRating per stock (keyed by StockId).</summary>
    Task<Dictionary<int, ZacksRating>> GetAllEarliestZacksAsync(CancellationToken cancellationToken);

    /// <summary>Returns the earliest StockPrice per stock (keyed by StockId).</summary>
    Task<Dictionary<int, StockPrice>> GetAllEarliestPricesAsync(CancellationToken cancellationToken);

    /// <summary>Returns the earliest FmpRating per stock (keyed by StockId).</summary>
    Task<Dictionary<int, FmpRating>> GetAllEarliestFmpAsync(CancellationToken cancellationToken);

    /// <summary>Returns the earliest FinvizSnapshot per stock (keyed by StockId).</summary>
    Task<Dictionary<int, FinvizSnapshot>> GetAllEarliestFinvizAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Evicts all cached baselines. Call after a first-ever import for a new stock
    /// so the baseline cache picks up the new entry on next access.
    /// </summary>
    void Invalidate();
}
