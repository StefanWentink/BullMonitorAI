namespace BullMonitor.Backtest.Models;

/// <summary>
/// Per-leaf quintile analysis result: how well does a leaf's level or delta predict excess returns?
/// </summary>
internal sealed record LeafQuintileResult(
    /// <summary>Leaf name (e.g. "Momentum12M", "PutCallRatio").</summary>
    string LeafName,
    /// <summary>Which pillar contains this leaf.</summary>
    string PillarName,
    /// <summary>Which sub-pillar contains this leaf.</summary>
    string SubPillarName,
    /// <summary>"Level" for current score, "Delta" for 4-week change.</summary>
    string SignalType,
    /// <summary>Declared weight in the sub-pillar.</summary>
    double Weight,
    /// <summary>Number of stock-week observations used.</summary>
    int ObservationCount,
    /// <summary>Average excess return for stocks in quintile 1 (top 20% of this leaf).</summary>
    double? Q1ExcessReturn,
    /// <summary>Average excess return for stocks in quintile 5 (bottom 20% of this leaf).</summary>
    double? Q5ExcessReturn,
    /// <summary>Q1 − Q5 spread: positive means "high leaf score → better returns".</summary>
    double? Spread,
    /// <summary>Monotonicity score: fraction of adjacent quintile pairs in correct order (0–1).</summary>
    double Monotonicity,
    /// <summary>Hit rate: fraction of Q1 stocks that beat the universe median.</summary>
    double? Q1HitRate,
    /// <summary>Average excess returns for each quintile [Q1..Q5].</summary>
    IReadOnlyList<double?> QuintileReturns,
    /// <summary>Average excess return for top decile (top 10% of signal).</summary>
    double? D1ExcessReturn,
    /// <summary>Average excess return for bottom decile (bottom 10% of signal).</summary>
    double? D10ExcessReturn,
    /// <summary>D1 − D10 spread: concentration of edge in top 10%.</summary>
    double? D1Spread,
    /// <summary>Hit rate: fraction of D1 (top 10%) stocks that beat the universe median.</summary>
    double? D1HitRate,
    /// <summary>Forward horizon in weeks (4, 8, or 12).</summary>
    int HorizonWeeks);

/// <summary>
/// One stock-week observation for the leaf-level backtest.
/// </summary>
internal sealed record LeafObservation(
    int StockId,
    string Symbol,
    DateOnly ReferenceDate,
    string LeafName,
    string PillarName,
    string SubPillarName,
    double Weight,
    /// <summary>Leaf score at reference date (0–100). Null if unavailable.</summary>
    double? Level,
    /// <summary>Leaf score change over 4 weeks (current − 4 weeks ago). Null if no prior snapshot.</summary>
    double? Delta,
    /// <summary>Excess return over SPY at +4 weeks.</summary>
    double? ExcessReturn4w,
    /// <summary>Excess return over SPY at +8 weeks.</summary>
    double? ExcessReturn8w,
    /// <summary>Excess return over SPY at +12 weeks.</summary>
    double? ExcessReturn12w);
