using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Service for importing stock prices from external providers
/// </summary>
public interface IPriceImportService
{
    Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken);

    Task<StockImportResult> UpdateAllLatestPrices(
        CancellationToken cancellationToken);

    /// <summary>
    /// Fetches the latest price for a benchmark symbol (SPY, XLK, …) directly via
    /// Yahoo Finance, bypassing TipRanks entirely. Benchmarks are not available on
    /// TipRanks and should never be routed through the primary provider.
    /// </summary>
    Task<StockImportResult> UpdateLatestBenchmarkPrice(
        string symbol,
        CancellationToken cancellationToken);

    /// <summary>
    /// Bulk-fills missing prices for all active stocks using Polygon.io grouped daily bars.
    /// One API call per missing trading day — fetches OHLCV for all US tickers in that day.
    /// Fills the gap between the oldest missing date across the portfolio and the latest trading day.
    /// </summary>
    Task<StockImportResult> BulkFillFromPolygon(CancellationToken cancellationToken);
}
