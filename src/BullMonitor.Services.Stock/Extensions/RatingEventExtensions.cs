using System.Text.Json;
using BullMonitor.Common.Enums;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Services.Stock.Extensions;

internal static class RatingEventExtensions
{
    internal static StockRating ToEntity(
        this RatingEvent ratingEvent,
        int stockId,
        ProviderName providerName) =>
        new()
        {
            StockId = stockId,
            ProviderName = providerName,
            RatingDate = ratingEvent.Date.Date,
            Rating = ratingEvent.NewRating,
            NumericScore = MapToNumericScore(ratingEvent.NewRating, ratingEvent.Action),
            TargetPrice = ratingEvent.PriceTarget,
            Recommendation = ratingEvent.Action.ToString(),
            RawData = JsonSerializer.Serialize(ratingEvent)
        };

    private static decimal? MapToNumericScore(string rating, RatingAction action) =>
        rating.ToLowerInvariant() switch
        {
            "strong buy" or "buy" or "outperform" or "overweight" => 5m,
            "moderate buy" => 4m,
            "hold" or "neutral" or "equal weight" => 3m,
            "moderate sell" or "underperform" => 2m,
            "sell" or "strong sell" or "underweight" => 1m,
            _ => action switch
            {
                RatingAction.Upgrade => 4m,
                RatingAction.Downgrade => 2m,
                _ => null
            }
        };
}
