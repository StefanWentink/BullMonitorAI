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

    /// <summary>
    /// How long (in minutes) to cache the full ranked-stocks list (GET /api/analysis).
    /// Scoring all active stocks is expensive (~60 s for 7k+ stocks); caching the result
    /// prevents repeated full-universe scoring on every dashboard page load.
    /// Invalidated explicitly by sync/snapshot completion via cache key removal.
    /// Default: 480 minutes (8 hours — data only changes 1x/day).
    /// </summary>
    public int RankedStocksCacheDurationMinutes { get; set; } = 480;

    /// <summary>
    /// Minimum persisted OverallScore a stock must have (from the most recent score-history snapshot)
    /// to be included in the ML leaderboard.  Prevents highly speculative, low-quality stocks
    /// (e.g. Bitcoin miners with SmartScore 1 / Zacks Rank 4) from dominating the ML ranking.
    /// Default: 40.0.
    /// </summary>
    public double MlLeaderboardMinOverallScore { get; set; } = 40.0;

    // ── OverallScore weights — must collectively sum to 1.0 ───────────────────────
    // Momentum and Growth lead: both are the strongest empirically validated return predictors.
    // AiInsight removed (Phase 1): news/blogger signals too noisy; 0.03 redistributed to
    // Momentum (+0.01), Growth (+0.01), AnalystConviction (+0.01).

    public double MomentumWeight { get; set; } = 0.23;
    public double GrowthWeight { get; set; } = 0.21;
    public double AnalystConvictionWeight { get; set; } = 0.17;
    public double FundamentalWeight { get; set; } = 0.14;
    public double ExecutionWeight { get; set; } = 0.10;
    public double ShortPressureWeight { get; set; } = 0.05;
    public double SentimentWeight { get; set; } = 0.06;
    public double InsiderActivityWeight { get; set; } = 0.04;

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

    // ── Top analyst pick ──────────────────────────────────────────────────────────

    /// <summary>
    /// Minimum analyst quality score (0–100) to count as a "top analyst" for the
    /// <c>IsTopAnalystPick</c> flag.  Uses <see cref="StockScoringEngine.ComputeAnalystQualityScore"/>.
    /// Default: 60.
    /// </summary>
    public double TopAnalystQualityThreshold { get; set; } = 75.0;

    /// <summary>
    /// Look-back window (in days) when checking for a top-analyst buy rating.
    /// Default: 90 — matches the PT revision velocity window.
    /// </summary>
    public int TopAnalystPickWindowDays { get; set; } = 45;

    // ── Price-target revision velocity ────────────────────────────────────────────

    /// <summary>
    /// Number of calendar days to look back when computing PT revision velocity.
    /// Analyst ratings older than this window are excluded from the signal.
    /// Default: 90 — approximately one fiscal quarter of analyst activity.
    /// </summary>
    public int PtRevisionWindowDays { get; set; } = 90;

    /// <summary>
    /// Short post-earnings window for the PT revision burst leaf.
    /// Captures rapid analyst consensus shifts (upgrades / target raises) immediately after
    /// an earnings beat or guidance raise. Requires at least 2 qualifying revisions to fire.
    /// Default: 14 days.
    /// </summary>
    public int PtRevisionBurstWindowDays { get; set; } = 14;

    // ── Earnings risk ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Calendar days before the next earnings announcement within which the earnings
    /// risk penalty is applied to the OverallScore.  Default: 14.
    /// </summary>
    public int EarningsRiskWindowDays { get; set; } = 14;

    /// <summary>
    /// Maximum fractional reduction applied to the OverallScore on the day immediately
    /// before the earnings announcement (quadratic taper across the window).
    /// Default: 0.50 — a stock scoring 80 drops to ~40 on earnings eve (when beat streak = 0).
    /// For stocks with a proven beat streak the reduction is scaled down proportionally.
    /// </summary>
    public double EarningsMaxPenaltyPct { get; set; } = 0.50;

    /// <summary>
    /// Minimum consecutive EPS beat streak required to treat upcoming earnings as an
    /// opportunity (catalyst) rather than a risk event.
    /// <list type="bullet">
    ///   <item>0 beats (or no data) → full penalty applied, QuickWin blocked.</item>
    ///   <item>1 beat  → 75 % of normal penalty.</item>
    ///   <item>2 beats → 50 % of normal penalty.</item>
    ///   <item>3 beats → 25 % of normal penalty.</item>
    ///   <item>≥ 4 beats → 0 % penalty, QuickWin NOT blocked — pre-earnings momentum setup.</item>
    /// </list>
    /// Default: 4. Increase to be more conservative; set to 1 to disable the penalty almost entirely.
    /// </summary>
    public int EarningsRiskMinBeatStreak { get; set; } = 4;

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

    /// <summary>
    /// Absolute increase in short interest (fraction of float) between the two most recent
    /// TipRanks snapshots that triggers the rising-trend additional penalty.
    /// Default: 0.02 (short interest rose 2 percentage points or more).
    /// </summary>
    public double ShortInterestRisingThreshold { get; set; } = 0.02;

    /// <summary>
    /// Fractional reduction applied to the conviction score when short interest is rising.
    /// Applied in addition to any absolute-level penalty already applied.
    /// Default: 0.08 (8 % additional reduction).
    /// </summary>
    public double ShortInterestRisingPenaltyPct { get; set; } = 0.08;

    // ── Investment profile thresholds ─────────────────────────────────────────────
    // Each profile is independently evaluated; a stock may qualify for multiple.

    // Long-term ("Buy and forget") — strong fundamental quality + proven execution.
    // Thresholds are calibrated for today's higher-multiple market: quality compounders
    // like NVDA, MSFT, META trade at elevated P/E ratios which compress our FundamentalScore.
    // Requiring 70 would exclude the best long-term holdings; 62 keeps the quality gate
    // without penalising justified premium valuations.

    /// <summary>Minimum Fundamental score to qualify as a long-term buy. Default: 62.</summary>
    public double LongTermMinFundamentalScore { get; set; } = 62.0;

    /// <summary>Minimum Growth score to qualify as a long-term buy. Default: 55.</summary>
    public double LongTermMinGrowthScore { get; set; } = 55.0;

    /// <summary>Minimum AnalystConviction score to qualify as a long-term buy. Default: 55.</summary>
    public double LongTermMinConvictionScore { get; set; } = 55.0;


    /// <summary>Minimum TipRanks SmartScore to satisfy the quality anchor for long-term. Default: 5.</summary>
    public int LongTermMinSmartScore { get; set; } = 5;

    /// <summary>
    /// Minimum consecutive EPS beat streak to qualify as a long-term buy.
    /// Ignored when no earnings history is available. Default: 1.
    /// One consecutive beat is sufficient — the streak is already scored as a leaf
    /// in the Execution dimension, so requiring 2 here was double-jeopardy.
    /// </summary>
    public int LongTermMinEpsBeatStreak { get; set; } = 1;

    // Medium-term ("6 months to 3 years") — catalyst building + smart money entering.

    /// <summary>
    /// Minimum Overall score to qualify as a medium-term buy.
    /// Calibrated for the weighted geometric mean: the geometric mean naturally scores lower
    /// than an arithmetic mean when any dimension is imbalanced, so 62 is the equivalent
    /// of the former 65 arithmetic-mean threshold.
    /// Default: 62.
    /// </summary>
    public double MediumTermMinOverallScore { get; set; } = 62.0;

    /// <summary>Minimum AnalystConviction score to qualify as a medium-term buy. Default: 62.</summary>
    public double MediumTermMinConvictionScore { get; set; } = 62.0;

    /// <summary>Minimum Growth score to qualify as a medium-term buy. Default: 58.</summary>
    public double MediumTermMinGrowthScore { get; set; } = 58.0;

    /// <summary>Minimum analyst upside fraction (e.g. 0.12 = 12 %) to qualify as a medium-term buy. Default: 0.12.</summary>
    public double MediumTermMinAnalystUpside { get; set; } = 0.12;

    /// <summary>
    /// Minimum InsiderActivity score for the smart-money gate in medium-term.
    /// Raised from 48 (near-neutral) to 55 to require a genuine net-buyer signal
    /// rather than a borderline neutral reading. Default: 55.
    /// </summary>
    public double MediumTermMinInsiderScore { get; set; } = 55.0;

    // Quick Win ("beat the market in 3 months") — technical breakout + crowd confirmation.

    /// <summary>Minimum Momentum score to qualify as a quick win. Default: 72.</summary>
    public double QuickWinMinMomentumScore { get; set; } = 72.0;

    /// <summary>Minimum RS Rating percentile to qualify as a quick win. Default: 75.</summary>
    public double QuickWinMinRsRating { get; set; } = 75.0;

    /// <summary>Minimum AnalystConviction score to qualify as a quick win. Default: 65.</summary>
    public double QuickWinMinConvictionScore { get; set; } = 65.0;

    /// <summary>Minimum Sentiment score to qualify as a quick win. Default: 60.</summary>
    public double QuickWinMinSentimentScore { get; set; } = 60.0;

    // ── Score velocity ────────────────────────────────────────────────────────────

    /// <summary>
    /// Minimum OverallScore improvement (points) since the last persisted snapshot
    /// to mark a stock as <c>IsAccelerating</c> (🔥 rising-star signal).
    /// Stocks below this delta are not flagged even if they have a recent snapshot.
    /// Default: 3.0 points.
    /// </summary>
    public double AcceleratingVelocityThreshold { get; set; } = 3.0;

    /// <summary>
    /// Maximum age (calendar days) of a stored score snapshot for it to be used
    /// in velocity computation.  Snapshots older than this window yield a null
    /// velocity so that stale baselines cannot trigger spurious flame signals.
    /// Default: 14 days.
    /// </summary>
    public int ScoreVelocityWindowDays { get; set; } = 14;

    // ── Squeeze setup detection ───────────────────────────────────────────────────────
    // Flags a structurally bullish setup: strong fundamentals + momentum vs high short pressure.
    // Short sellers are structurally wrong; any catalyst can trigger forced covering.

    /// <summary>Minimum OverallScore for a squeeze setup. Default: 65.</summary>
    public double SqueezeSetupMinOverallScore { get; set; } = 65.0;

    /// <summary>Minimum MomentumScore for a squeeze setup. Default: 65.</summary>
    public double SqueezeSetupMinMomentumScore { get; set; } = 65.0;

    /// <summary>
    /// Maximum ShortPressureScore (0-100, inverted: lower = more short pressure) to qualify
    /// as a squeeze setup.  A score at or below this threshold signals that significant short
    /// interest pressure exists — fertile ground for a forced-covering rally.  Default: 40.
    /// </summary>
    public double SqueezeSetupMaxShortPressureScore { get; set; } = 40.0;

    /// <summary>
    /// Minimum FINRA days-to-cover (short position ÷ avg daily volume) to qualify as a
    /// squeeze setup independent of SI %.  High days-to-cover means shorts need many days
    /// of full volume to exit — any catalyst can trigger a sharp move.  Default: 7.
    /// </summary>
    public double SqueezeSetupMinDaysToCover { get; set; } = 7.0;

    /// <summary>
    /// Minimum bi-weekly short-position % change (from FINRA ChangePercent) to apply the
    /// rising-trend conviction penalty when TipRanks SI delta is unavailable.
    /// Default: 0.05 (5 % increase in short positions between FINRA settlement dates).
    /// </summary>
    public double FinraRisingShortInterestThreshold { get; set; } = 0.05;

    // ── Short Volume Ratio (SVR) scoring ─────────────────────────────────────────
    // SVR = shortParQuantity / totalParQuantity per day (FINRA regShoDaily).
    // SVR5 = 5-day average; SVR20 = 20-day average.
    // ShortVolumeTrend = SVR5 - SVR20; negative = shorts reversing (bullish).
    // ShortVolumeAcceleration = SVR5 / SVR20; < 0.90 = rapid short covering (squeeze signal).

    /// <summary>
    /// SVR5 - SVR20 threshold below which shorts are considered to be reversing.
    /// A falling SVR5 vs the 20-day mean indicates shorts covering — potentially bullish.
    /// Default: -0.04 (4 percentage-point drop in short fraction over 5 days vs 20 days).
    /// </summary>
    public double SvrReversingTrendThreshold { get; set; } = -0.04;

    /// <summary>
    /// SVR5 / SVR20 ratio below which short covering is considered accelerating.
    /// A ratio below 0.90 means the 5-day average short volume is materially
    /// below the 20-day average — a leading squeeze compression signal.
    /// Default: 0.90.
    /// </summary>
    public double SvrAccelerationSqueezeThreshold { get; set; } = 0.90;

    // ── CAGR history length discount ──────────────────────────────────────────────

    /// <summary>
    /// Multiplier applied to a CAGR score when only a 3-year history is available
    /// instead of the preferred 5-year history (e.g. young companies, recent IPOs).
    /// A shorter track record carries less statistical confidence, so the resulting
    /// score is discounted slightly.
    /// Range: 0.75–1.0. Default: 0.90 (10 % discount for 3Y history).
    /// </summary>
    public double ShortCagrHistoryDiscount { get; set; } = 0.90;

    // ── Exit signal thresholds
    // Raised when multiple deteriorating signals align.  Not raised for stocks that
    // simultaneously qualify as a QuickWin, MediumTermBuy, or LongTermBuy.

    /// <summary>
    /// Momentum score at or below which an exit signal can be triggered.
    /// Combined with a weak conviction score to avoid false positives on temporarily
    /// stalled momentum.  Default: 42.
    /// </summary>
    public double ExitSignalMaxMomentumScore { get; set; } = 60.0;

    /// <summary>
    /// AnalystConviction score at or below which an exit signal can be triggered.
    /// Represents analysts broadly downgrading or abandoning coverage.  Default: 45.
    /// </summary>
    public double ExitSignalMaxConvictionScore { get; set; } = 60.0;

    /// <summary>
    /// Overall score at or below which an exit signal is triggered unconditionally
    /// (regardless of the conviction score) — the thesis has collapsed.  Default: 38.
    /// </summary>
    public double ExitSignalCollapseScore { get; set; } = 60.0;

    /// <summary>
    /// Score drop (in points) within <see cref="ScoreVelocityWindowDays"/> that triggers
    /// a velocity-based early exit signal — even before absolute thresholds are breached.
    /// Example: a stock scoring 76 that has dropped 8+ points to 68 in two weeks fires
    /// the exit signal regardless of current momentum or conviction levels.
    /// Default: 8.0 points.
    /// </summary>
    public double ExitSignalVelocityThreshold { get; set; } = 5.0;

    // ── Sell analysis — price-based conditions ────────────────────────────────
    // These thresholds drive SellAnalysis conditions evaluated on the detail page
    // for stocks in the user's portfolio.  All are independently evaluated.

    /// <summary>
    /// Price drop percentage (0–100) over the last 7 trading days that triggers
    /// the "PriceDropSharp" sell condition.  Default: 7.0 (7 %).
    /// </summary>
    public double SellPriceDrop7dThresholdPct { get; set; } = 7.0;

    /// <summary>
    /// Number of consecutive trading days with a closing price below the previous day
    /// that triggers the "ConsecutiveDownDays" sell condition.  Default: 3.
    /// </summary>
    public int SellConsecutiveDownDaysTrigger { get; set; } = 3;

    /// <summary>
    /// Score drop (points) between the two most-recent TipRanks snapshots that
    /// triggers the "ConvictionDeclining" sell condition.  Default: 5.0.
    /// </summary>
    public double SellConvictionDropThreshold { get; set; } = 5.0;

    /// <summary>
    /// 7-day return of the stock minus the 7-day return of SPY (percentage points) at or below
    /// which the "RelativeUnderperformance7d" sell condition fires.
    /// Example: stock −3 %, SPY +3 % → relative return −6 pp → fires at default −5.
    /// Default: −5.0 (stock underperformed the market by 5 or more percentage points in a week).
    /// </summary>
    public double SellRelativeUnderperformancePct { get; set; } = -5.0;

    /// <summary>
    /// Expected analyst upside fraction at or below which the "Upside Exhausted" sell
    /// condition fires.  A negative value means the stock has risen above the consensus
    /// price target (e.g., −0.03 = stock is 3 % above target).  Default: −0.03.
    /// </summary>
    public double SellUpsideExhaustedThreshold { get; set; } = -0.03;

    /// <summary>
    /// Percentage (0–100) by which the current price must be below its 50-day simple
    /// moving average to trigger the "Below50dMA" sell condition.
    /// Requires at least 50 prices in the recent history.  Default: 7.0.
    /// </summary>
    public double SellBelowMa50ThresholdPct { get; set; } = 7.0;

    // ── Factor Ring — node relative weights ──────────────────────────────────────
    // Pillars carry weight 2.0; bridges carry weight 1.25 (spec: scoring-engine.md).
    // These are RELATIVE weights passed to WeightedDimensionScore — not fractions summing to 1.

    /// <summary>Relative weight of the Momentum pillar in the Overall Ring Score. Default: 2.0.</summary>
    public double MomentumPillarRelativeWeight { get; set; } = 2.0;

    /// <summary>Relative weight of the Smart Money bridge (M ↔ C). Default: 1.25.</summary>
    public double SmartMoneyBridgeRelativeWeight { get; set; } = 1.25;

    /// <summary>Relative weight of the Conviction pillar. Default: 2.0.</summary>
    public double ConvictionPillarRelativeWeight { get; set; } = 2.0;

    /// <summary>Relative weight of the Estimate Engine bridge (C ↔ G). Default: 1.25.</summary>
    public double EstimateEngineBridgeRelativeWeight { get; set; } = 1.25;

    /// <summary>Relative weight of the Growth pillar. Default: 2.0.</summary>
    public double GrowthPillarRelativeWeight { get; set; } = 2.0;

    /// <summary>Relative weight of the Compounding Quality bridge (G ↔ Q). Default: 1.25.</summary>
    public double CompoundingQualityBridgeRelativeWeight { get; set; } = 1.25;

    /// <summary>Relative weight of the Quality pillar. Default: 2.0.</summary>
    public double QualityPillarRelativeWeight { get; set; } = 2.0;

    /// <summary>Relative weight of the Value Catalyst bridge (Q ↔ M). Default: 1.25.</summary>
    public double ValueCatalystBridgeRelativeWeight { get; set; } = 1.25;

    // ── ConvictionScore blend ─────────────────────────────────────────────────────

    /// <summary>
    /// Weight of OverallRingScore in the ConvictionScore blend.
    /// ConvictionScore = ring × ConvictionRingWeight + forward × ConvictionForwardWeight.
    /// Default: 0.40 — deliberately less than forward weight; alpha is in unpriced momentum.
    /// </summary>
    public double ConvictionRingWeight { get; set; } = 0.40;

    /// <summary>
    /// Weight of ForwardMomentumScore in the ConvictionScore blend.
    /// Default: 0.60 — you are not buying the best stock; you are buying the one not yet priced.
    /// </summary>
    public double ConvictionForwardWeight { get; set; } = 0.60;

    // ── Portfolio Intelligence — Exit thresholds (any 2 = Exit) ──────────────────

    /// <summary>Score fell this many points from entry → exit signal. Default: −15.</summary>
    public double ExitScoreDeltaThreshold { get; set; } = -15.0;

    /// <summary>Universe rank worsened by this many positions since entry → exit signal. Default: 60.</summary>
    public int ExitRankDeltaThreshold { get; set; } = 60;

    /// <summary>Zacks rank at or above this value → exit signal. Default: 4.</summary>
    public int ExitZacksRankThreshold { get; set; } = 4;

    /// <summary>Momentum pillar below this score → exit signal. Default: 40.</summary>
    public double ExitMomentumBreakThreshold { get; set; } = 40.0;

    /// <summary>Conviction pillar below this score → exit signal. Default: 35.</summary>
    public double ExitConvictionBreakThreshold { get; set; } = 35.0;

    // ── Portfolio Intelligence — Watch thresholds (any 1 = Watch) ────────────────

    /// <summary>Score fell this many points from entry → watch signal. Default: −8.</summary>
    public double WatchScoreDeltaThreshold { get; set; } = -8.0;

    /// <summary>Universe rank worsened by this many positions since entry → watch signal. Default: 30.</summary>
    public int WatchRankDeltaThreshold { get; set; } = 30;

    /// <summary>OLS slope more negative than this (pts/day) → watch signal. Default: −0.3.</summary>
    public double WatchScoreTrendThreshold { get; set; } = -0.3;

    // ── Portfolio Intelligence — Replacement filtering ────────────────────────────

    /// <summary>
    /// Minimum score improvement over the exited position for a replacement to qualify.
    /// Default: 8.0 — prevents recommending a marginally better stock.
    /// </summary>
    public double ReplacementMinScoreImprovement { get; set; } = 8.0;

    /// <summary>
    /// Score-point penalty applied to replacements to represent transaction friction.
    /// Prevents recommending switches that don't justify the cost.  Default: 3.0.
    /// </summary>
    public double TransactionCostPenalty { get; set; } = 3.0;

    // ── Anomaly detection thresholds ──────────────────────────────────────────────

    /// <summary>
    /// SrCnn anomaly score (0–100) at or above which a <b>watch</b> signal is added
    /// when the score trend is also negative.  Default: 70.
    /// </summary>
    public double AnomalyWatchThreshold { get; set; } = 70.0;

    /// <summary>
    /// SrCnn anomaly score (0–100) at or above which an <b>exit</b> signal is added
    /// regardless of trend direction.  Represents an extreme deviation from historical
    /// behaviour that warrants immediate attention.  Default: 90.
    /// </summary>
    public double AnomalyExitThreshold { get; set; } = 90.0;

    // ── Switch analysis ───────────────────────────────────────────────────────────

    /// <summary>
    /// Minimum net switch benefit (score points, after <see cref="TransactionCostPenalty"/>)
    /// required to recommend switching a held position to a candidate.
    /// Prevents constant churn recommendations for marginal improvements.  Default: 5.0.
    /// </summary>
    public double SwitchMinNetBenefit { get; set; } = 5.0;

    /// <summary>
    /// Number of top-ranked stocks pre-loaded as the candidate pool for the proactive
    /// portfolio switch scan.  Higher values surface more niche opportunities but increase
    /// CPU cost (all computation is in-memory using the ranked-stocks cache).  Default: 500.
    /// </summary>
    public int ProactiveSwitchCandidatePoolSize { get; set; } = 500;

    /// <summary>
    /// Maximum number of switch candidates returned per held position in the proactive scan.
    /// Default: 3.
    /// </summary>
    public int ProactiveSwitchTopNPerPosition { get; set; } = 5;

    // ── Proactive switch — momentum-first ranking ─────────────────────────────────

    /// <summary>
    /// Minimum 28-day score velocity advantage a candidate must have over the held position
    /// to qualify as a proactive switch opportunity.
    /// <c>candidate.ScoreVelocity28d − held.ScoreVelocity28d</c> must exceed this value.
    /// A candidate whose trajectory is not materially better than the position it replaces
    /// is not worth the friction of a switch.  Default: 2.0 pts / 28 days.
    /// </summary>
    public double ProactiveMinMomentumAdvantage { get; set; } = 2.0;

    /// <summary>
    /// A candidate may score at most this many points below the held position's current score.
    /// Prevents recommending a fundamentally weaker stock purely because it has better
    /// near-term momentum.  Default: 5.0.
    /// </summary>
    public double ProactiveMaxScoreDiscount { get; set; } = 5.0;

    /// <summary>
    /// Multiplier applied to the 28d velocity advantage when computing the proactive
    /// switch net benefit.  Makes momentum the dominant term in the ranking formula.
    /// Default: 1.5.
    /// </summary>
    public double ProactiveMomentumWeight { get; set; } = 1.5;

    /// <summary>
    /// Bonus added to net benefit when a candidate carries the <c>IsAccelerating</c> (🔥) signal,
    /// meaning its momentum is building across multiple dimensions simultaneously.
    /// Default: 3.0.
    /// </summary>
    public double AccelerationBonus { get; set; } = 3.0;

    // ── Sector concentration cap ──────────────────────────────────────────────────

    /// <summary>
    /// Maximum number of stocks from the same sector allowed in any top-N leaderboard
    /// or conviction-pick list (e.g. <c>GetConvictionLeaders</c>). Prevents a single
    /// macro factor (e.g. oil price driving refiners VLO/DINO/PBF/MPC together) from
    /// dominating the picks and creating hidden correlation risk.
    /// Set to <c>int.MaxValue</c> to disable. Default: 2.
    /// </summary>
    public int MaxPicksPerSector { get; set; } = 2;
}
