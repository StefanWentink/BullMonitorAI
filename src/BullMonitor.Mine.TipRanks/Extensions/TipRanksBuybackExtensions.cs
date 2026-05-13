using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksBuybackExtensions
{
    internal static List<BuybackData> ToBuybackData(this List<TipRanksBuybackDto>? buybacks)
    {
        if (buybacks is null || buybacks.Count == 0) return [];

        var results = new List<BuybackData>(buybacks.Count);

        foreach (var b in buybacks)
        {
            if (b.Value is null) continue;
            if (!DateTime.TryParse(b.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;

            results.Add(new BuybackData
            {
                Date = DateOnly.FromDateTime(parsed),
                Value = b.Value.Value,
            });
        }

        return [.. results.OrderByDescending(r => r.Date)];
    }
}
