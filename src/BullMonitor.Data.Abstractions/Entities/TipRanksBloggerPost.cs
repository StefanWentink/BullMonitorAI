using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// An individual blogger post from TipRanks <c>models.ratings[]</c> on stock-bloggers.
/// Natural key: ExternalId (TipRanks _id).
/// 12-101 posts per stock, ~12 months of history.
/// </summary>
public class TipRanksBloggerPost : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>TipRanks _id for deduplication.</summary>
    public string? ExternalId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>"buy" | "sell".</summary>
    public required string Position { get; set; }

    public string? Action { get; set; }
    public string? BloggerName { get; set; }
    public string? BloggerFirm { get; set; }
    public int? BloggerRank { get; set; }
    public double? BloggerSuccessRate { get; set; }
    public double? BloggerAvgReturn { get; set; }
    public string? ArticleUrl { get; set; }
    public string? ArticleSite { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
