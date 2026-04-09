using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksInsiderExtensions
{
    private const int LookbackDays = 90;

    internal static InsiderActivityData? ToInsiderActivityData(
        this List<TipRanksInsiderTransactionDto>? transactions, string symbol)
    {
        if (transactions is null || transactions.Count == 0) return null;

        var cutoff = DateTime.UtcNow.AddDays(-LookbackDays);

        var recent = transactions
            .Where(t => t.Date is not null
                && DateTime.TryParse(t.Date, out var d)
                && d >= cutoff)
            .ToList();

        if (recent.Count == 0) return null;

        var buys  = recent.Where(t => IsBuy(t.TransactionType)).ToList();
        var sells = recent.Where(t => IsSell(t.TransactionType)).ToList();

        return new InsiderActivityData
        {
            Symbol       = symbol,
            AsOfDate     = DateTime.UtcNow,
            BuyCount     = buys.Count,
            SellCount    = sells.Count,
            BuyersCount  = buys
                .Select(t => t.Insider?.Name)
                .Where(n => n is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
            SellersCount = sells
                .Select(t => t.Insider?.Name)
                .Where(n => n is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
        };
    }

    private static bool IsBuy(string? type)  => string.Equals(type, "Buy",  StringComparison.OrdinalIgnoreCase);
    private static bool IsSell(string? type) => string.Equals(type, "Sell", StringComparison.OrdinalIgnoreCase);
}
