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

    // ── OverallScore weights — must collectively sum to 1.0 ───────────────────────
    // IncomeScore is intentionally excluded so growth stocks are not penalised.

    public double AnalystConvictionWeight { get; set; } = 0.23;
    public double FundamentalWeight { get; set; } = 0.20;
    public double MomentumWeight { get; set; } = 0.15;
    public double GrowthWeight { get; set; } = 0.15;
    public double SentimentWeight { get; set; } = 0.15;
    public double AiInsightWeight { get; set; } = 0.05;
    public double InsiderActivityWeight { get; set; } = 0.07;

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
}
