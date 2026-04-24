using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions.Finra;

namespace BullMonitor.Services.Stock.Extensions;

internal static class FinraDataExtensions
{
    internal static FinraShortInterest ToEntity(this FinraShortInterestData data, int stockId, DateOnly syncDate) =>
        new()
        {
            StockId                       = stockId,
            Date                          = data.SettlementDate,
            SyncDate                      = syncDate,
            CurrentShortPositionQuantity  = data.CurrentShortPositionQuantity,
            PreviousShortPositionQuantity = data.PreviousShortPositionQuantity,
            AverageDailyVolumeQuantity    = data.AverageDailyVolumeQuantity,
            DaysToCoverQuantity           = data.DaysToCoverQuantity,
            ChangePercent                 = data.ChangePercent,
            MarketClassCode               = data.MarketClassCode,
        };

    internal static FinraThresholdList ToEntity(this FinraThresholdListData data, int stockId, DateOnly syncDate) =>
        new()
        {
            StockId             = stockId,
            Date                = data.TradeDate,
            SyncDate            = syncDate,
            RegShoThresholdFlag = data.RegShoThresholdFlag,
            Rule4320Flag        = data.Rule4320Flag,
            ThresholdListFlag   = data.ThresholdListFlag,
            MarketClassCode     = data.MarketClassCode,
        };

    internal static FinraShortVolumeDaily ToEntity(this FinraShortVolumeDailyData data, int stockId, DateOnly syncDate) =>
        new()
        {
            StockId          = stockId,
            Date             = data.TradeDate,
            SyncDate         = syncDate,
            ShortParQuantity = data.ShortParQuantity,
            TotalParQuantity = data.TotalParQuantity,
            ShortVolumeRatio = data.ShortVolumeRatio,
        };
}
