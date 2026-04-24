using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per SEC-reported insider transaction.  Natural key: ExternalId (TipRanks _id).
/// New transactions are appended on each sync; existing rows are never touched.
/// Replaces the aggregate-only counts previously stored in <see cref="TipRanksRating"/>.
/// </summary>
public class TipRanksInsiderTransaction : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>TipRanks _id for deduplication.  Null for manually back-filled records.</summary>
    public string? ExternalId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>"Buy" | "Sell".</summary>
    public required string TransactionType { get; set; }

    /// <summary>TipRanks action classification: "informativeBuy" | "uninformativeBuy" | "informativeSell" | "uninformativeSell".</summary>
    public string? ActionType { get; set; }

    public long? SharesAmount { get; set; }
    public string? InsiderName { get; set; }

    /// <summary>e.g. "Director", "Officer", "10% Owner".</summary>
    public string? InsiderRole { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
