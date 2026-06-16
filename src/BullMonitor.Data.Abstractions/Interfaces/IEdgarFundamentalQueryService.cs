using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Extended query service for EDGAR fundamentals.
/// Adds the ability to retrieve existing (Concept, PeriodEnd, Form) keys so
/// the import service can skip facts that are already stored and only insert deltas.
/// </summary>
public interface IEdgarFundamentalQueryService : IRatingQueryService<EdgarFundamental>
{
    /// <summary>
    /// Returns the set of already-stored (Concept, PeriodEnd, Form) keys for a single stock.
    /// Use <see cref="GetAllExistingKeysAsync"/> when syncing many stocks to avoid N round-trips.
    /// </summary>
    Task<HashSet<(string Concept, DateOnly PeriodEnd, string Form)>> GetExistingKeysAsync(
        int stockId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Bulk variant: returns a dictionary of stockId → existing-key set for all given stock IDs
    /// in a single query. Use this in bulk-sync scenarios to eliminate per-stock DB round-trips.
    /// </summary>
    Task<Dictionary<int, HashSet<(string Concept, DateOnly PeriodEnd, string Form)>>> GetAllExistingKeysAsync(
        IReadOnlyList<int> stockIds,
        CancellationToken cancellationToken);
}
