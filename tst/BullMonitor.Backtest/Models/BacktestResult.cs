namespace BullMonitor.Backtest.Models;

/// <summary>
/// Result of a single backtest week: which stocks were picked, what happened.
/// </summary>
internal sealed record WeekResult(
    DateOnly ReferenceDate,
    int UniverseSize,
    double UniverseMedianReturn30d,
    double UniverseAvgReturn30d,
    double? SpyReturn30d,
    IReadOnlyList<PickResult> Picks,
    /// <summary>All universe 30d returns sorted ascending — used for percentile calculations.</summary>
    IReadOnlyList<double> UniverseReturn30dSorted,
    /// <summary>How many stocks in the universe had at least one TipRanks snapshot.</summary>
    int StocksWithTipRanks = 0,
    /// <summary>How many stocks had 2+ TipRanks snapshots (needed for delta leaves).</summary>
    int StocksWithTipRanksDeltas = 0,
    /// <summary>How many stocks had at least one Zacks snapshot.</summary>
    int StocksWithZacks = 0);

/// <summary>
/// One picked stock's forward performance.
/// </summary>
internal sealed record PickResult(
    int StockId,
    string Symbol,
    string Name,
    double Score,
    int Rank,
    double? Return7d,
    double? Return14d,
    double? Return30d,
    double? ExcessReturn30d);

/// <summary>
/// Aggregated results across all backtest weeks for a single scenario.
/// </summary>
internal sealed record ScenarioSummary(
    string ScenarioName,
    string RankingCriterion,
    int TopN,
    int WeeksEvaluated,
    int WeeksWithData,
    double AvgPickReturn30d,
    double AvgUniverseReturn30d,
    double AvgExcessReturn30d,
    double AvgSpyReturn30d,
    double HitRate,
    double Top10PctRate,
    /// <summary>Median excess return — robust to outliers. Compare with mean to detect power-law signals.</summary>
    double MedianExcessReturn30d,
    /// <summary>Fraction of picks sharing the exact same score (indicates tie/lottery).</summary>
    double ScoreTieRate,
    /// <summary>Worst single pick excess return across all weeks.</summary>
    double? WorstPickExcess,
    /// <summary>Best single pick excess return across all weeks.</summary>
    double? BestPickExcess,
    IReadOnlyList<WeekResult> WeekResults);
