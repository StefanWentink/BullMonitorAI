namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Aggregate statistics over all active scored stocks, returned by
/// <see cref="Interfaces.IStockAnalysisService.GetStats"/>.
/// Only stocks with a TipRanks snapshot are included in <see cref="TotalCount"/>;
/// stocks lacking enough data to produce an <see cref="OverallScore"/> are counted
/// separately so callers can assess data coverage.
/// </summary>
public record AnalysisStatsResult(
    int TotalCount,
    int ScoredCount,
    int HighConviction,
    double? AvgScore)
{
    /// <summary>
    /// Percentage of scored stocks that qualify as high-conviction (score ≥ 70).
    /// Pre-computed to avoid duplicating the formula in every client.
    /// </summary>
    public int HighConvictionPercent =>
        ScoredCount > 0 ? (int)Math.Round((double)HighConviction / ScoredCount * 100) : 0;
}
