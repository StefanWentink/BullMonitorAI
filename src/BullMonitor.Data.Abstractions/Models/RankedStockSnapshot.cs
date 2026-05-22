namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Lightweight projection from StockScoreHistory + Stock metadata for the dashboard ranked list.
/// Avoids loading the full object graph — single SQL query, no re-scoring needed.
/// </summary>
public sealed record RankedStockSnapshot
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public required string Sector { get; init; }
    public required string Industry { get; init; }
    public required string Exchange { get; init; }

    public DateOnly SnapshotDate { get; init; }

    // ── Pillar scores ─────────────────────────────────────────────────────────
    public double? FoundationScore { get; init; }
    public double? CurrentSignalScore { get; init; }
    public double? SignalMomentumScore { get; init; }
    public double? RelativePositioningScore { get; init; }
    public double? FinalScore { get; init; }

    // ── Velocities ────────────────────────────────────────────────────────────
    public double? FoundationVelocity { get; init; }
    public double? CurrentSignalVelocity { get; init; }
    public double? SignalMomentumVelocity { get; init; }
    public double? RelativePositioningVelocity { get; init; }

    // ── Supplementary stock data (latest provider snapshots) ──────────────────
    public decimal? CurrentPrice { get; init; }
    public byte? ZacksRank { get; init; }
    public int? SmartScore { get; init; }
    public DateOnly? TipRanksDataDate { get; init; }
    public DateOnly? ZacksDataDate { get; init; }
    public DateOnly? PriceDataDate { get; init; }
}
