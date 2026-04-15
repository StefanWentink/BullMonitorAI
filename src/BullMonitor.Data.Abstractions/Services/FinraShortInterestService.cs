using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraShortInterestService(IEntityQuery<FinraShortInterest> Query)
    : IFinraShortInterestQueryService
{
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
}
