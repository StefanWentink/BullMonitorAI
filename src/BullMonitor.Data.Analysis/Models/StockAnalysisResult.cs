using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Full analysis result for a single stock: identity, key raw metrics, data freshness,
/// computed scores, and the original provider snapshots for detail views.
/// </summary>
public class StockAnalysisResult
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public int IndustryId { get; init; }
    public required string Sector { get; init; }
    public required string Industry { get; init; }
    public required string Exchange { get; init; }

    // ── Key metrics surfaced for list views ────────────────────────────────────────

    /// <summary>Most recent closing price (StockPrice.Close, falling back to Zacks Last).</summary>
    public decimal? CurrentPrice { get; init; }

    /// <summary>Zacks proprietary rank: 1 = Strong Buy … 5 = Strong Sell.</summary>
    public byte? ZacksRank { get; init; }

    /// <summary>TipRanks SmartScore: 1–10, higher is better.</summary>
    public int? SmartScore { get; init; }

    /// <summary>Annual dividend yield (Zacks preferred, TipRanks Yield as fallback).</summary>
    public decimal? DividendYield { get; init; }

    /// <summary>Analyst consensus upside potential relative to the current price.</summary>
    public double? AnalystUpsidePercent { get; init; }

    /// <summary>Analyst consensus 12-month price target.</summary>
    public decimal? AnalystPriceTarget { get; init; }

    /// <summary>Number of live analysts contributing to <see cref="AnalystPriceTarget"/>.</summary>
    public int AnalystCount { get; init; }

    // ── Data freshness ─────────────────────────────────────────────────────────────

    public DateOnly? ZacksDataDate { get; init; }
    public DateOnly? TipRanksDataDate { get; init; }
    public DateOnly? PriceDataDate { get; init; }

    // ── Computed scores ────────────────────────────────────────────────────────────

    public StockScores Scores { get; init; } = new();

    // ── Full provider snapshots (for detail views) ─────────────────────────────────

    public ZacksRating? LatestZacks { get; init; }
    public TipRanksRating? LatestTipRanks { get; init; }
    public StockPrice? LatestPrice { get; init; }
    public FmpRating? LatestFmp { get; init; }
    public YahooRating? LatestYahoo { get; init; }
}
