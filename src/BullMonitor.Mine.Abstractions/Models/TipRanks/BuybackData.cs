namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Quarterly buyback amount from TipRanks stock-buybacks tab.
/// Source: <c>models.stocks_extra[n].buyback[]</c>.
/// </summary>
public sealed class BuybackData
{
    public DateOnly Date { get; init; }
    public decimal Value { get; init; }
}
