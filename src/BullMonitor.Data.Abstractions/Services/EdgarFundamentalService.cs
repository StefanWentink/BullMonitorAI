using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

/// <summary>Projection record for EDGAR deduplication keys.</summary>
internal record EdgarKeyProjection(string Concept, DateOnly PeriodEnd, string Form);

internal sealed class EdgarFundamentalService(IEntityQuery<EdgarFundamental> query)
    : IEdgarFundamentalQueryService
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await query.Count(
            e => e.StockId == stockId && e.Date >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<EdgarFundamental, int>
        {
            Projection = e => e.StockId
        };
        command.AddCondition(e => e.Date >= date);
        return [.. await query.Get(command, cancellationToken)];
    }

    public async Task<HashSet<(string Concept, DateOnly PeriodEnd, string Form)>> GetExistingKeysAsync(
        int stockId,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<EdgarFundamental, EdgarKeyProjection>
        {
            Projection = e => new EdgarKeyProjection(e.Concept, e.PeriodEnd, e.Form)
        };
        command.AddCondition(e => e.StockId == stockId);
        var tuples = await query.Get(command, cancellationToken);
        return tuples.Select(t => (t.Concept, t.PeriodEnd, t.Form)).ToHashSet();
    }

    public async Task<EdgarFundamental?> GetLatestAsync(int stockId, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<EdgarFundamental>();
        command.AddCondition(e => e.StockId == stockId);
        command.AddOrder(true, e => e.Date);
        return await query.First(command, cancellationToken);
    }
}
