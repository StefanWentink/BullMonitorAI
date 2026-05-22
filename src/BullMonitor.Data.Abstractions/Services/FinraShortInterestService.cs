using BullMonitor.Data.Abstractions.Commands;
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
    {
        var command = new QueryCommand<FinraShortInterest, int>
        {
            Projection = s => s.StockId
        };
        command.AddCondition(s => s.SyncDate >= date);
        return [.. await Query.Get(command, cancellationToken)];
    }

    public async Task<DateOnly?> GetLatestSettlementDate(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortInterest>();
        command.AddOrder(true, r => r.Date);
        var latest = await Query.First(command, cancellationToken);
        return latest?.Date;
    }

    public async Task<bool> HasSettlementDate(int stockId, DateOnly settlementDate, CancellationToken cancellationToken)
        => await Query
            .Count(
                r => r.StockId == stockId && r.Date == settlementDate,
                cancellationToken) > 0;

    public async Task<List<DateOnly>> HasSettlementDates(
        int stockId,
        ICollection<DateOnly> settlementDates,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortInterest, DateOnly>
        {
            Projection = r => r.Date
        };
        command.AddCondition(r => r.StockId == stockId && settlementDates.Contains(r.Date));
        return await Query.Get(command, cancellationToken);
    }

    public async Task<FinraShortInterest?> GetLatestAsync(int stockId, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortInterest>();
        command.AddCondition(r => r.StockId == stockId);
        command.AddOrder(true, r => r.SyncDate);
        return await Query.First(command, cancellationToken);
    }
}
