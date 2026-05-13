namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// An individual blogger post with quality metrics from TipRanks stock-bloggers tab.
/// Source: <c>models.ratings[]</c> + <c>models.experts[]</c> on stock-bloggers.
/// </summary>
public sealed class BloggerPostRecord
{
    public required string Symbol { get; init; }
    public string? ExternalId { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>"buy" | "sell".</summary>
    public required string Position { get; init; }

    public string? Action { get; init; }
    public string? BloggerName { get; init; }
    public string? BloggerFirm { get; init; }
    public int? BloggerRank { get; init; }
    public double? BloggerSuccessRate { get; init; }
    public double? BloggerAvgReturn { get; init; }
    public string? ArticleUrl { get; init; }
    public string? ArticleSite { get; init; }
}
