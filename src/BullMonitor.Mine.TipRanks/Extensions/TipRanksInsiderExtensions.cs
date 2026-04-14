using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksInsiderExtensions
{
    private const int LookbackDays = 90;

    // Insider data arrives in models.ratings[] with action="informativeBuy"/"informativeSell"
    // and holding.description="buy"/"sell" + holding.shares.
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

        var buys  = recent.Where(r => IsBuy(r.Holding?.Description)).ToList();
        var sells = recent.Where(r => IsSell(r.Holding?.Description)).ToList();

        return new InsiderActivityData
        {
            Symbol       = symbol,
            AsOfDate     = DateTime.UtcNow,
            BuyCount     = buys.Count,
            SellCount    = sells.Count,
            BuyersCount  = buys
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
                Symbol          = symbol,
                ExternalId      = r.Id,
                TransactionDate = DateOnly.FromDateTime(parsed),
                TransactionType = direction,
                SharesAmount    = r.Holding?.Shares,
                InsiderName     = expert?.Name,
                InsiderRole     = expert?.Role ?? expert?.Type,
            });
        }

        return results;
    }

    private static TipRanksExpertDto? ResolveExpert(
        TipRanksRatingDto rating, Dictionary<string, TipRanksExpertDto> experts)
        => rating.Expert?.Uid is { } uid && experts.TryGetValue(uid, out var e) ? e : null;

    private static bool IsBuy(string? description)
        => string.Equals(description, "buy", StringComparison.OrdinalIgnoreCase);

    private static bool IsSell(string? description)
        => string.Equals(description, "sell", StringComparison.OrdinalIgnoreCase);
}
