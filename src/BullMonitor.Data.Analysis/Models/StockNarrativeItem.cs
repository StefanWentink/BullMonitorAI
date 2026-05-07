namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A categorized narrative insight about a stock. Richer than <see cref="StockInsightItem"/>:
/// each item belongs to a named category, carries a severity, and uses natural language.
/// </summary>
/// <param name="Category">
/// Grouping key: "strength", "concern", "catalyst", "metric", "sell_signal".
/// </param>
/// <param name="Severity">
/// "positive", "neutral", or "negative". Drives icon/color in UI.
/// </param>
/// <param name="Headline">One-line natural-language summary shown as the primary text.</param>
/// <param name="Detail">
/// Supporting context sentence. Null when the headline is self-explanatory.
/// </param>
/// <param name="Pillar">
/// Which four-pillar this relates to: "foundation", "trajectory", "timing", "environment", or null for cross-cutting.
/// </param>
public sealed record StockNarrativeItem(
    string Category,
    string Severity,
    string Headline,
    string? Detail,
    string? Pillar);
