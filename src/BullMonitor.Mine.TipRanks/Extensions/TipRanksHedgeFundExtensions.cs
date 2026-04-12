using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksHedgeFundExtensions
{
    internal static List<HedgeFundActivityData> ToHedgeFundActivity(
        this TipRanksHedgeFundDto? dto, string symbol)
    {
        if (dto?.Trend is null || dto.Trend.Count == 0) return [];

        var results = new List<HedgeFundActivityData>(dto.Trend.Count);

        foreach (var entry in dto.Trend)
        {
            if (entry.Date is null) continue;
            if (!DateOnly.TryParse(entry.Date, out var date)) continue;

            results.Add(new HedgeFundActivityData
            {
                Symbol        = symbol,
                Date          = date,
                TotalHolders  = entry.Holding,
                HoldersChange = entry.HoldingChange,
                TotalShares   = entry.SharesHeld,
                SharesChange  = entry.SharesChange,
            });
        }

        return results;
    }
}
