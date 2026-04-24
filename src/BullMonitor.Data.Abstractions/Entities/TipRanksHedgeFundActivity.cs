using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per stock per reporting quarter from TipRanks stock-hedge-funds.
/// Natural key: StockId + Date.  New quarters are appended; old rows are preserved.
/// </summary>
public class TipRanksHedgeFundActivity : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>End-of-quarter date for this snapshot.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Number of hedge funds holding the stock.</summary>
    public int? TotalHolders { get; set; }

    /// <summary>Change in holder count vs. prior quarter (+/−).</summary>
    public int? HoldersChange { get; set; }

    /// <summary>Total shares held by all hedge funds.</summary>
    public long? TotalShares { get; set; }

    /// <summary>Change in total shares vs. prior quarter.</summary>
    public long? SharesChange { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
