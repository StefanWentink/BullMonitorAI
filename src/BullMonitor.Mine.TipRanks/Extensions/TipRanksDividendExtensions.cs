using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksDividendExtensions
{
    internal static List<DividendData> ToDividends(
        this List<TipRanksDividendEntryDto>? entries, string symbol)
    {
        if (entries is null || entries.Count == 0) return [];

        var results = new List<DividendData>(entries.Count);

        foreach (var e in entries)
        {
            if (e.ExecutionDate is null) continue;
            if (!TryParseDate(e.ExecutionDate, out var exDate)) continue;

            DateOnly? payDate = null;
            if (e.PayDate is not null && TryParseDate(e.PayDate, out var pd))
                payDate = pd;

            results.Add(new DividendData
            {
                Symbol    = symbol,
                ExDate    = exDate,
                PayDate   = payDate,
                Amount    = e.Amount,
                Yield     = e.Yield,
                Frequency = e.PayoutInterval,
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
