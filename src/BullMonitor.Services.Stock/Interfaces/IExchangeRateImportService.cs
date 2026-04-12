using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IExchangeRateImportService
{
    /// <summary>
    /// Ensures today's USD/EUR rate is in the database.
    /// Fetches from open.er-api.com only when today's record is absent.
    /// Returns the rate for today (either existing or newly inserted).
    /// </summary>
    Task<ExchangeRateHistory?> SyncTodayAsync(CancellationToken cancellationToken);

    /// <summary>Returns the most recently stored rate record.</summary>
    Task<ExchangeRateHistory?> GetLatestAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Returns the closest stored rate to 7 days ago and 30 days ago respectively.
    /// Either element may be null when insufficient history is stored.
    /// </summary>
    Task<(ExchangeRateHistory? Week1, ExchangeRateHistory? Month1)> GetHistoricalAnchorsAsync(CancellationToken cancellationToken);
}
