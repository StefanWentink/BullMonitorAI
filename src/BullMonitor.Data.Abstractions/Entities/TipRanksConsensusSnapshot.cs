using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per stock per week per analyst series from TipRanks
/// <c>models.stocks_extra[symbol].analysts.consensus.month.all[]</c> and <c>.best[]</c>.
/// Natural key: StockId + Date + IsTopAnalysts.
/// New snapshots are appended on each sync; existing rows are never touched.
/// </summary>
public class TipRanksConsensusSnapshot : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>
    /// <c>false</c> = all covering analysts ("all" series).
    /// <c>true</c>  = top-ranked analysts only ("best" series).
    /// </summary>
    public bool IsTopAnalysts { get; set; }

    public int BuyCount { get; set; }
    public int HoldCount { get; set; }
    public int SellCount { get; set; }
    public int StrongBuyCount { get; set; }
    public int StrongSellCount { get; set; }

    public string? ConsensusRating { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
