using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Analysis.Models;

/// <summary>Weekly analyst consensus snapshot for the consensus trend chart.</summary>
public record ConsensusHistoryPoint(DateOnly WeekStart, int StrongBuyCount, int BuyCount, int HoldCount, int SellCount, int StrongSellCount);

/// <summary>Single data point for Zacks rank / SmartScore historical charts.</summary>
public record RatingHistoryPoint(DateOnly Date, double? Value);

/// <summary>Weekly AI scores snapshot (TipRanks AI composite + sub-scores).</summary>
public record AiScoreHistoryPoint(DateOnly Date, double? AiScore, double? AiFinancial, double? AiTechnical, double? AiValuation);

/// <summary>Weekly analyst count snapshot (All analysts + Best analysts B/H/S).</summary>
public record AnalystCountHistoryPoint(DateOnly Date, int Buy, int Hold, int Sell, int? BestBuy, int? BestHold, int? BestSell);

/// <summary>Weekly news/sentiment snapshot.</summary>
public record SentimentHistoryPoint(DateOnly Date, double? SentimentScore, double? BuzzRatio);

/// <summary>
/// Full analysis result used for single-stock detail views.
/// Scores are represented as a self-describing <see cref="ScoreDimension"/> tree so the
/// detail page can render dynamically without hard-coding dimension keys:
/// <code>foreach dim in Scores { foreach sub in dim.SubScores { … } }</code>
/// Provider snapshots are included for raw-data display panels.
/// Use <see cref="StockSummaryResult"/> for list views.
/// </summary>
public class StockDetailResult
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public int IndustryId { get; init; }
    public required string Sector { get; init; }
    public required string Industry { get; init; }
    public required string Exchange { get; init; }

    // ── Key metrics ────────────────────────────────────────────────────────────────

    /// <summary>Most recent closing price (StockPrice.Close, falling back to Zacks Last).</summary>
    public decimal? CurrentPrice { get; init; }

    /// <summary>Zacks proprietary rank: 1 = Strong Buy … 5 = Strong Sell.</summary>
    public byte? ZacksRank { get; init; }

    /// <summary>Previous Zacks rank (from prior weekly snapshot).</summary>
    public byte? ZacksRankPrior { get; init; }

    /// <summary>TipRanks SmartScore: 1–10, higher is better.</summary>
    public int? SmartScore { get; init; }

    /// <summary>Previous SmartScore (from prior weekly snapshot).</summary>
    public int? SmartScorePrior { get; init; }

    /// <summary>Annual dividend yield (Zacks preferred, TipRanks Yield as fallback).</summary>
    public decimal? DividendYield { get; init; }

    /// <summary>Analyst consensus upside potential relative to the current price.</summary>
    public double? AnalystUpsidePercent { get; init; }

    /// <summary>Analyst consensus 12-month price target.</summary>
    public decimal? AnalystPriceTarget { get; init; }

    /// <summary>Number of live analysts contributing to <see cref="AnalystPriceTarget"/>.</summary>
    public int AnalystCount { get; init; }

    // ── Data freshness ─────────────────────────────────────────────────────────────

    public DateOnly? ZacksDataDate { get; init; }
    public DateOnly? TipRanksDataDate { get; init; }
    public DateOnly? PriceDataDate { get; init; }
    public DateOnly? FinraDataDate { get; init; }
    public DateOnly? EdgarDataDate { get; init; }
    public DateOnly? FinvizDataDate { get; init; }

    /// <summary>
    /// Actual UTC timestamp of the most recent provider sync (from <c>CreatedAt</c> on the latest
    /// Zacks, TipRanks, or price entity). More accurate than date-only fields for freshness
    /// calculations because it preserves the time-of-day, avoiding phantom staleness caused by
    /// interpreting a <c>DateOnly</c> as midnight UTC across timezones.
    /// </summary>
    public DateTime? DataSyncedAt { get; init; }

    // ── Analysis outputs ───────────────────────────────────────────────────────────

    /// <summary>Strong Sell / Sell / Hold / Buy / Strong Buy — derived from the Overall score.</summary>
    public string BuyAdvice { get; init; } = "Unknown";

    /// <summary>True when at least one top-rated analyst has a buy rating within the last 90 days.</summary>
    public bool IsTopAnalystPick { get; init; }

    /// <summary>
    /// Investment horizon classification produced by the scoring engine.
    /// See <see cref="Models.InvestmentProfile.IsDiamond"/> for the decisive "buy now" signal.
    /// </summary>
    public InvestmentProfile InvestmentProfile { get; init; } = new();

    /// <summary>Financial and timing metadata: expected price, RS rating, earnings dates, short interest.</summary>
    public StockAnalysisMeta Meta { get; init; } = new();

    // ── Score tree ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Two-level score tree. Each top-level <see cref="ScoreDimension"/> carries the weighted
    /// sub-scores that produced it in <see cref="ScoreDimension.SubScores"/>.
    /// </summary>
    public IReadOnlyList<ScoreDimension> Scores { get; set; } = [];

    /// <summary>
    /// Four-pillar breakdown. Exposes Foundation, Trajectory,
    /// Timing, Environment, ConvictionScore and all 14 sub-pillar scores for charting and drill-down.
    /// Null when ring engine is inactive or legacy scoring path is used.
    /// See <see cref="FourPillarResult"/> for pillar semantics and <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c> for design spec.
    /// </summary>
    public FourPillarResult? FourPillar { get; init; }

    // ── Time-series data ───────────────────────────────────────────────────────────

    /// <summary>
    /// Up to 8 recent earnings quarters, ordered oldest-first, for the EPS chart.
    /// Each record carries fiscal period, reported date, EPS estimate vs actual and revenue estimate vs actual.
    /// </summary>
    public IReadOnlyList<TipRanksEarningsRecord> EarningsHistory { get; init; } = [];

    // ── Provider snapshots ─────────────────────────────────────────────────────────

    public ZacksRating? LatestZacks { get; init; }
    public TipRanksRating? LatestTipRanks { get; init; }
    public StockPrice? LatestPrice { get; init; }

    // ── Chart data ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Analyst consensus buy/hold/sell counts grouped by ISO week for the last 90 days.
    /// Each point represents the most-recent TipRanks snapshot within that calendar week.
    /// </summary>
    public IReadOnlyList<ConsensusHistoryPoint> ConsensusHistory { get; init; } = [];

    /// <summary>
    /// Insider buy/sell transactions from the last 90 days, ordered oldest-first.
    /// Used to render the insider transaction timeline chart.
    /// </summary>
    public IReadOnlyList<TipRanksInsiderTransaction> InsiderTransactions { get; init; } = [];

    /// <summary>
    /// Most-recent individual analyst rating events, ordered newest-first.
    /// All domain values (quality score, rating score, PT raise/lower, quality weight)
    /// are pre-computed so the frontend handles presentation only.
    /// </summary>
    public IReadOnlyList<AnalystRatingViewModel> AnalystRatings { get; init; } = [];

    /// <summary>
    /// Weekly analyst PT time series from the earliest available rating through today.
    /// Each point carries Raw, Weighted, and TopAnalyst PTs with metadata
    /// so charts can render all three lines without domain logic.
    /// </summary>
    public IReadOnlyList<PriceTargetSeriesPoint> AnalystPtSeries { get; init; } = [];

    /// <summary>Zacks rank history (1 = Strong Buy, 5 = Strong Sell), oldest-first, up to 6 months back.</summary>
    public IReadOnlyList<RatingHistoryPoint> ZacksRankHistory { get; init; } = [];

    /// <summary>TipRanks SmartScore history (1–10, higher is better), oldest-first, up to 6 months back.</summary>
    public IReadOnlyList<RatingHistoryPoint> SmartScoreHistory { get; init; } = [];

    /// <summary>Trailing P/E ratio history (weekly), oldest-first, up to 6 months. Null values filtered out.</summary>
    public IReadOnlyList<RatingHistoryPoint> PeHistory { get; init; } = [];

    /// <summary>Short interest as % of float, weekly, oldest-first, up to 6 months. Tracks squeeze buildup/unwind.</summary>
    public IReadOnlyList<RatingHistoryPoint> ShortInterestHistory { get; init; } = [];

    /// <summary>Dividend yield history (weekly), oldest-first, up to 6 months.</summary>
    public IReadOnlyList<RatingHistoryPoint> DividendYieldHistory { get; init; } = [];

    // ── Mini trend series (last 10 weeks from TipRanksRating snapshots) ────────────

    /// <summary>AI scores over time (composite + financial/technical/valuation), last 10 weeks.</summary>
    public IReadOnlyList<AiScoreHistoryPoint> AiScoreHistory { get; init; } = [];

    /// <summary>Analyst B/H/S counts over time (all + best analysts), last 10 weeks.</summary>
    public IReadOnlyList<AnalystCountHistoryPoint> AnalystCountHistory { get; init; } = [];

    /// <summary>News sentiment + buzz ratio over time, last 10 weeks.</summary>
    public IReadOnlyList<SentimentHistoryPoint> SentimentHistory { get; init; } = [];

    // ── Sell analysis ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Populated only when this stock is in the user's portfolio.
    /// Evaluates score decay, momentum collapse, sharp price drops and consecutive down-days.
    /// Null when not owned or when insufficient price history is available.
    /// </summary>
    public SellAnalysis? SellAnalysis { get; init; }

    // ── Insights ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Pre-evaluated strength and warning signals ordered strengths-first then warnings.
    /// All threshold comparisons are performed in <see cref="StockScoringEngine.ComputeInsights"/>
    /// so the frontend only needs to filter by <c>Type</c> and render <c>Text</c> / <c>Detail</c>.
    /// </summary>
    public IReadOnlyList<StockInsightItem> StockInsights { get; init; } = [];

    /// <summary>
    /// Four-pillar-aware narrative items generated by <see cref="StockNarrativeEngine"/>.
    /// Categorized as: strength, concern, catalyst, metric, sell_signal.
    /// Each item carries a severity (positive/neutral/negative) and optional pillar association.
    /// Replaces the legacy strengths/warnings panel in the detail view.
    /// </summary>
    public IReadOnlyList<StockNarrativeItem> Narrative { get; init; } = [];

    // ── Drug pipeline ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Drug pipeline entries from TipRanks.  Non-empty only for healthcare/biotech stocks.
    /// Ordered by stage then compound name.
    /// </summary>
    public IReadOnlyList<TipRanksDrugPipelineEntry> DrugPipeline { get; init; } = [];

    // ── Breakout signals ───────────────────────────────────────────────────────────

    /// <summary>
    /// Breakout readiness signals with current value and activation threshold.
    /// Based on empirically validated indicators (2.2–4.5× lift in backtest).
    /// </summary>
    public IReadOnlyList<BreakoutSignalDetail> BreakoutSignalDetails { get; init; } = [];
}

/// <summary>Single breakout signal with its current state, value, and threshold for display.</summary>
public record BreakoutSignalDetail(string Name, bool Active, string Value, string Threshold);
