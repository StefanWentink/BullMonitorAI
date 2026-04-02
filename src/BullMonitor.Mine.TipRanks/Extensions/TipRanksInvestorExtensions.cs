using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksInvestorExtensions
{
    internal static InvestorActivityData? ToInvestorActivityData(this TipRanksInvestorActivityDto? dto, string symbol)
    {
        if (dto?.All is null) return null;

        var all = dto.All;
        return new InvestorActivityData
        {
            Symbol           = symbol,
            AsOfDate         = DateTime.UtcNow,
            Score            = all.Score,
            Sentiment        = all.Sentiment,
            Holding          = all.Holding,
            Change7Days      = all.Change?.Days7,
            Change30Days     = all.Change?.Days30,
            PercentAllocated = all.PercentAllocated,
        };
    }
}
