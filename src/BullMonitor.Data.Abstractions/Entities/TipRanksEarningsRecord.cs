using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per stock per fiscal quarter.  Natural key: StockId + FiscalYear + FiscalQuarter.
/// Records are only added, never overwritten — historical quarters remain intact across syncs.
/// </summary>
public class TipRanksEarningsRecord : IStockIdEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public int FiscalYear { get; set; }

    /// <summary>1 = Q1, 2 = Q2, 3 = Q3, 4 = Q4.</summary>
    public int FiscalQuarter { get; set; }

    /// <summary>Actual earnings report date (reported date). Null for future / unconfirmed quarters. Stored in DB as <c>ReportedDate</c>.</summary>
    public DateOnly? Date { get; set; }

    public double? EpsEstimate { get; set; }
    public double? EpsActual { get; set; }

    /// <summary>(Actual − Estimate) / |Estimate|.  Positive = beat.</summary>
    public double? EpsSurprisePercent { get; set; }

    /// <summary>Analyst consensus revenue estimate (USD).</summary>
    public double? RevenueEstimate { get; set; }
    public double? RevenueActual { get; set; }

    /// <summary>(Actual − Estimate) / |Estimate|.  Positive = beat.</summary>
    public double? RevenueSurprisePercent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
