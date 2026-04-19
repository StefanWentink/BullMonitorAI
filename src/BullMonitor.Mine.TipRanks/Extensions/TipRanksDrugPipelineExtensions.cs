using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksDrugPipelineExtensions
{
    internal static List<DrugPipelineData> ToDrugPipeline(
        this TipRanksDrugPipelineContainerDto? container,
        string symbol)
    {
        var entries = container?.List;
        if (entries is null || entries.Count == 0) return [];

        var results = new List<DrugPipelineData>(entries.Count);
        foreach (var e in entries)
        {
            DateOnly? date = null;
            if (e.Date is not null && DateTimeOffset.TryParse(e.Date, out var dto))
                date = DateOnly.FromDateTime(dto.UtcDateTime);

            results.Add(new DrugPipelineData
            {
                Symbol    = symbol,
                Name      = e.Name,
                Condition = e.Condition,
                Stage     = e.Stage,
                Status    = e.Status,
                StudyName = e.StudyName,
                Date      = date,
            });
        }
        return results;
    }
}
