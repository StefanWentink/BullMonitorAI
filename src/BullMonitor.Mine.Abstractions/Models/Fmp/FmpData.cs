using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.Fmp;

/// <summary>
/// Combined FMP data payload returned by <c>FmpProvider.GetSnapshot</c>.
/// Preserves every piece of information returned by the FMP API in a single
/// round-trip so callers can store or process each record without re-fetching.
/// </summary>
public sealed class FmpData : IProviderData<RatingConsensus>
{
    // ── Analyst consensus ─────────────────────────────────────────────────────

    /// <summary>
    /// Aggregated buy/hold/sell analyst consensus with price targets.
    /// Computed from recent upgrade/downgrade events, or from the
    /// FMP price-target-consensus endpoint as a fallback.
    /// </summary>
    public RatingConsensus? Snapshot { get; init; }

    // ── Rating events ─────────────────────────────────────────────────────────

    /// <summary>Full upgrade/downgrade history returned by the FMP API.</summary>
    public IReadOnlyList<RatingEvent> RatingEvents { get; init; } = [];

    // ── Price data ────────────────────────────────────────────────────────────

    /// <summary>
    /// Latest quote price (from <c>/v3/quote/{symbol}</c>).
    /// </summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>
    /// Historical OHLCV data.
    /// May be empty — FMP free tier is limited to 100 requests/day so
    /// historical price fetches are skipped during bulk sync.
    /// </summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];
}
