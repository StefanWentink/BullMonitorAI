using BullMonitor.Mine.Abstractions.Fred;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Pure read-only query service for macro regime data.
/// Reads stored FRED observations from the database and computes the regime label —
/// no external API calls.
/// </summary>
public interface IMacroRegimeQueryService
{
    /// <summary>
    /// Reads the most-recent stored observation per FRED series and returns the computed regime.
    /// Returns null when no observations are stored.
    /// </summary>
    Task<MacroRegimeResult?> GetRegimeAsync(CancellationToken cancellationToken);
}
