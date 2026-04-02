using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksTechnicalExtensions
{
    internal static TechnicalData? ToTechnicalData(this TipRanksTechnicalDto? dto, string symbol)
    {
        if (dto is null) return null;

        return new TechnicalData
        {
            Symbol               = symbol,
            AsOfDate             = DateTime.UtcNow,
            Sma21                = dto.Sma?.Period21,
            Sma50                = dto.Sma?.Period50,
            Sma200               = dto.Sma?.Period200,
            Ema21                = dto.Ema?.Period21,
            Ema50                = dto.Ema?.Period50,
            Volume10DayAvg       = dto.Volume?.Period10?.Avg,
            Volume30DayAvg       = dto.Volume?.Period30?.Avg,
            Volume90DayAvg       = dto.Volume?.Period90?.Avg,
            MomentumTwelveMonths = dto.Momentum?.TwelveMonths,
            Score                = dto.Score,
            RatingId             = dto.RatingId,
            Summary              = dto.Summary,
        };
    }
}
