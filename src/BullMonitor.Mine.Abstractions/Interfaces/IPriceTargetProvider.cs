namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Provides analyst price target history from external data sources.
/// </summary>
public interface IPriceTargetProvider : IExternalDataProvider
{
    Task<PriceTargetResult> GetPriceTargetHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken);
}
