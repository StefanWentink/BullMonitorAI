namespace BullMonitor.Data.Analysis.Configuration;

public class StockAnalysisOptions
{
    public const string SectionName = "StockAnalysis";

    /// <summary>
    /// Number of calendar days to look back when searching for the latest snapshot.
    /// Any snapshot older than this is treated as stale and ignored (as if no data exists).
    /// Default: 10 days — covers weekends and short holidays.
    /// </summary>
    public int StalenessDays { get; set; } = 10;

    /// <summary>
    /// How long (in minutes) to cache the RS Rating universe rankings.
    /// The full-universe price query is expensive; since prices only load once per day
    /// caching for a few hours is safe and prevents repeated full-table scans.
    /// Default: 480 minutes (8 hours).
    /// </summary>
    public int RsCacheDurationMinutes { get; set; } = 480;

    // ── OverallScore weights — must collectively sum to 1.0 ───────────────────────
    // IncomeScore is intentionally excluded so growth stocks are not penalised.
    // Momentum and Growth raised: both are well-validated return predictors.
    // Conviction reduced: Zacks Rank moved to Growth; pure TipRanks analyst signal now.
    // Sentiment reduced: soft signal — supporting role only.

    public double AnalystConvictionWeight { get; set; } = 0.20;
    public double FundamentalWeight { get; set; } = 0.18;
    public double MomentumWeight { get; set; } = 0.20;
    public double GrowthWeight { get; set; } = 0.20;
    public double SentimentWeight { get; set; } = 0.12;
    public double AiInsightWeight { get; set; } = 0.05;
    public double InsiderActivityWeight { get; set; } = 0.05;

    // ── Analyst conviction tuning ─────────────────────────────────────────────────

    /// <summary>
    /// How many times heavier a sell recommendation is relative to a buy when computing
    /// the asymmetric analyst conviction score.  Default: 2.0 — one sell signal neutralises
    /// two buy signals, reflecting that analysts rarely publish outright sell recommendations.
    /// </summary>
    public double SellPenaltyFactor { get; set; } = 2.0;

    /// <summary>
    /// The "normal" number of analysts covering a stock.  Coverage below this threshold
    /// is discounted via a square-root factor so a 3/1/0 consensus is clearly less reliable
    /// than 16/4/2 even when the ratios look identical.  Default: 12.
    /// </summary>
    public int AnalystCoverageReference { get; set; } = 12;

    // ── Insider activity tuning ───────────────────────────────────────────────────

    /// <summary>
    /// How much heavier a sell transaction weighs relative to a buy in the asymmetric
    /// net-buyer ratio.  Default: 1.5 — insider sells are often liquidity-driven so the
    /// penalty is lower than the analyst sell penalty.
    /// </summary>
    public double InsiderSellPenaltyFactor { get; set; } = 1.5;

    /// <summary>
    /// The "normal" total insider transaction count over 90 days.  Coverage below this
    /// threshold is discounted via a square-root factor.  Default: 6.
    /// </summary>
    public int InsiderCoverageReference { get; set; } = 6;

    // ── RS Rating ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Weight of the Relative Strength percentile signal within ComputeMomentumScore.
    /// Total momentum leaf weight is ~1.55 when all signals present; RS at 0.40 contributes
    /// ~26 % so a missing RS applies a modest ~14 % coverage penalty rather than the
    /// previous 43 % penalty that capped momentum at ~57 pts.
    /// Default: 0.40.
    /// </summary>
    public double RsMomentumWeight { get; set; } = 0.40;

    // ── Earnings risk ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Calendar days before the next earnings announcement within which the earnings
    /// risk penalty is applied to the OverallScore.  Default: 14.
    /// </summary>
    public int EarningsRiskWindowDays { get; set; } = 14;

    /// <summary>
    /// Maximum fractional reduction applied to the OverallScore on the day immediately
    /// before the earnings announcement (quadratic taper across the window).
    /// Default: 0.50 — a stock scoring 80 drops to ~40 on earnings eve.
    /// </summary>
    public double EarningsMaxPenaltyPct { get; set; } = 0.50;

    // ── Short interest thresholds ─────────────────────────────────────────────────

    /// <summary>
    /// Short interest (as fraction of float, e.g. 0.10 = 10 %) above which a mild
    /// −5 % conviction score penalty is applied.  Default: 0.10.
    /// </summary>
    public double ShortInterestModerateThreshold { get; set; } = 0.10;

    /// <summary>
    /// Short interest above which a −15 % conviction score penalty is applied.  Default: 0.20.
    /// </summary>
    public double ShortInterestHighThreshold { get; set; } = 0.20;

    /// <summary>
    /// Short interest above which the conviction score is hard-capped at 40 / 100.
    /// This prevents a heavily-shorted stock from showing a high analyst conviction score.
    /// Default: 0.30.
    /// </summary>
    public double ShortInterestVeryHighThreshold { get; set; } = 0.30;
}
