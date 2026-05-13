using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per stock per KPI group per metric per quarter from TipRanks
/// <c>models.stocks_extra[symbol].kpis.list[].metrics[].values[]</c>.
/// Natural key: StockId + KpiGroup + MetricName + Date.
/// Company-specific segment metrics going back up to 9 years (36 quarters).
/// </summary>
public class TipRanksKpi : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>KPI group title, e.g. "Cloud Revenue", "Revenue by Segment".</summary>
    public required string KpiGroup { get; set; }

    /// <summary>Metric name within the group, e.g. "Cloud Revenue", "Intelligent Cloud".</summary>
    public required string MetricName { get; set; }

    /// <summary>Data type hint: "currency", "percentage", "number".</summary>
    public string? DataType { get; set; }

    public DateOnly Date { get; set; }
    public decimal Value { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
