using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily options-flow snapshot from TipRanks stock-options-activity.
/// Natural key: StockId + Date.  New dates are appended; old rows are preserved.
/// </summary>
public class TipRanksOptionsActivity : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Put/call volume ratio. Ratio &gt; 1 = bearish skew.</summary>
    public double? PutCallRatio { get; set; }

    public long? CallVolume { get; set; }
    public long? PutVolume { get; set; }

    /// <summary>Average implied volatility across all contracts (fraction).</summary>
    public double? ImpliedVolatility { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
