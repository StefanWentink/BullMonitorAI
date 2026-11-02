using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services;
using BullMonitor.Data.Analysis.Services.V2;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Runs the current scoring engine against historical <see cref="StockAnalysisData"/> snapshots.
/// Produces scored and ranked universes for backtesting.
/// </summary>
internal static class BacktestScoringService
{
    /// <summary>
    /// Scores all stocks in the universe using the v2 scoring engine and returns ranked results.
    /// RS ratings must be pre-computed and injected into each <see cref="StockAnalysisData.RsRating"/>.
    /// </summary>
    internal static List<ScoredStock> ScoreUniverse(
        IReadOnlyList<StockAnalysisData> universe,
        DateOnly referenceDate)
    {
        var results = new List<ScoredStock>(universe.Count);

        foreach (var data in universe)
        {
            var result = ScoringEngineV2.Score(data);
            var fourPillar = FourPillarResult.FromScoringResult(result);
            var riskInput = RiskGateInput.From(data, referenceDate);
            var risk = RiskGateEvaluator.Evaluate(riskInput);

            results.Add(new ScoredStock(
                StockId: data.Stock.Id,
                Symbol: data.Stock.Symbol,
                Name: data.Stock.Name,
                ConvictionScore: result.FinalScore,
                FoundationScore: result.FoundationScore,
                CurrentSignalScore: result.CurrentSignalScore,
                SignalMomentumScore: result.SignalMomentumScore,
                RelativePositioningScore: result.RelativePositioningScore,
                FourPillar: fourPillar,
                RsRating: data.RsRating)
            {
                RiskLevel = risk.Level,
                RiskFlagKeys = risk.Flags.Select(flag => flag.Key).ToList(),
                RiskInput = riskInput,
            });
        }

        return results;
    }
}

/// <summary>
/// A single stock with all its computed scores for one reference date.
/// </summary>
internal sealed record ScoredStock(
    int StockId,
    string Symbol,
    string Name,
    double? ConvictionScore,
    double? FoundationScore,
    double? CurrentSignalScore,
    double? SignalMomentumScore,
    double? RelativePositioningScore,
    FourPillarResult? FourPillar,
    double? RsRating = null)
{
    // ── Velocity fields — injected after scoring via BacktestEngine ───────────

    /// <summary>Risk-gate level (1 low .. 5 very high) as-of the reference date.</summary>
    public int RiskLevel { get; init; } = 1;

    /// <summary>Keys of the risk checks that fired (Earnings, Swings, Market, Size, Liquidity, Trend).</summary>
    public IReadOnlyList<string> RiskFlagKeys { get; init; } = [];

    /// <summary>Raw risk facts as-of the reference date, kept so thresholds can be re-evaluated.</summary>
    public RiskGateInput? RiskInput { get; init; }

    /// <summary>OLS slope of RelativePositioning score over the 30-day window (points/day).</summary>
    public double? RelativePositioningVelocity { get; init; }

    /// <summary>OLS slope of SignalMomentum score over the 30-day window (points/day).</summary>
    public double? SignalMomentumVelocity { get; init; }

    /// <summary>OLS slope of CurrentSignal score over the 30-day window (points/day).</summary>
    public double? CurrentSignalVelocity { get; init; }

    /// <summary>OLS slope of Foundation score over the 30-day window (points/day).</summary>
    public double? FoundationVelocity { get; init; }

    /// <summary>FinalScore delta (latest minus oldest in the 30-day window).</summary>
    public double? ScoreDelta30d { get; init; }

    /// <summary>
    /// Velocity-adjusted conviction score — promotes stocks rising through the ranks over
    /// stocks entrenched at the top.
    /// <para>
    /// Formula (rebalanced Aug 2026 — evidence: Apr winners WDC/STX/MCHP scored 34-37 but returned
    /// +53-73%; the original 0.65 base weight kept high static scorers above fast movers):
    ///   0.45 × FinalScore (quality floor — reduced so velocity can actually re-rank)
    /// + 0.30 × RPVelocityBonus (RP is the leading pillar; rising RP predicts breakout rotation)
    /// + 0.15 × SMVelocityBonus (SM spikes 1–2 weeks before breakouts)
    /// + 0.10 × ScoreDelta30dBonus (absolute 30-day rise — sanity check)
    /// </para>
    /// <para>Slope unit: pts/day. 0.5 pts/day ≈ 3.5 pts/week = meaningful acceleration → +5 bonus.</para>
    /// </summary>
    public double? VelocityAdjustedScore
    {
        get
        {
            if (ConvictionScore is null) return null;

            // Clamp slope to ±2.0 pts/day, scale to 0–20 bonus range
            // 0.5 pts/day → +5; 1.0 pts/day → +10; 2.0 pts/day → +20 (max)
            static double VelBonus(double? slope) =>
                slope.HasValue ? Math.Clamp(slope.Value * 10.0, -20.0, 20.0) : 0.0;

            // Clamp ScoreDelta30d to ±15 pts, scale to ±5 bonus
            static double DeltaBonus(double? delta) =>
                delta.HasValue ? Math.Clamp(delta.Value / 3.0, -5.0, 5.0) : 0.0;

            var baseScore  = ConvictionScore.Value;
            var rpBonus    = VelBonus(RelativePositioningVelocity);
            var smBonus    = VelBonus(SignalMomentumVelocity);
            var deltaBonus = DeltaBonus(ScoreDelta30d);

            return baseScore * 0.45 + rpBonus * 0.30 + smBonus * 0.15 + deltaBonus * 0.10;
        }
    }

    /// <summary>
    /// Number of pillars with a positive velocity slope (0–4).
    /// A high convergence count (≥ 3) means broad-based acceleration across the scoring model —
    /// the strongest leading indicator that a stock is genuinely breaking out rather than just
    /// having one noisy pillar spike.
    /// </summary>
    public int PillarConvergenceCount =>
        (RelativePositioningVelocity > 0 ? 1 : 0) +
        (SignalMomentumVelocity > 0 ? 1 : 0) +
        (CurrentSignalVelocity > 0 ? 1 : 0) +
        (FoundationVelocity > 0 ? 1 : 0);

    /// <summary>
    /// Quality-gated velocity score — the primary "best 5 from top 10" filter.
    /// <para>
    /// Three hard gates before velocity bonus is applied:
    /// 1. Foundation ≥ 40  — eliminates speculative names; CRWD/ONDS/BB/ACLS all failed this in Jun 2026.
    /// 2. PillarConvergenceCount ≥ 2 — requires broad-based acceleration (≥ 2 pillars rising simultaneously);
    ///    single-pillar spikes are noisy and often reverse within 2 weeks.
    /// 3. RsRating ≥ 50 — price must be confirming the score rise; a score rising while price lags
    ///    means the market hasn't agreed yet (CRWD had high velocity but weak RS before its -75% crash).
    /// </para>
    /// <para>
    /// Returns null when any gate fails → sorts below all valid picks in the ranking.
    /// Returns <see cref="VelocityAdjustedScore"/> when all gates pass.
    /// </para>
    /// </summary>
    public double? QualityGatedVelocityScore
    {
        get
        {
            if (FoundationScore is null || FoundationScore < 40) return null;
            if (PillarConvergenceCount < 2) return null;
            if (RsRating is null || RsRating < 50) return null;

            return VelocityAdjustedScore;
        }
    }

    /// <summary>
    /// Pure trajectory score — ranks by 30-day score rise with quality and price-confirmation gates.
    /// <para>
    /// Gates (all three required):
    /// 1. Foundation ≥ 40 — quality floor.
    /// 2. ScoreDelta30d > 0 — score must be rising (not just having risen then reversed).
    /// 3. RsRating ≥ 50 — price momentum must confirm the score trajectory.
    /// </para>
    /// <para>
    /// Evidence: PureVelocityScore (Aug 2026 run) had +4.33% avg excess 30d but terrible median (+0.58%)
    /// and worst picks of -37% (APLD), -35% (AMKR), -34% (TTMI) — all names that had high ScoreDelta
    /// from earlier weeks but had since peaked. RS gate kills post-peak reversals.
    /// </para>
    /// </summary>
    public double? PureVelocityScore
    {
        get
        {
            if (FoundationScore < 40) return null;
            if (ScoreDelta30d is null || ScoreDelta30d <= 0) return null;
            if (RsRating is null || RsRating < 50) return null;

            return ScoreDelta30d;
        }
    }

    /// <summary>
    /// Two-stage composite: quality pool by ConvictionScore, re-ranked within pool by velocity.
    /// <para>
    /// This mirrors the real-world workflow: screen for quality top stocks, then pick the ones
    /// with the most momentum behind them. The score is designed so the top 30 by ConvictionScore
    /// will all have a higher TwoStageVelocityScore than any stock outside the pool — achieved by
    /// adding a large pool bonus (1000) that only fires when ConvictionScore ≥ the pool threshold.
    /// Within the pool, stocks are ordered by VelocityAdjustedScore.
    /// </para>
    /// <para>
    /// Pool threshold is set dynamically at test time via <see cref="SetTwoStagePoolThreshold"/>.
    /// Default is 0 (all stocks qualify), making it identical to VelocityAdjustedScore.
    /// </para>
    /// </summary>
    public double? TwoStageVelocityScore
    {
        get
        {
            if (ConvictionScore is null) return null;
            var vel = VelocityAdjustedScore ?? ConvictionScore * 0.45;
            // Pool bonus: stocks in the quality pool rank above all non-pool stocks
            var poolBonus = ConvictionScore >= TwoStagePoolThreshold ? 1000.0 : 0.0;
            return poolBonus + vel;
        }
    }

    /// <summary>Pool threshold for <see cref="TwoStageVelocityScore"/>. Set before each backtest run.</summary>
    public static double TwoStagePoolThreshold { get; set; } = 0;

    /// <summary>
    /// Two-stage composite: quality pool by ConvictionScore, re-ranked within pool by
    /// RelativePositioning (the leading pillar — highest excess return and top-10% rate of any
    /// single pillar tested). Mirrors <see cref="TwoStageVelocityScore"/> but swaps the
    /// re-ranking criterion from velocity to peer-relative strength.
    /// <para>
    /// Uses the same <see cref="TwoStagePoolThreshold"/> (set from ConvictionScore each week),
    /// so both two-stage scenarios share the pool-qualification mechanism.
    /// </para>
    /// </summary>
    public double? TwoStageRelativePositioningScore
    {
        get
        {
            if (ConvictionScore is null || RelativePositioningScore is null) return null;
            var poolBonus = ConvictionScore >= TwoStagePoolThreshold ? 1000.0 : 0.0;
            return poolBonus + RelativePositioningScore.Value;
        }
    }

    // ── Dual-percentile intersection (ConvictionScore ∩ RelativePositioning) ──────

    /// <summary>Percentile rank (0–1, higher = better) of ConvictionScore within the week's universe.
    /// Assigned per-week by the scenario's scoredHook before <see cref="DualPercentileScore"/> is read.</summary>
    public double? ConvictionScorePercentile { get; init; }

    /// <summary>Percentile rank (0–1, higher = better) of RelativePositioning within the week's universe.</summary>
    public double? RelativePositioningPercentile { get; init; }

    /// <summary>Percentile rank (0–1, higher = better) of SignalMomentum within the week's universe.
    /// Only populated by scenarios that test the 3-axis intersection.</summary>
    public double? SignalMomentumPercentile { get; init; }

    /// <summary>Minimum percentile required on BOTH axes to qualify. Set before each backtest run.</summary>
    public static double DualPercentileThreshold { get; set; } = 0.70;

    /// <summary>
    /// True 2D intersection: a stock only qualifies if it is simultaneously in the top
    /// <c>1 - DualPercentileThreshold</c> slice of BOTH ConvictionScore and RelativePositioning —
    /// unlike <see cref="TwoStageRelativePositioningScore"/>, which sequentially gates then
    /// re-ranks (a weak-RP stock can still make the cut if the ConvictionScore pool is thin).
    /// Here, both axes must independently clear the bar. Ranked by the sum of both percentiles
    /// so "best of both worlds" stocks sort above those merely clearing the threshold.
    /// Returns null (disqualified) when either axis is missing or below threshold.
    /// </summary>
    public double? DualPercentileScore
    {
        get
        {
            if (ConvictionScorePercentile is null || RelativePositioningPercentile is null) return null;
            if (ConvictionScorePercentile < DualPercentileThreshold) return null;
            if (RelativePositioningPercentile < DualPercentileThreshold) return null;
            return ConvictionScorePercentile + RelativePositioningPercentile;
        }
    }

    /// <summary>
    /// True 3D intersection: extends <see cref="DualPercentileScore"/> with a third axis,
    /// SignalMomentum (the heaviest-weighted pillar at 38%). A stock must independently clear
    /// <see cref="DualPercentileThreshold"/> on all three axes — ConvictionScore,
    /// RelativePositioning, AND SignalMomentum — to qualify. Ranked by summed percentile.
    /// </summary>
    public double? TriplePercentileScore
    {
        get
        {
            if (ConvictionScorePercentile is null
                || RelativePositioningPercentile is null
                || SignalMomentumPercentile is null) return null;
            if (ConvictionScorePercentile < DualPercentileThreshold) return null;
            if (RelativePositioningPercentile < DualPercentileThreshold) return null;
            if (SignalMomentumPercentile < DualPercentileThreshold) return null;
            return ConvictionScorePercentile + RelativePositioningPercentile + SignalMomentumPercentile;
        }
    }
}
