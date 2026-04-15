namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// One FINRA <c>thresholdList</c> record for a single symbol / trade date.
/// A stock appears here when it has aggregate fails-to-deliver ≥10,000 shares
/// and ≥0.5% of shares outstanding for 5+ consecutive settlement days.
/// Mandatory broker close-out is triggered after 13 consecutive settlement days.
/// </summary>
public sealed class FinraThresholdListData
{
    public required string Symbol { get; init; }

    /// <summary>Daily trade date this threshold record was published.</summary>
    public DateOnly TradeDate { get; init; }

    /// <summary>"R" when subject to mandatory close-out under Reg SHO Rule 203(b)(3). Null otherwise.</summary>
    public string? RegShoThresholdFlag { get; init; }

    /// <summary>"NR" when subject to mandatory close-out under FINRA Rule 4320. Null otherwise.</summary>
    public string? Rule4320Flag { get; init; }

    /// <summary>Combined flag: "R" = Reg SHO threshold, "NR" = Rule 4320.</summary>
    public string? ThresholdListFlag { get; init; }

    /// <summary>Market class code from FINRA (e.g. "U" = OTC Bulletin Board).</summary>
    public string? MarketClassCode { get; init; }
}
