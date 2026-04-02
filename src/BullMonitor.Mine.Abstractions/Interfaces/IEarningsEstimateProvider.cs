namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Provides forward EPS estimates, EPS surprise history, and fundamental snapshot data.
/// </summary>
public interface IEarningsEstimateProvider : IExternalDataProvider
{
    Task<EarningsEstimateResult> GetEarningsEstimates(
        string symbol,
        CancellationToken cancellationToken);
}
