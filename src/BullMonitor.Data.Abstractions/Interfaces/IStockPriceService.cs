using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockPriceService
{
    Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken);
    Task<StockPrice?> GetForStockOnDate(int stockId, DateOnly date, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the most recent <paramref name="maxCount"/> daily price records for a stock,
    /// ordered most-recent-first.  Used for sell-signal price-drop detection and P&amp;L trends.
    /// </summary>
    Task<List<StockPrice>> GetRecentForStock(int stockId, int maxCount, CancellationToken cancellationToken);
}
