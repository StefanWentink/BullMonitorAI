namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A single stock that an analyst issued a buy-equivalent rating for within the recent pick window.
/// Returned as part of <see cref="AnalystLeaderboardEntry.RecentPicks"/> for the accordion display.
/// </summary>
public record AnalystPickedStock(
    string Symbol,
    string Name,
    decimal? PriceTarget,
    decimal? PreviousPriceTarget,
    DateOnly RatingDate,
    string NewRating);
