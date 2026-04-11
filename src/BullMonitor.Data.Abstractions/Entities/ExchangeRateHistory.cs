namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>One persisted USD/EUR exchange rate per calendar day.</summary>
public class ExchangeRateHistory
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal UsdToEur { get; set; }
    public decimal EurToUsd { get; set; }
    public DateTime CreatedAt { get; set; }
}
