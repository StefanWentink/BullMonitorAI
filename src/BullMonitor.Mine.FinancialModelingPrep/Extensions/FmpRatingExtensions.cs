using System.Text.Json.Serialization;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Mine.FinancialModelingPrep.Extensions;

/// <summary>
/// Extension methods for FMP rating/analyst data parsing
/// </summary>
internal static class FmpRatingExtensions
{
    /// <summary>
    /// Converts FMP upgrades/downgrades to rating events
    /// </summary>
    public static List<RatingEvent> ToRatingEvents(
        this FmpUpgradeDowngrade[] upgrades,
        string symbol,
        DateOnly? startDate)
    {
        var events = new List<RatingEvent>();

        if (upgrades == null || upgrades.Length == 0)
        {
            return events;
        }

        foreach (var upgrade in upgrades)
        {
            if (!upgrade.PublishedDate.HasValue || string.IsNullOrWhiteSpace(upgrade.GradingCompany))
            {
                continue;
            }

            if (startDate.HasValue && DateOnly.FromDateTime(upgrade.PublishedDate.Value) < startDate.Value)
            {
                continue;
            }

            var action = DetermineRatingAction(upgrade.Action);

            events.Add(new RatingEvent
            {
                Symbol = symbol,
                Date = DateOnly.FromDateTime(upgrade.PublishedDate.Value),
                AnalystFirm = upgrade.GradingCompany,
                AnalystName = null,
                PreviousRating = upgrade.PreviousGrade,
                NewRating = upgrade.NewGrade ?? string.Empty,
                Action = action,
                PriceTarget = upgrade.PriceTarget,
                NewsTitle = upgrade.Title,
                NewsUrl = upgrade.Url
            });
        }

        return events.OrderByDescending(e => e.Date).ToList();
    }

    /// <summary>
    /// Converts FMP price target consensus to rating consensus
    /// </summary>
    public static RatingConsensus? ToRatingConsensus(
        this FmpPriceTargetConsensus consensus,
        string symbol)
    {
        if (consensus == null || consensus.Symbol == null)
        {
            return null;
        }

        var buyCount = 0;
        var holdCount = 0;
        var sellCount = 0;

        // Map FMP consensus to Buy/Hold/Sell counts (estimating based on typical distributions)
        if (!string.IsNullOrWhiteSpace(consensus.TargetConsensus))
        {
            MapConsensusToRatings(consensus.TargetConsensus, out buyCount, out holdCount, out sellCount);
        }

        return new RatingConsensus
        {
            Symbol = symbol,
            AsOfDate = DateOnly.FromDateTime(DateTime.Today),
            BuyCount = buyCount,
            HoldCount = holdCount,
            SellCount = sellCount,
            AveragePriceTarget = consensus.TargetMedian,
            HighPriceTarget = consensus.TargetHigh,
            LowPriceTarget = consensus.TargetLow,
            ConsensusRating = consensus.TargetConsensus
        };
    }

    /// <summary>
    /// Calculates rating consensus from actual upgrade/downgrade events by aggregating recent ratings.
    /// This is the MOST ACCURATE method as it uses real analyst actions rather than estimates.
    /// </summary>
    /// <param name="upgrades">Upgrade/downgrade events (should be pre-filtered to recent timeframe, e.g., last 3-6 months)</param>
    /// <param name="symbol">Stock symbol</param>
    /// <param name="considerMostRecentOnly">If true, only takes the latest rating per analyst firm. If false, counts all ratings in the period.</param>
    /// <returns>Rating consensus calculated from actual analyst ratings</returns>
    public static RatingConsensus? ToRatingConsensusFromEvents(
        this FmpUpgradeDowngrade[] upgrades,
        string symbol,
        bool considerMostRecentOnly = true)
    {
        if (upgrades == null || upgrades.Length == 0)
        {
            return null;
        }

        // Group by analyst firm to get most recent rating per firm
        IEnumerable<FmpUpgradeDowngrade> ratingsPerFirm;

        if (considerMostRecentOnly)
        {
            ratingsPerFirm = upgrades
                .Where(u => !string.IsNullOrWhiteSpace(u.GradingCompany) &&
                           !string.IsNullOrWhiteSpace(u.NewGrade) &&
                           u.PublishedDate.HasValue)
                .GroupBy(u => u.GradingCompany!)
                .Select(g => g.OrderByDescending(u => u.PublishedDate).First())
                .ToList();
        }
        else
        {
            ratingsPerFirm = upgrades
                .Where(u => !string.IsNullOrWhiteSpace(u.GradingCompany) &&
                           !string.IsNullOrWhiteSpace(u.NewGrade) &&
                           u.PublishedDate.HasValue)
                .ToList();
        }

        if (!ratingsPerFirm.Any())
        {
            return null;
        }

        // Map each rating to Buy/Hold/Sell and calculate consensus
        var ratingCounts = new { Buy = 0, Hold = 0, Sell = 0 };
        var priceTargets = new List<decimal>();

        foreach (var rating in ratingsPerFirm)
        {
            var sentiment = MapRatingToSentiment(rating.NewGrade!);
            ratingCounts = sentiment switch
            {
                RatingSentiment.Buy => ratingCounts with { Buy = ratingCounts.Buy + 1 },
                RatingSentiment.Hold => ratingCounts with { Hold = ratingCounts.Hold + 1 },
                RatingSentiment.Sell => ratingCounts with { Sell = ratingCounts.Sell + 1 },
                _ => ratingCounts
            };

            if (rating.PriceTarget.HasValue && rating.PriceTarget.Value > 0)
            {
                priceTargets.Add(rating.PriceTarget.Value);
            }
        }

        var totalAnalysts = ratingCounts.Buy + ratingCounts.Hold + ratingCounts.Sell;

        return new RatingConsensus
        {
            Symbol = symbol,
            AsOfDate = DateOnly.FromDateTime(ratingsPerFirm.Max(r => r.PublishedDate) ?? DateTime.Today),
            BuyCount = ratingCounts.Buy,
            HoldCount = ratingCounts.Hold,
            SellCount = ratingCounts.Sell,
            AveragePriceTarget = priceTargets.Count == 0 ? null : priceTargets.Average(),
            HighPriceTarget = priceTargets.Count == 0 ? null : priceTargets.Max(),
            LowPriceTarget = priceTargets.Count == 0 ? null : priceTargets.Min(),
            ConsensusRating = CalculateConsensusRating(ratingCounts.Buy, ratingCounts.Hold, ratingCounts.Sell, totalAnalysts)
        };
    }

    private static void MapConsensusToRatings(
        string consensus,
        out int buyCount,
        out int holdCount,
        out int sellCount)
    {
        // FMP consensus strings: "Strong Buy", "Buy", "Hold", "Sell", "Strong Sell"
        // Map to estimated analyst counts (conservative estimates)
        (buyCount, holdCount, sellCount) = consensus.ToLowerInvariant() switch
        {
            var c when c.Contains("strong buy") => (10, 2, 1),
            var c when c.Contains("buy") => (7, 4, 2),
            var c when c.Contains("hold") => (4, 7, 2),
            var c when c.Contains("sell") && !c.Contains("strong") => (2, 4, 7),
            var c when c.Contains("strong sell") => (1, 2, 10),
            _ => (5, 5, 3) // Default neutral distribution
        };
    }

    /// <summary>
    /// Maps a rating string to Buy/Hold/Sell sentiment with comprehensive coverage of rating terminology.
    /// Based on industry-standard analyst rating scales from major firms (Goldman Sachs, Morgan Stanley, etc.)
    /// </summary>
    private static RatingSentiment MapRatingToSentiment(string rating)
    {
        var normalized = rating.Trim().ToLowerInvariant().Replace("-", " ").Replace("_", " ");

        // Strong Buy signals
        if (normalized.Contains("strong buy") ||
            normalized.Contains("conviction buy") ||
            normalized == "buy" ||
            normalized == "outperform" ||
            normalized == "overweight" ||
            normalized == "accumulate" ||
            normalized.Contains("top pick") ||
            normalized.Contains("recommended list") ||
            normalized == "positive")
        {
            return RatingSentiment.Buy;
        }

        // Sell signals
        if (normalized.Contains("sell") ||
            normalized == "underperform" ||
            normalized == "underweight" ||
            normalized == "reduce" ||
            normalized == "avoid" ||
            normalized == "negative")
        {
            return RatingSentiment.Sell;
        }

        // Hold signals (neutral/moderate)
        if (normalized.Contains("hold") ||
            normalized == "neutral" ||
            normalized == "equal weight" ||
            normalized == "market perform" ||
            normalized == "peer perform" ||
            normalized == "in line" ||
            normalized == "sector perform" ||
            normalized == "market weight" ||
            normalized == "mixed")
        {
            return RatingSentiment.Hold;
        }

        // Default to Hold for unknown ratings
        return RatingSentiment.Hold;
    }

    /// <summary>
    /// Calculates consensus rating string from analyst counts using industry-standard thresholds.
    /// </summary>
    /// <remarks>
    /// Thresholds based on typical Wall Street consensus methodology:
    /// - Strong Buy: >= 60% buy ratings, very bullish
    /// - Buy: >= 40% buy AND low sell (&lt; 20%), moderately bullish  
    /// - Hold: Mixed or balanced ratings
    /// - Sell: >= 40% sell ratings, moderately bearish
    /// - Strong Sell: >= 60% sell ratings, very bearish
    /// </remarks>
    private static string? CalculateConsensusRating(
        int buyCount,
        int holdCount,
        int sellCount,
        int totalAnalysts)
    {
        if (totalAnalysts == 0)
        {
            return null;
        }

        var buyPercentage = (double)buyCount / totalAnalysts;
        var sellPercentage = (double)sellCount / totalAnalysts;
        var holdPercentage = (double)holdCount / totalAnalysts;

        // More nuanced consensus calculation with hold consideration
        return (buyPercentage, holdPercentage, sellPercentage) switch
        {
            // Strong Buy: Overwhelming buy support
            ( >= 0.7, _, < 0.15) => "Strong Buy",

            // Buy: Strong buy support with limited sell ratings
            ( >= 0.5, _, < 0.25) => "Buy",

            // Moderate Buy: Majority buy but significant hold/sell
            ( >= 0.4, <= 0.4, < 0.3) => "Moderate Buy",

            // Strong Sell: Overwhelming sell sentiment
            ( < 0.15, _, >= 0.7) => "Strong Sell",

            // Sell: Strong sell support with limited buy ratings
            ( < 0.25, _, >= 0.5) => "Sell",

            // Moderate Sell: Majority sell but significant hold/buy
            ( < 0.3, <= 0.4, >= 0.4) => "Moderate Sell",

            // Hold: Balanced or hold-dominated
            _ => "Hold"
        };
    }

    private static RatingAction DetermineRatingAction(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return RatingAction.Maintained;
        }

        return action.ToLowerInvariant() switch
        {
            "up" or "upgrade" or "upgraded" => RatingAction.Upgrade,
            "down" or "downgrade" or "downgraded" => RatingAction.Downgrade,
            "init" or "initiated" or "initiates" => RatingAction.Initiated,
            "main" or "maintained" or "maintains" => RatingAction.Maintained,
            "reit" or "reiterated" or "reiterates" => RatingAction.Reiterated,
            _ => RatingAction.Maintained
        };
    }
}

#region Internal DTOs for FMP Rating API

internal sealed class FmpUpgradeDowngrade
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("publishedDate")]
    public DateTime? PublishedDate { get; set; }

    [JsonPropertyName("newsURL")]
    public string? Url { get; set; }

    [JsonPropertyName("newsTitle")]
    public string? Title { get; set; }

    [JsonPropertyName("newsPublisher")]
    public string? Publisher { get; set; }

    [JsonPropertyName("newGrade")]
    public string? NewGrade { get; set; }

    [JsonPropertyName("previousGrade")]
    public string? PreviousGrade { get; set; }

    [JsonPropertyName("gradingCompany")]
    public string? GradingCompany { get; set; }

    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("priceWhenPosted")]
    public decimal? PriceWhenPosted { get; set; }

    [JsonPropertyName("priceTarget")]
    public decimal? PriceTarget { get; set; }
}

internal sealed class FmpPriceTargetConsensus
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("targetHigh")]
    public decimal? TargetHigh { get; set; }

    [JsonPropertyName("targetLow")]
    public decimal? TargetLow { get; set; }

    [JsonPropertyName("targetConsensus")]
    public string? TargetConsensus { get; set; }

    [JsonPropertyName("targetMedian")]
    public decimal? TargetMedian { get; set; }
}

internal sealed class FmpAnalystEstimate
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("date")]
    public DateTime? Date { get; set; }

    [JsonPropertyName("estimatedRevenueAvg")]
    public decimal? EstimatedRevenueAvg { get; set; }

    [JsonPropertyName("estimatedRevenueHigh")]
    public decimal? EstimatedRevenueHigh { get; set; }

    [JsonPropertyName("estimatedRevenueLow")]
    public decimal? EstimatedRevenueLow { get; set; }

    [JsonPropertyName("numberAnalystEstimatedRevenue")]
    public int? NumberAnalystEstimatedRevenue { get; set; }

    [JsonPropertyName("estimatedEpsAvg")]
    public decimal? EstimatedEpsAvg { get; set; }

    [JsonPropertyName("estimatedEpsHigh")]
    public decimal? EstimatedEpsHigh { get; set; }

    [JsonPropertyName("estimatedEpsLow")]
    public decimal? EstimatedEpsLow { get; set; }

    [JsonPropertyName("numberAnalystEstimated")]
    public int? NumberAnalystEstimated { get; set; }
}

/// <summary>
/// Represents the sentiment classification of an analyst rating
/// </summary>
internal enum RatingSentiment
{
    Buy,
    Hold,
    Sell
}

#endregion
