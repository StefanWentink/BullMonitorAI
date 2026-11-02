using BullMonitor.Data.Analysis.Services;

namespace BullMonitor.Backtest.Models;

/// <summary>
/// Result of a single backtest week: which stocks were picked, what happened.
/// </summary>
internal sealed record WeekResult(
    DateOnly ReferenceDate,
    int UniverseSize,
    double UniverseMedianReturn30d,
    double UniverseAvgReturn30d,
    double UniverseMedianReturn14d,
    double UniverseAvgReturn14d,
    double? SpyReturn30d,
    double? SpyReturn14d,
    IReadOnlyList<PickResult> Picks,
    /// <summary>All universe 30d returns sorted ascending — used for percentile calculations.</summary>
    IReadOnlyList<double> UniverseReturn30dSorted,
    /// <summary>All universe 14d returns sorted ascending — used for percentile calculations.</summary>
    IReadOnlyList<double> UniverseReturn14dSorted,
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
    double? ExcessReturn14d,
    double? ExcessReturn30d,
    /// <summary>Risk-gate level (1 low .. 5 very high) as-of the reference date.</summary>
    int? RiskLevel = null,
    /// <summary>Worst close vs entry inside the 30d holding period (0 or negative).</summary>
    double? MaxDrawdown30d = null,
    /// <summary>Keys of the risk checks that fired for this pick.</summary>
    IReadOnlyList<string>? RiskFlags = null,
    /// <summary>Raw risk facts for this pick, used by the threshold sweep.</summary>
    RiskGateInput? RiskInput = null);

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
    double AvgPickReturn14d,
    double AvgUniverseReturn14d,
    double AvgExcessReturn14d,
    double AvgSpyReturn30d,
    double AvgSpyReturn14d,
    double HitRate,
    double HitRate14d,
    double Top10PctRate,
    /// <summary>Median excess return 30d — robust to outliers.</summary>
    double MedianExcessReturn30d,
    /// <summary>Median excess return 14d — robust to outliers.</summary>
    double MedianExcessReturn14d,
    /// <summary>Fraction of picks sharing the exact same score (indicates tie/lottery).</summary>
    double ScoreTieRate,
    /// <summary>Worst single pick excess return across all weeks.</summary>
    double? WorstPickExcess,
    /// <summary>Best single pick excess return across all weeks.</summary>
    double? BestPickExcess,
    IReadOnlyList<WeekResult> WeekResults,
    /// <summary>Downside stats for all picks.</summary>
    DownsideStats? Downside = null,
    /// <summary>Downside stats for picks the risk gate would have allowed (level 1-3).</summary>
    DownsideStats? Gated = null,
    /// <summary>Downside stats for picks the risk gate would have flagged Avoid (level 4-5).</summary>
    DownsideStats? Avoided = null,
    /// <summary>Effect of each individual risk check (fired vs not fired).</summary>
    IReadOnlyList<FlagEffect>? FlagEffects = null,
    /// <summary>Gate threshold variants evaluated on this scenario's picks.</summary>
    IReadOnlyList<RiskSweepRow>? RiskSweep = null);
