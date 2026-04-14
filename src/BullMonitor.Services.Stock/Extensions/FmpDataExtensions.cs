using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions.Fmp;

namespace BullMonitor.Services.Stock.Extensions;

internal static class FmpDataExtensions
{
    internal static FmpRating ToEntity(this FmpData data, int stockId, DateOnly date) =>
        new()
        {
            StockId          = stockId,
            RatingDate       = date,
            BuyCount         = data.Snapshot?.BuyCount ?? 0,
            HoldCount        = data.Snapshot?.HoldCount ?? 0,
            SellCount        = data.Snapshot?.SellCount ?? 0,
            ConsensusRating  = data.Snapshot?.ConsensusRating,
            AveragePriceTarget = data.Snapshot?.AveragePriceTarget,
            HighPriceTarget  = data.Snapshot?.HighPriceTarget,
            LowPriceTarget   = data.Snapshot?.LowPriceTarget,
            RatingEventCount = data.RatingEvents.Count,
            LatestClose      = data.LatestPrice?.Close,
        };
}
