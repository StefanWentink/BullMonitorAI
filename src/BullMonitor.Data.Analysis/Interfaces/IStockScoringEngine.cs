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

    /// <summary>
    /// Lightweight metadata path for the ring-engine ranked-list hot path.
    /// Extracts price targets, analyst counts, dates, EPS streaks, and investment profile
    /// from ring pillar scores — no full legacy dimension scoring required.
    /// </summary>
    (decimal? RawPriceTarget,
     decimal? ExpectedPrice,
     int AnalystCount,
     int? DaysUntilEarnings,
     InvestmentProfile InvestmentProfile,
     int? EpsBeatStreak,
     int? RevenueBeatStreak,
     double? InsiderActivityScore,
     double? ShortPressureScore) ComputeMeta(StockAnalysisData data, RingScoreResult ring, StockAnalysisOptions options);

    /// <summary>
    /// Returns a <see cref="RingScoreResult"/> with all ring nodes, forward momentum,
    /// and the blended ConvictionScore (ring × 0.40 + forward × 0.60).
    /// Safe to call regardless of <see cref="StockAnalysisOptions.UseRingEngine"/> —
    /// the flag is advisory; callers decide whether to consume the result.
    /// </summary>
    RingScoreResult ComputeRing(StockAnalysisData data, StockAnalysisOptions options);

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
        StockAnalysisOptions options,
        StockAnalysisData? data = null);
}

public enum SignalType
{
    None = 0,
    Bullish = 1,
    Bearish = 2,
    Neutral = 3
}

public class StockDistribution
{
    public int Days { get; set; }
    public SignalType Signal { get; set; }
    public double? Quantile { get; set; }
    public double? StandardDeviation { get; set; }
}

public class QuarterTrend
{
    public int Quarter { get; set; }
    public int Year { get; set; }
    public double? Revenue { get; set; }
    public double? Earnings { get; set; }
    public double? CashFlow { get; set; }
    public double? Dividend { get; set; }
}
