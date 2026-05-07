using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Injectable adapter over the internal static <see cref="StockScoringEngine"/>.
/// Keeps the static engine as the single source of truth for scoring logic while
/// allowing <see cref="StockAnalysisService"/> to depend on <see cref="IStockScoringEngine"/>
/// for testability.
/// </summary>
internal sealed class StockScoringEngineAdapter : IStockScoringEngine
{
    public (IReadOnlyList<ScoreDimension> Dimensions,
            decimal? RawPriceTarget,
            decimal? ExpectedPrice,
            int AnalystCount,
            int? DaysUntilEarnings,
            InvestmentProfile InvestmentProfile,
            int? EpsBeatStreak,
            int? RevenueBeatStreak,
            double? CompounderScore,
            double? CatalystScore,
            double? MomentumProfileScore) Compute(StockAnalysisData data, StockAnalysisOptions options)
        => StockScoringEngine.Compute(data, options);

    public RingScoreResult ComputeRing(StockAnalysisData data, StockAnalysisOptions options)
        => FactorRingEngine.Compute(data, options);

    public (decimal? RawPriceTarget,
            decimal? ExpectedPrice,
            int      AnalystCount,
            int?     DaysUntilEarnings,
            InvestmentProfile InvestmentProfile,
            int?     EpsBeatStreak,
            int?     RevenueBeatStreak,
            double?  InsiderActivityScore,
            double?  ShortPressureScore) ComputeMeta(StockAnalysisData data, RingScoreResult ring, StockAnalysisOptions options)
        => StockScoringEngine.ComputeMeta(data, ring, options);

    public bool ComputeIsTopAnalystPick(IReadOnlyList<TipRanksAnalystRating> ratings, StockAnalysisOptions options)
        => StockScoringEngine.ComputeIsTopAnalystPick(ratings, options);

    public double ComputeAnalystQualityScore(double? successRate, double? avgReturn)
        => StockScoringEngine.ComputeAnalystQualityScore(successRate, avgReturn);

    public IReadOnlyList<StockInsightItem> ComputeInsights(
        IReadOnlyList<ScoreDimension> dimensions,
        StockAnalysisMeta meta,
        double? shortInterestPercent,
        SellAnalysis? sellAnalysis)
        => StockScoringEngine.ComputeInsights(dimensions, meta, shortInterestPercent, sellAnalysis);

    public (string CssClass, string Tooltip) ClassifyShortInterest(double? shortInterestPercent, double? shortRatioDays)
        => StockScoringEngine.ClassifyShortInterest(shortInterestPercent, shortRatioDays);

    public SellAnalysis ComputeSellAnalysis(
        double? overallScore,
        double? momentumScore,
        double? convictionScore,
        double? velocity,
        double? relativeReturn7d,
        double? expectedUpsidePercent,
        IReadOnlyList<StockPrice> recentPrices,
        StockAnalysisOptions options,
        StockAnalysisData? data = null)
        => StockScoringEngine.ComputeSellAnalysis(overallScore, momentumScore, convictionScore, velocity, relativeReturn7d, expectedUpsidePercent, recentPrices, options, data);
}
