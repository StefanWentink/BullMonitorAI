using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksMediaCoverageExtensions
{
    internal static List<MediaCoverageData> ToMediaCoverageData(
        this List<TipRanksMediaCoverageDto>? coverages)
    {
        if (coverages is null || coverages.Count == 0) return [];

        var results = new List<MediaCoverageData>(coverages.Count);

        foreach (var c in coverages)
        {
            if (!DateTime.TryParse(c.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;

            results.Add(new MediaCoverageData
            {
                Date = DateOnly.FromDateTime(parsed),
                BuyCount = c.Buy,
                NeutralCount = c.Neutral,
                SellCount = c.Sell,
            });
        }

        return [.. results.OrderByDescending(r => r.Date)];
    }
}
