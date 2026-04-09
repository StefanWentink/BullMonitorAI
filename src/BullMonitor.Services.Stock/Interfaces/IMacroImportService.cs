using BullMonitor.Mine.Abstractions.Fred;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IMacroImportService
{
    /// <summary>Fetches the latest FRED observations and persists any new dates to the database.</summary>
    Task SyncAsync(CancellationToken cancellationToken);

    /// <summary>Reads the most-recent stored observation per series and returns the computed regime.</summary>
    Task<MacroRegimeResult?> GetRegimeAsync(CancellationToken cancellationToken);
}
