namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Slim analysis result used for ranked list views.
/// Contains identity, key raw metrics, data freshness and the named per-dimension
/// <see cref="StockScores"/> needed to drive a columnar stock-list table.
/// Provider snapshots are intentionally omitted — use <see cref="StockDetailResult"/> for detail views.
/// </summary>
public class StockSummaryResult
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public int IndustryId { get; init; }
    public required string Sector { get; init; }
    public required string Industry { get; init; }
    public required string Exchange { get; init; }

    // ── Key metrics ────────────────────────────────────────────────────────────────

    /// <summary>Most recent closing price (StockPrice.Close, falling back to Zacks Last).</summary>
    public decimal? CurrentPrice { get; init; }

    /// <summary>Zacks proprietary rank: 1 = Strong Buy … 5 = Strong Sell.</summary>
    public byte? ZacksRank { get; init; }

    /// <summary>Previous Zacks rank (from prior weekly snapshot). Null when no prior exists.</summary>
    public byte? ZacksRankPrior { get; init; }

    /// <summary>TipRanks SmartScore: 1–10, higher is better.</summary>
    public int? SmartScore { get; init; }

    /// <summary>Previous SmartScore (from prior weekly snapshot). Null when no prior exists.</summary>
    public int? SmartScorePrior { get; init; }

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
    public DateOnly? EdgarDataDate { get; init; }
    public DateOnly? FinvizDataDate { get; init; }

    // ── Computed scores ────────────────────────────────────────────────────────────

    /// <summary>
    /// Named per-dimension scores driving the table columns.
    /// Also carries <see cref="StockScores.BuyAdvice"/>, <see cref="StockScores.ExpectedPrice"/>,
    /// <see cref="StockScores.RsRating"/>, <see cref="StockScores.DaysUntilEarnings"/> and
    /// <see cref="StockScores.ShortInterestPercent"/>.
    /// </summary>
    public StockScores Scores { get; init; } = new();

    /// <summary>
    /// 1-based ordinal rank in the scored active-stock universe (1 = highest OverallScore).
    /// Set by <c>StockAnalysisService.GetRankedStocks</c> after ordering; null for non-ranked queries.
    /// </summary>
    public int? Rank { get; set; }

    // ── Score velocity ──────────────────────────────────────────────────────────────

    /// <summary>OverallScore delta since the last persisted snapshot.  Null when no baseline exists.</summary>
    public double? ScoreVelocity { get; init; }

    /// <summary>OverallScore delta vs. the closest snapshot on or before 7 days ago. Null when no baseline exists.</summary>
    public double? ScoreVelocity7d { get; init; }

    /// <summary>OverallScore delta vs. the closest snapshot on or before 28 days ago. Null when no baseline exists.</summary>
    public double? ScoreVelocity28d { get; init; }

    /// <summary>True when ScoreVelocity exceeds the configured threshold — the 🔥 rising-star signal.</summary>
    public bool IsAccelerating { get; init; }

    /// <summary>
    /// Standard deviation of OverallScore over the last 20 snapshots.
    /// Low stability (high σ) = thesis uncertainty. High stability + high score = high-conviction compounder.
    /// Null when fewer than 5 snapshots are available.
    /// </summary>
    public double? ScoreStability { get; init; }

    /// <summary>True when at least one top-rated analyst (quality ≥ threshold) has a buy-equivalent rating within the configured look-back window.</summary>
    public bool IsTopAnalystPick { get; init; }

    /// <summary>Calendar days until the next scheduled earnings announcement. Null when unknown.</summary>
    public int? DaysUntilEarnings { get; init; }

    /// <summary>Consecutive fiscal quarters beating EPS consensus. Null when no earnings history.</summary>
    public int? EpsBeatStreak { get; init; }

    /// <summary>
    /// Percentile rank (0–100) within the stock's own sector, based on ConvictionScore (ring engine) or OverallScore (legacy).
    /// 95 means the stock ranks in the top 5% of its sector. Null when sector has fewer than 5 stocks.
    /// </summary>
    public double? SectorPercentile { get; set; }

    /// <summary>
    /// Number of active breakout signals (0–6) based on empirically validated fundamental indicators.
    /// Only populated when ≥ 3 signals are active. Null otherwise.
    /// </summary>
    public int? BreakoutSignalCount { get; set; }

    /// <summary>
    /// Names of active breakout signals. Empty when fewer than 3 are active.
    /// </summary>
    public IReadOnlyList<string> BreakoutSignals { get; init; } = [];

    // ── Price returns ───────────────────────────────────────────────────────────────

    /// <summary>7-day price return percentage. Null when insufficient price history.</summary>
    public double? PriceReturn7d { get; init; }

    /// <summary>28-day price return percentage. Null when insufficient price history.</summary>
    public double? PriceReturn28d { get; init; }

    /// <summary>SPY 7-day return percentage. Null when insufficient SPY price history.</summary>
    public double? MarketReturn7d { get; init; }

    /// <summary>SPY 28-day return percentage. Null when insufficient SPY price history.</summary>
    public double? MarketReturn28d { get; init; }

    /// <summary>Sector ETF 28-day return percentage. Null when sector ETF unmapped or insufficient data.</summary>
    public double? SectorReturn28d { get; init; }

    /// <summary>Stock 7-day return minus SPY 7-day return (percentage points). Null when either is unavailable.</summary>
    public double? RelativeReturn7d { get; init; }

    /// <summary>Stock 28-day return minus SPY 28-day return (percentage points). Null when either is unavailable.</summary>
    public double? RelativeReturn28d { get; init; }

    // ── Pre-classified signals (business logic lives here, not in frontend) ─────────

    /// <summary>True when relative 28d return is below 15% — stock hasn't broken out yet.</summary>
    public bool IsNotBrokenOut { get; init; }

    /// <summary>True when the final week accounts for ≥40% of 4-week relative outperformance.</summary>
    public bool IsPriceAccelerating { get; init; }

    /// <summary>True when PT upside ≥15% OR (28d return ≥30% AND PT still positive).</summary>
    public bool HasStrongPT { get; init; }

    /// <summary>True when 7d drop ≤5% AND 28d drop ≤10%.</summary>
    public bool HasNoPriceDrops { get; init; }

    /// <summary>Short interest classification: null (unavailable), "mid" (10-20%), "high" (>20%).</summary>
    public string? ShortInterestLevel { get; init; }

    /// <summary>True when ≥3 insider buys in 3 months AND zero insider sells — smart money accumulating.</summary>
    public bool IsInsiderAccumulating { get; init; }

    /// <summary>
    /// Returns a copy with FourPillar.SubScores stripped for slim API serialization.
    /// </summary>
    public StockSummaryResult WithSlimFourPillar() =>
        Scores.FourPillar is null ? this : new StockSummaryResult
        {
            StockId = StockId,
            Symbol = Symbol,
            Name = Name,
            IndustryId = IndustryId,
            Sector = Sector,
            Industry = Industry,
            Exchange = Exchange,
            CurrentPrice = CurrentPrice,
            ZacksRank = ZacksRank,
            ZacksRankPrior = ZacksRankPrior,
            SmartScore = SmartScore,
            SmartScorePrior = SmartScorePrior,
            DividendYield = DividendYield,
            AnalystUpsidePercent = AnalystUpsidePercent,
            AnalystPriceTarget = AnalystPriceTarget,
            AnalystCount = AnalystCount,
            ZacksDataDate = ZacksDataDate,
            TipRanksDataDate = TipRanksDataDate,
            PriceDataDate = PriceDataDate,
            EdgarDataDate = EdgarDataDate,
            FinvizDataDate = FinvizDataDate,
            Scores = Scores with { FourPillar = Scores.FourPillar!.ToSummary() },
            Rank = Rank,
            ScoreVelocity = ScoreVelocity,
            ScoreVelocity7d = ScoreVelocity7d,
            ScoreVelocity28d = ScoreVelocity28d,
            IsAccelerating = IsAccelerating,
            ScoreStability = ScoreStability,
            IsTopAnalystPick = IsTopAnalystPick,
            DaysUntilEarnings = DaysUntilEarnings,
            EpsBeatStreak = EpsBeatStreak,
            SectorPercentile = SectorPercentile,
            BreakoutSignalCount = BreakoutSignalCount,
            BreakoutSignals = BreakoutSignals,
            PriceReturn7d = PriceReturn7d,
            PriceReturn28d = PriceReturn28d,
            MarketReturn7d = MarketReturn7d,
            MarketReturn28d = MarketReturn28d,
            SectorReturn28d = SectorReturn28d,
            RelativeReturn7d = RelativeReturn7d,
            RelativeReturn28d = RelativeReturn28d,
            IsNotBrokenOut = IsNotBrokenOut,
            IsPriceAccelerating = IsPriceAccelerating,
            HasStrongPT = HasStrongPT,
            HasNoPriceDrops = HasNoPriceDrops,
            ShortInterestLevel = ShortInterestLevel,
            IsInsiderAccumulating = IsInsiderAccumulating,
        };
}
