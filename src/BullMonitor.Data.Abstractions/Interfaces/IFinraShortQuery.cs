namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Combined freshness result for FINRA short-interest and short-volume-daily data.
/// </summary>
/// <param name="ShortInterestIsFresh"><see langword="true"/> when short-interest data exists within the threshold window.</param>
/// <param name="LatestShortVolumeDailyDate">The most recent <c>TradeDate</c> stored for short-volume-daily, or <see langword="null"/> if none.</param>
public readonly record struct FinraShortFreshness(bool ShortInterestIsFresh, DateOnly? LatestShortVolumeDailyDate);

/// <summary>
/// Single query service that checks freshness of both FINRA short-interest
/// and short-volume-daily data for a given stock.
/// </summary>
public interface IFinraShortQuery
{
    /// <summary>
    /// Returns combined freshness info: whether SI data exists on or after
    /// <paramref name="siThreshold"/> and the latest SVR <c>TradeDate</c>.
    /// </summary>
    Task<FinraShortFreshness> GetFreshness(int stockId, DateOnly siThreshold, CancellationToken cancellationToken);
}
