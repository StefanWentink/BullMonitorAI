namespace BullMonitor.Mine.Abstractions.Fred;

/// <summary>
/// Aggregate macro-regime snapshot derived from three FRED series:
/// T10Y2Y (yield curve spread), FEDFUNDS (Fed rate), VIXCLS (fear index).
/// Each series also includes a 90-day trend for sparkline rendering.
/// </summary>
public sealed class MacroRegimeResult
{
    /// <summary>Green, Amber, or Red based on how many signals are bearish.</summary>
    public string RegimeLabel { get; init; } = "Unknown";

    /// <summary>Number of bearish signals (0–3). ≥2 → Red, 1 → Amber, 0 → Green.</summary>
    public int BearishSignalCount { get; init; }

    // ── T10Y2Y ────────────────────────────────────────────────────────────────
    /// <summary>10-year minus 2-year yield spread. Negative = inverted curve.</summary>
    public double? YieldCurveSpread { get; init; }
    public DateOnly? YieldCurveDate { get; init; }
    /// <summary>Last 90 days of T10Y2Y observations, oldest first — for sparkline rendering.</summary>
    public IReadOnlyList<MacroObservationPoint> YieldCurveTrend { get; init; } = [];

    // ── FEDFUNDS ──────────────────────────────────────────────────────────────
    /// <summary>Effective Federal Funds Rate.</summary>
    public double? FedFundsRate { get; init; }
    public DateOnly? FedFundsDate { get; init; }
    /// <summary>Last 90 days of FEDFUNDS observations, oldest first — for sparkline rendering.</summary>
    public IReadOnlyList<MacroObservationPoint> FedFundsTrend { get; init; } = [];

    // ── VIXCLS ────────────────────────────────────────────────────────────────
    /// <summary>CBOE Volatility Index closing value.</summary>
    public double? VixClose { get; init; }
    public DateOnly? VixDate { get; init; }
    /// <summary>Last 90 days of VIXCLS observations, oldest first — for sparkline rendering.</summary>
    public IReadOnlyList<MacroObservationPoint> VixTrend { get; init; } = [];

    public DateTimeOffset FetchedAt { get; init; } = DateTimeOffset.UtcNow;
}
