namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Combined TipRanks snapshot for a single stock at a point in time.
/// Aggregates all-analyst and best-analyst consensus, the AI analysis report,
/// news sentiment, and the latest earnings estimate — all sourced from a single
/// stock-aianalyst payload call.
/// </summary>
public sealed class TipRanksSnapshotData
{
    public required string Symbol { get; init; }

    // ── Smart Score ───────────────────────────────────────────────────────────

    /// <summary>TipRanks Smart Score 1–10 (10 = best). Composite of analyst ratings, insider activity, hedge-fund activity, blogger sentiment, news sentiment, fundamentals, and technicals.</summary>
    public int? SmartScore { get; init; }

    // ── All-analyst consensus ─────────────────────────────────────────────────

    public int? AllBuyCount { get; init; }
    public int? AllHoldCount { get; init; }
    public int? AllSellCount { get; init; }
    /// <summary>Normalized label e.g. "Strong Buy", "Hold".</summary>
    public string? AllConsensus { get; init; }
    public decimal? AllPriceTarget { get; init; }
    public decimal? AllHighPriceTarget { get; init; }
    public decimal? AllLowPriceTarget { get; init; }
    /// <summary>Upside as a fraction (0.063 = 6.3%).</summary>
    public double? AllUpsidePercent { get; init; }

    // ── Best-analyst consensus ────────────────────────────────────────────────

    public int? BestBuyCount { get; init; }
    public int? BestHoldCount { get; init; }
    public int? BestSellCount { get; init; }
    public string? BestConsensus { get; init; }
    public decimal? BestPriceTarget { get; init; }
    public decimal? BestHighPriceTarget { get; init; }
    public decimal? BestLowPriceTarget { get; init; }
    /// <summary>Upside as a fraction (0.063 = 6.3%).</summary>
    public double? BestUpsidePercent { get; init; }

    public DateOnly? LastRatingDate { get; init; }

    // ── AI analysis report ────────────────────────────────────────────────────

    /// <summary>Overall TipRanks AI score 0–100.</summary>
    public int? AiScore { get; init; }
    /// <summary>AI rating label: "outperform", "neutral", "underperform".</summary>
    public string? AiRating { get; init; }
    public int? AiFinancialScore { get; init; }
    public int? AiTechnicalScore { get; init; }
    public int? AiValuationScore { get; init; }
    public int? AiEarningsCallScore { get; init; }

    // ── News sentiment ────────────────────────────────────────────────────────

    /// <summary>Overall sentiment score 0–1 (1 = fully positive).</summary>
    public double? SentimentScore { get; init; }
    /// <summary>Ratio of positive articles (0–1).</summary>
    public double? SentimentPositiveRatio { get; init; }
    /// <summary>Ratio of negative articles (0–1).</summary>
    public double? SentimentNegativeRatio { get; init; }
    /// <summary>Normalized TipRanks label: "positive", "neutral", "negative".</summary>
    public string? SentimentLabel { get; init; }
    /// <summary>Last-week articles / weekly-average buzz ratio.</summary>
    public double? BuzzRatio { get; init; }
    public int? BuzzArticlesLastWeek { get; init; }
    public double? BuzzWeeklyAvg { get; init; }

    // ── Earnings snapshot ─────────────────────────────────────────────────────

    public double? EpsReported { get; init; }
    public double? EpsEstimate { get; init; }
    public double? EpsForecast { get; init; }
    public double? ForwardPeRatio { get; init; }
    public double? ForwardPsRatio { get; init; }

    // ── Current price quote ───────────────────────────────────────────────────

    /// <summary>Current session price (open/close are the same value — TipRanks has no OHLC separation).</summary>
    public decimal? CurrentPrice { get; init; }
    public decimal? PriceChange { get; init; }
    /// <summary>Price change as a fraction (0.012 = 1.2%).</summary>
    public double? PriceChangePercent { get; init; }
    public long? CurrentVolume { get; init; }

    // ── Company classification ─────────────────────────────────────────────────

    /// <summary>TipRanks sector name as returned by the API (e.g. "Healthcare", "Technology").</summary>
    public string? Sector { get; init; }

    /// <summary>TipRanks industry name as returned by the API (e.g. "Medical - Diagnostics &amp; Research").</summary>
    public string? Industry { get; init; }
}
