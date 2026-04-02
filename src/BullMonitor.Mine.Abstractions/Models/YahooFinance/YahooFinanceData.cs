using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.YahooFinance;

/// <summary>
/// Combined Yahoo Finance data payload returned by <c>YahooFinanceProvider.GetSnapshot</c>.
/// Preserves every piece of information returned by the Yahoo Finance API in a single
/// round-trip so callers can store or process each record without re-fetching.
/// </summary>
public sealed class YahooFinanceData : IProviderData<RatingConsensus>
{
    // ── Analyst consensus ─────────────────────────────────────────────────────

    /// <summary>
    /// Aggregated buy/hold/sell analyst consensus with price targets.
    /// Derived from the Yahoo Finance <c>recommendationTrend</c> and
    /// <c>financialData</c> modules.
    /// </summary>
    public RatingConsensus? Snapshot { get; init; }

    // ── Rating events ─────────────────────────────────────────────────────────

    /// <summary>Full upgrade/downgrade history from the <c>upgradeDowngradeHistory</c> module.</summary>
    public IReadOnlyList<RatingEvent> RatingEvents { get; init; } = [];

    // ── Price data ────────────────────────────────────────────────────────────

    /// <summary>Latest session price extracted from the chart endpoint meta.</summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>Historical OHLCV data from the Yahoo Finance chart endpoint.</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];
}
