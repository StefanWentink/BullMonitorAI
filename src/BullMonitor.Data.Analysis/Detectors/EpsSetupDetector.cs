using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when the most recent quarter beat the consensus EPS estimate.
/// Strength scales with surprise magnitude, beat consistency across last 4 quarters,
/// and whether the surprise is improving vs. the prior quarter.
/// </summary>
public sealed class EpsSetupDetector : ISignalDetector
{
    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var history = data.EarningsHistory;

        var latest = history.FirstOrDefault(
            e => e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsEstimate != 0);

        if (latest is null || latest.EpsActual <= latest.EpsEstimate) return null;

        var surprise = latest.EpsSurprisePercent
            ?? (latest.EpsActual!.Value - latest.EpsEstimate!.Value) / Math.Abs(latest.EpsEstimate!.Value);

        var recent4    = history.Take(4).ToList();
        var beatCount  = recent4.Count(e =>
            e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsActual > e.EpsEstimate);

        var prior = history.Skip(1).FirstOrDefault(
            e => e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsEstimate != 0);
        var improving = prior?.EpsSurprisePercent.HasValue == true
            && surprise > prior.EpsSurprisePercent!.Value;

        var strengthFromSurprise = Math.Min(Math.Abs(surprise) * 150.0, 60.0);
        var strengthFromBeats    = beatCount * 5.0;
        var strengthFromTrend    = improving ? 10.0 : 0.0;
        var strength             = Math.Min(strengthFromSurprise + strengthFromBeats + strengthFromTrend, 90.0);

        if (strength < 20) return null;

        var beatLabel  = beatCount > 1 ? $" \u00d7{beatCount}/4" : string.Empty;
        var trendLabel = improving ? " \u2191" : string.Empty;

        return new MomentumSignal(
            Type:     "EpsSetup",
            Label:    $"EPS +{surprise:P0}{beatLabel}{trendLabel}",
            Detail:   $"Latest quarter beat consensus by {surprise:P1}{(improving ? ", improving vs. prior quarter" : "")}. {beatCount}/4 recent quarters beat estimates.",
            Strength: strength,
            CssClass: "signal--eps");
    }
}
