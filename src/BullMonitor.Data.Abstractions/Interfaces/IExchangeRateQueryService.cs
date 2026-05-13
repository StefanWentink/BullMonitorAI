using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Pure read-only query service for exchange rate data.
/// Reads stored rates from the database — no external API calls.
/// </summary>
public interface IExchangeRateQueryService
{
    /// <summary>Returns the most recently stored rate record, or null if none exists.</summary>
    Task<ExchangeRateHistory?> GetLatestAsync(CancellationToken cancellationToken);

    /// <summary>Returns today's stored rate, or null if not yet synced.</summary>
    Task<ExchangeRateHistory?> GetTodayAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Returns the closest stored rate to 7 days ago and 30 days ago respectively.
    /// Either element may be null when insufficient history is stored.
    /// </summary>
    Task<(ExchangeRateHistory? Week1, ExchangeRateHistory? Month1)> GetHistoricalAnchorsAsync(CancellationToken cancellationToken);
}
