using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Extended query service for EDGAR fundamentals.
/// Adds the ability to retrieve existing (Concept, PeriodEnd, Form) keys so
/// the import service can skip facts that are already stored and only insert deltas.
/// </summary>
public interface IEdgarFundamentalQueryService : IRatingQueryService<EdgarFundamental>
{
    Task<HashSet<(string Concept, DateOnly PeriodEnd, string Form)>> GetExistingKeysAsync(
        int stockId,
        CancellationToken cancellationToken);
}
