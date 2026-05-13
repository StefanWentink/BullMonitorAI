namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Daily options-flow snapshot from TipRanks stock-options-activity.
/// Put/call ratio and volume totals are computed from <b>unusual option trades only</b> (~50 contracts),
/// NOT full market volumes.
/// </summary>
public sealed class OptionsActivityData
{
    public required string Symbol { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>Put/call volume ratio from unusual trades only. Ratio &gt; 1 = bearish skew in unusual activity.</summary>
    public double? PutCallRatio { get; init; }

    /// <summary>Aggregate call volume from unusual option trades only.</summary>
    public long? CallVolume { get; init; }

    /// <summary>Aggregate put volume from unusual option trades only.</summary>
    public long? PutVolume { get; init; }

    /// <summary>Average implied volatility across unusual contracts (fraction).</summary>
    public double? ImpliedVolatility { get; init; }
}
