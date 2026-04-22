using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when the Zacks quantitative rank improved (lower number = better) within the 7-snapshot window.
/// Strength scales with rank-step improvement (capped at 100).
/// </summary>
public sealed class ZacksRankDetector : ISignalDetector
{
    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var current  = data.LatestZacks?.ZacksRank;
        var baseline = data.OldestZacks?.ZacksRank;
        if (current is null || baseline is null || current >= baseline) return null;

        var delta = baseline.Value - current.Value;
        var snapshots = data.ZacksRatingHistory.Count;
        var windowLabel = snapshots > 1 ? $" over {snapshots}d" : string.Empty;

        return new MomentumSignal(
            Type:     "ZacksRankImproved",
            Label:    $"Zacks {baseline}\u2192{current} \u2191",
            Detail:   $"Zacks rank improved {delta} step{(delta == 1 ? "" : "s")}{windowLabel} from {baseline} to {current} (1\u00a0=\u00a0Strong Buy).",
            Strength: Math.Min(delta * 25.0, 100.0),
            CssClass: "signal--zacks");
    }
}
