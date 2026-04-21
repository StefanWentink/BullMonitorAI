namespace BullMonitor.Mine.Abstractions.Fred;

/// <summary>
/// Aggregate macro-regime snapshot derived from three FRED series:
/// T10Y2Y (yield curve spread), FEDFUNDS (Fed rate), VIXCLS (fear index).
/// Each series also includes a 90-day trend for sparkline rendering and
/// a pre-computed 30-day delta with directional signal so clients need no domain logic.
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
    /// <summary>30-day change in yield curve spread. Positive = steepening = bullish.</summary>
    public double? YieldCurveDelta { get; init; }
    /// <summary>"positive" when YieldCurveDelta is rising; "negative" when falling; empty when flat or unavailable.</summary>
    public string YieldCurveSignal { get; init; } = string.Empty;

    // ── FEDFUNDS ──────────────────────────────────────────────────────────────
    /// <summary>Effective Federal Funds Rate.</summary>
    public double? FedFundsRate { get; init; }
    public DateOnly? FedFundsDate { get; init; }
    /// <summary>Last 90 days of FEDFUNDS observations, oldest first — for sparkline rendering.</summary>
    public IReadOnlyList<MacroObservationPoint> FedFundsTrend { get; init; } = [];
    /// <summary>30-day change in the Fed Funds rate. Negative = cutting = bullish.</summary>
    public double? FedFundsDelta { get; init; }
    /// <summary>"positive" when FedFundsDelta is falling (cutting); "negative" when rising; empty when flat or unavailable.</summary>
    public string FedFundsSignal { get; init; } = string.Empty;

    // ── VIXCLS ────────────────────────────────────────────────────────────────
    /// <summary>CBOE Volatility Index closing value.</summary>
    public double? VixClose { get; init; }
    public DateOnly? VixDate { get; init; }
    /// <summary>Last 90 days of VIXCLS observations, oldest first — for sparkline rendering.</summary>
    public IReadOnlyList<MacroObservationPoint> VixTrend { get; init; } = [];
    /// <summary>30-day change in VIX. Negative = fear subsiding = bullish.</summary>
    public double? VixDelta { get; init; }
    /// <summary>"positive" when VixDelta is falling (calming); "negative" when rising; empty when flat or unavailable.</summary>
    public string VixSignal { get; init; } = string.Empty;

    public DateTimeOffset FetchedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Computes the 30-day delta across a trend series (last value − value ~30 observations ago).
    /// Returns null when fewer than 2 observations are available.
    /// </summary>
    public static double? TrendDelta(IReadOnlyList<MacroObservationPoint> trend)
    {
        if (trend.Count < 2) return null;
        var last = trend[trend.Count - 1].Value;
        var ago  = trend[Math.Max(0, trend.Count - 31)].Value;
        return last - ago;
    }

    /// <summary>
    /// Maps a trend delta to a CSS signal class.
    /// <paramref name="goodIfUp"/> = true for yield curve (steepening is bullish);
    /// false for Fed Funds and VIX (rising is bearish).
    /// </summary>
    public static string DeltaSignal(double? delta, bool goodIfUp)
    {
        if (delta is null or 0.0) return string.Empty;
        return (delta > 0) == goodIfUp ? "positive" : "negative";
    }
}
