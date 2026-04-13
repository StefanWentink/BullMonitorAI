using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Extensions;

internal static class StockDimensionExtensions
{
    /// <summary>
    /// Projects a flat <see cref="ScoreDimension"/> list (as returned by
    /// <see cref="Services.StockScoringEngine.Compute"/>) into a <see cref="StockScores"/> record
    /// for use in list/summary views.
    /// </summary>
    internal static StockScores ToStockScores(
        this IReadOnlyList<ScoreDimension> dimensions,
        InvestmentProfile profile,
        double? compounderScore,
        double? catalystScore,
        double? momentumProfileScore)
    {
        double? Score(string name) => dimensions.FirstOrDefault(d => d.Name == name)?.Score;

        return new StockScores
        {
            OverallScore           = Score("Overall"),
            AnalystConvictionScore = Score("AnalystConviction"),
            MomentumScore          = Score("Momentum"),
            FundamentalScore       = Score("Fundamental"),
            GrowthScore            = Score("Growth"),
            IncomeScore            = Score("Income"),
            SentimentScore         = Score("Sentiment"),
            AiInsightScore         = Score("AiInsight"),
            InsiderActivityScore   = Score("InsiderActivity"),
            BuyAdvice              = dimensions.ToBuyAdvice(),
            InvestmentProfile      = profile,
            CompounderScore        = compounderScore,
            CatalystScore          = catalystScore,
            MomentumProfileScore   = momentumProfileScore,
        };
    }

    /// <summary>
    /// Derives a buy-advice label from the Overall dimension score.
    /// </summary>
    internal static string ToBuyAdvice(this IReadOnlyList<ScoreDimension> dimensions)
    {
        var overall = dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        return overall switch
        {
            null    => "Unknown",
            < 30.0  => "Strong Sell",
            < 45.0  => "Sell",
            < 60.0  => "Hold",
            < 75.0  => "Buy",
            _       => "Strong Buy",
        };
    }
}
