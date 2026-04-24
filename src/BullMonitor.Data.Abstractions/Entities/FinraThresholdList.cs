using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One FINRA <c>thresholdList</c> record per stock per daily trade date.
/// A stock appears on the threshold list when it has had ≥10,000 shares of aggregate
/// fails-to-deliver and ≥0.5% of shares outstanding for 5+ consecutive settlement days.
/// Mandatory broker close-out is triggered within 13 consecutive settlement days.
/// Rows are append-only; historical records are never overwritten.
/// </summary>
public class FinraThresholdList : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Daily trade date published by FINRA for this threshold record.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Calendar date on which BullMonitor synced this record.</summary>
    public DateOnly SyncDate { get; set; }

    // ── Flags ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// "R" when subject to mandatory close-out under Reg SHO Rule 203(b)(3) —
    /// aggregate FTD ≥10,000 shares AND ≥0.5% of shares outstanding for 5+ settlement days.
    /// Null when not applicable for this date.
    /// </summary>
    public string? RegShoThresholdFlag { get; set; }

    /// <summary>
    /// "NR" when subject to mandatory close-out under FINRA Rule 4320.
    /// Null when not applicable for this date.
    /// </summary>
    public string? Rule4320Flag { get; set; }

    /// <summary>Combined flag from FINRA: "R" = Reg SHO threshold, "NR" = Rule 4320.</summary>
    public string? ThresholdListFlag { get; set; }

    /// <summary>Market class code from FINRA (e.g. "U" = OTC Bulletin Board).</summary>
    public string? MarketClassCode { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────

    public virtual Stock? Stock { get; set; }
}
