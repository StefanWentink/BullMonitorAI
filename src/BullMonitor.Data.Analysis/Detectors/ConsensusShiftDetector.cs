using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when the analyst buy-ratio in the latest consensus snapshots is meaningfully
/// higher than in the earlier snapshots (≥ 5 pp shift, ≥ 4 snapshots required).
/// </summary>
public sealed class ConsensusShiftDetector : ISignalDetector
{
    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var history = data.ConsensusHistory;
        if (history.Count < 4) return null;

        static double BuyRate(int buy, int hold, int sell)
        {
            var total = buy + hold + sell;
            return total == 0 ? 0.0 : (double)buy / total;
        }

        var n    = history.Count;
        var half = n / 2;
        var prevAvg   = history.Take(half).Average(s => BuyRate(s.BuyCount, s.HoldCount, s.SellCount));
        var recentAvg = history.Skip(n - half).Average(s => BuyRate(s.BuyCount, s.HoldCount, s.SellCount));

        var delta = recentAvg - prevAvg;
        if (delta < 0.05) return null;

        return new MomentumSignal(
            Type:     "ConsensusShift",
            Label:    $"Consensus \u2191 +{delta:P0}",
            Detail:   $"Analyst buy consensus rose {delta:P1} in the latest {half} vs. prior {half} snapshots.",
            Strength: Math.Min(delta * 600.0, 90.0),
            CssClass: "signal--consensus");
    }
}
