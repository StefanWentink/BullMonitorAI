using BullMonitor.Mine.Abstractions.Fred;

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

    /// <summary>Reads the most-recent stored observation per series and returns the computed regime.</summary>
    Task<MacroRegimeResult?> GetRegimeAsync(CancellationToken cancellationToken);
}
