namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Output of the four-pillar scoring engine (<see cref="Services.FourPillarEngine"/>).
/// <para>
/// The four pillars answer:
/// <list type="bullet">
///   <item><b>Foundation</b>: "Is this a business worth owning?" (intrinsic quality, changes slowly)</item>
///   <item><b>Trajectory</b>: "Is improvement being recognized?" (alpha engine, estimate revisions)</item>
///   <item><b>Timing</b>: "Is there an unpriced catalyst RIGHT NOW?" (fresh edges, days window)</item>
///   <item><b>Environment</b>: "Is the market structure supportive?" (technical setup, veto power)</item>
/// </list>
/// </para>
/// <para>
/// <c>ConvictionScore = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor</c>
/// where multipliers are non-linear: Environment can cut returns in half or add 20%; Timing adds 0-20% urgency;
/// Foundation only penalizes weak businesses (floor 0.7-1.0).
/// </para>
/// <para>
/// Design spec: <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c>
/// </para>
/// </summary>
public record FourPillarResult
{
    // ── Four Main Pillars ─────────────────────────────────────────────────────────

    /// <summary>
    /// Foundation (0–100): Business quality floor. Weighted: Profitability 25%, FinancialHealth 25%,
    /// CompetitivePosition 25%, QuarterlyMomentum 25%.
    /// <para>
    /// <b>80+</b>: Fortress business (MSFT, AAPL)<br />
    /// <b>60-79</b>: Quality compounder (holds through volatility)<br />
    /// <b>40-59</b>: Average business (requires better Trajectory/Timing to own)<br />
    /// <b>20-39</b>: Cyclical or turnaround (only if Trajectory is stellar)<br />
    /// <b>&lt;20</b>: Distressed (avoid unless special situation)
    /// </para>
    /// </summary>
    public double? FoundationScore { get; init; }

    /// <summary>
    /// Trajectory (0–100): Recognition of improvement — the alpha engine. Weighted: EstimateRevisions 30%,
    /// EarningsProof 25%, InstitutionalRecognition 25%, SmartMoneyPositioning 20%.
    /// <para>
    /// <b>80+</b>: Strong recognition (estimates rising, funds accumulating)<br />
    /// <b>60-79</b>: Building momentum (positive but not explosive)<br />
    /// <b>40-59</b>: Neutral (market is aware but uncommitted)<br />
    /// <b>20-39</b>: Losing recognition (estimates flat/down, funds selling)<br />
    /// <b>&lt;20</b>: Negative surprise cycle (avoid)
    /// </para>
    /// </summary>
    public double? TrajectoryScore { get; init; }

    /// <summary>
    /// Timing (0–100): Fresh, unpriced catalysts with short expiration windows (days). Weighted: FreshCatalysts 40%,
    /// SentimentShift 30%, PriceLagDetection 30%.
    /// <para>
    /// <b>80+</b>: Strong edge (fresh catalyst, price hasn't reacted)<br />
    /// <b>60-79</b>: Moderate edge (some signals, act soon)<br />
    /// <b>40-59</b>: No clear edge (neutral timing)<br />
    /// <b>20-39</b>: Edge fading (signals are stale or price already moved)<br />
    /// <b>&lt;20</b>: Negative signals (insiders selling, PTs cut recently)
    /// </para>
    /// </summary>
    public double? TimingScore { get; init; }

    /// <summary>
    /// Environment (0–100): Market structure risk/support (technical setup, veto power). Weighted: TrendHealth 40%,
    /// VolumeDynamics 35%, RiskLevel 25%.
    /// <para>
    /// <b>80+</b>: Tailwind (strong trend, healthy volume, low risk)<br />
    /// <b>60-79</b>: Supportive (uptrend intact, no major red flags)<br />
    /// <b>40-59</b>: Neutral (choppy or sideways)<br />
    /// <b>20-39</b>: Headwind (weak trend, distribution visible)<br />
    /// <b>&lt;20</b>: Hostile (overextended, distribution, broken trend)
    /// </para>
    /// <para>
    /// <b>Key</b>: Environment is the only pillar that can DROP sharply in days (distribution spike, RSI spikes to 80).
    /// This is the DAVE at 485 detector.
    /// </para>
    /// </summary>
    public double? EnvironmentScore { get; init; }

    /// <summary>
    /// ConvictionScore (0–120+): Multiplicative blend of the four pillars using the formula:
    /// <c>Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor</c>.
    /// <para>
    /// <b>EnvironmentMultiplier</b> = 0.5 + (Environment / 100) × 0.7 → ranges [0.5, 1.2]<br />
    /// <b>TimingBoost</b> = 0.9 + (Timing / 100) × 0.3 → ranges [0.9, 1.2]<br />
    /// <b>FoundationFloor</b> = 0.7 + (Foundation / 100) × 0.3 → [0.7, 1.0] linear ramp
    /// </para>
    /// <para>
    /// <b>Interpretation</b>: Returns come from Trajectory (recognition); Environment can amplify or cut in half;
    /// Timing adds urgency; Foundation only penalizes weak businesses (risk control, not alpha).
    /// </para>
    /// </summary>
    public double? ConvictionScore { get; init; }

    // ── Pillar Dimension Trees (dynamic sub-pillar → leaf hierarchy) ──────────

    /// <summary>
    /// Foundation dimension tree: pillar → sub-pillars (Profitability, FinancialHealth, CompetitivePosition, QuarterlyMomentum) → leaves.
    /// Null when insufficient data for any Foundation sub-pillar.
    /// </summary>
    public ScoreDimension? FoundationDimension { get; init; }

    /// <summary>
    /// Trajectory dimension tree: pillar → sub-pillars (EstimateRevisions, EarningsProof, InstitutionalRecognition, SmartMoneyPositioning) → leaves.
    /// </summary>
    public ScoreDimension? TrajectoryDimension { get; init; }

    /// <summary>
    /// Timing dimension tree: pillar → sub-pillars (FreshCatalysts, SentimentShift, PriceLagDetection, TechnicalConfirmation, EarningsProximity) → leaves.
    /// </summary>
    public ScoreDimension? TimingDimension { get; init; }

    /// <summary>
    /// Environment dimension tree: pillar → sub-pillars (TrendHealth, VolumeDynamics, RiskLevel) → leaves.
    /// </summary>
    public ScoreDimension? EnvironmentDimension { get; init; }

    // ── Foundation Sub-Pillars (4 × 25%) ──────────────────────────────────────────

    /// <summary>
    /// Profitability (0–100, 25% of Foundation): Gross margin, net margin, ROE, operating margin.
    /// </summary>
    public double? ProfitabilityScore { get; init; }

    /// <summary>
    /// Financial Health (0–100, 25% of Foundation): Piotroski F-Score, debt trend, current ratio, interest coverage,
    /// earnings quality (OCF/NI).
    /// </summary>
    public double? FinancialHealthScore { get; init; }

    /// <summary>
    /// Competitive Position (0–100, 25% of Foundation): Gross margin trend (5Y), R&amp;D intensity, SGA leverage trend,
    /// dilution rate, SBC-adjusted FCF margin.
    /// </summary>
    public double? CompetitivePositionScore { get; init; }

    /// <summary>
    /// Quarterly Momentum (0–100, 25% of Foundation): Net margin slope (8Q), FCF trend (8Q), ROE trend (6Q),
    /// revenue growth acceleration (6Q), EPS curve trajectory (8Q OLS slope), EPS curve smoothness (R²).
    /// </summary>
    public double? QuarterlyMomentumScore { get; init; }

    // ── Trajectory Sub-Pillars ────────────────────────────────────────────────────

    /// <summary>
    /// Estimate Revisions (0–100, 30% of Trajectory): Zacks rank direction, EPS estimate revision (30d), PT revision
    /// velocity (90d OLS), analyst upside gap (consensus PT vs. price), revision breadth (30d distinct upward revisors
    /// vs total active analysts — broad revision = consensus shift, not a single outlier).
    /// </summary>
    public double? EstimateRevisionsScore { get; init; }

    /// <summary>
    /// Earnings Proof (0–100, 25% of Trajectory): EPS beat streak, revenue beat streak,
    /// dual beat pattern (both EPS + revenue beating = structural demand signal), latest surprise magnitude,
    /// OLS surprise acceleration across last 4 quarters, EPS curve × beat convergence (EDGAR rising curve
    /// + TipRanks consistent beats = chronic underestimation), filed YoY EPS growth.
    /// </summary>
    public double? EarningsProofScore { get; init; }

    /// <summary>
    /// Institutional Recognition (0–100, 25% of Trajectory): Hedge fund accumulation (13F quarterly), institutional
    /// ownership change (QoQ), investor flow (TipRanks 7d + 30d weighted), SmartScore level + recent change.
    /// </summary>
    public double? InstitutionalRecognitionScore { get; init; }

    /// <summary>
    /// Smart Money Positioning (0–100, 20% of Trajectory): Best analyst ratio (top-rated analysts only), insider
    /// cluster signal (3+ distinct buyers, 90d), options flow sentiment (P/C ratio trend), short interest trend
    /// (covering = bullish).
    /// </summary>
    public double? SmartMoneyPositioningScore { get; init; }

    // ── Timing Sub-Pillars ────────────────────────────────────────────────────────

    /// <summary>
    /// Fresh Catalysts (0–100, 40% of Timing): PT revision burst (14d spike), recent insider buy (days since + size),
    /// consensus drift acceleration (30d buy-ratio slope), post-earnings surprise (&lt;14d, PEAD window).
    /// </summary>
    public double? FreshCatalystsScore { get; init; }

    /// <summary>
    /// Sentiment Shift (0–100, 30% of Timing): News sentiment (positive, recency-weighted), blogger sentiment rising,
    /// SmartScore just jumped (level change last 7d), analyst rating upgrade (&lt;30d).
    /// </summary>
    public double? SentimentShiftScore { get; init; }

    /// <summary>
    /// Price Lag Detection (0–100, 22% of Timing): Price vs. PT gap widening (PT rose, price didn't), analyst upside
    /// expanding (rate of change, not level), institutional buying visible but price flat, post-earnings drift
    /// opportunity (beat + price hasn't moved).
    /// </summary>
    public double? PriceLagDetectionScore { get; init; }

    /// <summary>
    /// Technical Confirmation (0–100, 16% of Timing): TipRanks technical indicator consensus (Buy/Neutral/Sell ratio),
    /// MACD momentum (line vs signal distance = directional confirmation), Bollinger position (price within bands
    /// as pullback/breakout context).
    /// </summary>
    public double? TechnicalConfirmationScore { get; init; }

    // ── Environment Sub-Pillars ───────────────────────────────────────────────────

    /// <summary>
    /// Trend Health (0–100, 40% of Environment): RS Rating (cross-sectional momentum percentile), SMA alignment
    /// (price vs. 20/50/200), multi-frame return (1M×50% + 3M×35% + 6M×15%), 52W high proximity (breakout zone
    /// vs. exhaustion, context-aware).
    /// </summary>
    public double? TrendHealthScore { get; init; }

    /// <summary>
    /// Volume Dynamics (0–100, 35% of Environment): Relative volume on up days (buying pressure), distribution day
    /// count (inverse — fewer is better), short volume trend (SVR5 vs SVR20 — shorts covering = supportive),
    /// accumulation/distribution line (volume-weighted price action).
    /// </summary>
    public double? VolumeDynamicsScore { get; init; }

    /// <summary>
    /// Risk Level (0–100, 25% of Environment): RSI zone scoring (40-65 ideal, &gt;75 overbought), overextension
    /// signal count (from ConvictionModifiers, inverse), proximity to 52W high (&lt;3% = potential exhaustion),
    /// volatility regime (ATR relative to 50d — high vol = lower score).
    /// </summary>
    public double? RiskLevelScore { get; init; }
}
