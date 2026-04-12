using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksOptionsActivityExtensions
{
    internal static OptionsActivityData? ToOptionsActivityData(
        this TipRanksOptionsActivityDto? dto, string symbol)
    {
        if (dto is null) return null;

        var date = dto.Date is not null && DateOnly.TryParse(dto.Date, out var d)
            ? d
            : DateOnly.FromDateTime(DateTime.UtcNow);

        return new OptionsActivityData
        {
            Symbol            = symbol,
            Date              = date,
            PutCallRatio      = dto.PutCallRatio,
            CallVolume        = dto.CallVolume,
            PutVolume         = dto.PutVolume,
            ImpliedVolatility = dto.ImpliedVolatility,
        };
    }
}
