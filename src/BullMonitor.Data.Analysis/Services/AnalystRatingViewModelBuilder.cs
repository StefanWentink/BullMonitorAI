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
/// </list>
/// </summary>
internal static class AnalystRatingViewModelBuilder
{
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
            RatingDate = r.Date,
            NewRating = r.NewRating,
            Action = r.Action,
            PriceTarget = r.PriceTarget,
            PreviousPriceTarget = r.PreviousPriceTarget,
            RatingScore = MapRatingScore(r.NewRating),
            IsPtRaise = isPtRaise,
            AnalystFirm = r.AnalystFirm,
            AnalystName = r.AnalystName,
            AnalystRank = r.AnalystRank,
            SuccessRate = r.AnalystSuccessRate,
            AvgReturn = r.AnalystAvgReturn,
            QualityScore = qualityScore,
            QualityWeight = ComputeWeight(r, today),
        };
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
        if (s.Contains("strong buy")) return 90;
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
        var ratingDt = r.Date.ToDateTime(TimeOnly.MinValue);
        var monthsOld = Math.Max(0, (refDateUtc - ratingDt).TotalDays / 30.44);
        var qFactor = StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) / 100.0;
        return qFactor * Math.Exp(-monthsOld / HalfLifeMonths);
    }
}
