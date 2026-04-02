using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksPriceTargetExtensions
{
    /// <summary>
    /// Derives a price target history from individual analyst ratings in <c>models.ratings[]</c>.
    /// Each rating that carries a <c>priceTarget.value</c> becomes one snapshot, ordered newest-first.
    /// </summary>
    public static List<PriceTargetSnapshot> ToPriceTargetHistory(
        this TipRanksPayloadModelsDto models,
        string symbol,
        DateTime? startDate)
    {
        if (models.Ratings is null) return [];

        var snapshots = new List<PriceTargetSnapshot>(models.Ratings.Count);

        foreach (var rating in models.Ratings)
        {
            if (rating.PriceTarget?.Value is null) continue;
            if (!DateTime.TryParse(rating.Date, out var date)) continue;
            if (startDate.HasValue && date < startDate.Value) continue;

            snapshots.Add(new PriceTargetSnapshot
            {
                Date = date,
                PriceTarget = rating.PriceTarget.Value,
                AveragePriceTarget = null,
                LowPriceTarget = null,
                HighPriceTarget = null,
                NumberOfAnalysts = null
            });
        }

        // Prepend the current all-analyst consensus snapshot if available
        var stock = models.Stocks?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var ar = stock?.AnalystRatings?.All;
        if (ar?.PriceTarget?.Value is not null)
        {
            snapshots.Insert(0, new PriceTargetSnapshot
            {
                Date = DateTime.UtcNow,
                PriceTarget = ar.PriceTarget.Value,
                AveragePriceTarget = ar.PriceTarget.Value,
                LowPriceTarget = ar.LowPriceTarget,
                HighPriceTarget = ar.HighPriceTarget,
                NumberOfAnalysts = ar.Buy + ar.Hold + ar.Sell
            });
        }

        return [.. snapshots.OrderByDescending(s => s.Date)];
    }
}
