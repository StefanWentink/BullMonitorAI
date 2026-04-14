using System.Globalization;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksRatingExtensions
{
    /// <summary>
    /// Maps <c>models.ratings[]</c> to rating events, enriched with analyst quality data
    /// from the parallel <c>models.experts[]</c> list.
    /// </summary>
    public static List<RatingEvent> ToRatingEvents(
        this TipRanksPayloadModelsDto models,
        string symbol,
        DateOnly? startDate)
    {
        if (models.Ratings is null) return [];

        var expertLookup = models.Experts?
            .Where(e => e.Uid is not null)
            .ToDictionary(e => e.Uid!, StringComparer.OrdinalIgnoreCase)
            ?? [];

        var events = new List<RatingEvent>(models.Ratings.Count);

        foreach (var rating in models.Ratings)
        {
            if (string.IsNullOrWhiteSpace(rating.Position)) continue;
            if (!DateTime.TryParse(rating.Date, CultureInfo.CurrentCulture, out var parsed)) continue;
            var date = DateOnly.FromDateTime(parsed);
            if (startDate.HasValue && date < startDate.Value) continue;

            var expert = rating.Expert?.Uid is not null
                ? expertLookup.GetValueOrDefault(rating.Expert.Uid)
                : null;

            events.Add(new RatingEvent
            {
                Symbol = symbol,
                ExternalId = rating.Id,
                Date = date,
                AnalystFirm = expert?.Firm ?? "Unknown",
                AnalystName = expert?.Name,
                PreviousRating = null,
                NewRating = Capitalize(rating.Position),
                Action = DetermineAction(rating.Action),
                PriceTarget = rating.PriceTarget?.Value,
                PreviousPriceTarget = rating.OldPriceTarget?.Value,
                NewsTitle = rating.Article?.Title,
                NewsUrl = rating.Article?.Link,
                AnalystRank = expert?.Rank?.Value,
                AnalystSuccessRate = expert?.Distribution?.RatioGood,
                AnalystAvgReturn = expert?.AvgReturn
            });
        }

        return [.. events.OrderByDescending(e => e.Date)];
    }

    /// <summary>
    /// Maps <c>models.stocks[symbol].analystRatings</c> to a <see cref="RatingConsensus"/>,
    /// including the best-analyst breakdown and upside percentage.
    /// </summary>
    public static RatingConsensus? ToRatingConsensus(
        this TipRanksPayloadModelsDto models,
        string symbol)
    {
        var stock = models.Stocks?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var ar = stock?.AnalystRatings;
        if (ar?.All is null) return null;

        DateOnly? lastRatingDate = null;
        if (ar.LastRating?.Date is not null && DateTime.TryParse(ar.LastRating.Date, out var lrd))
            lastRatingDate = DateOnly.FromDateTime(lrd);

        return new RatingConsensus
        {
            Symbol = symbol,
            AsOfDate = DateOnly.FromDateTime(DateTime.UtcNow),
            BuyCount = ar.All.Buy,
            HoldCount = ar.All.Hold,
            SellCount = ar.All.Sell,
            AveragePriceTarget = ar.All.PriceTarget?.Value,
            HighPriceTarget = ar.All.HighPriceTarget,
            LowPriceTarget = ar.All.LowPriceTarget,
            ConsensusRating = NormalizeConsensusLabel(ar.All.Id),
            UpsidePercent = ar.All.PriceTarget?.Upside,
            LastRatingDate = lastRatingDate,
            BestBuyCount = ar.Best?.Buy ?? 0,
            BestHoldCount = ar.Best?.Hold ?? 0,
            BestSellCount = ar.Best?.Sell ?? 0,
            BestAveragePriceTarget = ar.Best?.PriceTarget?.Value,
            BestHighPriceTarget = ar.Best?.HighPriceTarget,
            BestLowPriceTarget = ar.Best?.LowPriceTarget,
            BestConsensusRating = NormalizeConsensusLabel(ar.Best?.Id),
            BestUpsidePercent = ar.Best?.PriceTarget?.Upside
        };
    }

    /// <summary>
    /// Extracts monthly historical consensus snapshots from <c>models.stocks_extra[symbol].analysts.consensus</c>.
    /// </summary>
    public static List<ConsensusSnapshot> ToConsensusHistory(
        this TipRanksPayloadModelsDto models,
        string symbol,
        DateOnly? startDate)
    {
        var extra = models.StocksExtra?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var allSeries  = extra?.Analysts?.Consensus?.Month?.All;
        var bestSeries = extra?.Analysts?.Consensus?.Month?.Best;

        if (allSeries is null && bestSeries is null) return [];

        var result = new List<ConsensusSnapshot>();

        AddSeries(allSeries,  isTopAnalysts: false, startDate, result);
        AddSeries(bestSeries, isTopAnalysts: true,  startDate, result);

        return [.. result.OrderByDescending(s => s.Date).ThenBy(s => s.IsTopAnalysts)];
    }

    private static void AddSeries(
        List<TipRanksConsensusSnapshotDto>? series,
        bool isTopAnalysts,
        DateOnly? startDate,
        List<ConsensusSnapshot> result)
    {
        if (series is null) return;

        foreach (var snap in series)
        {
            if (!DateTime.TryParse(snap.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;
            var date = DateOnly.FromDateTime(parsed);
            if (startDate.HasValue && date < startDate.Value) continue;

            result.Add(new ConsensusSnapshot
            {
                Date           = date,
                Buy            = snap.Buy,
                Hold           = snap.Hold,
                Sell           = snap.Sell,
                ConsensusRating = NormalizeConsensusLabel(snap.Id),
                IsTopAnalysts  = isTopAnalysts,
            });
        }
    }

    private static RatingAction DetermineAction(string? action)
        => action?.ToLowerInvariant() switch
        {
            "upgraded" => RatingAction.Upgrade,
            "downgraded" => RatingAction.Downgrade,
            "initiated" => RatingAction.Initiated,
            "reiterated" => RatingAction.Reiterated,
            "resumed" => RatingAction.Reiterated,
            _ => RatingAction.Reiterated
        };

    private static string? NormalizeConsensusLabel(string? id)
        => id switch
        {
            "strongBuy" => "Strong Buy",
            "moderateBuy" => "Moderate Buy",
            "hold" => "Hold",
            "moderateSell" => "Moderate Sell",
            "strongSell" => "Strong Sell",
            null => null,
            _ => id
        };

    private static string Capitalize(string s)
        => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
