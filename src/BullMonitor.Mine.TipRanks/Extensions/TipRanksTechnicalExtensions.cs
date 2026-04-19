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

    /// <summary>
    /// Returns a new <see cref="TechnicalData"/> that overlays RSI and MACD indicators
    /// from <paramref name="extended"/> (stock-technical-analysis endpoint) onto the
    /// base snapshot already obtained from stock-aianalyst.
    /// Moving averages from the extended endpoint are used when available.
    /// Bollinger Bands are not provided by the technical-analysis endpoint.
    /// </summary>
    internal static TechnicalData? MergeExtended(
        this TechnicalData? @base, TipRanksStockExtraTechnicalDayDto? extended)
    {
        if (@base is null && extended is null) return null;

        var rsi14     = extended?.Indicators?.Rsi14?.Score;
        var macdScore = extended?.Indicators?.Macd1226?.Score;
        var sma50     = extended?.MovingAverages?.Ma50?.Simple?.Value;
        var sma200    = extended?.MovingAverages?.Ma200?.Simple?.Value;
        var ema50     = extended?.MovingAverages?.Ma50?.Exponential?.Value;
        var buyCount      = extended?.Scores?.Summary?.Buy;
        var neutralCount  = extended?.Scores?.Summary?.Neutral;
        var sellCount     = extended?.Scores?.Summary?.Sell;

        if (@base is null)
        {
            return new TechnicalData
            {
                Symbol                = string.Empty,
                Rsi14                 = rsi14,
                MacdLine              = macdScore,
                Sma50                 = sma50,
                Sma200                = sma200,
                Ema50                 = ema50,
                TechnicalBuyCount     = buyCount,
                TechnicalNeutralCount = neutralCount,
                TechnicalSellCount    = sellCount,
            };
        }

        return new TechnicalData
        {
            Symbol                = @base.Symbol,
            AsOfDate              = @base.AsOfDate,
            Sma21                 = @base.Sma21,
            Sma50                 = sma50    ?? @base.Sma50,
            Sma200                = sma200   ?? @base.Sma200,
            Ema21                 = @base.Ema21,
            Ema50                 = ema50    ?? @base.Ema50,
            Volume10DayAvg        = @base.Volume10DayAvg,
            Volume30DayAvg        = @base.Volume30DayAvg,
            Volume90DayAvg        = @base.Volume90DayAvg,
            MomentumTwelveMonths  = @base.MomentumTwelveMonths,
            Score                 = @base.Score,
            RatingId              = @base.RatingId,
            Summary               = @base.Summary,
            Rsi14                 = rsi14     ?? @base.Rsi14,
            MacdLine              = macdScore ?? @base.MacdLine,
            MacdSignal            = @base.MacdSignal,
            MacdHistogram         = @base.MacdHistogram,
            BollingerUpper        = @base.BollingerUpper,
            BollingerMiddle       = @base.BollingerMiddle,
            BollingerLower        = @base.BollingerLower,
            TechnicalBuyCount     = buyCount     ?? @base.TechnicalBuyCount,
            TechnicalNeutralCount = neutralCount ?? @base.TechnicalNeutralCount,
            TechnicalSellCount    = sellCount    ?? @base.TechnicalSellCount,
        };
    }
}
