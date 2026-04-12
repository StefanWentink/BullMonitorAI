using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

public interface IStockAnalysisService
{
    /// <summary>
    /// Returns all active stocks ranked by OverallScore descending.
    /// Stocks with no data across all providers are included but sorted last.
    /// </summary>
    /// <param name="referenceDate">Reference date. Defaults to today (UTC) when null.</param>
    Task<List<StockSummaryResult>> GetRankedStocks(DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>Returns the full analysis for a single stock by symbol, or null when not found.</summary>
    Task<StockDetailResult?> GetStockAnalysis(string symbol, DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>Returns the full analysis for a single stock by integer ID, or null when not found.</summary>
    Task<StockDetailResult?> GetStockAnalysis(int stockId, DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns up to <paramref name="topN"/> active stocks ranked by OverallScore improvement
    /// over the last <paramref name="lookbackDays"/> calendar days.
    /// Only stocks with TipRanks data in both the current and historical snapshot are considered.
    /// </summary>
    Task<List<StockRiserResult>> GetRisers(DateOnly? referenceDate, int lookbackDays, int topN, CancellationToken cancellationToken);
}
