namespace BullMonitor.Data.Abstractions.Entities;

public class StockMarket
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Country { get; set; }
    public required string TimeZone { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int DefaultCurrencyId { get; set; }
    public Currency DefaultCurrency { get; set; } = null!;

    public ICollection<Stock> Stocks { get; set; } = [];
}
