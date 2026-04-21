namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A single pre-evaluated strength or warning signal for a stock.
/// Mirrors the same pattern as <see cref="SellCondition"/> so the frontend
/// renders both sell conditions and general insights with a single component.
/// </summary>
public sealed record StockInsightItem(
    /// <summary>"strength" or "warning".</summary>
    string Type,
    /// <summary>Human-readable label for the insight.</summary>
    string Text,
    /// <summary>Optional supporting detail sentence. Null when no elaboration is needed.</summary>
    string? Detail);
