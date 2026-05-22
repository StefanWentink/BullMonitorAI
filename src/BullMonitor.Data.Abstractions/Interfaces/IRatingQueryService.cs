namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Detects if there is a snapdhot available for a ticker for a day.
/// </summary>
/// <typeparam name="T">Type is used as a decorator.</typeparam>
public interface IRatingQueryService<T>
{
    Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the set of stock IDs that already have a rating on or after <paramref name="date"/>.
    /// Used by <c>SyncAll</c> to pre-filter the universe in a single query instead of N individual checks.
    /// </summary>
    Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the most recent entity for a stock, or <see langword="null"/> if none exists.
    /// Used by sync deduplication to compare incoming data against the last stored snapshot.
    /// </summary>
    Task<T?> GetLatestAsync(int stockId, CancellationToken cancellationToken);
}
