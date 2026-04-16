using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraShortInterestService(IEntityQuery<FinraShortInterest> Query)
    : IFinraShortInterestQueryService
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await Query.Count(
            s => s.StockId == stockId && s.SyncDate >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
        => [.. await Query.Get(s => s.SyncDate >= date, s => s.StockId, cancellationToken)];

    public async Task<DateOnly?> GetLatestSettlementDate(CancellationToken cancellationToken)
    {
        var latest = await Query.First(
            condition: null,
            orderBy: r => r.SettlementDate,
            descending: true,
            cancellationToken);

        return latest?.SettlementDate;
    }

    public async Task<bool> HasSettlementDate(int stockId, DateOnly settlementDate, CancellationToken cancellationToken)
        => await Query.Count(
            r => r.StockId == stockId && r.SettlementDate == settlementDate,
            cancellationToken) > 0;

    public async Task<List<DateOnly>> HasSettlementDates(
        int stockId,
        ICollection<DateOnly> settlementDates,
        CancellationToken cancellationToken)
        => await Query
            .Get(
                r => r.StockId == stockId && settlementDates.Contains(r.SettlementDate),
                r => r.SettlementDate,
                cancellationToken);
}
