using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Detectors;

/// <summary>
/// Fires when FINRA short interest is declining (≥ 5 % drop) while meaningful squeeze
/// fuel remains (float short ≥ 8 % or days-to-cover ≥ 4).
/// </summary>
public sealed class ShortSqueezeDetector : ISignalDetector
{
    public MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate)
    {
        var changePercent = data.LatestFinraShortInterest?.ChangePercent;
        if (changePercent is null || changePercent >= -5.0m) return null;

        var shortPercent = data.LatestTipRanks?.ShortInterestPercent;
        var daysToCover  = data.LatestFinraShortInterest?.DaysToCoverQuantity
                           ?? (data.LatestTipRanks?.ShortRatioDays is double d ? (decimal)d : null);

        if ((shortPercent is null || shortPercent < 0.08m)
         && (daysToCover  is null || daysToCover  < 4))
            return null;

        var absChange = Math.Abs((double)changePercent.Value);

        return new MomentumSignal(
            Type:     "ShortSqueeze",
            Label:    $"Squeeze \u2191 -{absChange:F0}% SI",
            Detail:   $"Short interest falling {absChange:F1}% with elevated float short \u2014 squeeze dynamics building.",
            Strength: Math.Min(absChange * 4.0, 90.0),
            CssClass: "signal--squeeze");
    }
}
