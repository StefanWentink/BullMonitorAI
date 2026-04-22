using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when the TipRanks Smart Score improved within the latest 7-snapshot window.
/// Strength scales linearly with the delta (capped at 80).
/// </summary>
public sealed class SmartScoreLiftDetector : ISignalDetector
{
    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var current  = data.LatestTipRanks?.SmartScore;
        var baseline = data.OldestTipRanks?.SmartScore;
        if (current is null || baseline is null || current <= baseline) return null;

        var delta = current.Value - baseline.Value;
        var snapshots = data.TipRanksRatingHistory.Count;
        var windowLabel = snapshots > 1 ? $" over {snapshots}d" : string.Empty;

        return new MomentumSignal(
            Type:     "SmartScoreLift",
            Label:    $"SmartScore \u2191 {baseline}\u2192{current}",
            Detail:   $"TipRanks Smart Score improved {delta} point{(delta == 1 ? "" : "s")}{windowLabel} \u2014 algorithmic conviction rising.",
            Strength: Math.Min(delta * 20.0, 80.0),
            CssClass: "signal--smart-score");
    }
}
