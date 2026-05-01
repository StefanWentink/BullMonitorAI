namespace BullMonitor.Mine.Abstractions.Edgar;

/// <summary>
/// Time series for a single XBRL concept (e.g. "Net Income", "EPS Diluted").
/// Data points are sorted ascending by <see cref="EdgarDataPoint.End"/> date.
/// </summary>
public sealed class EdgarConceptSeries
{
    /// <summary>XBRL concept name, e.g. "NetIncomeLoss".</summary>
    public required string Concept { get; init; }

    /// <summary>Human-readable label from EDGAR metadata, e.g. "Net Income (Loss)".</summary>
    public required string Label { get; init; }

    /// <summary>Reporting unit: "USD", "shares", "USD/shares", etc.</summary>
    public required string Unit { get; init; }

    /// <summary>All data points for this concept, sorted ascending by period-end date.</summary>
    public required IReadOnlyList<EdgarDataPoint> DataPoints { get; init; }

    /// <summary>
    /// Returns the most-recent annual (10-K) data point, or null if none is available.
    /// Useful for point-in-time scoring without double-counting interim quarters.
    /// </summary>
    public EdgarDataPoint? LatestAnnual =>
        DataPoints.LastOrDefault(p => string.Equals(p.FiscalPeriod, "FY", StringComparison.Ordinal)
                                   || string.Equals(p.Form, "10-K", StringComparison.Ordinal));

    /// <summary>Returns the most-recent data point regardless of form type.</summary>
    public EdgarDataPoint? Latest => DataPoints.Count > 0 ? DataPoints[^1] : null;
}
