using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per individual analyst rating event from TipRanks <c>models.ratings[]</c>.
/// Natural key: ExternalId (TipRanks _id).
/// New events are appended on each sync; existing rows are never touched.
/// Supersedes the aggregate-only buy/hold/sell counts in <see cref="TipRanksRating"/>.
/// </summary>
public class TipRanksAnalystRating : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>TipRanks _id field — unique per rating event; used for deduplication.</summary>
    public string? ExternalId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>"buy" | "hold" | "sell".</summary>
    public required string NewRating { get; set; }

    /// <summary>"upgraded" | "downgraded" | "initiated" | "reiterated".</summary>
    public string? Action { get; set; }

    public decimal? PriceTarget { get; set; }
    public decimal? PreviousPriceTarget { get; set; }

    public string? AnalystFirm { get; set; }
    public string? AnalystName { get; set; }

    /// <summary>TipRanks analyst rank (lower value = higher-ranked).</summary>
    public int? AnalystRank { get; set; }

    /// <summary>Ratio of analyst's successful calls (0–1).</summary>
    public double? AnalystSuccessRate { get; set; }

    /// <summary>Average return across all the analyst's rated stocks.</summary>
    public double? AnalystAvgReturn { get; set; }

    public string? NewsTitle { get; set; }
    public string? NewsUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
