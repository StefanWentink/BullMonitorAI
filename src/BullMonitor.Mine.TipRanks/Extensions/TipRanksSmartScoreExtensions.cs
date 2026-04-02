using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksSmartScoreExtensions
{
    internal static SmartScoreData? ToSmartScoreData(this TipRanksSmartScoreDto? dto, string symbol)
    {
        if (dto?.Value is null) return null;

        return new SmartScoreData
        {
            Symbol    = symbol,
            AsOfDate  = dto.Update is not null && DateTime.TryParse(dto.Update, out var d) ? d : DateTime.UtcNow,
            Value     = dto.Value,
        };
    }
}
