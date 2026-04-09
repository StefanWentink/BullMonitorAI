namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Computed composite scores for a stock derived from all available provider data.
/// Each score is a <see cref="ScoreResult"/> that carries both the final 0–100 value and the
/// named sub-components that contributed to it.  A null value means insufficient fresh data
/// was available to compute that dimension.
/// </summary>
public record StockScores
{
    /// <summary>
    /// Combined analyst buy/hold/sell conviction from Zacks Rank, TipRanks analyst consensus,
    /// and FMP/Yahoo Wall Street consensus (reinforcement).  0–100.
    /// </summary>
    public ScoreResult? AnalystConvictionScore { get; init; }

    /// <summary>
    /// Technical price trend direction: 12-month momentum, position relative to SMAs,
    /// TipRanks technical score, recent day-change, and investor flow signals.  0–100.
    /// </summary>
    public ScoreResult? MomentumScore { get; init; }

    /// <summary>
    /// Valuation quality: P/E, PEG, P/B, Return on Equity, and TipRanks fundamental score.  0–100.
    /// </summary>
    public ScoreResult? FundamentalScore { get; init; }

    /// <summary>
    /// Forward growth trajectory: EPS estimate progression, revenue growth, analyst upside,
    /// and latest EPS surprise.  0–100.
    /// </summary>
    public ScoreResult? GrowthScore { get; init; }

    /// <summary>
    /// Dividend yield attractiveness and payout sustainability.
    /// Excluded from OverallScore so growth stocks are not penalised.  0–100.
    /// </summary>
    public ScoreResult? IncomeScore { get; init; }

    /// <summary>
    /// Crowd intelligence: TipRanks SmartScore, news sentiment (confidence-weighted by blogger
    /// count), blogger signal (confidence-weighted), and investor activity.  0–100.
    /// </summary>
    public ScoreResult? SentimentScore { get; init; }

    /// <summary>
    /// TipRanks AI-derived composite (AI score + financial + technical + valuation sub-scores).  0–100.
    /// </summary>
    public ScoreResult? AiInsightScore { get; init; }

    /// <summary>
    /// Corporate insider buy/sell activity: asymmetric net-buyer ratio and cluster signal
    /// (3+ distinct buyers in 90 days), both coverage-discounted by transaction volume.  0–100.
    /// </summary>
    public ScoreResult? InsiderActivityScore { get; init; }

    /// <summary>
    /// Weighted composite of all scores except IncomeScore.  0–100.
    /// Weights are configurable via <see cref="Configuration.StockAnalysisOptions"/>.
    /// </summary>
    public ScoreResult? OverallScore { get; init; }

    /// <summary>Strong Sell / Sell / Hold / Buy / Strong Buy — derived from OverallScore.</summary>
    public string BuyAdvice { get; init; } = "Unknown";

    // ── Price target ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Bell-curve weighted consensus price target blended across TipRanks, FMP, and Yahoo,
    /// then shifted toward the current price proportional to analyst coverage —
    /// fewer analysts means a more conservative (pessimistic) target.
    /// </summary>
    public decimal? ExpectedPrice { get; init; }

    /// <summary>
    /// Upside potential of <see cref="ExpectedPrice"/> relative to the current price,
    /// expressed as a fraction (e.g. 0.15 = 15 % upside).  Null when either price is unavailable.
    /// </summary>
    public double? ExpectedUpsidePercentage { get; init; }

    // ── Flags ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Relative Strength percentile rank across the active stock universe (1 = weakest, 100 = strongest).
    /// Null when insufficient price history is available or for single-stock detail queries.
    /// </summary>
    public double? RsRating { get; init; }

    /// <summary>
    /// Calendar days until the next scheduled earnings announcement.
    /// Null when no upcoming date is known.  When ≤ EarningsRiskWindowDays, an earnings
    /// risk penalty has been applied to the OverallScore.
    /// </summary>
    public int? DaysUntilEarnings { get; init; }

    /// <summary>
    /// Short interest as a fraction of float (e.g. 0.085 = 8.5 %).
    /// Null when not available.  When above threshold, a modifier has been applied to
    /// the AnalystConvictionScore.
    /// </summary>
    public decimal? ShortInterestPercent { get; init; }
}
