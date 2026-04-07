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

    public double AnalystConvictionWeight { get; set; } = 0.25;
    public double FundamentalWeight { get; set; } = 0.20;
    public double MomentumWeight { get; set; } = 0.15;
    public double GrowthWeight { get; set; } = 0.15;
    public double SentimentWeight { get; set; } = 0.15;
    public double AiInsightWeight { get; set; } = 0.10;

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
}
