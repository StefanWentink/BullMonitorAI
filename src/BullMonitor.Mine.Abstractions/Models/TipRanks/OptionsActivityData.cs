namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Daily options-flow snapshot from TipRanks stock-options-activity.
/// Put/call ratio and volume totals are stored per calendar date.
/// </summary>
public sealed class OptionsActivityData
{
    public required string Symbol { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>Put/call volume ratio for the day. Ratio &gt; 1 = bearish skew.</summary>
    public double? PutCallRatio { get; init; }

    public long? CallVolume { get; init; }
    public long? PutVolume { get; init; }

    /// <summary>Average implied volatility across all contracts for the day (fraction).</summary>
    public double? ImpliedVolatility { get; init; }
}
