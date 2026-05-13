using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Weekly media coverage sentiment counts from TipRanks
/// <c>models.stocks_extra[symbol].news.mediaCoverage[]</c>.
/// Natural key: StockId + Date.
/// ~23 weeks (5 months) of history.
/// </summary>
public class TipRanksMediaCoverage : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    public int BuyCount { get; set; }
    public int NeutralCount { get; set; }
    public int SellCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
