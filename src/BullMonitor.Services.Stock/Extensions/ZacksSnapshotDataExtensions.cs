using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Services.Stock.Extensions;

internal static class ZacksSnapshotDataExtensions
{
    internal static ZacksSnapshot ToEntity(this ZacksSnapshotData snapshot, int stockId, DateTime syncDate) =>
        new()
        {
            StockId                 = stockId,
            SyncDate                = syncDate,
            ZacksRank               = snapshot.ZacksRank,
            ZacksRankText           = snapshot.ZacksRankText,
            Last                    = snapshot.Last,
            PreviousClose           = snapshot.PreviousClose,
            Change                  = snapshot.Change,
            ChangePercent           = snapshot.ChangePercent,
            Volume                  = snapshot.Volume,
            ForwardPeRatio          = snapshot.ForwardPeRatio,
            TrailingEps             = snapshot.TrailingEps,
            DividendYield           = snapshot.DividendYield,
            MarketCap               = snapshot.MarketCap,
            FiftyTwoWeekHigh        = snapshot.FiftyTwoWeekHigh,
            FiftyTwoWeekLow         = snapshot.FiftyTwoWeekLow,
            Volatility              = snapshot.Volatility,
            NextEarningsDate        = snapshot.NextEarningsDate,
            AfterHoursPrice         = snapshot.AfterHoursPrice,
            AfterHoursChangePercent = snapshot.AfterHoursChangePercent,
        };
}
