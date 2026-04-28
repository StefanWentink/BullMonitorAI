using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// Abstraction over the pure scoring engine, enabling injection and test-seam substitution
/// in <see cref="BullMonitor.Data.Analysis.Services.StockAnalysisService"/>.
/// The default implementation delegates to the internal static
/// <see cref="BullMonitor.Data.Analysis.Services.StockScoringEngine"/> class.
/// </summary>
public interface IStockScoringEngine
{
    (IReadOnlyList<ScoreDimension> Dimensions,
     decimal? RawPriceTarget,
     decimal? ExpectedPrice,
     int AnalystCount,
     int? DaysUntilEarnings,
     InvestmentProfile InvestmentProfile,
     int? EpsBeatStreak,
     int? RevenueBeatStreak,
     double? CompounderScore,
     double? CatalystScore,
     double? MomentumProfileScore) Compute(StockAnalysisData data, StockAnalysisOptions options);

    bool ComputeIsTopAnalystPick(IReadOnlyList<TipRanksAnalystRating> ratings, StockAnalysisOptions options);

    double ComputeAnalystQualityScore(double? successRate, double? avgReturn);

    IReadOnlyList<StockInsightItem> ComputeInsights(
        IReadOnlyList<ScoreDimension> dimensions,
        StockAnalysisMeta meta,
        double? shortInterestPercent,
        SellAnalysis? sellAnalysis);

    (string CssClass, string Tooltip) ClassifyShortInterest(double? shortInterestPercent, double? shortRatioDays);

    SellAnalysis ComputeSellAnalysis(
        double? overallScore,
        double? momentumScore,
        double? convictionScore,
        double? velocity,
        double? relativeReturn7d,
        double? expectedUpsidePercent,
        IReadOnlyList<StockPrice> recentPrices,
        StockAnalysisOptions options);
}
