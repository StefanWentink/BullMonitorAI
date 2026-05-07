namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Named per-dimension scores used to drive the columnar stock-list table.
/// Each value is a 0–100 composite; null means insufficient fresh data was available.
/// Financial metadata (price targets, RS rating, earnings dates) lives in
/// <see cref="StockAnalysisMeta"/> and is only populated for detail views.
/// </summary>
public record StockScores
{
    /// <summary>
    /// Combined analyst buy/hold/sell conviction from Zacks Rank, TipRanks analyst consensus,
    /// and FMP/Yahoo Wall Street consensus (reinforcement).  0–100.
    /// </summary>
    public double? AnalystConvictionScore { get; init; }

    /// <summary>
    /// Technical price trend direction: 12-month momentum, position relative to SMAs,
    /// TipRanks technical score, recent day-change, and investor flow signals.  0–100.
    /// </summary>
    public double? MomentumScore { get; init; }

    /// <summary>
    /// Valuation quality: P/E, PEG, P/B, Return on Equity, and TipRanks fundamental score.  0–100.
    /// </summary>
    public double? FundamentalScore { get; init; }

    /// <summary>
    /// Forward growth trajectory: EPS estimate progression, revenue growth, analyst upside,
    /// and latest EPS surprise.  0–100.
    /// </summary>
    public double? GrowthScore { get; init; }

    /// <summary>
    /// Dividend yield attractiveness and payout sustainability.
    /// Excluded from OverallScore so growth stocks are not penalised.  0–100.
    /// </summary>
    public double? IncomeScore { get; init; }

    /// <summary>
    /// Crowd intelligence: TipRanks SmartScore, news sentiment (confidence-weighted by blogger
    /// count), blogger signal (confidence-weighted), and investor activity.  0–100.
    /// </summary>
    public double? SentimentScore { get; init; }

    /// <summary>
    /// TipRanks AI-derived composite (AI score + financial + technical + valuation sub-scores).  0–100.
    /// </summary>
    public double? AiInsightScore { get; init; }

    /// <summary>
    /// Corporate insider buy/sell activity: asymmetric net-buyer ratio and cluster signal
    /// (3+ distinct buyers in 90 days), both coverage-discounted by transaction volume.  0–100.
    /// </summary>
    public double? InsiderActivityScore { get; init; }

    /// <summary>
    /// Short-seller pressure composite: short interest level (40 %), FINRA short volume trend
    /// SVR5-SVR20 (30 %), short interest trend delta (20 %), and days-to-cover (10 %).
    /// High score = low pressure = favourable for long positions. Included in OverallScore.  0–100.
    /// </summary>
    public double? ShortPressureScore { get; init; }

    /// <summary>
    /// Execution quality composite: EPS beat streak (35 %), revenue beat streak (15 %),
    /// price-target revision velocity (25 %), hedge-fund accumulation (15 %), options
    /// flow sentiment (10 %). Included in OverallScore.  0–100.
    /// </summary>
    public double? ExecutionScore { get; init; }

    /// <summary>
    /// Weighted composite of all scores except IncomeScore.  0–100.
    /// Weights are configurable via <see cref="Configuration.StockAnalysisOptions"/>.
    /// </summary>
    public double? OverallScore { get; init; }

    /// <summary>
    /// The effective primary score used for ranking, comparison, and portfolio intelligence.
    /// Returns <c>FourPillar.ConvictionScore</c> when available (ring engine), otherwise <c>OverallScore</c>.
    /// Use this instead of accessing <c>OverallScore</c> directly to avoid legacy/ring-engine mismatch.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double? EffectiveScore => FourPillar?.ConvictionScore ?? OverallScore;

    /// <summary>Strong Sell / Sell / Hold / Buy / Strong Buy — derived from OverallScore.</summary>
    public string BuyAdvice { get; init; } = "Unknown";

    // ── Investment-profile composites ──────────────────────────────────────────────────────────

    /// <summary>
    /// Foundation Score (0–100): business quality floor.
    /// Weighted blend: Quality (40%), CompoundingQuality (25%), Growth (35%).
    /// Slow-moving — changes over weeks/months. Ring engine only; null in legacy path.
    /// </summary>
    public double? FoundationScore { get; init; }

    /// <summary>
    /// Opportunity Score (0–100): "is NOW the right moment to buy?"
    /// Weighted blend: Momentum (20%), SmartMoney (15%), Conviction (20%),
    /// EstimateEngine (15%), ValueCatalyst (10%), ForwardMomentum (20%).
    /// Fast-moving — changes daily. Ring engine only; null in legacy path.
    /// </summary>
    public double? OpportunityScore { get; init; }

    /// <summary>
    /// Episodic bonus/penalty signals applied to ConvictionScore only.
    /// Foundation/Opportunity are unaffected. Empty when ring engine is inactive.
    /// </summary>
    public IReadOnlyList<ConvictionModifier> ConvictionModifiers { get; init; } = [];

    /// <summary>
    /// Investment horizon classification: LongTermBuy, MediumTermBuy, QuickWin and the
    /// derived Diamond flag. Each flag is independently evaluated by the scoring engine.
    /// </summary>
    public InvestmentProfile InvestmentProfile { get; init; } = new();

    /// <summary>
    /// Four-pillar architecture scores (Phase 2+).
    /// Foundation (business quality), Trajectory (recognition building), Timing (fresh edges), Environment (market structure).
    /// Null when ring engine is inactive or when legacy scoring path is used.
    /// Design spec: <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c>
    /// </summary>
    public FourPillarResult? FourPillar { get; init; }

    /// <summary>
    /// Plain-language summary of the strongest signal (or exit warning) for this stock.
    /// Suitable for display in a tooltip, card subtitle, or notification message.
    /// Null when there is insufficient data to score the stock.
    /// </summary>
    public string? Narrative { get; init; }

    // ── Short squeeze signals ──────────────────────────────────────────────────────

    /// <summary>Short interest as a fraction of float (e.g. 0.085 = 8.5 %). Null when unavailable.</summary>
    public decimal? ShortInterestPercent { get; init; }

    /// <summary>Short-interest ratio — days to cover (shares short ÷ avg daily volume). Null when unavailable.</summary>
    public double? ShortRatioDays { get; init; }

    /// <summary>Bi-weekly change in short position (%). Negative = shorts covering. Sourced from FINRA.</summary>
    public decimal? ShortChangePercent { get; init; }

    // ── Insider activity ───────────────────────────────────────────────────────────

    /// <summary>Number of insider buy transactions in the last 3 months.</summary>
    public int? InsiderBuyCount3M { get; init; }

    /// <summary>Number of insider sell transactions in the last 3 months.</summary>
    public int? InsiderSellCount3M { get; init; }
}
