using System.Text.Json.Serialization;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Mine.YahooFinance.Extensions;

/// <summary>
/// Extension methods for YahooQuoteSummaryResult to parse rating data
/// </summary>
internal static class YahooQuoteSummaryResultExtensions
{
    /// <summary>
    /// Parses rating history from Yahoo Finance quote summary result
    /// </summary>
    /// <param name="result">The Yahoo Finance quote summary result</param>
    /// <param name="symbol">Stock symbol</param>
    /// <param name="startDate">Optional start date filter</param>
    /// <returns>List of parsed rating events</returns>
    public static List<RatingEvent> ToRatingEvents(
        this YahooQuoteSummaryResult result,
        string symbol,
        DateOnly? startDate = null)
    {
        var events = new List<RatingEvent>();

        if (result.UpgradeDowngradeHistory?.History == null)
        {
            return events;
        }

        foreach (var history in result.UpgradeDowngradeHistory.History)
        {
            if (history.EpochGradeDate == null || history.ToGrade == null || history.Firm == null)
            {
                continue;
            }

            var eventDate = DateTimeOffset.FromUnixTimeSeconds(history.EpochGradeDate.Value).UtcDateTime;

            if (startDate.HasValue && DateOnly.FromDateTime(eventDate) < startDate.Value)
            {
                continue;
            }

            var action = DetermineRatingAction(history.FromGrade, history.ToGrade, history.Action);

            events.Add(new RatingEvent
            {
                Symbol = symbol,
                Date = DateOnly.FromDateTime(eventDate),
                AnalystFirm = history.Firm,
                AnalystName = null,
                PreviousRating = history.FromGrade,
                NewRating = history.ToGrade,
                Action = action
            });
        }

        return events.OrderByDescending(e => e.Date).ToList();
    }

    /// <summary>
    /// Parses current rating consensus from Yahoo Finance quote summary result
    /// </summary>
    /// <param name="result">The Yahoo Finance quote summary result</param>
    /// <param name="symbol">Stock symbol</param>
    /// <returns>Parsed rating consensus or null if data not available</returns>
    public static RatingConsensus? ToRatingConsensus(
        this YahooQuoteSummaryResult result,
        string symbol)
    {
        if (result.RecommendationTrend?.Trend == null || result.RecommendationTrend.Trend.Length == 0)
        {
            return null;
        }

        var currentTrend = result.RecommendationTrend.Trend[0];

        var buyCount = (currentTrend.StrongBuy ?? 0) + (currentTrend.Buy ?? 0);
        var holdCount = currentTrend.Hold ?? 0;
        var sellCount = (currentTrend.Sell ?? 0) + (currentTrend.StrongSell ?? 0);

        decimal? avgTarget = null;
        decimal? highTarget = null;
        decimal? lowTarget = null;

        if (result.FinancialData != null)
        {
            avgTarget = result.FinancialData.TargetMeanPrice?.Raw;
            highTarget = result.FinancialData.TargetHighPrice?.Raw;
            lowTarget = result.FinancialData.TargetLowPrice?.Raw;
        }

        var totalAnalysts = buyCount + holdCount + sellCount;
        var consensusRating = CalculateConsensusRating(buyCount, holdCount, sellCount, totalAnalysts);

        return new RatingConsensus
        {
            Symbol = symbol,
            AsOfDate = DateOnly.FromDateTime(DateTime.UtcNow),
            BuyCount = buyCount,
            HoldCount = holdCount,
            SellCount = sellCount,
            AveragePriceTarget = avgTarget,
            HighPriceTarget = highTarget,
            LowPriceTarget = lowTarget,
            ConsensusRating = consensusRating
        };
    }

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

        return (buyPercentage, sellPercentage) switch
        {
            ( >= 0.6, _) => "Strong Buy",
            ( >= 0.4, < 0.2) => "Buy",
            (_, >= 0.6) => "Strong Sell",
            (_, >= 0.4) => "Sell",
            _ => "Hold"
        };
    }

    private static RatingAction DetermineRatingAction(string? fromGrade, string? toGrade, string? action)
    {
        if (action != null)
        {
            return action.ToLowerInvariant() switch
            {
                "up" or "upgrade" => RatingAction.Upgrade,
                "down" or "downgrade" => RatingAction.Downgrade,
                "init" or "initiated" => RatingAction.Initiated,
                "main" or "maintained" => RatingAction.Maintained,
                "reit" or "reiterated" => RatingAction.Reiterated,
                _ => RatingAction.Maintained
            };
        }

        if (string.IsNullOrEmpty(fromGrade))
        {
            return RatingAction.Initiated;
        }

        var ratingOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Strong Sell"] = 1,
            ["Sell"] = 2,
            ["Underperform"] = 2,
            ["Hold"] = 3,
            ["Neutral"] = 3,
            ["Buy"] = 4,
            ["Outperform"] = 4,
            ["Strong Buy"] = 5
        };

        var fromRank = ratingOrder.GetValueOrDefault(fromGrade, 3);
        var toRank = ratingOrder.GetValueOrDefault(toGrade ?? "", 3);

        return toRank > fromRank ? RatingAction.Upgrade :
               toRank < fromRank ? RatingAction.Downgrade :
               RatingAction.Maintained;
    }
}

#region Internal DTOs for Yahoo Finance API

internal sealed class YahooQuoteSummaryResponse
{
    [JsonPropertyName("quoteSummary")]
    public YahooQuoteSummary? QuoteSummary { get; set; }
}

internal sealed class YahooQuoteSummary
{
    [JsonPropertyName("result")]
    public YahooQuoteSummaryResult[]? Result { get; set; }

    [JsonPropertyName("error")]
    public object? Error { get; set; }
}

internal sealed class YahooQuoteSummaryResult
{
    [JsonPropertyName("upgradeDowngradeHistory")]
    public YahooUpgradeDowngradeHistory? UpgradeDowngradeHistory { get; set; }

    [JsonPropertyName("recommendationTrend")]
    public YahooRecommendationTrend? RecommendationTrend { get; set; }

    [JsonPropertyName("financialData")]
    public YahooFinancialData? FinancialData { get; set; }
}

internal sealed class YahooUpgradeDowngradeHistory
{
    [JsonPropertyName("history")]
    public YahooRatingHistory[]? History { get; set; }
}

internal sealed class YahooRatingHistory
{
    [JsonPropertyName("epochGradeDate")]
    public long? EpochGradeDate { get; set; }

    [JsonPropertyName("firm")]
    public string? Firm { get; set; }

    [JsonPropertyName("toGrade")]
    public string? ToGrade { get; set; }

    [JsonPropertyName("fromGrade")]
    public string? FromGrade { get; set; }

    [JsonPropertyName("action")]
    public string? Action { get; set; }
}

internal sealed class YahooRecommendationTrend
{
    [JsonPropertyName("trend")]
    public YahooTrend[]? Trend { get; set; }
}

internal sealed class YahooTrend
{
    [JsonPropertyName("period")]
    public string? Period { get; set; }

    [JsonPropertyName("strongBuy")]
    public int? StrongBuy { get; set; }

    [JsonPropertyName("buy")]
    public int? Buy { get; set; }

    [JsonPropertyName("hold")]
    public int? Hold { get; set; }

    [JsonPropertyName("sell")]
    public int? Sell { get; set; }

    [JsonPropertyName("strongSell")]
    public int? StrongSell { get; set; }
}

internal sealed class YahooFinancialData
{
    [JsonPropertyName("targetMeanPrice")]
    public YahooValue? TargetMeanPrice { get; set; }

    [JsonPropertyName("targetHighPrice")]
    public YahooValue? TargetHighPrice { get; set; }

    [JsonPropertyName("targetLowPrice")]
    public YahooValue? TargetLowPrice { get; set; }
}

internal sealed class YahooValue
{
    [JsonPropertyName("raw")]
    public decimal? Raw { get; set; }

    [JsonPropertyName("fmt")]
    public string? Fmt { get; set; }
}

#endregion
