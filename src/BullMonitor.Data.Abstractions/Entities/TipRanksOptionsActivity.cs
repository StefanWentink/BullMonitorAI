using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily options-flow snapshot from TipRanks stock-options-activity.
/// Natural key: StockId + Date.  New dates are appended; old rows are preserved.
/// <para>
/// ⚠ Volumes are aggregated from <b>unusual option trades only</b> (~50 contracts),
/// NOT full market volumes. The put/call ratio reflects unusual-activity skew, not total market sentiment.
/// </para>
/// </summary>
public class TipRanksOptionsActivity : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Put/call volume ratio computed from unusual trades only. Ratio &gt; 1 = bearish skew in unusual activity.</summary>
    public double? PutCallRatio { get; set; }

    /// <summary>Aggregate call volume from unusual option trades only — not full market volume.</summary>
    public long? CallVolume { get; set; }

    /// <summary>Aggregate put volume from unusual option trades only — not full market volume.</summary>
    public long? PutVolume { get; set; }

    /// <summary>Average implied volatility across unusual contracts (fraction).</summary>
    public double? ImpliedVolatility { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
