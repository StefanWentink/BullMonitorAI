namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One TipRanks data snapshot per stock per calendar day.
/// Combines the stock-forecast payload (consensus, AI report, earnings) and
/// the stock-news payload (news sentiment) into a single row.
/// </summary>
public class TipRanksSnapshot
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>UTC calendar date on which this snapshot was synced (unique per stock per day).</summary>
    public DateTime SyncDate { get; set; }

    // ── All-analyst consensus ─────────────────────────────────────────────────

    public int? AllBuyCount { get; set; }
    public int? AllHoldCount { get; set; }
    public int? AllSellCount { get; set; }
    /// <summary>Normalized label e.g. "Strong Buy", "Hold".</summary>
    public string? AllConsensus { get; set; }
    public decimal? AllPriceTarget { get; set; }
    public decimal? AllHighPriceTarget { get; set; }
    public decimal? AllLowPriceTarget { get; set; }
    /// <summary>Upside to consensus price target as a percentage (6.3 = 6.3%).</summary>
    public decimal? AllUpsidePercent { get; set; }

    // ── Best-analyst consensus ────────────────────────────────────────────────

    public int? BestBuyCount { get; set; }
    public int? BestHoldCount { get; set; }
    public int? BestSellCount { get; set; }
    public string? BestConsensus { get; set; }
    public decimal? BestPriceTarget { get; set; }
    public decimal? BestHighPriceTarget { get; set; }
    public decimal? BestLowPriceTarget { get; set; }
    /// <summary>Upside to best-analyst price target as a percentage (6.3 = 6.3%).</summary>
    public decimal? BestUpsidePercent { get; set; }

    public DateTime? LastRatingDate { get; set; }

    // ── AI analysis report ────────────────────────────────────────────────────

    /// <summary>Overall TipRanks AI score 0–100.</summary>
    public byte? AiScore { get; set; }
    /// <summary>AI rating label: "outperform", "neutral", "underperform".</summary>
    public string? AiRating { get; set; }
    public byte? AiFinancialScore { get; set; }
    public byte? AiTechnicalScore { get; set; }
    public byte? AiValuationScore { get; set; }
    public byte? AiEarningsCallScore { get; set; }

    // ── News sentiment ────────────────────────────────────────────────────────

    /// <summary>Overall sentiment score 0–1 (1 = fully positive).</summary>
    public decimal? SentimentScore { get; set; }
    /// <summary>Ratio of positive articles (0–1).</summary>
    public decimal? SentimentPositiveRatio { get; set; }
    /// <summary>Ratio of negative articles (0–1).</summary>
    public decimal? SentimentNegativeRatio { get; set; }
    /// <summary>Normalized label: "positive", "neutral", "negative".</summary>
    public string? SentimentLabel { get; set; }
    /// <summary>Last-week articles / weekly-average buzz ratio.</summary>
    public decimal? BuzzRatio { get; set; }
    public int? BuzzArticlesLastWeek { get; set; }
    public int? BuzzWeeklyAvg { get; set; }

    // ── Earnings snapshot ─────────────────────────────────────────────────────

    public decimal? EpsReported { get; set; }
    public decimal? EpsEstimate { get; set; }
    public decimal? EpsForecast { get; set; }
    public decimal? ForwardPeRatio { get; set; }
    public decimal? ForwardPsRatio { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
