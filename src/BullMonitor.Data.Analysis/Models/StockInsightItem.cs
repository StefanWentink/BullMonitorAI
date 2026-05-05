namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A single pre-evaluated insight for a stock, categorised by the lens it belongs to.
/// <list type="bullet">
///   <item><b>foundation</b> — "Is this business worth owning?" (profitability, balance sheet, growth, capital efficiency, valuation)</item>
///   <item><b>opportunity</b> — "Is NOW the right time to buy?" (price momentum, earnings catalyst, smart money, breakout signals)</item>
///   <item><b>risk</b> — active warnings, deterioration signals, or sell-analysis conditions that are currently met</item>
/// </list>
/// </summary>
public sealed record StockInsightItem(
    /// <summary>"foundation", "opportunity", or "risk".</summary>
    string Type,
    /// <summary>Human-readable label for the insight.</summary>
    string Text,
    /// <summary>Optional supporting detail sentence. Null when no elaboration is needed.</summary>
    string? Detail);
