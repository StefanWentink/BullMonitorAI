using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when high-quality analysts (quality score ≥ 60) raised price targets faster
/// in the last 30 days than in the prior 30–90 day window (≥ 4% acceleration).
/// </summary>
public sealed class PtVelocityDetector : ISignalDetector
{
    private const double QualityThreshold  = 60.0;
    private const double VelocityThreshold = 0.04; // 4 % lift
    private const int    MinRecentRatings  = 2;

    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var cutoff30d = referenceDate.AddDays(-30);
        var cutoff90d = referenceDate.AddDays(-90);

        var recentPts = data.AnalystRatings
            .Where(r => r.RatingDate >= cutoff30d
                     && r.PriceTarget.HasValue
                     && StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= QualityThreshold)
            .Select(r => (double)r.PriceTarget!.Value)
            .ToList();

        var previousPts = data.AnalystRatings
            .Where(r => r.RatingDate < cutoff30d && r.RatingDate >= cutoff90d
                     && r.PriceTarget.HasValue
                     && StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= QualityThreshold)
            .Select(r => (double)r.PriceTarget!.Value)
            .ToList();

        if (recentPts.Count < MinRecentRatings || previousPts.Count == 0) return null;

        var avgRecent = recentPts.Average();
        var avgPrev   = previousPts.Average();
        if (avgPrev <= 0) return null;

        var velocity = (avgRecent - avgPrev) / avgPrev;
        if (velocity < VelocityThreshold) return null;

        return new MomentumSignal(
            Type:     "PtVelocity",
            Label:    $"PT Velocity +{velocity:P0}",
            Detail:   $"Quality analysts raised price targets by {velocity:P1} in the last 30 days vs. prior period.",
            Strength: Math.Min(velocity * 500.0, 90.0),
            CssClass: "signal--pt-velocity");
    }
}
