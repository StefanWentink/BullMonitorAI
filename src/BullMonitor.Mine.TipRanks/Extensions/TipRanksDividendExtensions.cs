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
            if (e.ExDividendDate is null) continue;
            if (!DateOnly.TryParse(e.ExDividendDate, out var exDate)) continue;

            DateOnly? payDate = null;
            if (e.PaymentDate is not null && DateOnly.TryParse(e.PaymentDate, out var pd))
                payDate = pd;

            results.Add(new DividendData
            {
                Symbol    = symbol,
                ExDate    = exDate,
                PayDate   = payDate,
                Amount    = e.Amount,
                Yield     = e.Yield,
                Frequency = e.Frequency,
            });
        }

        return results;
    }
}
