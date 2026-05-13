namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// A single quarterly KPI data point from TipRanks company-specific segment metrics.
/// Source: <c>models.stocks_extra[n].kpis.list[].metrics[].values[]</c> on stock-aianalyst.
/// Flattened from the nested group→metric→value hierarchy for storage.
/// </summary>
public sealed class KpiDataPoint
{
    /// <summary>KPI group slug, e.g. "Cloud Revenue", "Revenue by Segment".</summary>
    public required string KpiGroup { get; init; }

    /// <summary>Metric slug within the group, e.g. "Cloud Revenue", "Intelligent Cloud".</summary>
    public required string MetricName { get; init; }

    /// <summary>Data type hint from TipRanks: "currency", "percentage", "number".</summary>
    public string? DataType { get; init; }

    public DateOnly Date { get; init; }
    public decimal Value { get; init; }
}
