namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Financial and timing metadata produced by the scoring engine.
/// Populated only in detail views; not needed for the columnar list table.
/// </summary>
public record StockAnalysisMeta
{
    /// <summary>
    /// Bell-curve weighted consensus price target blended across TipRanks, FMP, and Yahoo,
    /// then shifted toward the current price proportional to analyst coverage —
    /// fewer analysts means a more conservative (closer-to-current) target.
    /// </summary>
    public decimal? ExpectedPrice { get; init; }

    /// <summary>
    /// Upside potential of <see cref="ExpectedPrice"/> relative to the current price,
    /// expressed as a fraction (e.g. 0.15 = 15 % upside).  Null when either price is unavailable.
    /// </summary>
    public double? ExpectedUpsidePercentage { get; init; }

    /// <summary>
    /// Relative Strength percentile rank across the active stock universe (1 = weakest, 100 = strongest).
    /// Null when insufficient price history is available.
    /// </summary>
    public double? RsRating { get; init; }

    /// <summary>
    /// Calendar days until the next scheduled earnings announcement.
    /// Null when no upcoming date is known.
    /// When &lt;= EarningsRiskWindowDays an earnings risk penalty was applied to the Overall score.
    /// </summary>
    public int? DaysUntilEarnings { get; init; }


    /// <summary>
    /// Days to cover (shares short ÷ average daily volume).
    /// Sourced from TipRanks statistics when available; falls back to FINRA consolidated short-interest.
    /// Null when neither source has data.
    /// </summary>
    public double? ShortRatioDays { get; init; }

    /// <summary>
    /// Bi-weekly change in short position (%) from FINRA consolidated short interest.
    /// Negative = shorts covering = bullish; positive = shorts building = bearish.
    /// Null when FINRA data has not been synced.
    /// </summary>
    public decimal? ShortChangePercent { get; init; }

    // ── Short interest classification — pre-computed so clients need no threshold knowledge ──

    /// <summary>Short interest as a fraction of float (0.20 = 20 %). Null when unavailable.</summary>
    public double? ShortInterestPercent { get; init; }

    /// <summary>
    /// CSS class for the short-interest chip: "danger" (≥30 %), "warn" (≥20 %), "caution" (≥10 %), "ok".
    /// Empty string when <see cref="ShortInterestPercent"/> is null.
    /// Thresholds mirror the scoring-engine penalty steps so the label and the score always agree.
    /// </summary>
    public string ShortInterestCssClass { get; init; } = string.Empty;

    /// <summary>
    /// Tooltip explaining the short interest level and its impact on the conviction score.
    /// Empty string when <see cref="ShortInterestPercent"/> is null.
    /// </summary>
    public string ShortInterestTooltip { get; init; } = string.Empty;
    /// Number of consecutive fiscal quarters in which the company beat the EPS consensus estimate.
    /// Null when no earnings history has been synced yet.
    /// </summary>
    public int? EpsBeatStreak { get; init; }

    /// <summary>
    /// Number of consecutive fiscal quarters in which the company beat the revenue consensus estimate.
    /// Null when no revenue surprise data has been synced yet.
    /// </summary>
    public int? RevenueBeatStreak { get; init; }

    // ── Investment-profile composites ─────────────────────────────────────────────

    /// <summary>Foundation Score (0–100): Quality×0.40 + CompoundingQuality×0.25 + Growth×0.35. Ring engine only.</summary>
    public double? FoundationScore { get; init; }

    /// <summary>Opportunity Score (0–100): Momentum/SmartMoney/Conviction/EstimateEngine/ValueCatalyst/ForwardMomentum blend. Ring engine only.</summary>
    public double? OpportunityScore { get; init; }

    // ── Score velocity ─────────────────────────────────────────────────────────────

    /// <summary>
    /// OverallScore change since the most recent persisted snapshot (positive = improving).
    /// Null when no snapshot exists to compare against.
    /// </summary>
    public double? ScoreVelocity { get; init; }

    /// <summary>
    /// True when <see cref="ScoreVelocity"/> exceeds the configured
    /// <c>AcceleratingVelocityThreshold</c> — the 🔥 rising-star signal.
    /// </summary>
    public bool IsAccelerating { get; init; }

    /// <summary>FoundationScore change since the last snapshot. Null when no snapshot exists.</summary>
    public double? FoundationVelocity { get; init; }

    /// <summary>OpportunityScore change since the last snapshot. Null when no snapshot exists.</summary>
    public double? OpportunityVelocity { get; init; }

    /// <summary>
    /// Factor Ring blended conviction score: Foundation × 0.40 + Opportunity × 0.60.
    /// Null when ring engine is inactive or insufficient data.
    /// </summary>
    public double? ConvictionScore { get; init; }

    /// <summary>
    /// ConvictionScore after episodic modifier adjustments. The sort key for the command centre.
    /// </summary>
    public double? AdjustedConvictionScore { get; init; }

    /// <summary>
    /// Episodic bonus/penalty signals applied to ConvictionScore for command centre display only.
    /// Foundation/Opportunity are unaffected. Empty when ring engine is inactive.
    /// </summary>
    public IReadOnlyList<ConvictionModifier> ConvictionModifiers { get; init; } = [];

    /// <summary>
    /// Same velocity-aware conviction formula used by the "best pick" feature
    /// (quality + RP/SM per-pillar velocity + RS confirmation), computed here for any single stock
    /// so the detail screen can show the identical signal, not just the plain gated score.
    /// -1 when RS &lt; 50 (price not confirming the score) — treat as "gated out."
    /// Null when insufficient data to compute (e.g. no RS rating available).
    /// </summary>
    public double? VelocityConvictionScore { get; init; }
}

