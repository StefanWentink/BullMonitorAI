using BullMonitor.Common.Enums;

namespace BullMonitor.Data.Abstractions.Entities;

public class StockRating
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public DateTime RatingDate { get; set; }
    public required string Rating { get; set; }
    /// <summary>Raw numeric score as reported by the provider (e.g. Zacks Rank 1–5).</summary>
    public decimal? NumericScore { get; set; }
    /// <summary>Normalized score 0–100 where 100 = strongest buy signal.</summary>
    public decimal? Score { get; set; }
    public decimal? TargetPrice { get; set; }
    public string? Recommendation { get; set; }
    /// <summary>Number of buy-rated analysts in the consensus (null for single-analyst events).</summary>
    public int? BuyCount { get; set; }
    /// <summary>Number of hold-rated analysts in the consensus (null for single-analyst events).</summary>
    public int? HoldCount { get; set; }
    /// <summary>Number of sell-rated analysts in the consensus (null for single-analyst events).</summary>
    public int? SellCount { get; set; }
    public string? RawData { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
    public ProviderName ProviderName { get; set; } = ProviderName.None;
}

