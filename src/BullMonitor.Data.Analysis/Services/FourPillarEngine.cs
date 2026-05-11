using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using static BullMonitor.Common.Utilities.CalculationUtilities;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Four-pillar scoring engine — produces <see cref="FourPillarResult"/> from raw data and ring engine leaves.
/// <para>
/// Consumes existing <see cref="FactorRingEngine"/> leaf scores + raw <see cref="StockAnalysisData"/>
/// to compute four independent pillars:
/// <list type="number">
///   <item><b>Foundation</b>: Business quality (profitability, health, position, quarterly trends)</item>
///   <item><b>Trajectory</b>: Recognition of improvement (estimates, earnings proof, institutional, smart money)</item>
///   <item><b>Timing</b>: Fresh unpriced catalysts (PT bursts, insider buys, sentiment shift, price lag)</item>
///   <item><b>Environment</b>: Market structure (trend health, volume dynamics, risk level)</item>
/// </list>
/// </para>
/// <para>
/// <c>ConvictionScore = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor</c>
/// </para>
/// <para>
/// Design spec: <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c>
/// </para>
/// </summary>
internal static class FourPillarEngine
{
    /// <summary>
    /// Wraps a <see cref="ScoreDimension"/> leaf array into a parent node.
    /// Returns null when <see cref="StockScoringEngine.WeightedDimensionScore"/> produces null (all leaves null).
    /// </summary>
    private static ScoreDimension? ToDimension(string name, string label, int order, ScoreDimension[] leaves, double weight = 0)
    {
        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue ? new ScoreDimension(name, label, "", order, score, weight, leaves) : null;
    }

    /// <summary>
    /// Computes all four pillars and the multiplicative ConvictionScore from ring dimensions and raw data.
    /// </summary>
    internal static FourPillarResult Compute(
        StockAnalysisData data,
        ScoreDimension? quality,
        ScoreDimension? compoundingQuality,
        ScoreDimension? growth,
        ScoreDimension? valueCatalyst,
        ScoreDimension? momentum,
        ScoreDimension? smartMoney,
        ScoreDimension? conviction,
        ScoreDimension? estimateEngine,
        StockAnalysisOptions options)
    {
        var foundation = ComputeFoundation(data, quality, compoundingQuality, valueCatalyst);
        var trajectory = ComputeTrajectory(data, growth, estimateEngine, conviction, smartMoney);
        var timing = ComputeTiming(data, estimateEngine, options);
        var environment = ComputeEnvironment(data, momentum);

        var convictionScore = ComputeConviction(
            foundation?.Score,
            trajectory?.Score,
            timing?.Score,
            environment?.Score);

        return new FourPillarResult
        {
            FoundationScore = foundation?.Score,
            TrajectoryScore = trajectory?.Score,
            TimingScore = timing?.Score,
            EnvironmentScore = environment?.Score,
            ConvictionScore = convictionScore,
            FoundationDimension = foundation,
            TrajectoryDimension = trajectory,
            TimingDimension = timing,
            EnvironmentDimension = environment,
            // Legacy flat sub-pillar properties — derived from tree for backward compatibility
            ProfitabilityScore = foundation?.SubScores.FirstOrDefault(s => s.Name == "ProfitabilityScore")?.Score,
            FinancialHealthScore = foundation?.SubScores.FirstOrDefault(s => s.Name == "FinancialHealthScore")?.Score,
            CompetitivePositionScore = foundation?.SubScores.FirstOrDefault(s => s.Name == "CompetitivePositionScore")?.Score,
            QuarterlyMomentumScore = foundation?.SubScores.FirstOrDefault(s => s.Name == "QuarterlyMomentumScore")?.Score,
            EstimateRevisionsScore = trajectory?.SubScores.FirstOrDefault(s => s.Name == "EstimateRevisionsScore")?.Score,
            EarningsProofScore = trajectory?.SubScores.FirstOrDefault(s => s.Name == "EarningsProofScore")?.Score,
            InstitutionalRecognitionScore = trajectory?.SubScores.FirstOrDefault(s => s.Name == "InstitutionalRecognitionScore")?.Score,
            SmartMoneyPositioningScore = trajectory?.SubScores.FirstOrDefault(s => s.Name == "SmartMoneyPositioningScore")?.Score,
            FreshCatalystsScore = timing?.SubScores.FirstOrDefault(s => s.Name == "FreshCatalystsScore")?.Score,
            SentimentShiftScore = timing?.SubScores.FirstOrDefault(s => s.Name == "SentimentShiftScore")?.Score,
            PriceLagDetectionScore = timing?.SubScores.FirstOrDefault(s => s.Name == "PriceLagDetectionScore")?.Score,
            TechnicalConfirmationScore = timing?.SubScores.FirstOrDefault(s => s.Name == "TechnicalConfirmationScore")?.Score,
            TrendHealthScore = environment?.SubScores.FirstOrDefault(s => s.Name == "TrendHealthScore")?.Score,
            VolumeDynamicsScore = environment?.SubScores.FirstOrDefault(s => s.Name == "VolumeDynamicsScore")?.Score,
            RiskLevelScore = environment?.SubScores.FirstOrDefault(s => s.Name == "RiskLevelScore")?.Score,
        };
    }

    // ── Foundation — "Is this a business worth owning?" ──────────────────────────
    // Weighted: Profitability 25%, FinancialHealth 25%, CompetitivePosition 25%, QuarterlyMomentum 25%

    private static ScoreDimension? ComputeFoundation(
            StockAnalysisData data,
            ScoreDimension? quality,
            ScoreDimension? compoundingQuality,
            ScoreDimension? valueCatalyst)
    {
        var prof = ComputeProfitability(data, quality);
        var health = ComputeFinancialHealth(quality, compoundingQuality, valueCatalyst);
        var position = ComputeCompetitivePosition(quality, compoundingQuality);
        var qtrMomentum = ComputeQuarterlyMomentum(data, quality, compoundingQuality);

        var subPillars = new[] { prof, health, position, qtrMomentum }
            .OfType<ScoreDimension>()
            .Select(sp => sp with { Weight = 0.25 })
            .ToArray();

        if (subPillars.Length == 0) return null;

        var foundationScore = StockScoringEngine.WeightedDimensionScore(subPillars);

        // Quality premium: when ALL sub-pillars are strong (≥70), the stock is a genuine
        // compounder — reward consistency.
        foundationScore = ApplyQualityPremium(foundationScore, prof?.Score, health?.Score, position?.Score, qtrMomentum?.Score);

        return foundationScore.HasValue
            ? new ScoreDimension("Foundation", "Foundation", "", 0, foundationScore, 0, subPillars)
            : null;
    }

    /// <summary>
    /// Quality premium: rewards consistently-strong foundations. A company with all sub-pillars ≥70
    /// is fundamentally different from one with a single spike — it deserves a ceiling lift.
    /// Lifts the base score by up to 15% when all pillars confirm quality simultaneously.
    /// </summary>
    private static double? ApplyQualityPremium(double? baseScore, double? prof, double? health, double? position, double? momentum)
    {
        if (baseScore is null) return null;

        var pillars = new[] { prof, health, position, momentum }.Where(p => p.HasValue).Select(p => p!.Value).ToArray();
        if (pillars.Length < 3) return baseScore; // not enough data to judge consistency

        var minPillar = pillars.Min();
        var allStrong = minPillar >= 70.0;
        var allModerate = minPillar >= 55.0;

        if (allStrong)
        {
            // Premium scales with how far above 70 the weakest pillar is: min 70 → +5%, min 85 → +12%, min 95 → +15%
            var premiumFactor = 1.0 + 0.05 + (minPillar - 70.0) / 250.0; // 70→1.05, 85→1.11, 95→1.15
            return Math.Min(100.0, baseScore.Value * premiumFactor);
        }

        if (allModerate)
        {
            // Mild consistency bonus: min 55 → +2%, min 65 → +4%
            var premiumFactor = 1.0 + (minPillar - 55.0) / 500.0;
            return Math.Min(100.0, baseScore.Value * premiumFactor);
        }

        return baseScore;
    }

    /// <summary>
    /// Profitability (25% of Foundation): Gross margin, net margin, ROE, operating margin.
    /// </summary>
    private static ScoreDimension? ComputeProfitability(StockAnalysisData data, ScoreDimension? quality)
    {
        var fv = data.LatestFinviz;

        double? L(string name) => quality?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        ScoreDimension[] leaves =
        [
            new("GrossMargin",     "Gross Margin",     "", 0, L("GrossMargin"),     0.25, []),
            new("NetMargin",       "Net Margin",       "", 1, L("NetMargin"),       0.25, []),
            new("ReturnOnEquity",  "ROE",              "", 2, L("ReturnOnEquity"),  0.25, []),
            new("OperatingMargin", "Operating Margin", "", 3, fv?.OperatingMargin is double om ? ScoringCurves.NetMargin(om) * 100.0 : null, 0.25, []),
        ];

        return ToDimension("ProfitabilityScore", "Profitability", 0, leaves);
    }

    /// <summary>
    /// Financial Health (25% of Foundation): Piotroski, debt trend, current ratio, interest coverage, earnings quality.
    /// </summary>
    private static ScoreDimension? ComputeFinancialHealth(
        ScoreDimension? quality,
        ScoreDimension? compoundingQuality,
        ScoreDimension? valueCatalyst)
    {
        double? L(ScoreDimension? parent, string name) => parent?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        ScoreDimension[] leaves =
        [
            new("PiotroskiSignal",   "Piotroski F-Score", "", 0, L(valueCatalyst, "PiotroskiSignal"),    0.25, []),
            new("DebtTrend",         "Debt Trend",        "", 1, L(quality, "DebtTrend"),                0.20, []),
            new("CurrentRatio",      "Current Ratio",     "", 2, L(quality, "CurrentRatio"),             0.20, []),
            new("InterestCoverage",  "Interest Coverage", "", 3, L(quality, "InterestCoverage"),         0.15, []),
            new("EarningsQuality",   "Earnings Quality",  "", 4, L(compoundingQuality, "EarningsQuality"), 0.20, []),
        ];

        return ToDimension("FinancialHealthScore", "Financial Health", 1, leaves);
    }

    /// <summary>
    /// Competitive Position (25% of Foundation): Gross margin trend, R&amp;D intensity, SGA leverage, dilution, SBC-adjusted FCF.
    /// </summary>
    private static ScoreDimension? ComputeCompetitivePosition(
        ScoreDimension? quality,
        ScoreDimension? compoundingQuality)
    {
        double? L(ScoreDimension? parent, string name) => parent?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        ScoreDimension[] leaves =
        [
            new("GrossMarginTrend",      "Gross Margin Trend",     "", 0, L(quality, "GrossMarginTrend"),                0.20, []),
            new("RdIntensity",           "R&D Intensity",          "", 1, L(compoundingQuality, "RdIntensity"),          0.20, []),
            new("SgaLeverage",           "SGA Leverage",           "", 2, L(quality, "SgaLeverage"),                     0.20, []),
            new("DilutionRate",          "Dilution Rate",          "", 3, L(compoundingQuality, "DilutionRate"),         0.20, []),
            new("SbcAdjustedFcfMargin",  "SBC-Adjusted FCF Margin","", 4, L(compoundingQuality, "SbcAdjustedFcfMargin"), 0.20, []),
        ];

        return ToDimension("CompetitivePositionScore", "Competitive Position", 2, leaves);
    }

    /// <summary>
    /// Quarterly Momentum (25% of Foundation): Net margin slope (8Q), FCF trend (8Q), ROE trend (6Q),
    /// revenue acceleration (6Q), EPS curve trajectory, EPS curve smoothness (R²).
    /// <para>
    /// EPS curve signals prefer TipRanks EarningsHistory (up to 16 quarters with actuals + estimates + surprise)
    /// over EDGAR (raw filed EPS only). TipRanks data is reliable since 2022-Q1 and provides a richer signal.
    /// EDGAR is used as fallback when TipRanks has insufficient quarters.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeQuarterlyMomentum(
        StockAnalysisData data,
        ScoreDimension? quality,
        ScoreDimension? compoundingQuality)
    {
        double? L(ScoreDimension? parent, string name) => parent?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        // EPS curve from TipRanks (primary) or EDGAR (fallback)
        var (epsCurveTrajectoryScore, epsCurveSmoothnessScore) = ComputeEpsCurveScores(data);

        ScoreDimension[] leaves =
        [
            new("NetMarginTrend",        "Net Margin Trend (8Q)",   "", 0, L(quality, "NetMarginTrend"),                 0.18, []),
            new("FcfTrend8Q",            "FCF Trend (8Q)",          "", 1, L(compoundingQuality, "FcfTrend8Q"),          0.18, []),
            new("RoeTrend6Q",            "ROE Trend (6Q)",          "", 2, L(compoundingQuality, "RoeTrend"),            0.15, []),
            new("RevenueAcceleration6Q", "Revenue Acceleration (6Q)","",3, L(compoundingQuality, "RevenueAcceleration"), 0.17, []),
            new("EpsCurveTrajectory",    "EPS Curve Trajectory",    "", 4, epsCurveTrajectoryScore,                      0.18, []),
            new("EpsCurveSmoothness",    "EPS Curve Smoothness",    "", 5, epsCurveSmoothnessScore,                      0.14, []),
        ];

        return ToDimension("QuarterlyMomentumScore", "Quarterly Momentum", 3, leaves);
    }

    // ── Trajectory — "Is improvement being recognized?" ──────────────────────────
    // Weighted: EstimateRevisions 30%, EarningsProof 25%, InstitutionalRecognition 25%, SmartMoneyPositioning 20%

    private static ScoreDimension? ComputeTrajectory(
            StockAnalysisData data,
            ScoreDimension? growth,
            ScoreDimension? estimateEngine,
            ScoreDimension? conviction,
            ScoreDimension? smartMoney)
    {
        var estimates = ComputeEstimateRevisions(data, estimateEngine);
        var earningsProof = ComputeEarningsProof(data, growth);
        var institutional = ComputeInstitutionalRecognition(data, conviction, smartMoney);
        var smartMoneyPos = ComputeSmartMoneyPositioning(data, conviction);

        var subPillars = new[] { estimates, earningsProof, institutional, smartMoneyPos }
            .OfType<ScoreDimension>()
            .Select(sp => sp with { Weight = sp.Name switch
            {
                "EstimateRevisionsScore" => 0.30,
                "EarningsProofScore" => 0.25,
                "InstitutionalRecognitionScore" => 0.25,
                "SmartMoneyPositioningScore" => 0.20,
                _ => 0.25,
            }})
            .ToArray();

        if (subPillars.Length == 0) return null;

        var trajectoryScore = StockScoringEngine.WeightedDimensionScore(subPillars);

        // Downward coherence: when estimates AND institutional flow are both declining,
        // the Trajectory score should drop harder — they're confirming each other's negative signal.
        trajectoryScore = ApplyTrajectoryCoherence(trajectoryScore, estimates?.Score, earningsProof?.Score, institutional?.Score);

        return trajectoryScore.HasValue
            ? new ScoreDimension("Trajectory", "Trajectory", "", 1, trajectoryScore, 0, subPillars)
            : null;
    }

    /// <summary>
    /// Trajectory coherence: when estimates AND institutional recognition are both weak (≤30),
    /// the signals confirm each other — nobody believes in this stock. Apply a penalty that
    /// pushes Trajectory below its natural floor. Conversely, when both are strong (≥75),
    /// apply a confirmation bonus since the improvement thesis is broadly validated.
    /// </summary>
    private static double? ApplyTrajectoryCoherence(double? baseScore, double? estimates, double? earningsProof, double? institutional)
    {
        if (baseScore is null) return null;

        var weakCount = 0;
        var strongCount = 0;
        foreach (var s in new[] { estimates, earningsProof, institutional })
        {
            if (s is <= 30) weakCount++;
            if (s is >= 75) strongCount++;
        }

        if (weakCount >= 2)
        {
            // Multiple confirming negative signals — trajectory should drop harder.
            // 2 weak → -15%, 3 weak → -25%
            var penalty = weakCount == 3 ? 0.75 : 0.85;
            return Math.Max(5.0, baseScore.Value * penalty);
        }

        if (strongCount >= 2)
        {
            // Multiple confirming positive signals — trajectory has real conviction behind it.
            // 2 strong → +5%, 3 strong → +10%
            var bonus = strongCount == 3 ? 1.10 : 1.05;
            return Math.Min(100.0, baseScore.Value * bonus);
        }

        return baseScore;
    }

    /// <summary>
    /// Estimate Revisions (30% of Trajectory): Zacks rank direction, EPS estimate revision,
    /// PT velocity, analyst upside, and revision breadth (how many analysts revised, not just magnitude).
    /// <para>
    /// S8 contradiction flag: when PT velocity is strongly positive but 90-day price velocity
    /// is strongly negative (&lt; −15%), the PT leaf is dampened — analysts are raising targets
    /// but the market is selling hard. This is a leaf-level contradiction that shouldn't
    /// inflate estimate confidence.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeEstimateRevisions(StockAnalysisData data, ScoreDimension? estimateEngine)
    {
        double? L(string name) => estimateEngine?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        var revisionBreadth = ComputeRevisionBreadth(data.AnalystRatings);

        var ptVelocityScore = L("PtRevisionVelocity");

        // S8: PT velocity contradiction — analysts raising targets while price collapses.
        var priceVelocity90d = ComputePriceVelocity90D(data.PriceHistory);
        if (ptVelocityScore is > 60 && priceVelocity90d is < -0.15)
        {
            var contradictionFactor = Math.Max(0.40, 0.65 + (priceVelocity90d.Value + 0.15) * 1.25);
            ptVelocityScore *= contradictionFactor;
        }

        // Consensus reinvention: quality-weighted analyst consensus buy ratio
        double? qualityConsensusScore = ComputeQualityWeightedConsensus(data.AnalystRatings);

        // Consensus trajectory: OLS slope of buy-ratio from ConsensusSnapshots
        double? consensusTrajectoryScore = ComputeConsensusTrajectorySlope(data.ConsensusHistory);

        ScoreDimension[] leaves =
        [
            new("ZacksRankLevel",        "Zacks Rank",                 "", 0, L("ZacksRankLevel"),        0.16, []),
            new("EpsEstimateRevision",   "EPS Revision (30d)",         "", 1, L("EpsEstimateRevision"),   0.16, []),
            new("PtRevisionVelocity",    "PT Velocity (90d)",          "", 2, ptVelocityScore,            0.16, []),
            new("AnalystUpside",         "Analyst Upside",             "", 3, L("AnalystUpside"),         0.16, []),
            new("RevisionBreadth",       "Revision Breadth (30d)",     "", 4, revisionBreadth,            0.12, []),
            new("QualityConsensus",      "Quality-Weighted Consensus", "", 5, qualityConsensusScore,      0.12, []),
            new("ConsensusTrajectory",   "Consensus Trajectory",       "", 6, consensusTrajectoryScore,   0.12, []),
        ];

        return ToDimension("EstimateRevisionsScore", "Estimate Revisions", 0, leaves);
    }

    /// <summary>
    /// Earnings Proof (25% of Trajectory): EPS beat streak, revenue beat streak, dual beat pattern,
    /// latest surprise, surprise acceleration (OLS slope across last 4 quarters).
    /// <para>
    /// The dual beat pattern captures guidance durability: a company beating on BOTH EPS and revenue
    /// for 3+ consecutive quarters signals structural demand, not accounting tricks or cost-cutting.
    /// This separates transient momentum from durable re-ratings.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeEarningsProof(StockAnalysisData data, ScoreDimension? growth)
    {
        double? L(string name) => growth?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        // Surprise acceleration — OLS slope of surprise % across last 4–8 quarters
        var surpriseAccel = ComputeEpsSurpriseAccelerationLocal(data.EarningsHistory);
        double? surpriseAccelScore = surpriseAccel.HasValue ? ScoringCurves.GrowthAcceleration(surpriseAccel.Value) * 100.0 : null;

        var dualBeatScore = ComputeDualBeatStreak(data.EarningsHistory);

        // E-22: EPS Curve × Beat Convergence — uses TipRanks EPS curve (primary) or EDGAR (fallback).
        // When curve is rising AND beats are consistent = chronic analyst underestimation.
        var convergenceScore = ComputeEpsCurveBeatConvergence(data);

        // E-22: YoY EPS growth from TipRanks actuals (primary) or EDGAR (fallback)
        double? epsYoYGrowthScore = ComputeEpsYoYGrowthScore(data);

        // E-22: Revenue-EPS divergence — when revenue growth outpaces EPS growth,
        // margin compression is coming; when EPS outpaces revenue, margin expansion is in play.
        double? revenueEpsDivergenceScore = ComputeRevenueEpsDivergence(data.EarningsHistory);

        ScoreDimension[] leaves =
        [
            new("EpsBeatStreak",          "EPS Beat Streak",        "", 0, L("EpsBeatStreak"),           0.12, []),
            new("RevenueBeatStreak",      "Revenue Beat Streak",    "", 1, L("RevenueBeatStreak"),       0.08, []),
            new("DualBeatPattern",        "Dual Beat Pattern",      "", 2, dualBeatScore,                0.16, []),
            new("EpsSurprise",            "Latest EPS Surprise",    "", 3, L("EpsSurprise"),             0.08, []),
            new("SurpriseAcceleration",   "Surprise Acceleration",  "", 4, surpriseAccelScore,           0.12, []),
            new("EpsCurveBeatConvergence","EPS Curve × Beat",       "", 5, convergenceScore,             0.18, []),
            new("EpsYoYGrowth",           "EPS YoY Growth",         "", 6, epsYoYGrowthScore,            0.12, []),
            new("RevenueEpsDivergence",   "Revenue-EPS Divergence", "", 7, revenueEpsDivergenceScore,    0.14, []),
        ];

        return ToDimension("EarningsProofScore", "Earnings Proof", 1, leaves);
    }

    /// <summary>
    /// Local copy of EPS surprise acceleration
    /// Computes OLS slope of EPS surprise % across the last 4 quarters.
    /// </summary>
    private static double? ComputeEpsSurpriseAccelerationLocal(IReadOnlyList<TipRanksEarningsRecord> history)
    {
        var recent = history.Where(e => e.EpsSurprisePercent.HasValue).Take(4).ToList();
        if (recent.Count < 3) return null;

        var surprises = recent.Select(e => e.EpsSurprisePercent!.Value).ToList();
        return OlsSlope(surprises);
    }

    /// <summary>
    /// Dual Beat Streak: counts consecutive quarters where BOTH EPS and revenue surprised positively.
    /// A dual beat signals structural demand and guidance durability — not just cost-cutting or one-off items.
    /// <para>
    /// Score mapping: 0 dual beats = 0, 1 = 30, 2 = 55, 3 = 80, 4+ = 100.
    /// </para>
    /// </summary>
    private static double? ComputeDualBeatStreak(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        if (records.Count == 0) return null;

        var ordered = records
            .OrderByDescending(r => r.FiscalYear)
            .ThenByDescending(r => r.FiscalQuarter);

        var streak = 0;
        foreach (var r in ordered)
        {
            if (!r.EpsSurprisePercent.HasValue || !r.RevenueSurprisePercent.HasValue)
                continue;

            if (r.EpsSurprisePercent > 0 && r.RevenueSurprisePercent > 0)
                streak++;
            else
                break;
        }

        return streak switch
        {
            0 => 0.0,
            1 => 30.0,
            2 => 55.0,
            3 => 80.0,
            _ => 100.0,
        };
    }

    /// <summary>
    /// EPS Curve × Beat Convergence (E-22): when the EPS trajectory is rising AND beats are consistent,
    /// analysts are chronically underestimating a structurally improving business.
    /// <para>
    /// Primary source: TipRanks EarningsHistory (EpsActual over 8–16 quarters since 2022).
    /// Fallback: EDGAR EpsCurveSlope8Q / EpsCurveR2 when TipRanks has &lt;4 quarters.
    /// </para>
    /// </summary>
    private static double? ComputeEpsCurveBeatConvergence(StockAnalysisData data)
    {
        var (trajectoryScore, smoothnessScore) = ComputeEpsCurveRawScores(data);
        if (trajectoryScore is null || smoothnessScore is null) return null;

        var beatConsistency = ComputeBeatConsistency(data.EarningsHistory);
        if (beatConsistency is null) return null;

        // Geometric mean — all three must contribute
        var convergence = Math.Pow(trajectoryScore.Value * smoothnessScore.Value * beatConsistency.Value, 1.0 / 3.0);
        return convergence * 100.0;
    }

    /// <summary>
    /// Computes normalised EPS curve slope and R² from TipRanks EarningsHistory (primary)
    /// or EDGAR (fallback). Returns raw 0–1 scores (not ×100).
    /// </summary>
    private static (double? Trajectory, double? Smoothness) ComputeEpsCurveRawScores(StockAnalysisData data)
    {
        // Try TipRanks first — richer data, longer history
        var (Slope, R2) = ComputeEpsCurveFromTipRanks(data.EarningsHistory);
        if (Slope.HasValue)
        {
            return (ScoringCurves.EpsCurveTrajectory(Slope.Value),
                    ScoringCurves.EpsCurveSmoothness(R2!.Value));
        }
        // Fallback to EDGAR
        var edgar = data.EdgarMetrics;

        if (edgar?.EpsCurveSlope8Q is double slope && edgar.EpsCurveR2 is double r2)
        {
            return (ScoringCurves.EpsCurveTrajectory(slope), ScoringCurves.EpsCurveSmoothness(r2));
        }

        return (null, null);
    }

    /// <summary>
    /// Computes EPS curve slope + R² and ×100 scores for the QuarterlyMomentum sub-pillar.
    /// </summary>
    private static (double? TrajectoryScore, double? SmoothnessScore) ComputeEpsCurveScores(StockAnalysisData data)
    {
        var (trajectory, smoothness) = ComputeEpsCurveRawScores(data);
        return (trajectory.HasValue ? trajectory.Value * 100.0 : null,
                smoothness.HasValue ? smoothness.Value * 100.0 : null);
    }

    /// <summary>
    /// Computes normalised OLS slope and R² of quarterly EPS from TipRanks EarningsHistory.
    /// Uses EpsActual (reported filed numbers), ordered by fiscal period.
    /// ReportedDate is after quarter end — we order by (FiscalYear, FiscalQuarter) not by Date.
    /// Returns normalised slope (fraction per quarter) and R² (smoothness).
    /// </summary>
    private static (double? Slope, double? R2) ComputeEpsCurveFromTipRanks(
        IReadOnlyList<TipRanksEarningsRecord> earnings)
    {
        var epsValues = earnings
            .Where(e => e.EpsActual.HasValue)
            .OrderBy(e => e.FiscalYear)
            .ThenBy(e => e.FiscalQuarter) // chronological: oldest first
            .Select(e => e.EpsActual!.Value)
            .ToList();

        if (epsValues.Count < 4) return (null, null);

        var rawSlope = OlsSlope(epsValues);

        // Normalise by mean |EPS| for scale-invariance
        var meanAbsEps = epsValues.Average(v => Math.Abs(v));
        var normalisedSlope = meanAbsEps > 0.01 ? rawSlope / meanAbsEps : 0.0;

        // R² = 1 − (SS_res / SS_tot)
        var mean = epsValues.Average();
        var ssTot = epsValues.Sum(v => (v - mean) * (v - mean));
        if (ssTot == 0) return (normalisedSlope, 1.0);

        var ssRes = 0.0;
        for (var i = 0; i < epsValues.Count; i++)
        {
            var predicted = mean + rawSlope * (i - (epsValues.Count - 1) / 2.0);
            ssRes += (epsValues[i] - predicted) * (epsValues[i] - predicted);
        }

        var r2 = Math.Max(0.0, 1.0 - ssRes / ssTot);
        return (normalisedSlope, r2);
    }

    /// <summary>
    /// YoY EPS growth score: prefers TipRanks (has estimate + actual), falls back to EDGAR.
    /// Uses TipRanks EpsActual for most-recent quarter vs same quarter one year ago.
    /// </summary>
    private static double? ComputeEpsYoYGrowthScore(StockAnalysisData data)
    {
        // TipRanks: compare same fiscal quarter YoY (e.g., 2025-Q1 vs 2024-Q1)
        var ordered = data.EarningsHistory
            .Where(e => e.EpsActual.HasValue)
            .OrderByDescending(e => e.FiscalYear)
            .ThenByDescending(e => e.FiscalQuarter)
            .ToList();

        if (ordered.Count >= 2)
        {
            var latest = ordered[0];
            var yearAgo = ordered.FirstOrDefault(e =>
                e.FiscalYear == latest.FiscalYear - 1 && e.FiscalQuarter == latest.FiscalQuarter);

            if (yearAgo is not null && yearAgo.EpsActual is not 0)
            {
                var growth = (latest.EpsActual!.Value - yearAgo.EpsActual!.Value) / Math.Abs(yearAgo.EpsActual.Value);
                return ScoringCurves.EpsYoYGrowth(growth) * 100.0;
            }
        }

        // Fallback to EDGAR
        if (data.EdgarMetrics?.EpsYoYGrowthLatest is double yoyGrowth)
            return ScoringCurves.EpsYoYGrowth(yoyGrowth) * 100.0;

        return null;
    }

    /// <summary>
    /// Revenue-EPS divergence: when revenue growth rate exceeds EPS growth rate, margins are
    /// compressing (operating leverage loss). When EPS growth outpaces revenue, margins are expanding
    /// (operating leverage gain — very bullish for profitability trajectory).
    /// <para>
    /// Score centred at 0 (no divergence). Positive = EPS growing faster (good). Negative = revenue
    /// growing faster (margin compression warning).
    /// </para>
    /// </summary>
    private static double? ComputeRevenueEpsDivergence(IReadOnlyList<TipRanksEarningsRecord> earnings)
    {
        var ordered = earnings
            .Where(e => e.EpsActual.HasValue && e.RevenueActual.HasValue)
            .OrderByDescending(e => e.FiscalYear)
            .ThenByDescending(e => e.FiscalQuarter)
            .ToList();

        if (ordered.Count < 5) return null; // need current + 4 quarters back for YoY

        var latest = ordered[0];
        var yearAgo = ordered.FirstOrDefault(e =>
            e.FiscalYear == latest.FiscalYear - 1 && e.FiscalQuarter == latest.FiscalQuarter);

        if (yearAgo is null) return null;
        if (yearAgo.EpsActual is null or 0 || yearAgo.RevenueActual is null or 0) return null;

        var epsGrowth = (latest.EpsActual!.Value - yearAgo.EpsActual!.Value) / Math.Abs(yearAgo.EpsActual.Value);
        var revGrowth = (latest.RevenueActual!.Value - yearAgo.RevenueActual!.Value) / Math.Abs(yearAgo.RevenueActual.Value);

        // Divergence = EPS growth − Revenue growth
        // Positive = margin expansion (EPS growing faster). Negative = margin compression.
        var divergence = epsGrowth - revGrowth;

        return ScoringCurves.RevenueEpsDivergence(divergence) * 100.0;
    }

    /// <summary>
    /// Beat consistency: measures not just whether earnings were beaten, but whether the beats
    /// form a reliable pattern. A company beating by 5%, 6%, 7%, 8% (CV=0.15) is fundamentally
    /// different from 20%, -5%, 15%, -10% (CV=1.2).
    /// <para>
    /// Returns 0–1 score based on: (beat rate × consistency). Requires at least 3 quarters.
    /// </para>
    /// </summary>
    private static double? ComputeBeatConsistency(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var surprises = records
            .Where(r => r.EpsSurprisePercent.HasValue)
            .OrderByDescending(r => r.FiscalYear)
            .ThenByDescending(r => r.FiscalQuarter)
            .Take(6)
            .Select(r => r.EpsSurprisePercent!.Value / 100.0) // convert to fraction
            .ToList();

        if (surprises.Count < 3) return null;

        // Beat rate: fraction of quarters with positive surprise
        var beatRate = (double)surprises.Count(s => s > 0) / surprises.Count;

        // Consistency: inverse of coefficient of variation of positive surprises.
        // Low CV = consistent beats. High CV = volatile surprises.
        var positiveSurprises = surprises.Where(s => s > 0).ToList();
        double consistencyFactor;
        if (positiveSurprises.Count >= 2)
        {
            var mean = positiveSurprises.Average();
            var stdDev = Math.Sqrt(positiveSurprises.Average(s => (s - mean) * (s - mean)));
            var cv = mean != 0 ? stdDev / Math.Abs(mean) : 2.0;
            // CV → score: CV 0 → 1.0, CV 0.5 → 0.75, CV 1.0 → 0.50, CV 2.0 → 0.25
            consistencyFactor = Math.Max(0.10, 1.0 - cv * 0.375);
        }
        else
        {
            consistencyFactor = 0.30; // too few positive surprises to judge consistency
        }

        return beatRate * consistencyFactor;
    }

    /// <summary>
    /// Revision Breadth (30d): ratio of distinct analysts who raised their PT in the last 30 days
    /// vs total distinct analysts who issued any rating in that window.
    /// <para>
    /// A broad revision (many analysts revising up) signals consensus shift, not a single outlier.
    /// Score: breadth 0% = 0, 50% = 50, 80%+ = 100 (linear).
    /// </para>
    /// </summary>
    private static double? ComputeRevisionBreadth(IReadOnlyList<TipRanksAnalystRating> ratings)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var recent = ratings.Where(r => r.Date >= cutoff).ToList();

        if (recent.Count < 2) return null;

        var totalAnalysts = recent
            .Select(r => r.AnalystName ?? r.AnalystFirm ?? r.ExternalId)
            .Distinct()
            .Count();

        if (totalAnalysts == 0) return null;

        var upwardRevisions = recent
            .Where(r => r.PriceTarget.HasValue && r.PreviousPriceTarget.HasValue
                        && r.PriceTarget > r.PreviousPriceTarget)
            .Select(r => r.AnalystName ?? r.AnalystFirm ?? r.ExternalId)
            .Distinct()
            .Count();

        var breadthRatio = (double)upwardRevisions / totalAnalysts;
        return Math.Min(100.0, breadthRatio * 125.0); // 80% breadth = 100
    }

    /// <summary>
    /// Quality-weighted analyst consensus: each analyst's most recent rating (Buy/Hold/Sell)
    /// is weighted by their quality score (derived from AnalystSuccessRate and AnalystRank).
    /// <para>
    /// A stock with 80% Buy calls from low-quality analysts is fundamentally different from
    /// 60% Buy calls from top-ranked analysts. This leaf captures that distinction.
    /// </para>
    /// <para>
    /// Quality weight = SuccessRate × RankMultiplier. RankMultiplier rewards top-ranked analysts
    /// (rank 1–50 = 1.5×, 51–200 = 1.2×, 201–500 = 1.0×, 500+ = 0.7×).
    /// Only uses each analyst's most recent rating to avoid double-counting reiterations.
    /// </para>
    /// </summary>
    private static double? ComputeQualityWeightedConsensus(IReadOnlyList<TipRanksAnalystRating> ratings)
    {
        if (ratings.Count < 3) return null;

        // Deduplicate to each analyst's most recent rating
        var latestByAnalyst = ratings
            .Where(r => r.NewRating is not null)
            .GroupBy(r => r.AnalystName ?? r.AnalystFirm ?? r.ExternalId)
            .Select(g => g.OrderByDescending(r => r.Date).First())
            .ToList();

        if (latestByAnalyst.Count < 3) return null;

        double totalWeight = 0;
        double buyWeight = 0;

        foreach (var rating in latestByAnalyst)
        {
            var quality = AnalystQualityWeight(rating);

            totalWeight += quality;
            if (string.Equals(rating.NewRating, "buy", StringComparison.OrdinalIgnoreCase))
                buyWeight += quality;
            // Hold and Sell contribute to totalWeight but not buyWeight
        }

        if (totalWeight == 0) return null;

        var qualityBuyRatio = buyWeight / totalWeight;
        return ScoringCurves.QualityWeightedConsensus(qualityBuyRatio) * 100.0;
    }

    /// <summary>
    /// Analyst quality weight based on SuccessRate and Rank. Higher-quality analysts
    /// get disproportionate influence on the consensus signal.
    /// </summary>
    private static double AnalystQualityWeight(TipRanksAnalystRating rating)
    {
        // Base weight from success rate (0–1, default 0.5 when unknown)
        var successRate = rating.AnalystSuccessRate ?? 0.50;

        // Rank multiplier: lower rank number = better analyst
        var rankMultiplier = rating.AnalystRank switch
        {
            <= 50 => 1.50,   // elite analysts — 50% bonus
            <= 200 => 1.20,  // strong track record
            <= 500 => 1.00,  // average
            _ => 0.70,       // lower-ranked or unranked
        };

        // Null rank = unranked = average
        if (rating.AnalystRank is null)
            rankMultiplier = 0.85;

        return successRate * rankMultiplier;
    }

    /// <summary>
    /// Consensus trajectory: OLS slope of buy-ratio across ConsensusSnapshot time series.
    /// More reliable than the delta-based <see cref="StockScoringEngine.ComputeConsensusDrift"/>
    /// because OLS uses all available snapshots and is less sensitive to endpoint noise.
    /// <para>
    /// Positive slope = analysts are upgrading over time. Negative = downgrades accumulating.
    /// </para>
    /// </summary>
    private static double? ComputeConsensusTrajectorySlope(IReadOnlyList<TipRanksConsensusSnapshot> snapshots)
    {
        if (snapshots.Count < 4) return null;

        // Compute buy-ratio for each snapshot, ordered chronologically
        var buyRatios = snapshots
            .OrderBy(s => s.Date)
            .Select(s =>
            {
                var total = s.BuyCount + s.HoldCount + s.SellCount;
                return total > 0 ? (double)s.BuyCount / total : 0.5;
            })
            .ToList();

        // OLS slope of buy-ratio over time (per-snapshot units)
        var slope = OlsSlope(buyRatios);

        return ScoringCurves.ConsensusTrajectory(slope) * 100.0;
    }

    /// <summary>
    /// Institutional Recognition (25% of Trajectory): Hedge fund accumulation, institutional ownership change, investor flow, SmartScore.
    /// <para>
    /// S8 market regime guard: HedgeFundAccumulation is discounted by 20-30% when the stock's
    /// price environment is bearish (90d velocity below −15%). In falling markets, accumulation
    /// could be value-trap catching rather than informed buying.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeInstitutionalRecognition(
        StockAnalysisData data,
        ScoreDimension? conviction,
        ScoreDimension? smartMoney)
    {
        var tr = data.LatestTipRanks;

        double? hedgeFundScore = StockScoringEngine.ComputeHedgeFundScore(data.HedgeFundTrend);

        // S8: Discount hedge fund accumulation in bearish price environments.
        // Uses 90d price velocity as a lightweight regime proxy (avoids coupling to Environment pillar).
        var priceVelocity90d = ComputePriceVelocity90D(data.PriceHistory);
        if (priceVelocity90d is < -0.15 && hedgeFundScore is > 0.50)
        {
            // -15% → ×0.80, -25% → ×0.70, -35%+ → ×0.60
            var regimeDiscount = Math.Max(0.60, 0.80 + (priceVelocity90d.Value + 0.15) * 1.0);
            hedgeFundScore *= regimeDiscount;
        }

        double? instOwnershipChangeScore = conviction?.SubScores.FirstOrDefault(s => s.Name == "InstitutionalOwnership")?.Score;

        // InvestorFlow: weighted blend of 7d (60%) and 30d (40%) from TipRanks
        double? investorFlowScore = null;
        if (tr?.InvestorChange7Days is double c7 && tr.InvestorChange30Days is double c30)
        {
            var blended = c7 * 0.60 + c30 * 0.40;
            investorFlowScore = ScoringCurves.ConsensusDrift(blended) * 100.0;
        }

        // SmartScore level + momentum (from smartMoney bridge)
        var smartScoreLeaf = smartMoney?.SubScores.FirstOrDefault(s => s.Name == "SmartScore");
        double? smartScoreScore = smartScoreLeaf?.Score;

        ScoreDimension[] leaves =
        [
            new("HedgeFundAccumulation",  "Hedge Fund Accumulation",  "", 0, hedgeFundScore.HasValue ? hedgeFundScore.Value * 100.0 : null, 0.30, []),
            new("InstOwnershipChange",    "Institutional Ownership",  "", 1, instOwnershipChangeScore,  0.25, []),
            new("InvestorFlow",           "Investor Flow",            "", 2, investorFlowScore,         0.25, []),
            new("SmartScore",             "SmartScore",               "", 3, smartScoreScore,           0.20, []),
        ];

        return ToDimension("InstitutionalRecognitionScore", "Institutional Recognition", 2, leaves);
    }

    /// <summary>
    /// Smart Money Positioning
    /// (quality-weighted), insider cluster (role-diverse), options flow, short interest trend.
    /// <para>
    /// E-23: Upgraded from naive buyer count to quality-weighted insider signal using
    /// ActionType (informative vs uninformative), InsiderRole weighting, and recency decay.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeSmartMoneyPositioning(
        StockAnalysisData data,
        ScoreDimension? conviction)
    {
        double? bestAnalystRatio = conviction?.SubScores.FirstOrDefault(s => s.Name == "BestAnalystRatio")?.Score;
        double? insiderBuySignal = ComputeInsiderBuySignal(data.InsiderTransactions);
        double? insiderCluster = ComputeInsiderClusterScore(data);
        double? optionsFlowScore = StockScoringEngine.ComputeOptionsSentimentScore(data.OptionsFlow);
        double? shortTrendScore = conviction?.SubScores.FirstOrDefault(s => s.Name == "ShortInterest")?.Score;

        ScoreDimension[] leaves =
        [
            new("BestAnalystRatio",  "Best Analyst Ratio",     "", 0, bestAnalystRatio,                                  0.25, []),
            new("InsiderBuySignal",  "Insider Buy Signal",     "", 1, insiderBuySignal,                                  0.25, []),
            new("InsiderCluster",    "Insider Cluster",        "", 2, insiderCluster,                                    0.20, []),
            new("OptionsFlow",       "Options Flow",           "", 3, optionsFlowScore.HasValue ? optionsFlowScore.Value * 100.0 : null, 0.15, []),
            new("ShortInterestTrend","Short Interest Trend",   "", 4, shortTrendScore,                                   0.15, []),
        ];

        return ToDimension("SmartMoneyPositioningScore", "Smart Money Positioning", 3, leaves);
    }

    /// <summary>
    /// E-23: Quality-weighted insider buy signal.
    /// uninformative), role weighting (Officer/Director > 10% Owner), and recency decay (45d halflife).
    /// <para>
    /// The signal answers: "Are knowledgeable insiders making discretionary purchases recently?"
    /// A single informative buy by an Officer last week is stronger than five uninformative buys
    /// by a 10% Owner two months ago.
    /// </para>
    /// </summary>
    private static double? ComputeInsiderBuySignal(IReadOnlyList<TipRanksInsiderTransaction> transactions)
    {
        if (transactions.Count == 0) return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        const double halflifeDays = 45.0;

        double weightedBuys = 0;
        double weightedSells = 0;

        foreach (var transaction in transactions)
        {
            var daysOld = Math.Max(0, today.DayNumber - transaction.Date.DayNumber);
            var recencyWeight = Math.Exp(-daysOld / halflifeDays);
            var roleWeight = InsiderRoleWeight(transaction.InsiderRole);
            var shares = (double)(transaction.SharesAmount ?? 0L);

            if (string.Equals(transaction.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
            {
                var actionWeight = StockScoringEngine.ActionTypeWeight(transaction.ActionType, isBuy: true);
                weightedBuys += shares * recencyWeight * roleWeight * actionWeight;
            }
            else
            {
                var actionWeight = StockScoringEngine.ActionTypeWeight(transaction.ActionType, isBuy: false);
                weightedSells += shares * recencyWeight * roleWeight * actionWeight;
            }
        }

        var total = weightedBuys + weightedSells;
        if (total == 0) return 0.0;

        // Buy ratio: 0 = all selling, 0.5 = balanced, 1.0 = all buying
        var buyRatio = weightedBuys / total;

        return ScoringCurves.InsiderBuySignal(buyRatio) * 100.0;
    }

    /// <summary>
    /// Role-based insider weight: Officers and Directors have the deepest operational
    /// knowledge (CEO, CFO, COO). Board members are slightly less informed about
    /// day-to-day operations. 10% Owners often trade for portfolio reasons.
    /// </summary>
    private static double InsiderRoleWeight(string? role) =>
        role?.ToLowerInvariant() switch
        {
            "ceo" or "cfo" or "coo" or "cto" => 1.00,
            "officer" or "evp" or "svp" or "vp" => 0.90,
            "director" => 0.80,
            "10% owner" or "10 percent owner" => 0.50,
            _ => 0.70, // unclassified — modest weight
        };

    /// <summary>
    /// E-23: Insider cluster signal with role diversity bonus.
    /// Base: distinct buyers (linear ramp to 5). Bonus: unique roles add conviction
    /// (3+ different roles = officers + directors + others buying together).
    /// </summary>
    private static double? ComputeInsiderClusterScore(StockAnalysisData data)
    {
        if (data.InsiderTransactions.Count == 0) return null;

        var recentBuys = data.InsiderTransactions
            .Where(t => string.Equals(t.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (recentBuys.Count == 0) return 0.0;

        var distinctBuyers = recentBuys.Select(t => t.InsiderName).Where(n => n is not null).Distinct().Count();
        var distinctRoles = recentBuys.Select(t => t.InsiderRole).Where(r => r is not null).Distinct().Count();

        // Base cluster score: 5 distinct buyers = 1.0
        var baseCluster = Math.Min(1.0, distinctBuyers / 5.0);

        // Role diversity bonus: 3+ distinct roles = +0.15 (capped at 1.0)
        // Multiple role types buying = independent conviction across org levels
        var roleDiversityBonus = distinctRoles >= 3 ? 0.15 : distinctRoles >= 2 ? 0.07 : 0.0;

        var clusterScore = Math.Min(1.0, baseCluster + roleDiversityBonus);
        return clusterScore * 100.0;
    }

    // ── Timing — "Is there an unpriced catalyst RIGHT NOW?" ──────────────────────
    // Weighted: FreshCatalysts 30%, SentimentShift 22%, PriceLagDetection 22%,
    //           TechnicalConfirmation 16%, EarningsProximity 10%

    private static ScoreDimension? ComputeTiming(
            StockAnalysisData data,
            ScoreDimension? estimateEngine,
            StockAnalysisOptions options)
    {
        var freshCatalysts = ComputeFreshCatalysts(data, options);
        var sentimentShift = ComputeSentimentShift(data);
        var priceLag = ComputePriceLagDetection(data, estimateEngine);
        var earningsProximity = ComputeEarningsProximity(data);
        var technicalConfirmation = ComputeTechnicalConfirmation(data);

        var subPillars = new[] { freshCatalysts, sentimentShift, priceLag, technicalConfirmation, earningsProximity }
            .OfType<ScoreDimension>()
            .Select(sp => sp with { Weight = sp.Name switch
            {
                "FreshCatalystsScore" => 0.30,
                "SentimentShiftScore" => 0.22,
                "PriceLagDetectionScore" => 0.22,
                "TechnicalConfirmationScore" => 0.16,
                "EarningsProximityScore" => 0.10,
                _ => 0.20,
            }})
            .ToArray();

        if (subPillars.Length == 0) return null;

        var timingScore = StockScoringEngine.WeightedDimensionScore(subPillars);
        return timingScore.HasValue
            ? new ScoreDimension("Timing", "Timing", "", 2, timingScore, 0, subPillars)
            : null;
    }

    /// <summary>
    /// Technical Confirmation (16% of Timing): Do the mechanical indicators confirm the opportunity?
    /// <para>
    /// This sub-pillar is complementary to the event-driven catalysts — it answers whether the
    /// technical setup supports acting now. A stock with fresh catalysts (FreshCatalysts) but
    /// bearish technicals (MACD below signal, price at upper Bollinger) is riskier to enter.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeTechnicalConfirmation(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        if (tr is null) return null;

        // TipRanks technical indicator consensus: Buy/Neutral/Sell counts from ~10 indicators
        double? indicatorConsensus = ComputeTechnicalIndicatorConsensus(tr);

        // MACD momentum: distance of MACD line above/below signal line = directional strength
        double? macdMomentum = ComputeMacdMomentum(tr);

        // Bollinger position: where is price within the bands?
        double? bollingerPosition = ComputeBollingerPosition(tr);

        ScoreDimension[] leaves =
        [
            new("TechnicalIndicatorConsensus", "Indicator Consensus", "", 0, indicatorConsensus, 0.40, []),
            new("MacdMomentum",                "MACD Momentum",       "", 1, macdMomentum,       0.35, []),
            new("BollingerPosition",           "Bollinger Position",  "", 2, bollingerPosition,   0.25, []),
        ];

        return ToDimension("TechnicalConfirmationScore", "Technical Confirmation", 3, leaves);
    }

    /// <summary>
    /// TipRanks technical indicator consensus: Buy ratio from their ~10-indicator aggregate.
    /// High buy ratio = most indicators confirm upward momentum.
    /// </summary>
    private static double? ComputeTechnicalIndicatorConsensus(TipRanksRating tr)
    {
        var buy = tr.TechnicalBuyCount;
        var neutral = tr.TechnicalNeutralCount;
        var sell = tr.TechnicalSellCount;

        if (buy is null && neutral is null && sell is null) return null;

        var total = (buy ?? 0) + (neutral ?? 0) + (sell ?? 0);
        if (total == 0) return null;

        var buyRatio = (double)(buy ?? 0) / total;
        return ScoringCurves.TechnicalIndicatorConsensus(buyRatio) * 100.0;
    }

    /// <summary>
    /// MACD momentum: MACD line vs signal line distance as a directional confirmation.
    /// Positive distance = bullish momentum (MACD above signal). Negative = bearish.
    /// Larger distance = stronger confirmation.
    /// </summary>
    private static double? ComputeMacdMomentum(TipRanksRating tr)
    {
        if (tr.TechnicalMacdLine is not double macdLine || tr.TechnicalMacdSignal is not double macdSignal)
            return null;

        var distance = macdLine - macdSignal;

        return ScoringCurves.MacdMomentum(distance) * 100.0;
    }

    /// <summary>
    /// Bollinger position: where is price relative to the Bollinger bands?
    /// Near lower band in uptrend = pullback opportunity. Above upper = overextended.
    /// Position = (Price − Lower) / (Upper − Lower), ranging 0–1.
    /// </summary>
    private static double? ComputeBollingerPosition(TipRanksRating tr)
    {
        if (tr.TechnicalBollingerUpper is not double upper || tr.TechnicalBollingerLower is not double lower)
            return null;

        var bandwidth = upper - lower;
        if (bandwidth <= 0) return null;

        // Use SMA-21 as proxy for current price when TipRanks price isn't directly available
        var price = tr.TechnicalSma21;
        if (price is null or 0) return null;

        var position = (price.Value - lower) / bandwidth; // 0 = at lower, 0.5 = middle, 1.0 = at upper

        return ScoringCurves.BollingerPosition(position) * 100.0;
    }

    /// <summary>
    /// Fresh Catalysts (35% of Timing): PT revision burst (14d), recent insider buy, consensus drift acceleration, post-earnings PEAD, options activity spike.
    /// <para>
    /// S8 context gate: when the stock is actively declining (distribution days / weekly drop),
    /// InsiderBuyRecency and PtRevisionBurst are dampened — an insider buy or PT raise during
    /// a death cross is speculative, not catalytic.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeFreshCatalysts(StockAnalysisData data, StockAnalysisOptions options)
    {
        var ptBurst = StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, options);
        // Episodic: null only when no analyst ratings exist at all; otherwise neutral baseline (no burst = 45)
        double? ptBurstScore = ptBurst.HasValue
            ? ScoringCurves.PtRevisionVelocity(ptBurst.Value) * 100.0
            : data.AnalystRatings.Count > 0 ? 45.0 : null;

        double? insiderRecencyScore = ComputeInsiderBuyRecency(data);

        // S8: Dampen speculative catalysts during active decline
        var declining = IsActivelyDeclining(data.PriceHistory);
        if (declining)
        {
            ptBurstScore = ptBurstScore.HasValue ? ptBurstScore.Value * 0.50 : null;
            insiderRecencyScore = insiderRecencyScore.HasValue ? insiderRecencyScore.Value * 0.40 : null;
        }

        var consensusDrift = StockScoringEngine.ComputeConsensusDrift(data.ConsensusHistory);
        double? consensusDriftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) * 100.0 : null;

        double? peadScore = ComputePostEarningsDriftScore(data);

        double? convictionMomentum = ComputeConvictionMomentum(data);

        double? optionsSpike = ComputeOptionsActivitySpike(data);

        ScoreDimension[] leaves =
        [
            new("PtRevisionBurst14D",     "PT Revision Burst (14d)",      "", 0, ptBurstScore,        0.20, []),
            new("InsiderBuyRecency",      "Recent Insider Buy",           "", 1, insiderRecencyScore, 0.15, []),
            new("ConsensusDriftAccel",    "Consensus Drift (30d)",        "", 2, consensusDriftScore, 0.15, []),
            new("PostEarningsDrift",      "Post-Earnings Drift (<14d)",   "", 3, peadScore,           0.10, []),
            new("ConvictionMomentum",     "Best Analyst Conviction Δ",    "", 4, convictionMomentum,  0.25, []),
            new("OptionsActivitySpike",   "Options Activity Spike",       "", 5, optionsSpike,        0.15, []),
        ];

        return ToDimension("FreshCatalystsScore", "Fresh Catalysts", 0, leaves);
    }

    /// <summary>
    /// Conviction Momentum: measures the change in best-analyst Buy%
    /// A stock going 40%→80% top-analyst Buy is a massive signal — the best analysts are converging on a thesis.
    /// Flat or declining = weak/negative signal.
    /// <para>
    /// Uses TipRanksRatingHistory snapshots (latest vs previous vs oldest) to compute the delta.
    /// Sigmoid mapping: +30pp delta = 95, +15pp = 75, 0 = 40, -15pp = 15, -30pp = 5.
    /// </para>
    /// </summary>
    private static double? ComputeConvictionMomentum(StockAnalysisData data)
    {
        var current = ComputeBestAnalystBuyPercent(data.LatestTipRanks);
        if (current is null) return null;

        // Try short-term delta (latest vs previous, ~7d apart)
        var previous = ComputeBestAnalystBuyPercent(data.PreviousTipRanks);
        // Try longer-term delta (latest vs oldest, ~21-28d apart)
        var oldest = ComputeBestAnalystBuyPercent(data.OldestTipRanks);

        if (previous is null && oldest is null) return null;

        // Blend: recent change × 0.5 + longer trend × 0.5 (when both available)
        double delta;
        if (previous is not null && oldest is not null)
        {
            var recentDelta = current.Value - previous.Value;
            var trendDelta = current.Value - oldest.Value;
            delta = recentDelta * 0.5 + trendDelta * 0.5;
        }
        else
        {
            delta = previous is not null
                ? current.Value - previous.Value
                : current.Value - oldest!.Value;
        }

        // Sigmoid mapping: delta is in percentage points (0-100 scale)
        // +30pp improvement → 95, +15pp → 75, 0 → 40 (slight negative bias: no change = not a catalyst)
        // -15pp → 15, -30pp → 5
        return 5.0 + 90.0 / (1.0 + Math.Exp(-0.08 * (delta - 5.0)));
    }

    private static double? ComputeBestAnalystBuyPercent(TipRanksRating? rating)
    {
        if (rating is null) return null;
        var buy = rating.BestAnalystBuyCount ?? 0;
        var hold = rating.BestAnalystHoldCount ?? 0;
        var sell = rating.BestAnalystSellCount ?? 0;
        var total = buy + hold + sell;
        if (total == 0) return null;
        return (double)buy / total * 100.0; // 0-100 scale
    }

    /// <summary>
    /// Insider buy recency: days since last buy (within 90d window) + size as % of market cap.
    /// Exponential decay: 0 days = 1.0, 30 days = 0.50, 60 days = 0.25, 90+ = 0.
    /// Scaled by size signal (transaction value / market cap).
    /// </summary>
    private static double? ComputeInsiderBuyRecency(StockAnalysisData data)
    {
        var cutoff = DateTime.UtcNow.AddDays(-90);
        var recentBuys = data.InsiderTransactions
            .Where(t => t.Date >= DateOnly.FromDateTime(cutoff) &&
                        string.Equals(t.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.Date)
            .ToList();

        if (data.LatestPrice is null || data.LatestTipRanks?.MarketCap is null)
            return null; // Genuine data unavailability

        if (recentBuys.Count == 0)
            return 40.0; // No recent insider buys = neutral-low baseline (absence of signal, not missing data)

        var latestBuy = recentBuys.First();
        var daysSince = (DateTime.UtcNow.Date - latestBuy.Date.ToDateTime(TimeOnly.MinValue)).Days;
        var recencyFactor = Math.Exp(-daysSince / 30.0); // exponential decay, halflife ~30 days

        var netValue = (double)(latestBuy.SharesAmount ?? 0L) * (double)data.LatestPrice.Close;
        var mcapValue = (double)data.LatestTipRanks.MarketCap.Value;
        var sizeFactor = ScoringCurves.InsiderSizeSignal(netValue / mcapValue);

        return (recencyFactor * sizeFactor) * 100.0;
    }

    /// <summary>
    /// Post-earnings drift: if latest earnings (<14 days) had a beat AND price is confirming, score positively.
    /// If beat occurred but price is FALLING (sell-the-news), score NEGATIVELY — this is catalyst exhaustion.
    /// </summary>
    private static double? ComputePostEarningsDriftScore(StockAnalysisData data)
    {
        var latest = data.EarningsHistory.FirstOrDefault();
        if (latest?.Date is not DateOnly reportDate) return null;

        var daysSince = DateOnly.FromDateTime(DateTime.UtcNow).DayNumber - reportDate.DayNumber;
        if (daysSince < 0 || daysSince > 14) return 50.0; // Outside PEAD window = neutral (not missing data)

        var surprise = latest.EpsSurprisePercent;
        if (surprise is null || surprise <= 0) return 0.0; // no beat = no PEAD signal

        // Check if price is confirming the beat or rejecting it
        var fv = data.LatestFinviz;
        var weeklyPerf = fv?.PerfWeek;

        // Beat + price falling = sell-the-news exhaustion → NEGATIVE signal
        if (weeklyPerf is < -0.05)
        {
            // Stronger beat + bigger selloff = worse signal (market is explicitly rejecting the catalyst)
            return weeklyPerf switch
            {
                < -0.15 => 0.0,   // beat + severe selloff = total catalyst rejection
                < -0.10 => 10.0,  // beat + strong selloff = significant exhaustion
                _ => 20.0,        // beat + moderate selloff = profit-taking after catalyst
            };
        }

        // Beat + price flat or slightly down → neutral (market already priced it in)
        if (weeklyPerf is < 0)
            return 40.0;

        // Beat + price confirming → classical PEAD (positive drift)
        var surpriseScore = Math.Min(1.0, surprise.Value / 10.0);
        return surpriseScore * 100.0;
    }

    /// <summary>
    /// Sentiment Shift (25% of Timing): SmartScore trajectory, Zacks rank delta, insider sell pressure,
    /// news sentiment, recent analyst upgrade.
    /// <para>
    /// S8 price confirmation: SmartScoreTrajectory and ZacksRankDelta are discounted when
    /// 90-day price velocity is below −10%. Sentiment improving while price collapses
    /// is a leaf-level contradiction — the market is disagreeing with the sentiment signal.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeSentimentShift(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        var prev = data.PreviousTipRanks;
        var oldest = data.OldestTipRanks;

        double? newsScore = tr?.NewsSentimentScore is double ns ? ScoringCurves.NewsSentiment(ns) * 100.0 : null;

        // SmartScore trajectory — continuous sigmoid, compares recent delta vs 21d trend.
        // A fresh improvement scores higher than a "dip recovery" back to the same level.
        double? smartScoreTrajectoryScore = null;
        if (tr?.SmartScore is int curr && prev?.SmartScore is int prevSs)
        {
            var recentDelta = curr - prevSs;        // 7d delta
            var trendDelta = oldest?.SmartScore is int oldSs ? curr - oldSs : recentDelta; // ~21d delta

            // Blend: recent matters more, but trend context penalizes "dip recovery"
            var blended = recentDelta * 0.6 + trendDelta * 0.4;
            // Continuous sigmoid: maps [-3, +3] → [0, 100] with inflection at 0 → 45
            smartScoreTrajectoryScore = 100.0 / (1.0 + Math.Exp(-1.5 * blended));
        }

        // Zacks rank delta — week-over-week and full-window comparison.
        // Lower Zacks rank = better (1=Strong Buy, 5=Strong Sell), so negative delta = improvement.
        double? zacksRankDeltaScore = null;
        if (data.LatestZacks?.ZacksRank is byte currentZacks && data.PreviousZacks?.ZacksRank is byte prevZacks)
        {
            var weekDelta = (int)currentZacks - prevZacks;  // negative = improved
            var trendDelta = data.OldestZacks?.ZacksRank is byte oldZacks ? (int)currentZacks - oldZacks : weekDelta;
            var blended = weekDelta * 0.6 + trendDelta * 0.4;
            // Map [-3, +3] → [100, 0]: −2 improvement = 95, 0 = 40, +2 worsening = 5
            zacksRankDeltaScore = 100.0 / (1.0 + Math.Exp(2.0 * blended));
        }

        // S8: Discount improving sentiment when price is collapsing (90d velocity < -10%).
        // Sentiment says "improving" but market says "no" — contradiction at leaf level.
        var priceVelocity90d = ComputePriceVelocity90D(data.PriceHistory);
        if (priceVelocity90d is < -0.10)
        {
            // Scale discount by severity: -10% → ×0.70, -20% → ×0.55, -30%+ → ×0.40
            var discountFactor = Math.Max(0.40, 0.70 + (priceVelocity90d.Value + 0.10) * 1.5);
            smartScoreTrajectoryScore = smartScoreTrajectoryScore.HasValue ? smartScoreTrajectoryScore.Value * discountFactor : null;
            zacksRankDeltaScore = zacksRankDeltaScore.HasValue ? zacksRankDeltaScore.Value * discountFactor : null;
        }

        // Insider sell pressure — mirrors buy logic but inverted.
        // Many recent sellers = strong negative signal, no sellers = neutral/positive.
        double? insiderSellPressure = ComputeInsiderSellPressure(data);

        double? upgradeScore = ComputeRecentUpgradeScore(data);

        ScoreDimension[] leaves =
        [
            new("SmartScoreTrajectory", "SmartScore Trajectory",   "", 0, smartScoreTrajectoryScore, 0.25, []),
            new("ZacksRankDelta",       "Zacks Rank Delta",        "", 1, zacksRankDeltaScore,       0.20, []),
            new("InsiderSellPressure",  "Insider Sell Pressure",   "", 2, insiderSellPressure,       0.20, []),
            new("NewsSentiment",        "News Sentiment",          "", 3, newsScore,                 0.20, []),
            new("RecentUpgrade",        "Analyst Upgrade (<30d)",  "", 4, upgradeScore,              0.15, []),
        ];

        return ToDimension("SentimentShiftScore", "Sentiment Shift", 1, leaves);
    }

    /// <summary>
    /// Recent analyst upgrade: any upgrade (Strong Buy or Buy) within 30 days
    /// </summary>
    private static double? ComputeRecentUpgradeScore(StockAnalysisData data)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var recentUpgrades = data.AnalystRatings
            .Where(r => r.Date >= DateOnly.FromDateTime(cutoff) &&
                        (string.Equals(r.NewRating, "buy", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return recentUpgrades.Count > 0 ? 100.0 : 0.0;
    }

    /// <summary>
    /// Insider sell pressure: distinct sellers × recency decay.
    /// Inverted scale: 0 sellers in 30d = 85 (no sell pressure = positive), 3+ distinct sellers = 10.
    /// </summary>
    private static double? ComputeInsiderSellPressure(StockAnalysisData data)
    {
        if (data.InsiderTransactions.Count == 0) return null;

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var recentSells = data.InsiderTransactions
            .Where(t => t.Date >= cutoff &&
                        string.Equals(t.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (recentSells.Count == 0) return 85.0; // no sellers = positive signal

        var distinctSellers = recentSells.Select(t => t.InsiderName).Distinct().Count();

        // Recency weighting: more recent sells weigh heavier
        var recencyWeight = recentSells.Average(t =>
        {
            var daysSince = (DateTime.UtcNow.Date - t.Date.ToDateTime(TimeOnly.MinValue)).Days;
            return Math.Exp(-daysSince / 15.0); // halflife ~15 days
        });

        // Combined pressure: sellers × recency
        var pressure = distinctSellers * recencyWeight;
        // Map: 0 = 85, 1 = 60, 2 = 35, 3+ = 10
        return Math.Max(5.0, 85.0 - pressure * 25.0);
    }

    /// <summary>
    /// Options activity spike: detects unusual call/put activity relative to recent average.
    /// High call-side spike = bullish catalyst bet, high put-side = bearish hedge.
    /// </summary>
    private static double? ComputeOptionsActivitySpike(StockAnalysisData data)
    {
        if (data.OptionsFlow.Count == 0) return null; // No options data at all
        if (data.OptionsFlow.Count < 5) return 45.0; // Insufficient history for spike detection = neutral

        var latest = data.OptionsFlow[0];
        if (latest.CallVolume is not > 0) return null;

        var avgCallVol = data.OptionsFlow.Skip(1).Take(10)
            .Where(o => o.CallVolume is > 0)
            .Select(o => (double)o.CallVolume!.Value)
            .DefaultIfEmpty(0)
            .Average();

        if (avgCallVol <= 0) return null;

        var callSpike = (double)latest.CallVolume.Value / avgCallVol;
        var putCallRatio = latest.PutVolume is > 0
            ? (double)latest.PutVolume.Value / (double)latest.CallVolume.Value
            : 0.5;

        // High call spike with low P/C ratio = bullish catalyst bet
        if (callSpike >= 3.0 && putCallRatio < 0.5) return 95.0;
        if (callSpike >= 2.0 && putCallRatio < 0.7) return 80.0;
        if (callSpike >= 1.5 && putCallRatio < 1.0) return 65.0;
        if (callSpike >= 1.0) return 45.0;

        // High put spike = bearish, low score
        if (putCallRatio > 2.0) return 10.0;
        if (putCallRatio > 1.5) return 20.0;

        return 40.0;
    }

    /// <summary>
    /// Earnings proximity: days until next earnings report.
    /// Stocks approaching earnings with a beat streak get a timing boost — the market hasn't priced
    /// the upcoming catalyst yet. Far from earnings = neutral (50).
    /// </summary>
    private static ScoreDimension? ComputeEarningsProximity(StockAnalysisData data)
    {
        if (data.EarningsHistory.Count == 0) return null;

        // Estimate next earnings: most recent earnings date + ~90 days (quarterly cadence)
        var lastEarnings = data.EarningsHistory
            .Where(e => e.Date.HasValue)
            .Select(e => e.Date!.Value)
            .OrderByDescending(d => d)
            .FirstOrDefault();

        if (lastEarnings == default) return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var estimatedNext = lastEarnings.AddDays(90); // approximate next quarter
        var days = estimatedNext.DayNumber - today.DayNumber;
        if (days < -14) return null; // too far past — no signal

        // Compute EPS beat streak as a quality multiplier
        var beatStreak = 0;
        foreach (var e in data.EarningsHistory)
        {
            if (e.EpsSurprisePercent is > 0) beatStreak++;
            else break;
        }

        // Base proximity score: closer = higher (exponential decay from 100 at day 0)
        double proximityBase = days switch
        {
            <= 3 => 95.0,     // imminent
            <= 7 => 85.0,     // this week
            <= 14 => 70.0,    // next two weeks
            <= 21 => 55.0,    // three weeks
            <= 30 => 40.0,    // next month
            <= 60 => 25.0,    // still visible horizon
            _ => 10.0,        // far away — no timing catalyst
        };

        // Beat streak multiplier: a stock with 4+ consecutive beats approaching earnings
        // is a much stronger timing signal than a stock with 0 beats
        var streakMultiplier = beatStreak switch
        {
            >= 4 => 1.3,
            3 => 1.15,
            2 => 1.05,
            1 => 1.0,
            _ => 0.85,  // no beat streak = slight penalty
        };

        var score = Math.Min(100.0, proximityBase * streakMultiplier);

        ScoreDimension[] leaves =
        [
            new("ProximityBase",  "Days to Earnings", "", 0, proximityBase, 0.60, []),
            new("BeatStreakBoost","Beat Streak Boost", "", 1, Math.Min(100.0, 50.0 * streakMultiplier), 0.40, []),
        ];

        return new ScoreDimension("EarningsProximityScore", "Earnings Proximity", "", 4, score, 0, leaves);
    }

    /// <summary>
    /// Price Lag Detection (30% of Timing): PT gap widening, analyst upside expanding, institutional buying + flat price, post-earnings drift opportunity.
    /// </summary>
    private static ScoreDimension? ComputePriceLagDetection(StockAnalysisData data, ScoreDimension? estimateEngine)
    {
        // Distribution-day gate: if the stock is in active decline, PriceLag is a false signal.
        if (IsActivelyDeclining(data.PriceHistory))
        {
            ScoreDimension[] floorLeaves = [new("BreakdownFloor", "Breakdown in Progress", "", 0, 12.0, 1.0, [])];
            return new ScoreDimension("PriceLagDetectionScore", "Price Lag Detection", "", 2, 12.0, 0, floorLeaves);
        }

        double? ptGapScore = ComputePtGapWideningScore(data);
        double? upsideExpandScore = estimateEngine?.SubScores.FirstOrDefault(s => s.Name == "AnalystUpside")?.Score;

        // Institutional buying + flat price: hedge fund accumulation is positive but price hasn't moved
        double? instBuyingFlatScore = ComputeInstitutionalBuyingFlatScore(data);

        // Higher-low pattern: detects bullish price structure forming
        double? higherLowScore = ComputeHigherLowPattern(data.PriceHistory);

        ScoreDimension[] leaves =
        [
            new("PtGapWidening",         "PT Gap Widening",              "", 0, ptGapScore,            0.25, []),
            new("UpsideExpanding",       "Analyst Upside Expanding",     "", 1, upsideExpandScore,     0.25, []),
            new("InstBuyingFlat",        "Inst Buying + Flat Price",     "", 2, instBuyingFlatScore,   0.20, []),
            new("HigherLowPattern",      "Higher Low Pattern",           "", 3, higherLowScore,        0.30, []),
        ];

        return ToDimension("PriceLagDetectionScore", "Price Lag Detection", 2, leaves);
    }

    /// <summary>
    /// Detects active price breakdown: ≥4 distribution days in the last 10 trading days.
    /// A distribution day = close below prior close AND volume above 20-day average volume.
    /// Secondary gate: weekly return below −5% also triggers suppression.
    /// </summary>
    private static bool IsActivelyDeclining(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 11) return false;

        // Compute 20-day average volume (or as many days as available up to 20)
        var volumeWindow = Math.Min(20, priceHistory.Count);
        var avgVolume = priceHistory.Take(volumeWindow).Average(p => (double)p.Volume);
        if (avgVolume <= 0) return false;

        // Count distribution days in the last 10 trading days (index 0 = most recent)
        var distributionDays = 0;
        for (int i = 0; i < 10 && i + 1 < priceHistory.Count; i++)
        {
            var today = priceHistory[i];
            var prior = priceHistory[i + 1];
            if (today.Close < prior.Close && (double)today.Volume > avgVolume)
                distributionDays++;
        }

        if (distributionDays >= 4) return true;

        // Secondary: weekly return below −5%
        if (priceHistory.Count >= 5)
        {
            var weekReturn = (double)((priceHistory[0].Close - priceHistory[4].Close) / priceHistory[4].Close);
            if (weekReturn < -0.05) return true;
        }

        return false;
    }

    /// <summary>
    /// PT gap widening: if PT increased recently but price is flat or down, signal is present.
    /// Compare PT velocity (90d) vs. price velocity (90d): if PT velocity > 0 and price velocity <= 0, score high.
    /// </summary>
    private static double? ComputePtGapWideningScore(StockAnalysisData data)
    {
        var ptVelocity = ComputePtVelocity90D(data.AnalystRatings);
        if (ptVelocity is null) return null;

        var priceVelocity = ComputePriceVelocity90D(data.PriceHistory);
        if (priceVelocity is null) return null;

        if (ptVelocity <= 0) return 5.0; // PT flat or declining = no gap signal

        // Gap ratio: how much faster PT is moving vs price. Higher = bigger unpriced gap.
        var gapRatio = priceVelocity.Value <= 0
            ? 3.0 + Math.Min(2.0, ptVelocity.Value * 10.0) // PT rising, price flat/down = strong
            : ptVelocity.Value / Math.Max(0.001, priceVelocity.Value); // both rising, compare speeds

        // Continuous sigmoid mapping: gapRatio 0→20, 1→45, 2→70, 3→85, 5→95
        return Math.Min(100.0, 20.0 + 80.0 / (1.0 + Math.Exp(-0.8 * (gapRatio - 2.0))));
    }

    private static double? ComputePtVelocity90D(IReadOnlyList<TipRanksAnalystRating> ratings)
    {
        var cutoff = DateTime.UtcNow.AddDays(-90);
        var recentRatings = ratings.Where(r => r.Date >= DateOnly.FromDateTime(cutoff) && r.PriceTarget.HasValue)
            .OrderBy(r => r.Date)
            .ToList();

        if (recentRatings.Count < 2) return null;

        var first = recentRatings.First();
        var last = recentRatings.Last();
        var daysDiff = (last.Date.ToDateTime(TimeOnly.MinValue) - first.Date.ToDateTime(TimeOnly.MinValue)).Days;
        if (daysDiff == 0) return null;

        var ptDiff = (double)(last.PriceTarget!.Value - first.PriceTarget!.Value);
        return ptDiff / daysDiff; // $/day
    }

    private static double? ComputePriceVelocity90D(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 60) return null; // need at least 60 days for 90d calc (assuming ~45 trading days)

        var latestPrice = priceHistory[0].Close;
        var price90d = priceHistory.FirstOrDefault(p => p.Date <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)))?.Close;
        if (price90d is null || price90d == 0) return null;

        var returnPct = (double)((latestPrice - price90d.Value) / price90d.Value);
        return returnPct; // fraction per 90 days
    }

    /// <summary>
    /// Institutional buying + flat price: if hedge fund score is positive (>0.60) but price is flat/down (price velocity <= 0), opportunity exists.
    /// </summary>
    private static double? ComputeInstitutionalBuyingFlatScore(StockAnalysisData data)
    {
        var hedgeFundScore = StockScoringEngine.ComputeHedgeFundScore(data.HedgeFundTrend);
        if (hedgeFundScore is null || hedgeFundScore < 0.60) return null;

        var priceVelocity = ComputePriceVelocity90D(data.PriceHistory);
        if (priceVelocity is null) return null;

        if (priceVelocity <= 0) return 100.0; // buying but price flat/down = strong signal
        if (priceVelocity < 0.05) return 75.0; // buying, price barely up = moderate signal

        return 50.0; // buying, price rising = neutral (already priced in)
    }

    /// <summary>
    /// Higher-low pattern: detects bullish price structure in last 20 trading days.
    /// Finds swing lows (local minima in 5-day windows) and counts how many consecutive
    /// lows are higher than the previous low. More higher lows = stronger base forming.
    /// Score: 0 higher lows = 15 (breakdown), 1 = 35, 2 = 60, 3+ = 90.
    /// </summary>
    private static double? ComputeHigherLowPattern(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 20) return null;

        // Find swing lows in the last 20 days using 5-day windows
        var prices = priceHistory.Take(20).Select(p => (double)p.Low).ToList();
        var swingLows = new List<double>();

        for (int i = 2; i < prices.Count - 2; i++)
        {
            if (prices[i] <= prices[i - 1] && prices[i] <= prices[i - 2] &&
                prices[i] <= prices[i + 1] && prices[i] <= prices[i + 2])
            {
                swingLows.Add(prices[i]);
            }
        }

        if (swingLows.Count < 2) return 50.0; // insufficient swing lows to detect pattern

        // Count consecutive higher lows (from most recent backward)
        swingLows.Reverse(); // most recent first
        var higherLowCount = 0;
        for (int i = 0; i < swingLows.Count - 1; i++)
        {
            if (swingLows[i] > swingLows[i + 1])
                higherLowCount++;
            else
                break;
        }

        // Also detect lower lows (bearish)
        var lowerLowCount = 0;
        for (int i = 0; i < swingLows.Count - 1; i++)
        {
            if (swingLows[i] < swingLows[i + 1])
                lowerLowCount++;
            else
                break;
        }

        if (lowerLowCount >= 2) return 10.0; // active breakdown
        if (lowerLowCount == 1) return 25.0;  // weakening

        return higherLowCount switch
        {
            0 => 40.0,   // flat / consolidation
            1 => 60.0,   // one higher low
            2 => 80.0,   // two higher lows — base forming
            _ => 95.0,   // three+ — strong ascending structure
        };
    }

    // ── Environment — "Is the market structure supportive?" ──────────────────────
    // Weighted: TrendHealth 40%, VolumeDynamics 35%, RiskLevel 25%

    private static ScoreDimension? ComputeEnvironment(
            StockAnalysisData data,
            ScoreDimension? momentum)
    {
        var trendHealth = ComputeTrendHealth(data, momentum);
        var volumeDynamics = ComputeVolumeDynamics(data, momentum);
        var riskLevel = ComputeRiskLevel(data);

        var subPillars = new[] { trendHealth, volumeDynamics, riskLevel }
            .OfType<ScoreDimension>()
            .Select(sp => sp with { Weight = sp.Name switch
            {
                "TrendHealthScore" => 0.40,
                "VolumeDynamicsScore" => 0.35,
                "RiskLevelScore" => 0.25,
                _ => 0.33,
            }})
            .ToArray();

        if (subPillars.Length == 0) return null;

        var environmentScore = StockScoringEngine.WeightedDimensionScore(subPillars);
        return environmentScore.HasValue
            ? new ScoreDimension("Environment", "Environment", "", 3, environmentScore, 0, subPillars)
            : null;
    }

    /// <summary>
    /// Trend Health (40% of Environment): RS Rating, SMA alignment (magnitude-aware), multi-frame return,
    /// momentum reversal, secular trend (12M return).
    /// <para>
    /// E-02: Added SecularTrend — 12-month return as a long-term trend anchor. Distinct from
    /// MultiFrameReturn (1M/3M/6M blend — PerfYear is unused there). Positive 12M = secular uptrend intact.
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeTrendHealth(StockAnalysisData data, ScoreDimension? momentum)
    {
        double? L(string name) => momentum?.SubScores.FirstOrDefault(s => s.Name == name)?.Score;

        var fv = data.LatestFinviz;
        var smaScore = ComputeMagnitudeSmaAlignment(fv);
        var reversalScore = ComputeMomentumReversal(fv);

        // E-02: Secular trend — 12-month return as the longest-frame anchor
        double? secularTrendScore = fv?.PerfYear is double perfYear
            ? ScoringCurves.SecularTrend(perfYear) * 100.0
            : null;

        ScoreDimension[] leaves =
        [
            new("RsRating",            "RS Rating",            "", 0, L("RsRating"),          0.22, []),
            new("SmaAlignment",        "SMA Alignment",        "", 1, smaScore,               0.25, []),
            new("SecularTrend",        "Secular Trend (12M)",  "", 2, secularTrendScore,       0.18, []),
            new("MultiFrameReturn",    "Multi-Frame Return",   "", 3, L("MultiFrameReturn"),  0.18, []),
            new("MomentumReversal",    "Momentum Reversal",    "", 4, reversalScore,           0.17, []),
        ];

        return ToDimension("TrendHealthScore", "Trend Health", 0, leaves);
    }

    /// <summary>
    /// Volume Dynamics (35% of Environment):
    /// </summary>
    private static ScoreDimension? ComputeVolumeDynamics(StockAnalysisData data, ScoreDimension? momentum)
    {
        double? relVolScore = momentum?.SubScores.FirstOrDefault(s => s.Name == "RelativeVolume")?.Score;

        var distributionDays = ComputeDistributionDays(data.PriceHistory);
        double? distributionScore = distributionDays.HasValue ? Math.Max(0.0, 100.0 - distributionDays.Value * 10.0) : null; // 0 days = 100, 5 days = 50, 10+ = 0

        double? shortVolTrendScore = momentum?.SubScores.FirstOrDefault(s => s.Name == "ShortVolumeTrend")?.Score;

        // Accumulation/Distribution: simplified A/D ratio from price position within daily range × volume.
        // Up-close days (close near high) with volume = accumulation. Down-close days = distribution.
        double? accumulationScore = ComputeAccumulationDistribution(data.PriceHistory);

        ScoreDimension[] leaves =
        [
            new("RelativeVolume",        "Relative Volume",       "", 0, relVolScore,        0.25, []),
            new("DistributionDays",      "Distribution Days",     "", 1, distributionScore,  0.25, []),
            new("ShortVolumeTrend",      "Short Volume Trend",    "", 2, shortVolTrendScore, 0.25, []),
            new("AccumulationLine",      "Accumulation/Distribution", "", 3, accumulationScore,  0.25, []),
        ];

        return ToDimension("VolumeDynamicsScore", "Volume Dynamics", 1, leaves);
    }

    private static int? ComputeDistributionDays(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 25) return null;

        var distributionCount = 0;
        for (int i = 0; i < Math.Min(25, priceHistory.Count); i++)
        {
            var day = priceHistory[i];
            if (day.Close < day.Open && day.Volume > 0)
            {
                // down day — check if volume is above average (using simple 20d MA)
                var avgVolume = priceHistory.Take(Math.Min(20, priceHistory.Count)).Average(p => (double)p.Volume);
                if (day.Volume > avgVolume * 1.2) // 20% above average
                    distributionCount++;
            }
        }

        return distributionCount;
    }

    /// <summary>
    /// Simplified Accumulation/Distribution score based on the Money Flow Multiplier.
    /// For each of the last 20 days: MFM = ((Close - Low) - (High - Close)) / (High - Low).
    /// MFM ranges [-1, +1]: +1 = close at high (accumulation), -1 = close at low (distribution).
    /// Volume-weighted average MFM → score: +0.5 = 95 (strong accumulation), -0.5 = 5 (strong distribution).
    /// </summary>
    private static double? ComputeAccumulationDistribution(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 10) return null;

        var days = priceHistory.Take(20).ToList();
        double totalWeightedMfm = 0;
        double totalVolume = 0;

        foreach (var day in days)
        {
            var range = (double)(day.High - day.Low);
            if (range <= 0 || day.Volume <= 0) continue;

            var mfm = ((double)(day.Close - day.Low) - (double)(day.High - day.Close)) / range;
            totalWeightedMfm += mfm * (double)day.Volume;
            totalVolume += (double)day.Volume;
        }

        if (totalVolume <= 0) return null;

        var avgMfm = totalWeightedMfm / totalVolume; // [-1, +1]
        // Map [-1, +1] → [0, 100] using sigmoid for smooth distribution
        return 100.0 / (1.0 + Math.Exp(-4.0 * avgMfm));
    }

    /// <summary>
    /// Risk Level (25% of Environment): Two-tailed RSI, breakdown detection, overextension,
    /// post-run exhaustion, beta risk, volatility regime.
    /// <para>
    /// E-02: Added BetaRisk (sweet zone 0.7–1.3, two-tailed) and VolatilityRegime (ATR/Price normalised).
    /// </para>
    /// </summary>
    private static ScoreDimension? ComputeRiskLevel(StockAnalysisData data)
    {
        var fv = data.LatestFinviz;

        // Two-tailed RSI: both oversold AND overbought are risks in Environment context.
        double? rsiRiskScore = null;
        if (fv?.Rsi14 is double rsi)
        {
            rsiRiskScore = rsi switch
            {
                < 20 => 0.0,    // capitulation
                < 25 => 5.0,    // severe breakdown
                < 30 => 12.0,   // breakdown
                < 35 => 22.0,   // weak
                < 40 => 35.0,   // recovering but fragile
                < 45 => 55.0,   // below sweet zone
                < 48 => 75.0,   // approaching sweet zone
                <= 55 => 100.0, // sweet zone — healthy momentum
                <= 60 => 85.0,  // slightly above sweet zone
                <= 65 => 65.0,  // getting extended
                <= 70 => 45.0,  // warm
                <= 75 => 25.0,  // overheated
                <= 80 => 12.0,  // overbought
                _ => 5.0,       // extreme overbought
            };
        }

        double? breakdownScore = ComputeBreakdownScore(fv);
        double? exhaustionScore = ComputePostRunExhaustion(fv);

        double? drawdownScore = null;
        if (fv?.FiftyTwoWeekHighDistance is double dist)
        {
            drawdownScore = dist switch
            {
                >= -0.05 => 90.0,
                >= -0.10 => 75.0,
                >= -0.20 => 55.0,
                >= -0.30 => 30.0,
                _ => 10.0,
            };
        }

        // E-02: Beta risk — sweet zone 0.7–1.3. Two-tailed: too low (illiquid/defensive)
        // and too high (volatile/speculative) both penalised.
        double? betaRiskScore = null;
        var beta = fv?.Beta ?? data.LatestTipRanks?.Beta;
        if (beta is double b)
            betaRiskScore = ScoringCurves.BetaRisk(b) * 100.0;

        // E-02: Volatility regime — ATR14 / Price. Low = calm (supportive for holding),
        // high = choppy (risk of shakeout before thesis plays out).
        double? volatilityRegimeScore = null;
        if (fv?.Atr14 is decimal atr && fv.Price is > 0)
            volatilityRegimeScore = ScoringCurves.VolatilityRegime((double)atr / (double)fv.Price) * 100.0;

        ScoreDimension[] leaves =
        [
            new("RsiRisk",            "RSI Risk (Two-Tailed)", "", 0, rsiRiskScore,          0.22, []),
            new("BreakdownDetection", "Trend Breakdown",       "", 1, breakdownScore,        0.22, []),
            new("BetaRisk",           "Beta Risk",             "", 2, betaRiskScore,         0.18, []),
            new("VolatilityRegime",   "Volatility Regime",     "", 3, volatilityRegimeScore, 0.18, []),
            new("PostRunExhaustion",  "Post-Run Exhaustion",   "", 4, exhaustionScore,       0.10, []),
            new("DrawdownSeverity",   "Drawdown Severity",     "", 5, drawdownScore,         0.10, []),
        ];

        return ToDimension("RiskLevelScore", "Risk Level", 2, leaves);
    }

    /// <summary>
    /// Magnitude-aware SMA alignment.
    /// based on how far price is from each SMA. Deeply below SMA-50/200 = severe penalty.
    /// </summary>
    private static double? ComputeMagnitudeSmaAlignment(FinvizSnapshot? fv)
    {
        if (fv is null) return null;
        var items = new List<(double score, double weight)>();

        // SMA-20: short-term trend (weight 1.0)
        if (fv.Sma20Distance is double sma20)
        {
            var score = sma20 switch
            {
                >= 0.05 => 100.0,  // 5%+ above = strong
                >= 0.0 => 80.0,    // above = healthy
                >= -0.03 => 55.0,  // slightly below = caution
                >= -0.08 => 30.0,  // significantly below = weak
                _ => 10.0,         // deeply below = breakdown
            };
            items.Add((score, 1.0));
        }

        // SMA-50: medium-term trend (weight 1.5)
        if (fv.Sma50Distance is double sma50)
        {
            var score = sma50 switch
            {
                >= 0.08 => 100.0,
                >= 0.0 => 85.0,
                >= -0.05 => 50.0,  // below SMA-50 = trouble
                >= -0.12 => 25.0,  // deep below = serious
                _ => 5.0,          // collapsed below = severe breakdown
            };
            items.Add((score, 1.5));
        }

        // SMA-200: primary trend anchor (weight 2.0)
        if (fv.Sma200Distance is double sma200)
        {
            var score = sma200 switch
            {
                >= 0.15 => 100.0,  // well above = strong uptrend
                >= 0.0 => 85.0,    // above = intact trend
                >= -0.05 => 45.0,  // just broke = major warning
                >= -0.15 => 20.0,  // confirmed downtrend
                _ => 5.0,          // bear market territory
            };
            items.Add((score, 2.0));
        }

        if (items.Count == 0) return null;
        var totalWeight = items.Sum(i => i.weight);
        return items.Sum(i => i.score * i.weight) / totalWeight;
    }

    /// <summary>
    /// Momentum Reversal detection: identifies the "big run → sudden collapse" pattern.
    /// Compares longer-term performance (quarter/half-year) vs short-term (week/month).
    /// A stock that ran +50% in a quarter but dropped -15% this week is in reversal.
    /// Score: 100 = no reversal (or uptrend confirming), 0 = severe reversal.
    /// </summary>
    private static double? ComputeMomentumReversal(FinvizSnapshot? fv)
    {
        if (fv is null) return null;

        // Need both a longer-term and a shorter-term reference
        double? longTerm = fv.PerfQuarter ?? fv.PerfHalfYear;
        double? shortTerm = fv.PerfWeek;
        double? medTerm = fv.PerfMonth;

        if (longTerm is null || shortTerm is null) return null;

        // Reversal signal: long-term positive but short-term sharply negative
        // E.g. Quarter +40%, Week -15% → strong reversal signal
        if (longTerm > 0.20 && shortTerm < -0.08)
        {
            // Severity based on how negative the short-term is
            return shortTerm switch
            {
                < -0.20 => 0.0,   // catastrophic reversal
                < -0.15 => 10.0,  // severe reversal
                < -0.10 => 20.0,  // strong reversal
                _ => 35.0,        // moderate reversal
            };
        }

        // Medium-term divergence: month sharply negative while quarter was positive
        if (longTerm > 0.15 && medTerm is < -0.10)
        {
            return 25.0; // distribution phase — the run is unwinding
        }

        // Confirmation: short-term confirming long-term direction (both positive)
        if (longTerm > 0 && shortTerm > 0)
            return 100.0; // healthy — no reversal

        // Mild divergence or neutral
        if (shortTerm >= -0.05)
            return 75.0; // minor pullback within trend

        // Short-term negative but no prior big run → just a down week, not a reversal per se
        if (longTerm <= 0.10)
            return 60.0;

        return 45.0; // ambiguous — some weakness after a moderate run
    }

    /// <summary>
    /// Trend Breakdown: SMA structure analysis. Price below SMA-50, SMA-50 below SMA-200 = death cross.
    /// Score: 100 = bullishly aligned (price > 50 > 200), 0 = confirmed breakdown.
    /// </summary>
    private static double? ComputeBreakdownScore(FinvizSnapshot? fv)
    {
        if (fv is null) return null;

        var priceBelowSma50 = fv.Sma50Distance is < 0;
        var priceBelowSma200 = fv.Sma200Distance is < 0;
        var priceBelowSma20 = fv.Sma20Distance is < 0;

        // Bullish alignment: price > all SMAs
        if (!priceBelowSma20 && !priceBelowSma50 && !priceBelowSma200)
            return 100.0;

        // Below SMA-20 only — minor, could be normal pullback
        if (priceBelowSma20 && !priceBelowSma50 && !priceBelowSma200)
            return 75.0;

        // Below SMA-20 and SMA-50, but above SMA-200 — significant weakness, trend at risk
        if (priceBelowSma50 && !priceBelowSma200)
            return 35.0;

        // Below ALL SMAs — full breakdown, bearish structure
        if (priceBelowSma50 && priceBelowSma200)
            return 5.0;

        // Below SMA-200 only (unusual: above 50 but below 200 — choppy recovery)
        return 45.0;
    }

    /// <summary>
    /// Post-run exhaustion: stock had a big run (PerfQuarter > 30% or PerfHalfYear > 60%)
    /// but is now showing signs of exhaustion (PerfWeek negative + near 52W high still).
    /// Detects "buy the rumor sell the news" and profit-taking after overvaluation stretch.
    /// Score: 100 = no exhaustion signs, 0 = severe post-run selloff.
    /// </summary>
    private static double? ComputePostRunExhaustion(FinvizSnapshot? fv)
    {
        if (fv is null) return null;

        var hadBigRun = (fv.PerfQuarter is > 0.30) || (fv.PerfHalfYear is > 0.60);
        if (!hadBigRun) return 100.0; // no prior big run → no exhaustion risk

        // Big run exists — check for exhaustion signals
        var weeklyLoss = fv.PerfWeek ?? 0.0;
        var monthlyLoss = fv.PerfMonth ?? 0.0;

        // If still going up → no exhaustion yet
        if (weeklyLoss >= 0 && monthlyLoss >= 0) return 90.0;

        // Mild weekly dip after big run — normal profit-taking
        if (weeklyLoss >= -0.05 && monthlyLoss >= -0.05) return 70.0;

        // Significant weekly loss after big run — profit-taking accelerating
        if (weeklyLoss < -0.10 || monthlyLoss < -0.15)
            return 15.0; // severe exhaustion

        if (weeklyLoss < -0.05 || monthlyLoss < -0.10)
            return 35.0; // meaningful exhaustion

        return 55.0; // moderate exhaustion signal
    }

    // ── ConvictionScore — Multiplicative blend ───────────────────────────────────

    /// <summary>
    /// ConvictionScore = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor × CoherenceModifier
    /// <para>
    /// EnvironmentMultiplier = 0.5 + (Environment / 100) × 0.7 → [0.5, 1.2]<br />
    /// TimingBoost = 0.9 + (Timing / 100) × 0.3 → [0.9, 1.2]<br />
    /// FoundationFloor = 0.7 + (Foundation / 100) × 0.3 → [0.7, 1.0] linear ramp<br />
    /// CoherenceModifier = penalty when pillars contradict, bonus when they confirm.
    /// </para>
    /// <para>
    /// Coherence addresses: "Analysts say BUY (Trajectory=80) but stock is in death cross (Environment=15)."
    /// This is a CONTRADICTION — the analysts are late, not prescient. Penalize the contradiction.
    /// Conversely: Trajectory=80 + Environment=80 = confirmation that improvement is real and priced in orderly.
    /// </para>
    /// </summary>
    private static double? ComputeConviction(
        double? foundation,
        double? trajectory,
        double? timing,
        double? environment)
    {
        if (trajectory is null) return null; // Trajectory is the base — can't compute without it

        var envMultiplier = environment.HasValue ? 0.70 + (environment.Value / 100.0) * 0.60 : 1.0;
        var timingBoost = timing.HasValue ? 0.85 + (timing.Value / 100.0) * 0.30 : 1.0;
        var foundationFloor = foundation.HasValue ? 0.85 + (foundation.Value / 100.0) * 0.30 : 1.0;

        // Cross-signal coherence modifier
        var coherence = ComputeCoherenceModifier(trajectory.Value, environment, timing);

        var rawScore = trajectory.Value * envMultiplier * timingBoost * foundationFloor * coherence;
        return Math.Round(rawScore, 1);
    }

    /// <summary>
    /// Coherence modifier — detects when pillars agree or contradict:
    /// <list type="bullet">
    ///   <item>Trajectory HIGH + Environment LOW = "analysts are late" → penalty 0.80–0.90</item>
    ///   <item>Trajectory HIGH + Timing HIGH + Environment HIGH = full confirmation → bonus 1.05–1.10</item>
    ///   <item>Trajectory LOW + Environment HIGH = "stock is healthy but nobody cares yet" → neutral (separate opportunity, not contradiction)</item>
    /// </list>
    /// The key insight: a HIGH Trajectory in a HOSTILE Environment is the dangerous case,
    /// because it means the bullish signal (analyst targets) is not confirmed by money flow.
    /// </summary>
    private static double ComputeCoherenceModifier(double trajectory, double? environment, double? timing)
    {
        if (environment is null) return 1.0;

        // Contradiction: Trajectory bullish (≥65) but Environment hostile (≤25)
        // This is the "analysts raised targets but the stock is in death cross" scenario.
        // The market is telling you the analysts are wrong — penalize.
        if (trajectory >= 65 && environment.Value <= 25)
        {
            // Penalty scales with divergence severity
            var divergence = trajectory - environment.Value; // e.g. 80 - 15 = 65
            return divergence switch
            {
                >= 60 => 0.78, // extreme contradiction — severe penalty
                >= 50 => 0.83,
                >= 40 => 0.88,
                _ => 0.92,
            };
        }

        // Mild contradiction: Trajectory high (≥65) + Environment weak (≤40)
        if (trajectory >= 65 && environment.Value <= 40)
            return 0.93;

        // Full confirmation: all three agree bullishly (≥60)
        if (trajectory >= 60 && environment.Value >= 60 && timing is >= 60)
            return 1.08; // confirmed thesis — small bonus for coherence

        // Strong confirmation: Trajectory + Environment both very strong
        if (trajectory >= 70 && environment.Value >= 70)
            return 1.05;

        return 1.0; // neutral — no strong agreement or disagreement
    }
}
