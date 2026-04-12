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
    double? AvgScore);
