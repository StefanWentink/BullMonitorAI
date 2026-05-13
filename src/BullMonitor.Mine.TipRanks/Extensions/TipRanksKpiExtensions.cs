using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksKpiExtensions
{
    internal static List<KpiDataPoint> ToKpiDataPoints(
        this TipRanksKpisContainerDto? container)
    {
        if (container?.List is null || container.List.Count == 0) return [];

        var results = new List<KpiDataPoint>();

        foreach (var group in container.List)
        {
            if (group.Title is null || group.Metrics is null) continue;

            foreach (var metric in group.Metrics)
            {
                if (metric.Title is null || metric.Values is null) continue;

                foreach (var value in metric.Values)
                {
                    if (value.Value is null) continue;
                    if (!DateTime.TryParse(value.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;

                    results.Add(new KpiDataPoint
                    {
                        KpiGroup = group.Title,
                        MetricName = metric.Title,
                        DataType = group.DataType,
                        Date = DateOnly.FromDateTime(parsed),
                        Value = value.Value.Value,
                    });
                }
            }
        }

        return results;
    }
}
