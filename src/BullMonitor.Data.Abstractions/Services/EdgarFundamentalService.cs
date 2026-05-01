using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class EdgarFundamentalService(IEntityQuery<EdgarFundamental> query)
    : IEdgarFundamentalQueryService
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await query.Count(
            e => e.StockId == stockId && e.Date >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
        => [.. await query.Get(e => e.Date >= date, e => e.StockId, cancellationToken)];

    /// <summary>
    /// Returns existing (Concept, PeriodEnd, Form) keys for a stock so the import service
    /// can skip rows that are already stored and only insert genuinely new EDGAR facts.
    /// </summary>
    public async Task<HashSet<(string Concept, DateOnly PeriodEnd, string Form)>> GetExistingKeysAsync(
        int stockId,
        CancellationToken cancellationToken)
    {
        var tuples = await query.Get(
            e => e.StockId == stockId,
            e => new { e.Concept, e.PeriodEnd, e.Form },
            cancellationToken);

        return tuples.Select(t => (t.Concept, t.PeriodEnd, t.Form)).ToHashSet();
    }
}
