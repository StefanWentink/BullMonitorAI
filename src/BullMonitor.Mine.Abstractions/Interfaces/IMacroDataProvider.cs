using BullMonitor.Mine.Abstractions.Fred;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Fetches the latest macro indicator observations from an external source (e.g. FRED).
/// Universe-level — not per-stock symbol.
/// </summary>
public interface IMacroDataProvider
{
    Task<MacroRegimeResult?> GetLatestAsync(CancellationToken cancellationToken);
}
