namespace BullMonitor.Mine.Polygon.Providers;

/// <summary>
/// Fetches grouped daily OHLCV bars for all US stocks from Polygon.io.
/// One API call → all tickers for a given trading date.
/// </summary>
public interface IPolygonGroupedDailyProvider
{
    /// <summary>
    /// Fetches OHLCV bars for all US stocks on the specified date.
    /// Returns null when the API key is missing or the request fails.
    /// </summary>
    Task<PolygonGroupedDailyResult?> GetGroupedDaily(DateOnly date, CancellationToken cancellationToken);
}
