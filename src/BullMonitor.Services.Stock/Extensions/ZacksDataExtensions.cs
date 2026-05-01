using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Zacks;

namespace BullMonitor.Services.Stock.Extensions;

internal static class ZacksDataExtensions
{
    internal static ZacksRating ToEntity(this ZacksData data, int stockId, DateOnly syncDate) =>
        new()
        {
            StockId                 = stockId,
            Date                    = syncDate,
            ZacksRank               = data.Snapshot?.ZacksRank,
            ZacksRankText           = data.Snapshot?.ZacksRankText,
            Last                    = data.Snapshot?.Last,
            PreviousClose           = data.Snapshot?.PreviousClose,
            Change                  = data.Snapshot?.Change,
            ChangePercent           = data.Snapshot?.ChangePercent,
            Volume                  = data.Snapshot?.Volume,
            ForwardPeRatio          = data.Snapshot?.ForwardPeRatio,
            TrailingEps             = data.Snapshot?.TrailingEps,
            DividendYield           = data.Snapshot?.DividendYield,
            MarketCap               = data.Snapshot?.MarketCap,
            FiftyTwoWeekHigh        = data.Snapshot?.FiftyTwoWeekHigh,
            FiftyTwoWeekLow         = data.Snapshot?.FiftyTwoWeekLow,
            Volatility              = data.Snapshot?.Volatility,
            NextEarningsDate        = data.Snapshot?.NextEarningsDate,
            ExDividendDate          = data.Snapshot?.ExDividendDate,
            DividendPerShare        = data.Snapshot?.DividendPerShare,
            DividendFrequency       = data.Snapshot?.DividendFrequency,
            AfterHoursPrice         = data.Snapshot?.AfterHoursPrice,
            AfterHoursChangePercent = data.Snapshot?.AfterHoursChangePercent,

            EpsCurrentYearEstimate  = data.EarningsEstimate?.ForwardEstimates
                                          .FirstOrDefault(e => e.Year == DateTime.UtcNow.Year)?.LatestEstimate,
            EpsNextYearEstimate     = data.EarningsEstimate?.ForwardEstimates
                                          .FirstOrDefault(e => e.Year == DateTime.UtcNow.Year + 1)?.LatestEstimate,
            EpsLatestSurprise       = data.EarningsEstimate?.SurpriseHistory.FirstOrDefault()?.SurpriseValue,
        };
}
