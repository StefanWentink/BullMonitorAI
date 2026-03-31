namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// A single point-in-time analyst price target consensus snapshot.
/// </summary>
public class PriceTargetSnapshot
{
    public DateTime Date { get; init; }
    public decimal? PriceTarget { get; init; }
    public decimal? AveragePriceTarget { get; init; }
    public decimal? LowPriceTarget { get; init; }
    public decimal? HighPriceTarget { get; init; }
    public int? NumberOfAnalysts { get; init; }
}

/// <summary>
/// Result wrapper for price target history queries.
/// </summary>
public class PriceTargetResult : ProviderResult
{
    public List<PriceTargetSnapshot> History { get; init; } = [];
}
