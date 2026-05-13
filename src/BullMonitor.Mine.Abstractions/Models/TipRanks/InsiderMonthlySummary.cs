namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Pre-computed monthly insider trading aggregate with informative/uninformative breakdown.
/// Source: <c>models.stocks_extra[n].insiders.transactions[]</c> on the stock-insider-trading tab.
/// Dollar amounts and informative breakdown are only available here — not derivable from individual transactions.
/// </summary>
public sealed class InsiderMonthlySummary
{
    public DateOnly Date { get; init; }
    public int BuyCount { get; init; }
    public int SellCount { get; init; }
    public long BuyAmount { get; init; }
    public long SellAmount { get; init; }
    public int InformativeBuyCount { get; init; }
    public int InformativeSellCount { get; init; }
    public long InformativeBuyAmount { get; init; }
    public long InformativeSellAmount { get; init; }
}
