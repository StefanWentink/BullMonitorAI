using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraShortVolumeDailyService(IEntityQuery<FinraShortVolumeDaily> Query)
    : IFinraShortVolumeDailyQueryService
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await Query.Count(
            s => s.StockId == stockId && s.SyncDate >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
        => [.. await Query.Get(s => s.SyncDate >= date, s => s.StockId, cancellationToken)];

    public async Task<List<DateOnly>> HasTradeDates(
        int stockId,
        ICollection<DateOnly> tradeDates,
        CancellationToken cancellationToken)
        => await Query.Get(
            r => r.StockId == stockId && tradeDates.Contains(r.TradeDate),
            r => r.TradeDate,
            cancellationToken);
}
