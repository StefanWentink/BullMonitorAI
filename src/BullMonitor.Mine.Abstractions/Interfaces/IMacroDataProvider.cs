using BullMonitor.Mine.Abstractions.Fred;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Fetches the latest macro indicator observations from an external source (e.g. FRED).
/// Universe-level — not per-stock symbol.
/// </summary>
public interface IMacroDataProvider
{
    Task<MacroRegimeResult?> GetLatestAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Fetches all available observations for a single FRED series from <paramref name="startDate"/> to now.
    /// Returns observations in ascending date order. "." (unpublished) values are excluded.
    /// </summary>
    Task<IReadOnlyList<FredObservation>> FetchSeriesAsync(
        string seriesId,
        DateOnly startDate,
        CancellationToken cancellationToken);
}
