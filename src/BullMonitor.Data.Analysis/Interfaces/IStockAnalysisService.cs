using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

public interface IStockAnalysisService
{
    /// <summary>
    /// Returns all active stocks ranked by OverallScore descending.
    /// Stocks with no data across all providers are included but sorted last.
    /// </summary>
    /// <param name="referenceDate">Reference date. Defaults to today (UTC) when null.</param>
    Task<List<StockAnalysisResult>> GetRankedStocks(DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the full analysis for a single stock, or null when the stock is not found.
    /// </summary>
    /// <param name="referenceDate">Reference date. Defaults to today (UTC) when null.</param>
    Task<StockAnalysisResult?> GetStockAnalysis(string symbol, DateOnly? referenceDate, CancellationToken cancellationToken);
}
