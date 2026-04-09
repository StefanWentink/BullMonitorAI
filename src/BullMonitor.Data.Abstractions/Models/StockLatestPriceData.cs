using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Raw data bag returned from the database for a single active stock.
/// All rating snapshots are the latest available within the configured staleness window.
/// A null snapshot means no fresh data exists for that provider.
/// </summary>
public class StockLatestPriceData
{
    public required Stock Stock { get; init; }
    public DateTime? LatestPrice { get; init; }
}
