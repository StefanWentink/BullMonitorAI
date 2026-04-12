using BullMonitor.Mine.Abstractions.TipRanks;

namespace BullMonitor.Services.Stock.Interfaces;

public interface ITipRanksTimeSeriesService
{
    /// <summary>
    /// Appends any new time-series rows from <paramref name="data"/> for the given stock.
    /// Existing rows (identified by their natural keys) are never modified.
    /// </summary>
    Task SyncAsync(TipRanksData data, int stockId, CancellationToken cancellationToken);
}
