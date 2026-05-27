using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Weekly snapshot of consensus estimate for a future quarter.
/// Natural key: StockId + FiscalYear + FiscalQuarter + SnapshotDate.
/// Enables computation of estimate revision velocity (how fast consensus is moving).
/// Only stored for quarters that have not yet reported (EpsActual is null).
/// </summary>
public class TipRanksEstimateRevision : IStockIdEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public int FiscalYear { get; set; }

    /// <summary>1 = Q1, 2 = Q2, 3 = Q3, 4 = Q4.</summary>
    public int FiscalQuarter { get; set; }

    /// <summary>Date this snapshot was captured (typically the sync date, truncated to Monday for weekly alignment).</summary>
    public DateOnly SnapshotDate { get; set; }

    /// <summary>Consensus EPS estimate at snapshot time.</summary>
    public double? EpsEstimate { get; set; }

    /// <summary>Consensus revenue estimate (USD) at snapshot time.</summary>
    public double? RevenueEstimate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
