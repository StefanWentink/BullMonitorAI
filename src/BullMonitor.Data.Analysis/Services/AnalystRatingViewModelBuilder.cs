using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Maps <see cref="TipRanksAnalystRating"/> entities to presentation-ready viewmodels.
/// All domain calculations that were previously duplicated in the Angular frontend
/// are centralised here:
/// <list type="bullet">
///   <item><description>Rating → numeric score mapping</description></item>
///   <item><description>PT raise/lower classification</description></item>
///   <item><description>Analyst quality score (SR × AR formula)</description></item>
///   <item><description>Quality × time-decay weight</description></item>
///   <item><description>Weekly PT consensus series (simple + quality-weighted)</description></item>
/// </list>
/// </summary>
internal static class AnalystRatingViewModelBuilder
{
    private const int HardExpiryDays = 548; // 18 months
    private const double HalfLifeMonths = 6.0;

    // ── Public mapping API ────────────────────────────────────────────────────

    /// <summary>
    /// Projects a single <see cref="TipRanksAnalystRating"/> to a fully pre-computed
    /// <see cref="AnalystRatingViewModel"/>. <paramref name="today"/> is passed in so
    /// callers can reuse a single <c>DateOnly.FromDateTime(DateTime.UtcNow)</c> across a batch.
    /// </summary>
    public static AnalystRatingViewModel ToViewModel(TipRanksAnalystRating r, DateOnly today)
    {
        var qualityScore = (int)Math.Round(
            StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn));

        var isPtRaise = r.PreviousPriceTarget.HasValue && r.PriceTarget.HasValue
            ? r.PriceTarget > r.PreviousPriceTarget
            : (bool?)null;

        return new AnalystRatingViewModel
        {
            RatingDate          = r.RatingDate,
            NewRating           = r.NewRating,
            Action              = r.Action,
            PriceTarget         = r.PriceTarget,
            PreviousPriceTarget = r.PreviousPriceTarget,
            RatingScore         = MapRatingScore(r.NewRating),
            IsPtRaise           = isPtRaise,
            AnalystFirm         = r.AnalystFirm,
            AnalystName         = r.AnalystName,
            AnalystRank         = r.AnalystRank,
            SuccessRate         = r.AnalystSuccessRate,
            AvgReturn           = r.AnalystAvgReturn,
            QualityScore        = qualityScore,
            QualityWeight       = ComputeWeight(r, today),
        };
    }

    /// <summary>
    /// Builds the full weekly analyst PT consensus series from <paramref name="chartStart"/>
    /// through today. Starting from the price-history window boundary ensures the PT line
    /// covers the full chart from day one, even when no analyst ratings exist yet for early weeks
    /// (those weeks produce no data point and the frontend interpolates or leaves a gap).
    /// For each week the consensus is computed relative to that week's Wednesday reference point
    /// (not today) so historical weeks reflect the analysts' standing <em>at that time</em>,
    /// not discounted to the present.
    /// </summary>
    public static IReadOnlyList<AnalystPtSeriesPoint> BuildPtSeries(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        DateOnly chartStart)
    {
        var withPt = ratings
            .Where(r => r.PriceTarget != null && r.RatingDate != default)
            .ToList();

        if (withPt.Count == 0) return [];

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var weeks = EnumerateWeekStarts(chartStart, today);
        var points = new List<AnalystPtSeriesPoint>(weeks.Count);

        foreach (var wk in weeks)
        {
            // Mid-week proxy: Wednesday of this week.
            var wkRef           = wk.AddDays(3);
            var hardExpiryStart = wkRef.AddDays(-HardExpiryDays);

            var ptRatings = withPt
                .Where(r => r.RatingDate <= wkRef && r.RatingDate >= hardExpiryStart)
                .ToList();

            if (ptRatings.Count == 0) continue;

            var simple   = (decimal)(ptRatings.Sum(r => (double)r.PriceTarget!.Value) / ptRatings.Count);
            var totalW   = ptRatings.Sum(r => ComputeWeight(r, wkRef));
            var weighted = totalW > 0
                ? (decimal)(ptRatings.Sum(r => (double)r.PriceTarget!.Value * ComputeWeight(r, wkRef)) / totalW)
                : simple;

            points.Add(new AnalystPtSeriesPoint(wk, simple, weighted));
        }

        return points;
    }

    // ── Rating-score mapping ──────────────────────────────────────────────────

    /// <summary>
    /// Maps a TipRanks <c>newRating</c> string to a 0–100 integer scale so the
    /// frontend only needs to apply colour thresholds against a number.
    /// </summary>
    public static int? MapRatingScore(string? rating)
    {
        if (rating is null) return null;
        var s = rating.ToLowerInvariant().Trim();
        if (s.Contains("strong buy"))  return 90;
        if (s is "buy" or "outperform" or "overweight") return 70;
        if (s is "hold" or "neutral" or "equal-weight" or "market perform") return 50;
        if (s is "sell" or "underperform" or "underweight") return 25;
        if (s.Contains("strong sell")) return 10;
        return null;
    }

    // ── Weight calculation ────────────────────────────────────────────────────

    /// <summary>
    /// Analyst weight = quality factor × exponential time-decay (6-month half-life).
    /// Quality factor = <see cref="StockScoringEngine.ComputeAnalystQualityScore"/> / 100.
    /// </summary>
    internal static double ComputeWeight(TipRanksAnalystRating r, DateOnly refDate)
        => ComputeWeight(r, refDate.ToDateTime(TimeOnly.MinValue));

    private static double ComputeWeight(TipRanksAnalystRating r, DateTime refDateUtc)
    {
        var ratingDt   = r.RatingDate.ToDateTime(TimeOnly.MinValue);
        var monthsOld  = Math.Max(0, (refDateUtc - ratingDt).TotalDays / 30.44);
        var qFactor    = StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) / 100.0;
        return qFactor * Math.Exp(-monthsOld / HalfLifeMonths);
    }

    // ── Week enumeration ──────────────────────────────────────────────────────

    /// <summary>Returns the Sunday that starts the ISO week containing <paramref name="d"/>.</summary>
    private static DateOnly SundayOf(DateOnly d)
        => d.AddDays(-(int)d.DayOfWeek);

    private static List<DateOnly> EnumerateWeekStarts(DateOnly earliest, DateOnly today)
    {
        var weeks  = new List<DateOnly>();
        var cursor = SundayOf(earliest);
        var end    = SundayOf(today);
        while (cursor <= end)
        {
            weeks.Add(cursor);
            cursor = cursor.AddDays(7);
        }
        return weeks;
    }
}
