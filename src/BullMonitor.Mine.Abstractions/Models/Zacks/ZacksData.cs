using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.Zacks;

/// <summary>
/// Combined Zacks data payload returned by the provider.
/// Each property corresponds to a class produced by one of the
/// BullMonitor.Mine.Zacks.Extensions mappers, assembled in a single
/// round-trip so callers can store every record without re-fetching.
/// </summary>
public sealed class ZacksData : IProviderData<ZacksSnapshotData>
{
    // ── ZacksSnapshotExtensions ───────────────────────────────────────────────

    /// <summary>Rank, fundamentals and valuation snapshot (from quote feed).</summary>
    public ZacksSnapshotData? Snapshot { get; init; }

    // ── ZacksPriceExtensions ──────────────────────────────────────────────────

    /// <summary>Current session OHLCV price (from quote feed).</summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>All available daily close-price history (from chart endpoint).</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];

    // ── ZacksRatingExtensions ─────────────────────────────────────────────────

    /// <summary>Current Zacks Rank expressed as a consensus object (from quote feed).</summary>
    public RatingConsensus? RatingConsensus { get; init; }

    /// <summary>Current Zacks Rank expressed as a single rating event (from quote feed).</summary>
    public RatingEvent? RatingEvent { get; init; }

    // ── ZacksEarningsExtensions ───────────────────────────────────────────────

    /// <summary>Forward EPS estimates and surprise history (from quote feed + chart endpoint).</summary>
    public EarningsEstimateResult? EarningsEstimate { get; init; }
}
