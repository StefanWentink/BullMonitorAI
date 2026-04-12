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
            Rsi14                = dto.Rsi?.Value,
            MacdLine             = dto.Macd?.MacdLine,
            MacdSignal           = dto.Macd?.SignalLine,
            MacdHistogram        = dto.Macd?.Histogram,
            BollingerUpper       = dto.BollingerBands?.Upper,
            BollingerMiddle      = dto.BollingerBands?.Middle,
            BollingerLower       = dto.BollingerBands?.Lower,
        };
    }

    /// <summary>
    /// Returns a new <see cref="TechnicalData"/> that overlays non-null extended-indicator
    /// fields from <paramref name="extended"/> onto the existing <paramref name="base"/> snapshot.
    /// Used to merge RSI/MACD/Bollinger from the stock-technical-analysis endpoint into the
    /// base technical data already obtained from stock-aianalyst.
    /// </summary>
    internal static TechnicalData? MergeExtended(
        this TechnicalData? @base, TipRanksTechnicalDto? extended)
    {
        if (@base is null && extended is null) return null;

        if (@base is null) return extended?.ToTechnicalData(extended.RatingId ?? "");

        return new TechnicalData
        {
            Symbol               = @base.Symbol,
            AsOfDate             = @base.AsOfDate,
            Sma21                = @base.Sma21,
            Sma50                = @base.Sma50,
            Sma200               = @base.Sma200,
            Ema21                = @base.Ema21,
            Ema50                = @base.Ema50,
            Volume10DayAvg       = @base.Volume10DayAvg,
            Volume30DayAvg       = @base.Volume30DayAvg,
            Volume90DayAvg       = @base.Volume90DayAvg,
            MomentumTwelveMonths = @base.MomentumTwelveMonths,
            Score                = @base.Score,
            RatingId             = @base.RatingId,
            Summary              = @base.Summary,
            Rsi14                = extended?.Rsi?.Value          ?? @base.Rsi14,
            MacdLine             = extended?.Macd?.MacdLine       ?? @base.MacdLine,
            MacdSignal           = extended?.Macd?.SignalLine      ?? @base.MacdSignal,
            MacdHistogram        = extended?.Macd?.Histogram       ?? @base.MacdHistogram,
            BollingerUpper       = extended?.BollingerBands?.Upper  ?? @base.BollingerUpper,
            BollingerMiddle      = extended?.BollingerBands?.Middle ?? @base.BollingerMiddle,
            BollingerLower       = extended?.BollingerBands?.Lower  ?? @base.BollingerLower,
        };
    }
}
