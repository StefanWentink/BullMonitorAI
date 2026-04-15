namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Read-only queries specific to the FINRA threshold-list table.
/// </summary>
public interface IFinraThresholdListQueryService
{
    /// <summary>Returns the most recent trade date stored, or <see langword="null"/> if the table is empty.</summary>
    Task<DateOnly?> GetLatestTradeDate(CancellationToken cancellationToken);

    /// <summary>Returns <see langword="true"/> when a row already exists for the given stock / trade date pair.</summary>
    Task<bool> HasTradeDate(int stockId, DateOnly tradeDate, CancellationToken cancellationToken);
}
