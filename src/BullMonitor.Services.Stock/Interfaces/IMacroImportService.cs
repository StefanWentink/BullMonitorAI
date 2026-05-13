namespace BullMonitor.Services.Stock.Interfaces;

public interface IMacroImportService
{
    /// <summary>Fetches the latest FRED observations and persists any new dates to the database.</summary>
    Task SyncAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Back-fills all three FRED series from <paramref name="years"/> years ago to today,
    /// inserting only dates not already in the database.
    /// </summary>
    Task SyncHistoryAsync(int years, CancellationToken cancellationToken);
}
