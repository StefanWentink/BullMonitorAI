using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksHedgeFundExtensions
{
    // Data is at models.stocks_extra[n].hedgeFunds.holding[]
    // Each entry has date + amount (total shares). Holders/change counts not available.

    internal static List<HedgeFundActivityData> ToHedgeFundActivity(
        this TipRanksHedgeFundsContainerDto? dto, string symbol)
    {
        if (dto?.Holding is null || dto.Holding.Count == 0) return [];

        // Fund-ID strings are only present for the most-recent quarter.
        var latestHolderCount = dto.Ratings?.Count is > 0 ? dto.Ratings.Count : (int?)null;

        var results = new List<HedgeFundActivityData>(dto.Holding.Count);

        for (var i = 0; i < dto.Holding.Count; i++)
        {
            var entry = dto.Holding[i];
            if (entry.Date is null) continue;
            if (!TryParseDate(entry.Date, out var date)) continue;

            var prev = i > 0 ? dto.Holding[i - 1] : null;
            var sharesChange = prev?.Amount is { } prevAmt && entry.Amount.HasValue
                ? entry.Amount.Value - prevAmt
                : (long?)null;

            // TotalHolders is only known for the most-recent period (API limitation).
            var isLast      = i == dto.Holding.Count - 1;
            var totalHolders = isLast ? latestHolderCount : (int?)null;

            results.Add(new HedgeFundActivityData
            {
                Symbol        = symbol,
                Date          = date,
                TotalShares   = entry.Amount,
                TotalHolders  = totalHolders,
                HoldersChange = null,
                SharesChange  = sharesChange,
            });
        }

        return results;
    }

    private static bool TryParseDate(string s, out DateOnly result)
    {
        if (DateOnly.TryParse(s, out result)) return true;
        if (DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
        {
            result = DateOnly.FromDateTime(dt);
            return true;
        }
        result = default;
        return false;
    }
}
