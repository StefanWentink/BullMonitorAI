using BullMonitor.Mine.Abstractions.Interfaces;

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
public class PriceTargetResult : ProviderJsonResult, IProviderResultFactory<PriceTargetResult>
{
    public List<PriceTargetSnapshot> History { get; init; } = [];

    public static PriceTargetResult CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}
