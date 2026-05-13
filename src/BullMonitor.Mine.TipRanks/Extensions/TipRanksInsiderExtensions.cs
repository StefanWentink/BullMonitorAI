using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksInsiderExtensions
{
    private const int LookbackDays = 90;

    // Insider data arrives in models.ratings[] on the stock-insider-trading tab.
    // All entries carry a holding object — no action-string filtering is needed.
    //
    // holding.description buy-side values:  "buy", "acquisition", "autoBuy"
    // holding.description sell-side values: "sell", "autoSell", "disposal"
    //
    // action values for informational use: "informativeBuy" / "informativeSell" (high conviction)
    //   vs "uninformativeBuy" / "uninformativeSell" (automatic / tax-driven, counted but less meaningful)
    //
    // Expert name/role resolved from models.experts[] keyed by expert.uid.

    internal static InsiderActivityData? ToInsiderActivityData(
        this List<TipRanksRatingDto>? ratings,
        string symbol,
        Dictionary<string, TipRanksExpertDto> experts)
    {
        if (ratings is null || ratings.Count == 0) return null;

        var cutoff = DateTime.UtcNow.AddDays(-LookbackDays);

        var recent = ratings
            .Where(r => r.Date is not null
                && DateTime.TryParse(r.Date, out var d)
                && d >= cutoff)
            .ToList();

        if (recent.Count == 0) return null;

        var buys = recent.Where(r => IsBuy(r.Holding?.Description)).ToList();
        var sells = recent.Where(r => IsSell(r.Holding?.Description)).ToList();

        return new InsiderActivityData
        {
            Symbol = symbol,
            AsOfDate = DateTime.UtcNow,
            BuyCount = buys.Count,
            SellCount = sells.Count,
            BuyersCount = buys
                .Select(r => ResolveExpert(r, experts)?.Name)
                .Where(n => n is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
            SellersCount = sells
                .Select(r => ResolveExpert(r, experts)?.Name)
                .Where(n => n is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
        };
    }

    internal static List<InsiderTransactionRecord> ToInsiderTransactionRecords(
        this List<TipRanksRatingDto>? ratings,
        string symbol,
        Dictionary<string, TipRanksExpertDto> experts)
    {
        if (ratings is null || ratings.Count == 0) return [];

        var results = new List<InsiderTransactionRecord>(ratings.Count);

        foreach (var r in ratings)
        {
            var direction = r.Holding?.Description;
            if (direction is null) continue;
            if (!DateTime.TryParse(r.Date, out var parsed)) continue;

            var expert = ResolveExpert(r, experts);

            results.Add(new InsiderTransactionRecord
            {
                Symbol = symbol,
                ExternalId = r.Id,
                TransactionDate = DateOnly.FromDateTime(parsed),
                TransactionType = IsBuy(direction) ? "Buy" : "Sell",
                ActionType = r.Action,
                SharesAmount = r.Holding?.Shares,
                InsiderName = expert?.Name,
                InsiderRole = expert?.Role ?? expert?.Type,
            });
        }

        return results;
    }

    private static TipRanksExpertDto? ResolveExpert(
        TipRanksRatingDto rating, Dictionary<string, TipRanksExpertDto> experts)
        => rating.Expert?.Uid is { } uid && experts.TryGetValue(uid, out var e) ? e : null;

    private static bool IsBuy(string? description)
        => description.Contains("buy", StringComparison.OrdinalIgnoreCase)
            || description is "acquisition" or "optionsFullyKept";

    private static bool IsSell(string? description)
        => description.Contains("sell", StringComparison.OrdinalIgnoreCase)
            || description is "disposal" or "optionsFullySold";

    internal static List<InsiderMonthlySummary> ToInsiderMonthlySummaries(
        this List<TipRanksInsiderMonthlyTransactionDto>? transactions)
    {
        if (transactions is null || transactions.Count == 0) return [];

        var results = new List<InsiderMonthlySummary>(transactions.Count);

        foreach (var t in transactions)
        {
            if (!DateTime.TryParse(t.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;

            results.Add(new InsiderMonthlySummary
            {
                Date = DateOnly.FromDateTime(parsed),
                BuyCount = t.Buy,
                SellCount = t.Sell,
                BuyAmount = t.BuyAmount,
                SellAmount = t.SellAmount,
                InformativeBuyCount = t.Informative?.Buy ?? 0,
                InformativeSellCount = t.Informative?.Sell ?? 0,
                InformativeBuyAmount = t.Informative?.BuyAmount ?? 0,
                InformativeSellAmount = t.Informative?.SellAmount ?? 0,
            });
        }

        return [.. results.OrderByDescending(s => s.Date)];
    }
}
