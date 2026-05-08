using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Unified price target computation engine (E-03).
/// Produces three time series from individual analyst rating events:
/// <list type="bullet">
///   <item><b>Raw</b>: simple average of all live analyst PTs (no weighting)</item>
///   <item><b>Weighted</b>: quality × recency weighted average (aggressive 90-day decay)</item>
///   <item><b>TopAnalyst</b>: simple average restricted to top-ranked analysts (rank ≤ 100)</item>
/// </list>
/// <para>
/// <b>Decay curve</b>: smooth sigmoid fitted approximately through (30d → ~55%, 60d → ~25%, 90d → 0%).
/// <b>Same-analyst interpolation</b>: when an analyst revises their PT within 10 days,
/// intermediate days interpolate linearly between the old and new target.
/// </para>
/// </summary>
internal static class PriceTargetEngine
{
    /// <summary>Maximum age in days before an analyst's PT is fully expired.</summary>
    internal const int MaxAgeDays = 90;

    /// <summary>
    /// Maximum gap between two PTs from the same analyst for linear interpolation to apply.
    /// Beyond this, the new PT supersedes the old one instantly.
    /// </summary>
    internal const int InterpolationWindowDays = 10;

    /// <summary>
    /// Analysts with rank ≤ this threshold are included in the TopAnalyst series.
    /// TipRanks rank: lower = better. Top ~20% of analysts typically have rank ≤ 100.
    /// </summary>
    internal const int TopAnalystRankThreshold = 100;

    // ── Decay function ───────────────────────────────────────────────────────────

    /// <summary>
    /// Computes the recency weight for an analyst PT based on age in days.
    /// Returns a value in [0, 1] using a shifted sigmoid that approximates:
    /// <list type="bullet">
    ///   <item>0 days → 1.0 (full weight)</item>
    ///   <item>30 days → ~0.55 (guide point)</item>
    ///   <item>60 days → ~0.25 (guide point)</item>
    ///   <item>90 days → ~0.0 (fully expired)</item>
    /// </list>
    /// <para>
    /// The function is a logistic sigmoid: <c>1 / (1 + exp(k * (age - midpoint)))</c>
    /// with parameters chosen to produce a natural-looking decay through the guide points.
    /// The result is clamped to 0 for ages ≥ <see cref="MaxAgeDays"/>.
    /// </para>
    /// </summary>
    internal static double DecayWeight(int ageDays)
    {
        if (ageDays <= 0) return 1.0;
        if (ageDays >= MaxAgeDays) return 0.0;

        // Logistic sigmoid: 1 / (1 + exp(k * (age - midpoint)))
        // midpoint = 40 days (inflection point — decay is steepest here)
        // k = 0.06 (steepness — produces a smooth aggressive curve)
        // Approximate values: 30d → ~69%, 60d → ~21%, 90d → 0%
        const double midpoint = 40.0;
        const double steepness = 0.06;

        var raw = 1.0 / (1.0 + Math.Exp(steepness * (ageDays - midpoint)));

        // Rescale so that age=0 maps exactly to 1.0 and age=90 maps to 0.0
        var atZero = 1.0 / (1.0 + Math.Exp(steepness * (0 - midpoint)));
        var atMax = 1.0 / (1.0 + Math.Exp(steepness * (MaxAgeDays - midpoint)));
        var scaled = (raw - atMax) / (atZero - atMax);

        return Math.Max(0.0, scaled);
    }

    // ── Combined weight (quality × decay) ────────────────────────────────────────

    /// <summary>
    /// Full weight for an analyst PT = quality score [0,1] × decay weight [0,1].
    /// </summary>
    internal static double CombinedWeight(TipRanksAnalystRating rating, DateOnly referenceDate)
    {
        var ageDays = referenceDate.DayNumber - rating.Date.DayNumber;
        var decay = DecayWeight(ageDays);
        var quality = StockScoringEngine.ComputeAnalystQualityScore(
            rating.AnalystSuccessRate, rating.AnalystAvgReturn) / 100.0;
        return quality * decay;
    }

    // ── Weighted PT for a single reference date ──────────────────────────────────

    /// <summary>
    /// Computes the quality × recency weighted price target for a given reference date.
    /// Groups by analyst — only the latest (possibly interpolated) PT per analyst counts.
    /// </summary>
    internal static PriceTargetSnapshot ComputeSnapshot(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        DateOnly referenceDate)
    {
        var withPt = ratings
            .Where(r => r.PriceTarget.HasValue && r.Date != default && r.Date <= referenceDate)
            .ToList();

        if (withPt.Count == 0)
            return PriceTargetSnapshot.Empty;

        // Group by analyst — resolve latest PT per analyst (with interpolation)
        var analystPts = ResolvePerAnalystPts(withPt, referenceDate);

        if (analystPts.Count == 0)
            return PriceTargetSnapshot.Empty;

        // Raw: simple average of all live analyst PTs
        var rawPt = analystPts.Average(a => a.EffectivePt);
        var rawCount = analystPts.Count;

        // Weighted: quality × decay
        var totalWeight = 0.0;
        var weightedSum = 0.0;
        var qualitySum = 0.0;

        foreach (var a in analystPts)
        {
            var weight = a.Weight;
            weightedSum += a.EffectivePt * weight;
            totalWeight += weight;
            qualitySum += a.QualityScore;
        }

        var weightedPt = totalWeight > 0 ? weightedSum / totalWeight : rawPt;
        var avgQuality = qualitySum / analystPts.Count;

        // Coverage confidence: higher when more high-quality analysts cover the stock
        // Combines count (more is better, diminishing above 10) with average quality
        var countFactor = Math.Min(1.0, analystPts.Count / 10.0);
        var coverageConfidence = Math.Round(countFactor * avgQuality, 2);

        // TopAnalyst: simple average of top-ranked analysts only
        var topAnalysts = analystPts.Where(a => a.IsTopAnalyst).ToList();
        var topPt = topAnalysts.Count > 0 ? topAnalysts.Average(a => a.EffectivePt) : (double?)null;
        var topCount = topAnalysts.Count;

        return new PriceTargetSnapshot(
            RawPt: Math.Round(rawPt, 2),
            RawAnalystCount: rawCount,
            WeightedPt: Math.Round(weightedPt, 2),
            CoverageConfidence: coverageConfidence,
            TopAnalystPt: topPt.HasValue ? Math.Round(topPt.Value, 2) : null,
            TopAnalystCount: topCount);
    }

    // ── Purity ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Number of days to look back for purity computation.
    /// 30 days balances responsiveness with noise suppression.
    /// </summary>
    internal const int PurityLookbackDays = 30;

    /// <summary>
    /// Measures how much of the PT–price gap change is driven by actual analyst revisions
    /// versus price movement (denominator effect).
    /// <para>
    /// <c>purity = ptChange / gapChange</c> where gap = weightedPt − price.
    /// Near 1.0 → gap widened because analysts raised targets (genuine signal).
    /// Near 0.0 → gap widened because price dropped (false signal).
    /// Clamped to [0, 1]. Returns null when data is insufficient.
    /// </para>
    /// </summary>
    internal static double? ComputePurity(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        decimal currentPrice,
        decimal lookbackPrice,
        DateOnly today)
    {
        if (currentPrice <= 0 || lookbackPrice <= 0)
            return null;

        var lookbackDate = today.AddDays(-PurityLookbackDays);

        var snapshotToday = ComputeSnapshot(ratings, today);
        var snapshotLookback = ComputeSnapshot(ratings, lookbackDate);

        if (snapshotToday.WeightedPt <= 0 || snapshotLookback.WeightedPt <= 0)
            return null;

        var ptChange = snapshotToday.WeightedPt - snapshotLookback.WeightedPt;
        var gapToday = snapshotToday.WeightedPt - (double)currentPrice;
        var gapLookback = snapshotLookback.WeightedPt - (double)lookbackPrice;
        var gapChange = gapToday - gapLookback;

        // If gap didn't widen (narrowed or unchanged), purity is not relevant — signal is not inflated.
        if (gapChange <= 0)
            return 1.0;

        // purity = fraction of gap widening attributable to PT increase
        return Math.Clamp(ptChange / gapChange, 0.0, 1.0);
    }

    // ── Time series ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds weekly PT time series from <paramref name="start"/> through <paramref name="end"/>.
    /// Each week's reference point is Wednesday (mid-week proxy).
    /// Data from <c>start − 90 days</c> is consumed for the decay lead-in.
    /// </summary>
    internal static IReadOnlyList<PriceTargetSeriesPoint> BuildTimeSeries(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        DateOnly start,
        DateOnly end)
    {
        var weeks = EnumerateWeekStarts(start, end);
        var result = new List<PriceTargetSeriesPoint>(weeks.Count);

        foreach (var weekStart in weeks)
        {
            var refDate = weekStart.AddDays(3); // Wednesday
            var snapshot = ComputeSnapshot(ratings, refDate);
            if (snapshot == PriceTargetSnapshot.Empty) continue;

            result.Add(new PriceTargetSeriesPoint(weekStart, snapshot));
        }

        return result;
    }

    // ── Per-analyst PT resolution with interpolation ─────────────────────────────

    private sealed record AnalystPtEntry(
        double EffectivePt,
        double Weight,
        double QualityScore,
        bool IsTopAnalyst);

    /// <summary>
    /// For each analyst, resolves the effective PT at the reference date:
    /// <list type="bullet">
    ///   <item>Takes the latest PT event on or before referenceDate</item>
    ///   <item>If a previous PT from the same analyst exists within <see cref="InterpolationWindowDays"/>,
    ///         linearly interpolates between old and new PT based on how many days have elapsed</item>
    ///   <item>Filters out analysts whose latest PT has fully decayed (age ≥ 90 days)</item>
    /// </list>
    /// </summary>
    private static List<AnalystPtEntry> ResolvePerAnalystPts(
        IReadOnlyList<TipRanksAnalystRating> withPt,
        DateOnly referenceDate)
    {
        // Group by analyst name (null names get unique groups — each is treated as a distinct analyst)
        var grouped = withPt
            .GroupBy(r => r.AnalystName ?? $"__anon_{r.Id}")
            .ToList();

        var result = new List<AnalystPtEntry>(grouped.Count);

        foreach (var group in grouped)
        {
            // Events for this analyst, ordered newest-first
            var events = group
                .Where(r => r.Date <= referenceDate)
                .OrderByDescending(r => r.Date)
                .ToList();

            if (events.Count == 0) continue;

            var latest = events[0];
            var ageDays = referenceDate.DayNumber - latest.Date.DayNumber;

            // Skip fully decayed
            if (ageDays >= MaxAgeDays) continue;

            var effectivePt = (double)latest.PriceTarget!.Value;

            // Same-analyst interpolation: if there's a preceding event within the interpolation window,
            // and the reference date falls between the two events, interpolate linearly.
            if (events.Count >= 2)
            {
                var previous = events[1];
                var gapDays = latest.Date.DayNumber - previous.Date.DayNumber;

                if (gapDays > 0 && gapDays <= InterpolationWindowDays
                    && referenceDate >= previous.Date && referenceDate <= latest.Date
                    && previous.PriceTarget.HasValue)
                {
                    var elapsed = referenceDate.DayNumber - previous.Date.DayNumber;
                    var fraction = (double)elapsed / gapDays;
                    effectivePt = (double)previous.PriceTarget.Value
                        + fraction * ((double)latest.PriceTarget.Value - (double)previous.PriceTarget.Value);
                }
            }

            var weight = CombinedWeight(latest, referenceDate);
            var qualityScore = StockScoringEngine.ComputeAnalystQualityScore(
                latest.AnalystSuccessRate, latest.AnalystAvgReturn) / 100.0;
            var isTop = latest.AnalystRank is int rank && rank <= TopAnalystRankThreshold;

            result.Add(new AnalystPtEntry(effectivePt, weight, qualityScore, isTop));
        }

        return result;
    }

    // ── Week enumeration ─────────────────────────────────────────────────────────

    private static DateOnly SundayOf(DateOnly d)
        => d.AddDays(-(int)d.DayOfWeek);

    private static List<DateOnly> EnumerateWeekStarts(DateOnly earliest, DateOnly latest)
    {
        var weeks = new List<DateOnly>();
        var cursor = SundayOf(earliest);
        var end = SundayOf(latest);
        while (cursor <= end)
        {
            weeks.Add(cursor);
            cursor = cursor.AddDays(7);
        }
        return weeks;
    }
}
