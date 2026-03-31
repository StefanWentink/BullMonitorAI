using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksSnapshotExtensions
{
    /// <summary>
    /// Builds a <see cref="TipRanksSnapshotData"/> from the stock-forecast and
    /// stock-news payload models.  Either argument may be null; at least one must
    /// be non-null for a meaningful result.
    /// </summary>
    internal static TipRanksSnapshotData? ToSnapshotData(
        string symbol,
        TipRanksPayloadModelsDto? forecast,
        TipRanksPayloadModelsDto? news)
    {
        if (forecast is null && news is null) return null;

        var stock = forecast?.Stocks?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var newsStock = news?.Stocks?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var ar      = stock?.AnalystRatings;
        var report  = stock?.Report;
        var earning = stock?.Earning;
        var sent    = newsStock?.NewsSentiment;

        DateTime? lastRatingDate = ar?.LastRating?.Date is not null
            && DateTime.TryParse(ar.LastRating.Date, out var lrd) ? lrd : null;

        return new TipRanksSnapshotData
        {
            Symbol = symbol,

            // ── All-analyst consensus ─────────────────────────────────────────
            AllBuyCount        = ar?.All?.Buy,
            AllHoldCount       = ar?.All?.Hold,
            AllSellCount       = ar?.All?.Sell,
            AllConsensus       = NormalizeConsensusLabel(ar?.All?.Id),
            AllPriceTarget     = ar?.All?.PriceTarget?.Value,
            AllHighPriceTarget = ar?.All?.HighPriceTarget,
            AllLowPriceTarget  = ar?.All?.LowPriceTarget,
            AllUpsidePercent   = ar?.All?.PriceTarget?.Upside,

            // ── Best-analyst consensus ────────────────────────────────────────
            BestBuyCount        = ar?.Best?.Buy,
            BestHoldCount       = ar?.Best?.Hold,
            BestSellCount       = ar?.Best?.Sell,
            BestConsensus       = NormalizeConsensusLabel(ar?.Best?.Id),
            BestPriceTarget     = ar?.Best?.PriceTarget?.Value,
            BestHighPriceTarget = ar?.Best?.HighPriceTarget,
            BestLowPriceTarget  = ar?.Best?.LowPriceTarget,
            BestUpsidePercent   = ar?.Best?.PriceTarget?.Upside,

            LastRatingDate = lastRatingDate,

            // ── AI report ─────────────────────────────────────────────────────
            AiScore            = report?.Score,
            AiRating           = report?.RatingId,
            AiFinancialScore   = report?.ScoreBreakdown?.FinancialPerformance?.Score,
            AiTechnicalScore   = report?.ScoreBreakdown?.TechnicalAnalysis?.Score,
            AiValuationScore   = report?.ScoreBreakdown?.Valuation?.Score,
            AiEarningsCallScore = report?.ScoreBreakdown?.EarningsCall?.Score,

            // ── News sentiment ────────────────────────────────────────────────
            SentimentScore         = sent?.Score,
            SentimentPositiveRatio = sent?.Positive,
            SentimentNegativeRatio = sent?.Negative,
            SentimentLabel         = sent?.Sentiment,
            BuzzRatio              = sent?.Buzz?.Value,
            BuzzArticlesLastWeek   = sent?.Buzz?.LastWeek,
            BuzzWeeklyAvg          = sent?.Buzz?.WeeklyAvg,

            // ── Earnings snapshot ─────────────────────────────────────────────
            EpsReported    = earning?.ReportedEps,
            EpsEstimate    = earning?.EpsEstimate,
            EpsForecast    = earning?.EpsForecast,
            ForwardPeRatio = earning?.ForwardPeRatio,
            ForwardPsRatio = earning?.ForwardPsRatio,

            // ── Current price quote ───────────────────────────────────────────
            CurrentPrice        = stock?.Quotes?.Open?.Price,
            PriceChange         = stock?.Quotes?.Open?.Change?.Amount,
            PriceChangePercent  = stock?.Quotes?.Open?.Change?.Percent,
            CurrentVolume       = stock?.Quotes?.Open?.Volume,
        };
    }

    private static string? NormalizeConsensusLabel(string? id)
        => id switch
        {
            "strongBuy"    => "Strong Buy",
            "moderateBuy"  => "Moderate Buy",
            "hold"         => "Hold",
            "moderateSell" => "Moderate Sell",
            "strongSell"   => "Strong Sell",
            null           => null,
            _              => id
        };
}
