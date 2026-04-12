namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A stock whose OverallScore improved materially between two reference dates.
/// Only stocks with TipRanks data in both snapshots are included.
/// </summary>
public record StockRiserResult
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public required string Sector { get; init; }
    public required string Exchange { get; init; }
    public decimal? CurrentPrice { get; init; }
    public double CurrentScore { get; init; }
    public double PastScore { get; init; }
    /// <summary>CurrentScore − PastScore, always positive (non-risers are excluded).</summary>
    public double ScoreDelta { get; init; }
    public required string CurrentAdvice { get; init; }
    public required string PastAdvice { get; init; }
    /// <summary>The reference date used for the historical (past) snapshot.</summary>
    public DateOnly PastDate { get; init; }
}
