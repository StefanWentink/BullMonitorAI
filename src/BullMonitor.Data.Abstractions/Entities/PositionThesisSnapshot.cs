namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Captures the scoring thesis at the time of a buy transaction.
/// Stores the top-N leaves (by contribution) that justified the position entry.
/// Used by the thesis tracker to detect degradation of the original investment rationale.
/// </summary>
public class PositionThesisSnapshot
{
    public long Id { get; set; }

    /// <summary>Foreign key to the stock.</summary>
    public int StockId { get; set; }

    /// <summary>Date the position was opened (transaction date).</summary>
    public DateOnly EntryDate { get; set; }

    /// <summary>Price at entry.</summary>
    public decimal EntryPrice { get; set; }

    /// <summary>FinalScore (ConvictionScore) at buy time.</summary>
    public double EntryScore { get; set; }

    /// <summary>Foundation pillar score at buy time.</summary>
    public double? FoundationScore { get; set; }

    /// <summary>Current Signal pillar score at buy time.</summary>
    public double? CurrentSignalScore { get; set; }

    /// <summary>Signal Momentum pillar score at buy time.</summary>
    public double? SignalMomentumScore { get; set; }

    /// <summary>Relative Positioning pillar score at buy time.</summary>
    public double? RelativePositioningScore { get; set; }

    /// <summary>
    /// JSON array of the top-N leaves at buy time.
    /// Format: [{ "name": "PriceTargetMomentum", "pillar": "SignalMomentum", "score": 82.3, "weight": 0.18 }, ...]
    /// </summary>
    public string TopLeavesJson { get; set; } = "[]";

    /// <summary>
    /// JSON of the full four-pillar breakdown at entry (same format as StockScoreHistory breakdowns).
    /// Allows detailed thesis comparison on demand.
    /// </summary>
    public string? FullBreakdownJson { get; set; }

    /// <summary>Whether this thesis is still active (position still held).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Date the position was closed (sell). Null while active.</summary>
    public DateOnly? ExitDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
