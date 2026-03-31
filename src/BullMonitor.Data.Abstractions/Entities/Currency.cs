namespace BullMonitor.Data.Abstractions.Entities;

public class Currency
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Symbol { get; set; }
    public int DecimalPlaces { get; set; } = 2;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public ICollection<StockMarket> StockMarkets { get; set; } = [];
    public ICollection<Stock> Stocks { get; set; } = [];
}
