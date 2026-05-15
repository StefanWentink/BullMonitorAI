using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services.V2;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Injectable adapter that delegates scoring to <see cref="ScoringEngineV2"/>.
/// Utility methods (meta extraction, insights, sell analysis) still delegate to the
/// static <see cref="StockScoringEngine"/> until they are migrated.
/// </summary>
internal sealed class StockScoringEngineAdapter(
    ScoringEngineV2 Engine,
    IOptions<StockAnalysisOptions> Options) : IStockScoringEngine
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
    {
        // Legacy path — delegate to ComputeRing + ComputeMeta
        var ring = ComputeRing(data, options);
        var meta = ComputeMeta(data, ring, options);
        return (ring.RingDimensions, meta.RawPriceTarget, meta.ExpectedPrice,
                meta.AnalystCount, meta.DaysUntilEarnings, meta.InvestmentProfile,
                meta.EpsBeatStreak, meta.RevenueBeatStreak, null, null, null);
    }

    public RingScoreResult ComputeRing(StockAnalysisData data, StockAnalysisOptions options)
    {
        var result = Engine.Score(data);

        // Map v2 pillars into RingDimensions that the analysis service expects
        var ringDimensions = new List<ScoreDimension>();

        // Overall score dimension
        if (result.FinalScore.HasValue)
            ringDimensions.Add(new ScoreDimension("Overall", "Overall", "", 0, result.FinalScore, 1.0, []));

        // Map pillars to legacy dimension names
        if (result.CurrentSignalDimension is not null)
            ringDimensions.Add(result.CurrentSignalDimension with { Name = "AnalystConviction", Label = "Analyst Conviction" });
        if (result.SignalMomentumDimension is not null)
            ringDimensions.Add(result.SignalMomentumDimension with { Name = "Momentum", Label = "Momentum" });
        if (result.FoundationDimension is not null)
            ringDimensions.Add(result.FoundationDimension with { Name = "Fundamental", Label = "Fundamental" });
        if (result.RelativePositioningDimension is not null)
            ringDimensions.Add(result.RelativePositioningDimension with { Name = "Growth", Label = "Growth" });

        return new RingScoreResult
        {
            RingDimensions = ringDimensions,
            FoundationDimensions = result.FoundationDimension?.SubScores ?? [],
            OpportunityDimensions = result.CurrentSignalDimension?.SubScores ?? [],
            OverallRingScore = ringDimensions.FirstOrDefault(d => d.Name == "Overall"),
            FoundationScore = result.FoundationScore,
            OpportunityScore = result.CurrentSignalScore,
            ForwardMomentumScore = result.SignalMomentumDimension,
            ConvictionScore = result.FinalScore,
            AdjustedConvictionScore = result.FinalScore,
            ConvictionModifiers = [],
            ActiveForwardSignals = 0,
            ConvergencePremiumApplied = result.ConfluenceMultiplier > 1.0,
            FourPillar = FourPillarResult.FromScoringResult(result),
        };
    }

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
