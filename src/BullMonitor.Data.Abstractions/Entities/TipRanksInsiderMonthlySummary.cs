using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Pre-computed monthly insider trading aggregate from TipRanks
/// <c>models.stocks_extra[symbol].insiders.transactions[]</c>.
/// Natural key: StockId + Date.
/// Contains dollar amounts and informative/uninformative breakdown not available on individual transactions.
/// </summary>
public class TipRanksInsiderMonthlySummary : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    public int BuyCount { get; set; }
    public int SellCount { get; set; }

    /// <summary>Aggregate dollar value of insider buys (thousands).</summary>
    public long BuyAmount { get; set; }

    /// <summary>Aggregate dollar value of insider sells (thousands).</summary>
    public long SellAmount { get; set; }

    public int InformativeBuyCount { get; set; }
    public int InformativeSellCount { get; set; }
    public long InformativeBuyAmount { get; set; }
    public long InformativeSellAmount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
