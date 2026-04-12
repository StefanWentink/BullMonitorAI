namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Quarterly snapshot of hedge-fund holdings for a single stock from TipRanks.
/// Accumulates over time; each quarter produces a new row.
/// </summary>
public sealed class HedgeFundActivityData
{
    public required string Symbol { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>Number of hedge funds holding the stock at the end of the quarter.</summary>
    public int? TotalHolders { get; init; }

    /// <summary>Change in holder count vs. the prior quarter (positive = more funds buying).</summary>
    public int? HoldersChange { get; init; }

    /// <summary>Total shares held by hedge funds (sum across all holders).</summary>
    public long? TotalShares { get; init; }

    /// <summary>Change in total shares held vs. the prior quarter.</summary>
    public long? SharesChange { get; init; }
}
