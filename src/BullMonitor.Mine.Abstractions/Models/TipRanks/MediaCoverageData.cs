namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Weekly media coverage sentiment counts from TipRanks stock-news tab.
/// Source: <c>models.stocks_extra[n].news.mediaCoverage[]</c>.
/// </summary>
public sealed class MediaCoverageData
{
    public DateOnly Date { get; init; }
    public int BuyCount { get; init; }
    public int NeutralCount { get; init; }
    public int SellCount { get; init; }
}
