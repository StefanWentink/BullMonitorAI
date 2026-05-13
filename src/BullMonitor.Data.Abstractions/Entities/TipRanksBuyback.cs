using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Quarterly buyback amount from TipRanks <c>models.stocks_extra[symbol].buyback[]</c>.
/// Natural key: StockId + Date.
/// Up to 49 quarters (12+ years) of history.
/// </summary>
public class TipRanksBuyback : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Buyback amount in USD for the quarter.</summary>
    public decimal Value { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
