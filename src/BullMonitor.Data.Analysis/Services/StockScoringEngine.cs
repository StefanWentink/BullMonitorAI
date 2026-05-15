using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using static BullMonitor.Common.Utilities.CalculationUtilities;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Utility methods extracted from the legacy scoring engine. The main scoring entry point
/// is now <see cref="V2.ScoringEngineV2"/>; this class retains only helper methods used by
/// <see cref="StockScoringEngineAdapter"/> and other active services.
/// </summary>
internal static class StockScoringEngine
{
    /// <summary>
    /// Lightweight metadata extraction for the v2-engine path.
    /// Uses ring pillar/bridge dimensions to classify the investment profile.
    /// </summary>
    internal static (decimal? RawPriceTarget,
                     decimal? ExpectedPrice,
                     int AnalystCount,
                     int? DaysUntilEarnings,
                     InvestmentProfile InvestmentProfile,
                     int? EpsBeatStreak,
                     int? RevenueBeatStreak,
                     double? InsiderActivityScore,
                     double? ShortPressureScore)
        ComputeMeta(this StockAnalysisData data, RingScoreResult ring, StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;

        int? daysUntilEarnings = null;
        if (z?.NextEarningsDate is DateOnly earningsDate)
        {
            var daysRaw = earningsDate.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
            if (daysRaw >= 0) daysUntilEarnings = daysRaw;
        }

        var (expectedPrice, rawPriceTarget, analystCount) = ComputeExpectedPrice(data, options);
        var epsBeatStreak = ComputeEpsBeatStreak(data.EarningsHistory);
        var revenueBeatStreak = ComputeRevenueBeatStreak(data.EarningsHistory);
        var hedgeFundAccumulating = IsHedgeFundAccumulating(data.HedgeFundTrend);
        var finraDaysToCover = data.LatestFinraShortInterest?.DaysToCoverQuantity;

        var (svr5, svr20) = ComputeSvrAverages(data.ShortVolumeDaily);
        double? svrTrend = svr5.HasValue && svr20.HasValue ? svr5.Value - svr20.Value : null;

        // Compute insider activity and short pressure for the ring path.
        // These are not ring pillars but are needed for correct profile classification
        // (IsSqueezeSetup, IsMediumTermBuy) and to populate StockScores columns.
        var insiderDim = ComputeInsiderActivityDimension(
            tr, data.InsiderTransactions, data.LatestPrice, options);
        var shortPressureDim = ComputeShortPressureDimension(
            shortInterestPercent: tr?.ShortInterestPercent,
            previousShortInterestPercent: data.PreviousTipRanks?.ShortInterestPercent,
            finraChangePercent: data.LatestFinraShortInterest?.ChangePercent,
            finraDaysToCover: finraDaysToCover,
            svrTrend: svrTrend,
            svr5: svr5,
            options: options);

        // Map ring dimensions to the profile classifier's legacy-named parameters.
        // The ring pillar scores are on the same 0–100 scale so the configured thresholds remain meaningful.
        ScoreDimension? D(string name) => ring.RingDimensions.FirstOrDefault(d => d.Name == name);

        var profile = ClassifyInvestmentProfile(
            analystConviction: D("ConvictionPillar"),
            momentum: D("MomentumPillar"),
            fundamental: D("QualityPillar"),
            growth: D("GrowthPillar"),
            sentiment: D("SmartMoneyBridge"),
            insiderActivity: insiderDim,
            overall: ring.OverallRingScore,
            shortPressure: shortPressureDim,
            epsBeatStreak: epsBeatStreak,
            hedgeFundAccumulating: hedgeFundAccumulating,
            daysUntilEarnings: daysUntilEarnings,
            tipRanks: tr,
            rsRating: data.RsRating,
            options: options);

        return (rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings, profile, epsBeatStreak, revenueBeatStreak,
                insiderDim?.Score, shortPressureDim?.Score);
    }
    /// <summary>
    /// Counts consecutive quarters where <c>EpsSurprisePercent &gt; 0</c>, walking
    /// most-recent-first.  Returns null when no earnings history is available.
    /// </summary>
    internal static int? ComputeEpsBeatStreak(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        if (records.Count == 0) return null;
        var streak = 0;
        foreach (var r in records.OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter))
        {
            // Skip future quarters that have not yet been reported (null surprise).
            if (!r.EpsSurprisePercent.HasValue) continue;
            if (r.EpsSurprisePercent > 0) streak++;
            else break;
        }
        return streak;
    }

    /// <summary>
    /// Counts consecutive quarters where <c>RevenueSurprisePercent &gt; 0</c>, walking
    /// most-recent-first.  Returns null when no revenue surprise data is available.
    /// </summary>
    internal static int? ComputeRevenueBeatStreak(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        if (records.Count == 0) return null;
        if (!records.Any(r => r.RevenueSurprisePercent.HasValue)) return null;
        var streak = 0;
        foreach (var r in records.OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter))
        {
            // Skip future quarters that have not yet been reported (null surprise).
            if (!r.RevenueSurprisePercent.HasValue) continue;
            if (r.RevenueSurprisePercent > 0) streak++;
            else break;
        }
        return streak;
    }

    /// <summary>SR weight component: <c>(SR + 0.05)^2.5 + 0.1</c>.</summary>
    /// <remarks>SR=0.5 → 0.32 · SR=0.75 → 0.67 · SR=0.9 → 0.98 · SR=1.0 → 1.23</remarks>
    private static double AnalystSuccessRateWeight(double successrate) =>
        CalculationUtilities.GetSigmoidValue(successrate * 100, 0.1, 60);

    /// <summary>AR weight component: <c>(((AR / 2)^0.25 + 0.1) − 0.25) × 2</c>.</summary>
    /// <remarks>
    /// AR=0 → −0.30 (clamped to 0 by caller) · AR=0.1 → 0.65 · AR=0.5 → 1.11 · AR=1.0 → 1.38 · AR=1.5 → 1.56.
    /// Negative AR is treated as 0 before calling.
    /// </remarks>
    private static double AnalystAvgReturnWeight(double averageReturn) =>
        CalculationUtilities.GetSigmoidValue(averageReturn * 100, 0.18, 30);

    /// <summary>
    /// Returns <see langword="true"/> when at least one analyst with a quality score at or above
    /// <paramref name="options"/>.<see cref="StockAnalysisOptions.TopAnalystQualityThreshold"/> has
    /// published a buy-equivalent rating within the configured look-back window.
    /// Buy-equivalent ratings: "strong buy", "buy", "outperform", "overweight".
    /// </summary>
    internal static bool ComputeIsTopAnalystPick(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        StockAnalysisOptions options)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-options.TopAnalystPickWindowDays);
        return ratings
            .Any(r =>
                r.Date >= cutoff &&
                ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= options.TopAnalystQualityThreshold &&
                IsTopAnalystBuyRating(r.NewRating));
    }

    private static bool IsTopAnalystBuyRating(string? rating)
    {
        if (rating is null) return false;
        var s = rating.Trim().ToLowerInvariant();
        return s.Contains("strong buy") || s is "buy" or "outperform" or "overweight";
    }

    /// <summary>
    /// Computes an analyst quality score on a 0–100 scale from <paramref name="successRate"/> (SR)
    /// and <paramref name="avgReturn"/> (AR), both stored as fractions (e.g. 0.9 = 90 %, 0.15 = 15 %).
    /// <para>
    /// Delegates to <see cref="AnalystSuccessRateWeight"/> and <see cref="AnalystAvgReturnWeight"/>,
    /// multiplies the two components and normalises to 0–100.
    /// The AR weight is clamped to 0 for non-positive values, so analysts with zero or negative
    /// average returns contribute 0 weight (breakeven ≈ AR 0.1 %).
    /// Theoretical maximum: SR=1.0 × AR=1.5 ≈ 1.230 × 1.560 = 1.920 → score 100.
    /// </para>
    /// </summary>
    internal static double ComputeAnalystQualityScore(double? successRate, double? avgReturn)
    {
        var sr = Math.Clamp(successRate ?? 0.4, 0.0, 1.0);
        var ar = Math.Max(0.0, avgReturn ?? 0.0);

        var srWeight = AnalystSuccessRateWeight(sr);
        var arWeight = Math.Max(0.0, AnalystAvgReturnWeight(ar));

        return Math
            .Round(
                Math
                    .Clamp(
                        srWeight * arWeight / 100.0,
                        0.0,
                        100.0),
                    1);
    }
    /// Multiplier applied to a transaction's share count based on TipRanks action-type classification.
    /// Informative trades carry full weight; automatic (tax plan, option exercise) trades are discounted.
    /// Sells are always discounted more than buys: insiders sell for many non-negative reasons.
    /// </summary>
    internal static double ActionTypeWeight(string? actionType, bool isBuy) =>
        actionType?.ToLowerInvariant() switch
        {
            "informativebuy" => 1.00,   // genuine discretionary purchase — maximum bullish signal
            "uninformativebuy" => 0.60,   // 10b5-1 / automatic — still positive, but plan-driven
            "informativesell" => 1.00,   // genuine discretionary sale — full bearish weight
            "uninformativesell" => 0.30,   // automatic / tax plan — minimal bearish weight
            _ when isBuy => 0.80,   // unclassified buy — modest discount
            _ => 0.65,   // unclassified sell — larger discount (most sells are benign)
        };

    /// <summary>True when the most recent quarterly hedge-fund snapshot shows net share accumulation.</summary>
    private static bool IsHedgeFundAccumulating(IReadOnlyList<TipRanksHedgeFundActivity> trend)
        => trend.OrderByDescending(h => h.Date).FirstOrDefault()?.SharesChange > 0;

    /// <summary>
    /// Computes SVR5 (5-day average ShortVolumeRatio) and SVR20 (20-day average) from the
    /// most-recent-first list loaded from <c>FinraShortVolumeDaily</c>.
    /// Returns (null, null) when fewer than 5 records are available.
    /// </summary>
    internal static (double? Svr5, double? Svr20) ComputeSvrAverages(
        IReadOnlyList<Data.Abstractions.Entities.FinraShortVolumeDaily> records)
    {
        if (records.Count < 5) return (null, null);

        var svr5 = records.Take(5).Average(r => (double)r.ShortVolumeRatio);
        var svr20 = records.Count >= 20
            ? records.Take(20).Average(r => (double)r.ShortVolumeRatio)
            : records.Average(r => (double)r.ShortVolumeRatio);

        return (svr5, svr20);
    }

    // ── Short Pressure dimension ─────────────────────────────────────────────────
    // Aggregates all short-side signals into one inverted scored dimension.
    // High score = low short pressure (bullish); low score = heavy short overhang (bearish).
    //
    // Sources: ShortInterestLevel (0.40) — absolute SI % of float.
    //          ShortVolumeTrend  (0.30) — FINRA SVR5-SVR20; negative = covering = bullish.
    //          ShortInterestTrend(0.20) — SI delta between TipRanks snapshots.
    //          DaysToCover       (0.10) — FINRA days-to-cover; low = easy exit.

    internal static ScoreDimension? ComputeShortPressureDimension(
        decimal? shortInterestPercent,
        decimal? previousShortInterestPercent,
        decimal? finraChangePercent,
        decimal? finraDaysToCover,
        double? svrTrend,
        double? svr5,
        StockAnalysisOptions options)
    {
        // SI % of float is the preferred source; TipRanks does not publish this value so it is
        // always null today.  Fall back to the 5-day short volume ratio (SVR5) as a directional
        // proxy: high short-volume fraction = heavy short-side activity = similar bearish signal.
        double? siLevel = shortInterestPercent.HasValue
            ? ScoringCurves.ShortInterestLevel((double)shortInterestPercent.Value)
            : svr5.HasValue ? ScoringCurves.ShortVolumeLevelFromSvr(svr5.Value) : null;

        double? svrScore = svrTrend.HasValue ? ScoringCurves.ShortVolumeTrend(svrTrend.Value) : null;

        double? siTrend = null;
        if (shortInterestPercent.HasValue && previousShortInterestPercent.HasValue)
            siTrend = ScoringCurves.ShortInterestTrend((double)(shortInterestPercent.Value - previousShortInterestPercent.Value));
        else if (finraChangePercent.HasValue)
            siTrend = ScoringCurves.ShortInterestTrend((double)finraChangePercent.Value / 100.0);

        double? dtcScore = finraDaysToCover.HasValue
            ? ScoringCurves.DaysToCover((double)finraDaysToCover.Value)
            : null;

        ScoreDimension[] leaves =
        [
            Leaf("ShortInterestLevel", "Short interest as % of float (primary) or 5-day short volume ratio SVR5 (proxy when SI % is unavailable) - inverted; low short activity = high score",
                 0, siLevel,  0.40),
            Leaf("ShortVolumeTrend",   "FINRA SVR5-SVR20: negative = shorts covering (bullish), positive = piling in (bearish)",
                 1, svrScore, 0.30),
            Leaf("ShortInterestTrend", "Change in SI % between two TipRanks snapshots — falling SI = improving score",
                 2, siTrend,  0.20),
            Leaf("DaysToCover",        "FINRA days-to-cover: low DTC = easy exit = less overhang",
                 3, dtcScore, 0.10),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("ShortPressure", "Short Pressure",
                "Inverted short-side composite: SI level (40 %), FINRA short-volume trend SVR5-SVR20 (30 %), SI change trend (20 %), days-to-cover (10 %). Higher score = less short pressure = bullish.",
                8, score, options.ShortPressureWeight, leaves)
            : null;
    }

    // ── Investment profile classification ─────────────────────────────────────────
    // Three independent horizon profiles; a stock may qualify for multiple.
    // Diamond = QuickWin with LongTerm or MediumTerm backing.

    private static InvestmentProfile ClassifyInvestmentProfile(
        ScoreDimension? analystConviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? insiderActivity,
        ScoreDimension? overall,
        ScoreDimension? shortPressure,
        int? epsBeatStreak,
        bool hedgeFundAccumulating,
        int? daysUntilEarnings,
        TipRanksRating? tipRanks,
        double? rsRating,
        StockAnalysisOptions options)
    {
        // ── Long-term ("Buy and forget") ──────────────────────────────────────────
        // Strong fundamentals + consistent execution + analyst conviction + SmartScore anchor.
        var longTerm =
            fundamental?.Score >= options.LongTermMinFundamentalScore &&
            growth?.Score >= options.LongTermMinGrowthScore &&
            analystConviction?.Score >= options.LongTermMinConvictionScore &&
            tipRanks?.SmartScore >= options.LongTermMinSmartScore &&
            (!epsBeatStreak.HasValue || epsBeatStreak.Value >= options.LongTermMinEpsBeatStreak);

        // ── Medium-term ("6 months to 3 years") ──────────────────────────────────
        // Catalyst building: solid overall score + analyst upside + smart money entering.
        var mediumTerm =
            overall?.Score >= options.MediumTermMinOverallScore &&
            analystConviction?.Score >= options.MediumTermMinConvictionScore &&
            growth?.Score >= options.MediumTermMinGrowthScore &&
            tipRanks?.AnalystUpsidePercent >= options.MediumTermMinAnalystUpside &&
            (insiderActivity?.Score >= options.MediumTermMinInsiderScore || hedgeFundAccumulating);

        // ── Quick Win ("beat the market in 3 months") ────────────────────────────
        // Technical breakout confirmed by top-quartile RS, analyst backing and crowd
        // sentiment.  Earnings risk is only a blocker for stocks without a proven beat
        // track record — consistent beaters (streak ≥ EarningsRiskMinBeatStreak) are NOT
        // blocked: for them the pre-earnings window IS the momentum setup.
        var isProvenBeater = epsBeatStreak >= options.EarningsRiskMinBeatStreak;
        var inEarningsRisk = daysUntilEarnings is int due && due <= options.EarningsRiskWindowDays && !isProvenBeater;
        var quickWin =
            !inEarningsRisk &&
            momentum?.Score >= options.QuickWinMinMomentumScore &&
            rsRating >= options.QuickWinMinRsRating &&
            analystConviction?.Score >= options.QuickWinMinConvictionScore &&
            sentiment?.Score >= options.QuickWinMinSentimentScore;

        return new InvestmentProfile
        {
            IsLongTermBuy = longTerm,
            IsMediumTermBuy = mediumTerm,
            IsQuickWin = quickWin,
            HedgeFundAccumulating = hedgeFundAccumulating,
            IsSqueezeSetup = shortPressure?.Score <= options.SqueezeSetupMaxShortPressureScore
                && overall?.Score >= options.SqueezeSetupMinOverallScore
                && momentum?.Score >= options.SqueezeSetupMinMomentumScore,
            IsExitSignal = !longTerm && !mediumTerm && !quickWin && ComputeExitSignal(overall, momentum, analystConviction, options),
            ExitReason = !longTerm && !mediumTerm && !quickWin ? BuildExitReason(overall, momentum, analystConviction, options) : null,
        };
    }

    private static bool ComputeExitSignal(
        ScoreDimension? overall,
        ScoreDimension? momentum,
        ScoreDimension? analystConviction,
        StockAnalysisOptions options)
    {
        if (overall?.Score <= options.ExitSignalCollapseScore) return true;
        return momentum?.Score <= options.ExitSignalMaxMomentumScore
            && analystConviction?.Score <= options.ExitSignalMaxConvictionScore;
    }

    private static string? BuildExitReason(
        ScoreDimension? overall,
        ScoreDimension? momentum,
        ScoreDimension? analystConviction,
        StockAnalysisOptions options)
    {
        if (overall?.Score <= options.ExitSignalCollapseScore)
            return $"Overall score has collapsed to {overall.Score:F0}/100 — the investment thesis is broken. Consider exiting.";

        if (momentum?.Score <= options.ExitSignalMaxMomentumScore
            && analystConviction?.Score <= options.ExitSignalMaxConvictionScore)
            return $"Price momentum has broken down ({momentum?.Score:F0}/100) and analyst conviction is weak ({analystConviction?.Score:F0}/100). Consider trimming or exiting.";

        return null;
    }

    // ── Insider Activity ──────────────────────────────────────────────────────────
    // Sources:
    //   • Share-weighted net buyer ratio (0.40) — preferred; falls back to count-based.
    //   • Cluster signal (0.35)               — distinct buyers = independent conviction.
    //   • Size-vs-market-cap signal (0.25)     — net buy value / market cap; most volatile.
    //
    // Key design decisions:
    //   • When transaction-level data is available, the ratio is computed from total
    //     shares bought vs sold (share-weighted), not raw transaction counts.
    //     One executive buying 500 000 shares outweighs ten buying 1 000 each.
    //   • SizeSignal normalises net buy value by market cap so large-cap companies'
    //     insider activity is judged on the same scale as small-caps.
    //     It is the most volatile leaf: each new filing shifts it immediately.
    //   • Sells are penalised less because insiders sell for liquidity and tax reasons,
    //     whereas buys are almost always discretionary positive signals.
    //   • Coverage is discounted via sqrt(total / InsiderCoverageReference) so
    //     thin data (1–2 transactions) stays close to the neutral 50 rather than
    //     swinging the score on a single event.

    internal static ScoreDimension? ComputeInsiderActivityDimension(
        TipRanksRating? t,
        IReadOnlyList<Data.Abstractions.Entities.TipRanksInsiderTransaction> transactions,
        Data.Abstractions.Entities.StockPrice? latestPrice,
        StockAnalysisOptions options)
    {
        // ── Net-buyer ratio ──────────────────────────────────────────────────────
        // Prefer share-weighted ratio from individual transactions when available,
        // falling back to count-based aggregates from TipRanksRating.
        double netScore;
        int totalTransactions;
        int distinctBuyers;

        double? recencyScore = null;

        if (transactions.Count > 0)
        {
            // Action-type weighting: informative trades carry full weight; automatic / tax-driven
            // trades are discounted so a routine option-exercise or 10b5-1 plan sale does not
            // overwhelm the signal from a discretionary purchase.
            double effectiveBuyShares = transactions
                .Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                .Sum(x => (x.SharesAmount ?? 0L) * ActionTypeWeight(x.ActionType, isBuy: true));
            double effectiveSellShares = transactions
                .Where(x => string.Equals(x.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .Sum(x => (x.SharesAmount ?? 0L) * ActionTypeWeight(x.ActionType, isBuy: false));
            totalTransactions = transactions.Count;
            distinctBuyers = transactions.Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                                            .Select(x => x.InsiderName).Distinct().Count(n => n is not null);

            if (effectiveBuyShares == 0.0 && effectiveSellShares == 0.0) return null;

            // Log-ratio on action-weighted share volumes, coverage-scaled exactly as the count-based formula.
            var logRatio = Math.Log((effectiveBuyShares + 1.0) / (effectiveSellShares + 1.0));
            const double insiderLogNorm = 20.0; // wider norm because share counts are large numbers
            var coverage = Math.Min(1.0, Math.Sqrt((double)totalTransactions / options.InsiderCoverageReference));
            netScore = Math.Max(0.0, Math.Min(1.0, 0.5 + (logRatio / insiderLogNorm) * coverage));

            // ── Recency-weighted flow ratio ──────────────────────────────────────────
            // Insider intent decays with time: purchases last week are far more actionable
            // than a block bought 11 weeks ago.  Each transaction is weighted by
            // exp(−daysOld / 45) giving a ~6-week halflife.
            // Score = recencyBuys / (recencyBuys + recencySells) on the same action-type weights.
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            const double halflifeDays = 45.0;
            double recencyBuys = transactions
                .Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                .Sum(x =>
                {
                    var daysOld = Math.Max(0, today.DayNumber - x.Date.DayNumber);
                    return (x.SharesAmount ?? 0L)
                           * Math.Exp(-daysOld / halflifeDays)
                           * ActionTypeWeight(x.ActionType, isBuy: true);
                });
            double recencySells = transactions
                .Where(x => string.Equals(x.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .Sum(x =>
                {
                    var daysOld = Math.Max(0, today.DayNumber - x.Date.DayNumber);
                    return (x.SharesAmount ?? 0L)
                           * Math.Exp(-daysOld / halflifeDays)
                           * ActionTypeWeight(x.ActionType, isBuy: false);
                });
            var recencyTotal = recencyBuys + recencySells;
            if (recencyTotal > 0)
                recencyScore = recencyBuys / recencyTotal;
        }
        else
        {
            // Fallback: count-based (original formula — no regression when transactions absent).
            if (t?.InsiderBuyCount3M is null && t?.InsiderSellCount3M is null) return null;
            var buys = t!.InsiderBuyCount3M ?? 0;
            var sells = t!.InsiderSellCount3M ?? 0;
            totalTransactions = buys + sells;
            distinctBuyers = t!.InsiderBuyersCount3M ?? 0;

            if (totalTransactions == 0) return null;

            var logRatio = Math.Log((distinctBuyers + 1.0) / ((t!.InsiderSellersCount3M ?? 0) + 1.0));
            const double insiderLogNorm = 4.0;
            var coverage = Math.Min(1.0, Math.Sqrt((double)totalTransactions / options.InsiderCoverageReference));
            netScore = Math.Max(0.0, Math.Min(1.0, 0.5 + (logRatio / insiderLogNorm) * coverage));
            // recencyScore stays null — no transaction dates available in the fallback path.
        }

        // ── Cluster signal ───────────────────────────────────────────────────────
        // Continuous ramp: requires 5 distinct insiders for full score.
        // A single buyer driving many transactions no longer saturates the signal.
        // Genuine cluster conviction (multiple independent decision-makers) is rewarded.
        double? clusterScore = distinctBuyers > 0
            ? Math.Min(1.0, distinctBuyers / 5.0)
            : (double?)null;

        // ── Size-vs-market-cap signal ────────────────────────────────────────────
        // Net buy value as a fraction of market cap — most volatile and most informative.
        // Null when transaction data or market cap is unavailable.
        double? sizeScore = null;
        if (transactions.Count > 0 && t?.MarketCap is > 0 && latestPrice?.Close is > 0
            && transactions.Any(x => x.SharesAmount > 0))
        {
            var netShares = transactions
                .Sum(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase) ? (x.SharesAmount ?? 0L) : -(x.SharesAmount ?? 0L));
            var netValue = (double)netShares * (double)latestPrice!.Close;
            var fraction = netValue / (double)t!.MarketCap!.Value;
            sizeScore = ScoringCurves.InsiderSizeSignal(fraction);
        }

        ScoreDimension[] leaves =
        [
            Leaf("RecencyFlow",       "Recency-weighted share flow (45d halflife): recent buy pressure relative to total activity; null in fallback path",
                 0, recencyScore,    0.30),
            Leaf("NetBuyerRatio",     "Share-weighted log-ratio of insider buyers vs sellers, coverage-scaled; neutral 50 when balanced",
                 1, netScore,        0.30),
            Leaf("ClusterSignal",     "Continuous cluster depth: 5 distinct insiders = 1.0; scales linearly — 1 buyer → 0.20, 3 → 0.60, 5+ → 1.0",
                 2, clusterScore,    0.25),
            Leaf("InsiderSizeSignal", "Net buy value as fraction of market cap — updates on each new SEC filing",
                 3, sizeScore,       0.15),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("InsiderActivity", "Insider Activity",
                "Recency-weighted flow (30 %), share-weighted net buyer ratio (30 %), continuous cluster depth (25 %), size vs market-cap (15 %). " +
                "Recent buying matters more; cluster requires 5 distinct insiders for max score. Short pressure captured separately.",
                7, score, options.InsiderActivityWeight, leaves)
            : null;
    }

    // ── Expected Price ────────────────────────────────────────────────────────────
    // Each provider's average is bell-curve blended with its own High/Low endpoints
    // (70 % centre, 15 % each tail) to reduce the pull of extreme individual estimates.

    private static (decimal? ExpectedPrice, decimal? RawPriceTarget, int AnalystCount) ComputeExpectedPrice(
        StockAnalysisData data, StockAnalysisOptions options)
    {
        var t = data.LatestTipRanks;
        var cap = options.AnalystCoverageReference;
        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;

        // TipRanks buy+hold+sell is the most reliable live analyst count
        var tipAnalystCount = t is null ? 0
            : (t.AnalystBuyCount ?? 0) + (t.AnalystHoldCount ?? 0) + (t.AnalystSellCount ?? 0);

        // Adjusted entries (bell-curve blend) and raw numerator/denominator are built in one pass.
        var entries = new List<(double Target, int Weight)>();
        var rawNumerator = 0.0;
        var rawDenominator = 0;

        // TipRanks: single consensus average — no High/Low available
        if (t?.AnalystPriceTarget is decimal tp)
        {
            var w = Math.Max(1, Math.Min(tipAnalystCount, cap));
            entries.Add(((double)tp, w));
            rawNumerator += (double)tp * w;
            rawDenominator += w;
        }

        if (entries.Count == 0) return (null, null, 0);

        decimal? rawPriceTarget = rawDenominator > 0
            ? Math.Round((decimal)(rawNumerator / rawDenominator), 2)
            : null;

        var totalWeight = entries.Sum(e => e.Weight);
        var weightedAvg = entries.Sum(e => e.Target * e.Weight) / totalWeight;

        // Coverage discount: shift target toward current price when analyst count is thin.
        var coverageBase = tipAnalystCount > 0 ? tipAnalystCount : totalWeight;
        var analystCount = tipAnalystCount > 0 ? tipAnalystCount : totalWeight;

        if (currentPrice is decimal cp && cp > 0)
        {
            var coverage = Math.Min(1.0, Math.Sqrt(coverageBase / (double)options.AnalystCoverageReference));
            var adjusted = (double)cp + (weightedAvg - (double)cp) * coverage;
            return (Math.Round((decimal)adjusted, 2), rawPriceTarget, analystCount);
        }

        return (Math.Round((decimal)weightedAvg, 2), rawPriceTarget, analystCount);
    }

    // ── Overall ───────────────────────────────────────────────────────────────────
    // Weighted composite of the 7 scored dimensions (Income excluded).

    // ── Profile scores ─────────────────────────────────────────────────────────────
    // Three investment-profile composites derived from existing dimension scores.
    // Each weight vector is re-normalised when inputs are null so coverage gaps never
    // produce artificially low readings — same guarantee as WeightedDimensionScore.
    //
    //   Compounder  : quality + growth story for long-term holders
    //   Catalyst    : analyst + growth + momentum + execution for medium-term plays
    //   Momentum    : price trend + conviction + sentiment + execution for quick wins

    private static (double? Compounder, double? Catalyst, double? MomentumProfile) ComputeProfileScores(
        ScoreDimension? conviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? execution) => (
            // Compounder: quality + growth story for long-term holders.
            // aiInsight removed; its 0.15 weight redistributed to fundamental (+0.10) and execution (+0.05).
            ProfileScore((fundamental?.Score, 0.35), (growth?.Score, 0.25), (conviction?.Score, 0.20),
                         (execution?.Score, 0.15), (sentiment?.Score, 0.05)),
            // Catalyst: analyst + growth + momentum + execution for medium-term plays.
            ProfileScore((conviction?.Score, 0.30), (growth?.Score, 0.25), (momentum?.Score, 0.20),
                         (execution?.Score, 0.15), (sentiment?.Score, 0.10)),
            // Momentum profile: price trend + conviction + sentiment + execution for quick wins.
            ProfileScore((momentum?.Score, 0.40), (conviction?.Score, 0.25),
                         (sentiment?.Score, 0.20), (execution?.Score, 0.15)));

    /// <summary>
    /// Weighted average of score/weight pairs with the same convex coverage penalty as
    /// <see cref="WeightedDimensionScore"/>: <c>1 − (missingFraction)^1.5</c>.
    /// Returns null when all inputs are null.
    /// </summary>
    private static double? ProfileScore(params (double? Score, double Weight)[] inputs)
    {
        var totalWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedSum = 0.0;

        foreach (var (score, weight) in inputs)
        {
            totalWeight += weight;
            if (score.HasValue)
            {
                coveredWeight += weight;
                weightedSum += weight * score.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;
        var missingFraction = (totalWeight - coveredWeight) / totalWeight;
        return Math.Round(weightedSum / coveredWeight * (1.0 - Math.Pow(missingFraction, 1.5)), 1);
    }

    // ── Core helpers ──────────────────────────────────────────────────────────────

    /// <summary>Creates a leaf <see cref="ScoreDimension"/> with Score on the 0–100 scale.</summary>
    internal static ScoreDimension Leaf(string name, string description, int order, double? value01, double weight) =>
        new(name, ScoringCurves.LeafLabels.GetValueOrDefault(name, name), description, order,
            value01.HasValue ? Math.Round(value01.Value * 100.0, 1) : (double?)null,
            weight, []);

    /// <summary>
    /// Computes a weighted average of <see cref="ScoreDimension"/> nodes (0–100 scale),
    /// applying a non-linear coverage penalty: <c>1 − (missingFraction)^1.5</c>.
    /// Returns null when no node has a value.
    /// </summary>
    internal static double? WeightedDimensionScore(IReadOnlyList<ScoreDimension> nodes)
    {
        var totalDeclaredWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedSum = 0.0;

        foreach (var node in nodes)
        {
            totalDeclaredWeight += node.Weight;
            if (node.Score.HasValue)
            {
                coveredWeight += node.Weight;
                weightedSum += node.Weight * node.Score.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalDeclaredWeight - coveredWeight) / totalDeclaredWeight;
        var normalizedScore = weightedSum / coveredWeight;
        var coverageMultiplier = 1.0 - Math.Pow(missingFraction, 1.5);
        return Math.Round(normalizedScore * coverageMultiplier, 1);
    }

    /// <summary>
    /// Computes a weighted geometric mean of <see cref="ScoreDimension"/> nodes (0–100 scale).
    /// Unlike the arithmetic mean, the geometric mean penalises imbalance: a single weak
    /// dimension cannot be hidden by strong scores elsewhere.
    /// Applies the same non-linear coverage penalty as <see cref="WeightedDimensionScore"/>:
    /// <c>1 − (missingFraction)^1.5</c>.
    /// Scores below 1.0 are clamped to 1.0 before log-transformation to avoid <c>ln(0)</c>.
    /// Returns <see langword="null"/> when no node has a value.
    /// </summary>
    internal static double? GeometricMeanDimensionScore(IReadOnlyList<ScoreDimension> nodes)
    {
        var totalDeclaredWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedLogSum = 0.0;

        foreach (var node in nodes)
        {
            totalDeclaredWeight += node.Weight;
            if (node.Score.HasValue)
            {
                coveredWeight += node.Weight;
                // Clamp to 1.0: a genuine near-zero score still drags the mean well below any
                // real signal. ln(0) = −∞ would be numerically meaningless.
                weightedLogSum += node.Weight * Math.Log(Math.Max(1.0, node.Score.Value));
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalDeclaredWeight - coveredWeight) / totalDeclaredWeight;
        var geometricMean = Math.Exp(weightedLogSum / coveredWeight);
        var coverageMultiplier = 1.0 - Math.Pow(missingFraction, 2.0);
        return Math.Round(geometricMean * coverageMultiplier, 1);
    }

    // ── Stock insights ────────────────────────────────────────────────────────────

    /// <summary>
    /// Produces a pre-evaluated list of strength and warning insights for a stock so
    /// the frontend binds directly to <c>stock.stockInsights</c> with no threshold logic.
    /// Strengths mirror the dashboard's green bullets; warnings extend <see cref="SellAnalysis"/>
    /// conditions with broader risk signals.
    /// </summary>
    internal static IReadOnlyList<StockInsightItem> ComputeInsights(
        IReadOnlyList<ScoreDimension> dimensions,
        StockAnalysisMeta meta,
        double? shortInterestPercent,
        SellAnalysis? sellAnalysis)
    {
        var items = new List<StockInsightItem>(16);
        var context = InsightContext.Create(dimensions, meta);

        AddFoundationInsights(context, items);
        AddOpportunityInsights(context, items);
        AddRiskInsights(context, shortInterestPercent, sellAnalysis, items);

        return items;
    }

    private readonly record struct InsightContext(
        double? Profitability, double? BalanceSheet, double? CompoundGrowth,
        double? CapitalEfficiency, double? Valuation,
        double? PriceMomentum, double? EarningsCatalyst, double? SmartMoney, double? Breakout,
        double? LegacyFundamental, double? LegacyGrowth, double? LegacyMomentum,
        double? LegacyConviction, double? LegacyInsider,
        double Upside, double? RsRating, int EpsBeatStreak, int RevenueBeatStreak)
    {
        internal static InsightContext Create(IReadOnlyList<ScoreDimension> dimensions, StockAnalysisMeta meta)
        {
            double? Score(string name) => dimensions.FirstOrDefault(d => d.Name == name)?.Score;

            return new InsightContext(
                Profitability: Score("ProfitabilityPower"),
                BalanceSheet: Score("BalanceSheetFortress"),
                CompoundGrowth: Score("CompoundingGrowth"),
                CapitalEfficiency: Score("CapitalEfficiency"),
                Valuation: Score("ValuationFloor"),
                PriceMomentum: Score("PriceMomentum"),
                EarningsCatalyst: Score("EarningsCatalyst"),
                SmartMoney: Score("SmartMoneyFlow"),
                Breakout: Score("BreakoutSignals"),
                LegacyFundamental: Score("Fundamental"),
                LegacyGrowth: Score("Growth"),
                LegacyMomentum: Score("Momentum"),
                LegacyConviction: Score("AnalystConviction") ?? Score("ConvictionPillar"),
                LegacyInsider: Score("InsiderActivity"),
                Upside: meta.ExpectedUpsidePercentage ?? 0,
                RsRating: meta.RsRating,
                EpsBeatStreak: meta.EpsBeatStreak ?? 0,
                RevenueBeatStreak: meta.RevenueBeatStreak ?? 0);
        }
    }

    private static void AddFoundationInsights(in InsightContext ctx, List<StockInsightItem> items)
    {
        if (ctx.Profitability is not null)
        {
            if (ctx.Profitability >= 75)
                items.Add(new("foundation", $"High profitability ({ctx.Profitability:F1}) — strong margins, ROE and free cash flow",
                    "Novy-Marx 2013: gross profitability is the single most reliable long-term return predictor."));
            else if (ctx.Profitability <= 30)
                items.Add(new("risk", $"Weak profitability ({ctx.Profitability:F1}) — margins and capital returns below benchmark",
                    "Low ROE or negative FCF suggests the business is not yet earning its cost of capital."));
        }
        else if ((ctx.LegacyFundamental ?? 0) >= 70)
        {
            items.Add(new("foundation", $"Solid fundamentals ({ctx.LegacyFundamental:F1})", "Favorable P/E, ROE and balance sheet metrics."));
        }

        if (ctx.BalanceSheet is not null)
        {
            if (ctx.BalanceSheet >= 75)
                items.Add(new("foundation", $"Fortress balance sheet ({ctx.BalanceSheet:F1}) — low leverage and high Piotroski health score",
                    "Piotroski F-Score, debt trend and interest coverage all above threshold."));
            else if (ctx.BalanceSheet <= 30)
                items.Add(new("risk", $"Balance sheet under stress ({ctx.BalanceSheet:F1}) — leverage or liquidity concerns flagged",
                    "Piotroski score is low or debt trend is worsening. Review debt-to-equity and current ratio."));
        }

        if (ctx.CompoundGrowth is not null)
        {
            if (ctx.CompoundGrowth >= 70)
                items.Add(new("foundation", $"Strong compounding growth ({ctx.CompoundGrowth:F1}) — revenue and EPS growing at above-market CAGR",
                    "Multi-year CAGR backed by an expanding gross margin suggests a widening moat."));
            else if (ctx.CompoundGrowth <= 30)
                items.Add(new("risk", $"Weak historical growth ({ctx.CompoundGrowth:F1}) — compounding thesis is not yet established",
                    "Revenue or EPS CAGR is below benchmark; the business has not demonstrated sustained reinvestment returns."));
        }
        else if ((ctx.LegacyGrowth ?? 0) >= 65)
        {
            items.Add(new("foundation", $"Positive growth trajectory ({ctx.LegacyGrowth:F1})", "Revenue and EPS growth on track."));
        }

        if (ctx.CapitalEfficiency is not null && ctx.CapitalEfficiency >= 68)
            items.Add(new("foundation", $"Capital deployed efficiently ({ctx.CapitalEfficiency:F1}) — strong earnings quality and reasonable PEG",
                "High OCF/NI ratio means earnings are real, not accounting artefacts (Sloan accruals anomaly)."));

        if (ctx.Valuation is not null)
        {
            if (ctx.Valuation >= 68)
                items.Add(new("foundation", $"Valuation is reasonable ({ctx.Valuation:F1}) — no premium compression risk at current levels",
                    "P/E, TipRanks fundamental score and institutional ownership all suggest fair or attractive pricing."));
            else if (ctx.Valuation <= 28)
                items.Add(new("risk", $"Valuation looks stretched ({ctx.Valuation:F1}) — multiple expansion is already priced in",
                    "P/E is elevated relative to growth; a miss or guidance cut could compress the multiple sharply."));
        }
    }

    private static void AddOpportunityInsights(in InsightContext ctx, List<StockInsightItem> items)
    {
        if (ctx.PriceMomentum is not null)
        {
            if (ctx.PriceMomentum >= 75)
                items.Add(new("opportunity", $"Strong price momentum ({ctx.PriceMomentum:F1}) — high RS Rating with SMAs aligned upward",
                    "Jegadeesh & Titman 1993: top-decile momentum stocks outperform by 1–1.5% per month over the next 3–12 months."));
            else if (ctx.PriceMomentum <= 30)
                items.Add(new("risk", $"Price momentum is deteriorating ({ctx.PriceMomentum:F1}) — below key moving averages",
                    "RS Rating and SMA alignment are weak; the stock is losing ground relative to the broader market."));
        }
        else
        {
            if ((ctx.LegacyMomentum ?? 0) >= 70)
                items.Add(new("opportunity", $"Strong price momentum ({ctx.LegacyMomentum:F1})", "Technical trend and 12-month return above peers."));
            if ((ctx.RsRating ?? 0) >= 80)
                items.Add(new("opportunity", $"RS Rating {ctx.RsRating:F0} — top-quintile 12-month price performer", null));
        }

        if (ctx.EarningsCatalyst is not null)
        {
            if (ctx.EarningsCatalyst >= 70)
                items.Add(new("opportunity", $"Earnings engine firing ({ctx.EarningsCatalyst:F1}) — beat streak building and estimates revised upward",
                    "Bernard & Thomas 1989: post-earnings drift (PEAD) is strongest when beats are consecutive and analysts are upgrading."));
        }
        else
        {
            if (ctx.EpsBeatStreak >= 3)
                items.Add(new("opportunity", $"EPS beat streak: {ctx.EpsBeatStreak} consecutive quarters",
                    "Consistent earnings delivery above analyst estimates — the strongest single earnings-quality signal."));
            if (ctx.RevenueBeatStreak >= 2)
                items.Add(new("opportunity", $"Revenue beat streak: {ctx.RevenueBeatStreak} quarters", null));
        }

        if (ctx.SmartMoney is not null)
        {
            if (ctx.SmartMoney >= 70)
                items.Add(new("opportunity", $"Smart money is accumulating ({ctx.SmartMoney:F1}) — insider buying and institutional inflows are both positive",
                    "Lakonishok & Lee 2001: cluster insider buying is the strongest insider signal; hedge fund accumulation adds conviction."));
            else if (ctx.SmartMoney <= 28)
                items.Add(new("risk", $"Smart money flow is absent ({ctx.SmartMoney:F1}) — no institutional accumulation signal",
                    "Neither insiders nor hedge funds are buying. Low flow can precede distribution."));
        }
        else if ((ctx.LegacyInsider ?? 0) >= 60)
        {
            items.Add(new("opportunity", $"Net insider buying (score {ctx.LegacyInsider:F1})",
                "Multiple insiders acquiring shares in the last 90 days."));
        }

        if (ctx.Breakout is not null && ctx.Breakout >= 70)
            items.Add(new("opportunity", $"Breakout conditions forming ({ctx.Breakout:F1}) — near 52-week high with improving sentiment and estimate revisions",
                "O'Neil CAN SLIM: stocks that break out to 52-week highs with above-average volume have the highest odds of sustained runs."));

        if (ctx.LegacyConviction is not null && ctx.EarningsCatalyst is null)
        {
            if ((ctx.LegacyConviction ?? 0) >= 70)
                items.Add(new("opportunity", $"High analyst conviction ({ctx.LegacyConviction:F1})", "Broad buy consensus with strong price target."));
        }

        if (ctx.Upside >= 0.15 && ctx.PriceMomentum is null)
            items.Add(new("opportunity", $"{ctx.Upside * 100:F1}% expected upside to consensus target", null));
    }

    private static void AddRiskInsights(in InsightContext ctx, double? shortInterestPercent, SellAnalysis? sellAnalysis, List<StockInsightItem> items)
    {
        foreach (var c in (sellAnalysis?.Conditions ?? []).Where(c => c.IsMet))
            items.Add(new("risk", c.Description, c.Detail));

        if ((shortInterestPercent ?? 0) >= 0.20)
            items.Add(new("risk", $"High short interest: {(shortInterestPercent ?? 0) * 100:F1}% of float",
                "Conviction score is penalised. Elevated squeeze potential but also indicates strong bearish conviction."));
        if (ctx.Upside < -0.05)
            items.Add(new("risk", $"Negative expected upside ({ctx.Upside * 100:F1}%)", "Analyst consensus price target is below the current price."));
        if ((ctx.LegacyConviction ?? 100) < 40 && (ctx.LegacyConviction ?? 100) > 0)
            items.Add(new("risk", $"Weak analyst conviction ({ctx.LegacyConviction:F1})", null));
    }

    // ── Short interest classification ─────────────────────────────────────────────
    /// Classifies short interest into a CSS class and tooltip string so the frontend
    /// needs no threshold knowledge. Thresholds match the scoring-engine penalty steps
    /// (30 % hard-cap, 20 % −15 %, 10 % −5 %) so the chip label and the score always agree.
    /// Returns (empty, empty) when <paramref name="shortInterestPercent"/> is null.
    /// </summary>
    internal static (string CssClass, string Tooltip) ClassifyShortInterest(
        double? shortInterestPercent,
        double? shortRatioDays)
    {
        if (shortInterestPercent is not double si) return (string.Empty, string.Empty);

        var pct = (si * 100).ToString("F1");
        var tip = $"{pct}% of float is sold short.";
        if (shortRatioDays.HasValue)
            tip += $" Short ratio: {shortRatioDays.Value:F1} days to cover.";

        string cssClass;
        if (si >= 0.30)
        {
            cssClass = "danger";
            tip += " Very high — conviction score is hard-capped at 40. Elevated squeeze risk or strong bearish signal.";
        }
        else if (si >= 0.20)
        {
            cssClass = "warn";
            tip += " High — conviction score is penalised −15%.";
        }
        else if (si >= 0.10)
        {
            cssClass = "caution";
            tip += " Moderate — conviction score is penalised −5%.";
        }
        else
        {
            cssClass = "ok";
            tip += " Low short interest.";
        }

        return (cssClass, tip);
    }

    // ── Sell analysis ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Pure function — no I/O.  Returns a <see cref="SellAnalysis"/> with each condition
    /// independently assessed so the UI can display all active warnings simultaneously.
    /// </summary>
    /// <param name="overallScore">Current overall score (0–100).</param>
    /// <param name="momentumScore">Current momentum dimension score (0–100).</param>
    /// <param name="convictionScore">Current analyst-conviction dimension score (0–100).</param>
    /// <param name="velocity">Overall score velocity (Δpoints over last N days). Negative = deteriorating.</param>
    /// <param name="relativeReturn7d">Stock 7d return minus SPY 7d return (percentage points). Null when benchmark prices are unavailable.</param>
    /// <param name="expectedUpsidePercent">Analyst consensus upside as a fraction (e.g. −0.05 = 5 % above target). Null when unavailable.</param>
    /// <param name="recentPrices">
    /// Recent closing prices ordered <b>descending</b> (index 0 = latest).
    /// At least 7 entries needed for the 7-day condition; 50 for the 50-day MA condition.
    /// </param>
    /// <param name="options">Scoring options carrying all thresholds.</param>
    internal static SellAnalysis ComputeSellAnalysis(
        double? overallScore,
        double? momentumScore,
        double? convictionScore,
        double? velocity,
        double? relativeReturn7d,
        double? expectedUpsidePercent,
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices,
        StockAnalysisOptions options,
        StockAnalysisData? data = null)
    {
        var conditions = new List<SellCondition>(12)
        {
            EvaluateThesisCollapsed(overallScore, options),
            EvaluateScoreDropVelocity(velocity, options),
            EvaluateRelativeUnderperformance(relativeReturn7d, options),
            EvaluateUpsideExhausted(expectedUpsidePercent, options),
            EvaluateBelow50dMovingAverage(recentPrices, options),
            EvaluatePriceDrop7d(recentPrices, options),
            EvaluateConsecutiveDownDays(recentPrices, options),
            EvaluateOverextension(recentPrices, data),
            EvaluateVolumeDivergence(recentPrices),
            EvaluateInsiderSellingCluster(data),
            EvaluateEstimateCut(data)
        };

        return new SellAnalysis(conditions.Any(c => c.IsMet), conditions);
    }

    private static SellCondition EvaluateThesisCollapsed(double? overallScore, StockAnalysisOptions options)
    {
        var threshold = options.ExitSignalCollapseScore;
        var isMet = overallScore.HasValue && overallScore.Value <= threshold;
        return new SellCondition(
            "ThesisCollapsed",
            $"Overall score at or below {threshold:F0} — the investment thesis has broken down.",
            isMet,
            overallScore.HasValue
                ? $"{overallScore.Value:F1} vs ≤{threshold:F0} threshold"
                : "Overall score unavailable");
    }

    private static SellCondition EvaluateScoreDropVelocity(double? velocity, StockAnalysisOptions options)
    {
        var threshold = options.ExitSignalVelocityThreshold;
        var isMet = velocity.HasValue && velocity.Value <= -threshold;
        return new SellCondition(
            "ScoreDropVelocity",
            $"Overall score dropped ≥{threshold:F0} points in the last {options.ScoreVelocityWindowDays} days.",
            isMet,
            velocity.HasValue
                ? $"{velocity.Value:+0.0;-0.0} pts vs ≤−{threshold:F0} threshold"
                : "Score velocity unavailable");
    }

    private static SellCondition EvaluateRelativeUnderperformance(double? relativeReturn7d, StockAnalysisOptions options)
    {
        var threshold = options.SellRelativeUnderperformancePct;
        var isMet = relativeReturn7d.HasValue && relativeReturn7d.Value <= threshold;
        return new SellCondition(
            "RelativeUnderperformance7d",
            $"Stock underperformed the market (SPY) by {Math.Abs(threshold):F0}+ percentage points over the last 7 trading days.",
            isMet,
            relativeReturn7d.HasValue
                ? $"Relative return {relativeReturn7d.Value:+0.0;-0.0} pp vs ≤{threshold:F0} pp threshold"
                : "SPY benchmark prices unavailable");
    }

    private static SellCondition EvaluateUpsideExhausted(double? expectedUpsidePercent, StockAnalysisOptions options)
    {
        var threshold = options.SellUpsideExhaustedThreshold;
        var isMet = expectedUpsidePercent.HasValue && expectedUpsidePercent.Value <= threshold;
        var pctStr = expectedUpsidePercent.HasValue ? $"{expectedUpsidePercent.Value * 100:+0.0;-0.0}%" : "n/a";
        return new SellCondition(
            "UpsideExhausted",
            "Stock has risen above the analyst consensus price target — the bull thesis is fully priced in.",
            isMet,
            expectedUpsidePercent.HasValue
                ? $"Expected upside {pctStr} vs ≤{threshold * 100:F0}% threshold"
                : "Upside data unavailable");
    }

    private static SellCondition EvaluateBelow50dMovingAverage(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var thresholdPct = options.SellBelowMa50ThresholdPct / 100.0;
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 50 && recentPrices[0].Close > 0)
        {
            var ma50 = (double)recentPrices.Take(50).Average(p => p.Close);
            var deviation = ((double)recentPrices[0].Close - ma50) / ma50;
            isMet = deviation <= -thresholdPct;
            detail = $"{deviation * 100:+0.0;-0.0}% vs 50d MA vs ≤−{options.SellBelowMa50ThresholdPct:F0}% threshold";
        }
        else
        {
            detail = "Insufficient price history (need ≥50 days)";
        }
        return new SellCondition(
            "Below50dMA",
            $"Price is more than {options.SellBelowMa50ThresholdPct:F0}% below its 50-day moving average — intermediate uptrend has broken down.",
            isMet, detail);
    }

    private static SellCondition EvaluatePriceDrop7d(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var threshold = options.SellPriceDrop7dThresholdPct / 100.0;
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 7 && recentPrices[6].Close > 0)
        {
            var drop = (double)((recentPrices[0].Close - recentPrices[6].Close) / recentPrices[6].Close);
            isMet = drop <= -threshold;
            detail = $"{drop * 100:+0.0;-0.0}% (7d) vs ≤−{options.SellPriceDrop7dThresholdPct:F0}% threshold";
        }
        else
        {
            detail = "Insufficient price history (need ≥7 days)";
        }
        return new SellCondition(
            "PriceDropSharp7d",
            $"Price dropped more than {options.SellPriceDrop7dThresholdPct:F0}% over the last 7 trading days.",
            isMet, detail);
    }

    private static SellCondition EvaluateConsecutiveDownDays(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var triggerCount = options.SellConsecutiveDownDaysTrigger;
        var consecutiveDown = 0;
        for (var i = 0; i < recentPrices.Count - 1 && consecutiveDown < triggerCount; i++)
        {
            if (recentPrices[i].Close < recentPrices[i + 1].Close)
                consecutiveDown++;
            else
                break;
        }
        return new SellCondition(
            "ConsecutiveDownDays",
            $"{triggerCount}+ consecutive trading days with a lower closing price.",
            consecutiveDown >= triggerCount,
            $"{consecutiveDown} consecutive down day(s) vs ≥{triggerCount} trigger");
    }

    private static SellCondition EvaluateOverextension(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisData? data)
    {
        var fv = data?.LatestFinviz;
        bool isMet = false;
        string detail;
        if (fv?.Rsi14 is double rsi && recentPrices.Count >= 50 && recentPrices[0].Close > 0)
        {
            var prices50 = recentPrices.Take(50).Select(p => (double)p.Close).ToList();
            var ma50 = prices50.Average();
            var stdDev = Math.Sqrt(prices50.Average(p => (p - ma50) * (p - ma50)));
            var currentPrice = (double)recentPrices[0].Close;
            var sigmasAbove = stdDev > 0 ? (currentPrice - ma50) / stdDev : 0;
            isMet = rsi > 75 && sigmasAbove > 2.0;
            detail = $"RSI {rsi:F1}, price {sigmasAbove:F1}σ above 50d MA";
        }
        else
        {
            detail = "RSI or price history unavailable";
        }
        return new SellCondition(
            "Overextension",
            "Stock is overextended — RSI above 75 with price more than 2 standard deviations above 50d MA.",
            isMet, detail);
    }

    private static SellCondition EvaluateVolumeDivergence(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices)
    {
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 20)
        {
            var last5 = recentPrices.Take(5).ToList();
            var prev15 = recentPrices.Skip(5).Take(15).ToList();
            var priceHigher = last5.Max(p => p.Close) >= prev15.Max(p => p.Close);
            var avgVolRecent = last5.Average(p => (double)p.Volume);
            var avgVolPrior = prev15.Average(p => (double)p.Volume);
            var volumeDecline = avgVolPrior > 0 ? (avgVolRecent - avgVolPrior) / avgVolPrior : 0;
            isMet = priceHigher && volumeDecline < -0.20;
            detail = $"Volume change {volumeDecline * 100:F1}% while price at recent highs";
        }
        else
        {
            detail = "Insufficient price history (need ≥20 days)";
        }
        return new SellCondition(
            "VolumeDivergence",
            "Price is making new highs but volume is declining by 20%+ — distribution may be occurring.",
            isMet, detail);
    }

    private static SellCondition EvaluateInsiderSellingCluster(StockAnalysisData? data)
    {
        bool isMet = false;
        string detail;
        if (data is not null)
        {
            var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
            var recentSells = data.InsiderTransactions
                .Where(t => t.Date >= cutoff &&
                            string.Equals(t.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var distinctSellers = recentSells.Select(t => t.InsiderName).Distinct().Count();
            isMet = distinctSellers >= 3;
            detail = $"{distinctSellers} distinct insider seller(s) in last 30 days";
        }
        else
        {
            detail = "Insider transaction data unavailable";
        }
        return new SellCondition(
            "InsiderSellingCluster",
            "3+ distinct insiders sold shares in the last 30 days — coordinated selling is a strong warning.",
            isMet, detail);
    }

    private static SellCondition EvaluateEstimateCut(StockAnalysisData? data)
    {
        bool isMet = false;
        string detail;
        if (data?.AnalystRatings is { Count: > 0 } ratings)
        {
            var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
            var recentRevisions = ratings
                .Where(r => r.Date >= cutoff && r.PriceTarget.HasValue && r.PreviousPriceTarget.HasValue && r.PreviousPriceTarget > 0)
                .ToList();

            if (recentRevisions.Count >= 2)
            {
                var avgCut = recentRevisions
                    .Average(r => (double)(r.PriceTarget!.Value - r.PreviousPriceTarget!.Value) / (double)r.PreviousPriceTarget.Value);
                isMet = avgCut <= -0.05;
                detail = $"Average PT revision {avgCut * 100:F1}% across {recentRevisions.Count} analyst(s)";
            }
            else
            {
                detail = "Fewer than 2 recent analyst revisions";
            }
        }
        else
        {
            detail = "Analyst rating data unavailable";
        }
        return new SellCondition(
            "EstimateCut",
            "Analyst price targets cut by an average of 5%+ in the last 30 days — earnings expectations are deteriorating.",
            isMet, detail);
    }
}
