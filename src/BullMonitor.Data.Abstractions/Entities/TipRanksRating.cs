using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One TipRanks rating per stock per calendar day. Flat, denormalized record with all major signals.
/// </summary>
public class TipRanksRating : IDailySnapshotEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    /// <summary>Calendar date of this rating snapshot. Stored in DB as <c>RatingDate</c>.</summary>
    public DateOnly Date { get; set; }

    // ── Smart Score ──
    public int? SmartScore { get; set; }

    // ── Analyst consensus ──
    public int? AnalystBuyCount { get; set; }
    public int? AnalystHoldCount { get; set; }
    public int? AnalystSellCount { get; set; }
    public string? AnalystConsensusLabel { get; set; }
    public decimal? AnalystPriceTarget { get; set; }
    public double? AnalystUpsidePercent { get; set; }
    public decimal? AnalystHighPriceTarget { get; set; }
    public decimal? AnalystLowPriceTarget { get; set; }

    // ── Best-analyst consensus (top-ranked analysts only) ──
    public int? BestAnalystBuyCount { get; set; }
    public int? BestAnalystHoldCount { get; set; }
    public int? BestAnalystSellCount { get; set; }
    public string? BestAnalystConsensusLabel { get; set; }
    public decimal? BestAnalystPriceTarget { get; set; }
    public double? BestAnalystUpsidePercent { get; set; }
    public decimal? BestAnalystHighPriceTarget { get; set; }
    public decimal? BestAnalystLowPriceTarget { get; set; }

    // ── AI scores ──
    public int? AiScore { get; set; }
    public string? AiRating { get; set; }
    public int? AiFinancialScore { get; set; }
    public int? AiTechnicalScore { get; set; }
    public int? AiValuationScore { get; set; }
    public int? AiEarningsCallScore { get; set; }

    // ── Technicals ──
    public int? TechnicalScore { get; set; }
    public string? TechnicalRating { get; set; }
    public double? TechnicalMomentum12M { get; set; }
    public double? TechnicalSma21 { get; set; }
    public double? TechnicalSma50 { get; set; }
    public double? TechnicalSma200 { get; set; }

    // ── Fundamentals ──
    public double? FundamentalScore { get; set; }
    public double? Pe { get; set; }
    public double? PegRatio { get; set; }
    public double? PriceToBook { get; set; }
    public double? PriceToSales { get; set; }
    public double? Yield { get; set; }
    public long? MarketCap { get; set; }
    public double? ReturnOnEquity { get; set; }
    public double? RevenueGrowth { get; set; }

    // ── Sentiment ──
    public double? NewsSentimentScore { get; set; }
    public string? NewsSentimentLabel { get; set; }
    public double? NewsBuzzRatio { get; set; }

    // ── Blogger ──
    public string? BloggerSignal { get; set; }
    public int? BloggerPositiveCount { get; set; }
    public int? BloggerNegativeCount { get; set; }
    public double? BloggerRatioPositive { get; set; }

    // ── Investor ──
    public double? InvestorScore { get; set; }
    public string? InvestorSentiment { get; set; }
    public int? InvestorHolding { get; set; }
    public double? InvestorChange7Days { get; set; }
    public double? InvestorChange30Days { get; set; }

    // ── Insider ──
    public int? InsiderBuyCount3M { get; set; }
    public int? InsiderSellCount3M { get; set; }
    public int? InsiderBuyersCount3M { get; set; }
    public int? InsiderSellersCount3M { get; set; }

    // ── Fundamentals (extended — fields already in FundamentalsData but not yet stored) ──
    public double? EpsGrowth { get; set; }
    public double? EpsTtm { get; set; }
    public double? YieldForward { get; set; }
    public double? PayoutRatio { get; set; }
    public long? EnterpriseValue { get; set; }
    public double? PriceFreeCashFlowRatio { get; set; }
    public double? Beta { get; set; }

    // ── Technical (extended — from stock-technical-analysis endpoint) ──────────
    public double? TechnicalRsi14 { get; set; }
    public double? TechnicalMacdLine { get; set; }
    public double? TechnicalMacdSignal { get; set; }
    public double? TechnicalBollingerUpper { get; set; }
    public double? TechnicalBollingerLower { get; set; }

    // Indicator vote counts from day.scores.summary
    public int? TechnicalBuyCount { get; set; }
    public int? TechnicalNeutralCount { get; set; }
    public int? TechnicalSellCount { get; set; }

    // ── Statistics (extended — from stock-statistics endpoint) ───────────────
    // ⚠ JSON field names are provisional; verify against stock-statistics/payload.json
    public double? StatNetMargin { get; set; }
    public double? StatGrossMargin { get; set; }
    public double? StatOperatingMargin { get; set; }
    public double? StatDebtToEquity { get; set; }
    public double? StatCurrentRatio { get; set; }
    public double? StatReturnOnAssets { get; set; }

    // ── Short Interest ────────────────────────────────────────────────────────

    /// <summary>
    /// Short interest as a fraction of float (e.g. 0.085 = 8.5 %).
    /// ⚠️ TipRanks does not publish short-interest % of float in any API endpoint.
    /// This field is reserved for a future data source and will always be null until one is integrated.
    /// </summary>
    public decimal? ShortInterestPercent { get; set; }

    /// <summary>
    /// Short-interest ratio — days to cover (shares short ÷ avg daily volume).
    /// ⚠️ TipRanks does not publish this value. Populated at query time from FINRA
    /// consolidated short interest (<c>FinraShortInterest.DaysToCoverQuantity</c>) as a fallback.
    /// </summary>
    public double? ShortRatioDays { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <inheritdoc />
    public DateOnly? LastCheckedOn { get; set; }

    public Stock Stock { get; set; } = null!;
}
