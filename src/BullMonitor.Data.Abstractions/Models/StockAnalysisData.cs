using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Raw data bag returned from the database for a single active stock.
/// All rating snapshots are the latest available within the configured staleness window.
/// A null snapshot means no fresh data exists for that provider.
/// Time-series collections contain the most recent N rows; empty lists indicate no data synced yet.
/// </summary>
public record StockAnalysisData
{
    public required Stock Stock { get; init; }
    /// <summary>
    /// Up to 7 Zacks snapshots within the staleness window, most-recent-first.
    /// The collection is ordered descending so index 0 is always the freshest.
    /// Used for rank-shift detection across the full window.
    /// </summary>
    public IReadOnlyList<ZacksRating> ZacksRatingHistory { get; init; } = [];

    /// <summary>Most-recent Zacks snapshot — shorthand for <c>ZacksRatingHistory[0]</c>.</summary>
    public ZacksRating? LatestZacks => ZacksRatingHistory.Count > 0 ? ZacksRatingHistory[0] : null;

    /// <summary>Second-most-recent Zacks snapshot (direct predecessor). Null when only one snapshot exists.</summary>
    public ZacksRating? PreviousZacks => ZacksRatingHistory.Count > 1 ? ZacksRatingHistory[1] : null;

    /// <summary>Oldest Zacks snapshot in the loaded window. Used to measure rank shift over the full window.</summary>
    public ZacksRating? OldestZacks => ZacksRatingHistory.Count > 0 ? ZacksRatingHistory[^1] : null;

    /// <summary>
    /// Up to 7 TipRanks snapshots within the staleness window, most-recent-first.
    /// The collection is ordered descending so index 0 is always the freshest.
    /// Used for SmartScore-shift detection across the full window.
    /// </summary>
    public IReadOnlyList<TipRanksRating> TipRanksRatingHistory { get; init; } = [];

    /// <summary>Most-recent TipRanks snapshot — shorthand for <c>TipRanksRatingHistory[0]</c>.</summary>
    public TipRanksRating? LatestTipRanks => TipRanksRatingHistory.Count > 0 ? TipRanksRatingHistory[0] : null;

    /// <summary>Second-most-recent TipRanks snapshot (direct predecessor). Null when only one snapshot exists.</summary>
    public TipRanksRating? PreviousTipRanks => TipRanksRatingHistory.Count > 1 ? TipRanksRatingHistory[1] : null;

    /// <summary>Oldest TipRanks snapshot in the loaded window. Used to measure SmartScore shift over the full window.</summary>
    public TipRanksRating? OldestTipRanks => TipRanksRatingHistory.Count > 0 ? TipRanksRatingHistory[^1] : null;

    /// <summary>
    /// PEG ratio coalesced across the TipRanks history (most-recent non-null wins).
    /// Some TipRanks snapshots omit PegRatio when the provider can't compute it that day,
    /// but a snapshot from 3–5 days earlier may have it. This prevents score instability
    /// in the CompoundingQuality bridge during backfill.
    /// </summary>
    public double? CoalescedPegRatio => TipRanksRatingHistory
        .Select(t => t.PegRatio)
        .FirstOrDefault(v => v.HasValue);

    /// <summary>
    /// TipRanks proprietary fundamental score coalesced across history (most-recent non-null wins).
    /// Prevents score drops in the ValueCatalyst bridge when a single snapshot omits the field.
    /// </summary>
    public double? CoalescedFundamentalScore => TipRanksRatingHistory
        .Select(t => t.FundamentalScore)
        .FirstOrDefault(v => v.HasValue);

    /// <summary>
    /// TipRanks P/E ratio coalesced across history (most-recent non-null wins).
    /// Prevents ValuationFloor instability when a single snapshot lacks PE data.
    /// </summary>
    public double? CoalescedPe => TipRanksRatingHistory
        .Select(t => t.Pe)
        .FirstOrDefault(v => v.HasValue);
    public StockPrice? LatestPrice => PriceHistory.Count > 0 ? PriceHistory[0] : null;

    /// <summary>
    /// Last 30 daily price records, most-recent-first. Used for distribution day counting
    /// (O'Neil CAN SLIM: down ≥0.2% on above-average volume = institutional selling).
    /// Empty in single-stock detail queries that load prices separately.
    /// </summary>
    public IReadOnlyList<StockPrice> PriceHistory { get; init; } = [];

    /// <summary>
    /// Up to 16 earnings quarters since 2022-Q1, most-recent-first.
    /// Used for EPS beat-streak scoring, EPS curve shape, surprise consistency, and revenue-EPS divergence.
    /// </summary>
    public IReadOnlyList<TipRanksEarningsRecord> EarningsHistory { get; init; } = [];

    /// <summary>Last 4 quarterly hedge-fund snapshots, most-recent-first. Used for institutional accumulation signal.</summary>
    public IReadOnlyList<TipRanksHedgeFundActivity> HedgeFundTrend { get; init; } = [];

    /// <summary>Last 20 daily options-flow aggregates, most-recent-first. Used for put/call sentiment signal.</summary>
    public IReadOnlyList<TipRanksOptionsActivity> OptionsFlow { get; init; } = [];

    /// <summary>Most recent 50 individual analyst rating events, most-recent-first. Used for price-target revision velocity.</summary>
    public IReadOnlyList<TipRanksAnalystRating> AnalystRatings { get; init; } = [];

    /// <summary>
    /// Most recent FINRA short-interest record (bi-weekly settlement snapshot), or null.
    /// Provides <c>DaysToCoverQuantity</c> (squeeze pressure proxy) and
    /// <c>ChangePercent</c> (bi-weekly short-position trend).
    /// Used as a fallback for the conviction rising-trend modifier and squeeze classification
    /// when TipRanks short-interest data is unavailable.
    /// </summary>
    public FinraShortInterest? LatestFinraShortInterest { get; init; }

    /// <summary>
    /// Individual insider buy/sell transactions in the last 90 days (SEC-reported via TipRanks).
    /// Used for share-weighted insider scoring and size-vs-market-cap signal.
    /// Empty list falls back to count-based scoring from <see cref="LatestTipRanks"/>.
    /// </summary>
    public IReadOnlyList<TipRanksInsiderTransaction> InsiderTransactions { get; init; } = [];

    /// <summary>
    /// Second-most-recent FINRA short-interest record.
    /// when <c>LatestFinraShortInterest.ChangePercent</c> is null.
    /// </summary>
    public FinraShortInterest? PreviousFinraShortInterest { get; init; }

    /// <summary>
    /// Most recent 30 trading days of FINRA <c>regShoDaily</c> short-volume data, most-recent-first.
    /// Used to compute SVR5 (5-day avg), SVR20 (20-day avg) and derived signals
    /// <c>ShortVolumeTrend</c> and <c>ShortVolumeAcceleration</c> in the scoring engine.
    /// Empty list falls back gracefully (signals scored as null / unavailable).
    /// </summary>
    public IReadOnlyList<FinraShortVolumeDaily> ShortVolumeDaily { get; init; } = [];

    /// <summary>
    /// Last 8 "all analysts" consensus snapshots, ordered ascending by date.
    /// Used for the ConsensusDrift leaf in AnalystConviction — trend of buy-ratio over ~90 days.
    /// Empty list falls back gracefully (leaf scored as null).
    /// </summary>
    public IReadOnlyList<TipRanksConsensusSnapshot> ConsensusHistory { get; init; } = [];

    /// <summary>
    /// Relative Strength percentile rank (1–100) pre-computed across the full active stock
    /// universe by <c>StockAnalysisService</c>.  Null for single-stock detail queries where
    /// cross-stock ranking context is unavailable.
    /// </summary>
    public double? RsRating { get; set; }

    /// <summary>
    /// OLS-based score velocity derived from the last 20 trading-day history snapshots.
    /// Populated by <c>StockAnalysisService</c> before the ring engine is invoked.
    /// Null when insufficient history exists (stock is new or snapshot service has not run yet).
    /// Consumed by the <c>ScoreVelocity20D</c> leaf in <c>FactorRingEngine</c>.
    /// </summary>
    public ScoreVelocity? ScoreVelocity { get; set; }

    /// <summary>
    /// Up to 5 most recent Finviz daily snapshots on or before the reference date, most-recent-first.
    /// Used for field-level coalescing: if the latest snapshot has a null field (e.g. CurrentRatio),
    /// the scoring engine can scan older snapshots for the most recent non-null value.
    /// This prevents score instability when Finviz intermittently omits fields.
    /// </summary>
    public IReadOnlyList<FinvizSnapshot> FinvizHistory { get; init; } = [];

    /// <summary>Most recent Finviz snapshot — shorthand for <c>FinvizHistory[0]</c>.</summary>
    public FinvizSnapshot? LatestFinviz => FinvizHistory.Count > 0 ? FinvizHistory[0] : null;

    /// <summary>
    /// Returns the first non-null value of a Finviz field across the loaded history (most-recent-first).
    /// Prevents score instability when the latest snapshot intermittently omits a field
    /// that was present in a slightly older snapshot.
    /// </summary>
    public T? CoalesceFinviz<T>(Func<FinvizSnapshot, T?> selector) where T : struct
        => FinvizHistory.Select(selector).FirstOrDefault(v => v.HasValue);

    /// <summary>
    /// Pre-computed fundamental metrics derived from SEC EDGAR XBRL filings.
    /// Null when EDGAR has not been synced for this stock or insufficient data exists.
    /// Provides filed margins, ROE, FCF quality, multi-year CAGRs, debt trend, and Piotroski score.
    /// </summary>
    public EdgarMetrics? EdgarMetrics { get; init; }

    /// <summary>
    /// Sector ETF price history (last 30 days, ascending). Used for sector-relative strength calculation (F27.2).
    /// Null when sector mapping is unavailable or ETF prices not synced.
    /// </summary>
    public IReadOnlyList<StockPrice>? SectorEtfPrices { get; set; }

    /// <summary>
    /// Average 5-day price return of sector peers (excluding this stock), normalised 0–100.
    /// Populated by StockAnalysisService after loading all stocks in the universe.
    /// Null when fewer than 3 sector peers exist. Used by F27.8 Peer Contagion.
    /// </summary>
    public double? SectorPeerMomentum { get; set; }

    /// <summary>
    /// Drug pipeline entries from TipRanks.  Populated only for single-stock detail queries
    /// (not in ranking/batch queries).  Empty list for non-healthcare stocks.
    /// </summary>
    public IReadOnlyList<TipRanksDrugPipelineEntry> DrugPipeline { get; init; } = [];

    // ── V2 engine collections ────────────────────────────────────────────────
    // These are populated by StockAnalysisQuery for the v2 scoring engine.
    // Empty lists indicate no data synced yet; the engine handles gracefully.

    /// <summary>Last 12 months of TipRanks insider monthly summaries, most-recent-first.</summary>
    public IReadOnlyList<TipRanksInsiderMonthlySummary> InsiderMonthlySummaries { get; init; } = [];

    /// <summary>Last 10 quarterly ratio snapshots, most-recent-first. Used for Foundation pillar.</summary>
    public IReadOnlyList<TipRanksQuarterlyRatio> QuarterlyRatios { get; init; } = [];

    /// <summary>KPI data (revenue segments) for revenue stability scoring.</summary>
    public IReadOnlyList<TipRanksKpi> Kpis { get; init; } = [];

    /// <summary>Last 8 quarters of dividend data for shareholder returns scoring.</summary>
    public IReadOnlyList<TipRanksDividend> Dividends { get; init; } = [];

    /// <summary>Last 8 quarters of buyback data for shareholder returns scoring.</summary>
    public IReadOnlyList<TipRanksBuyback> Buybacks { get; init; } = [];

    /// <summary>Last 30 days of media coverage snapshots, most-recent-first.</summary>
    public IReadOnlyList<TipRanksMediaCoverage> MediaCoverages { get; init; } = [];

    /// <summary>Last 90 days of blogger posts, most-recent-first.</summary>
    public IReadOnlyList<TipRanksBloggerPost> BloggerPosts { get; init; } = [];

    // ── Macro context (F27.4) ────────────────────────────────────────────────

    /// <summary>
    /// Macro regime multiplier (0.85–1.15) pre-computed from FRED indicators (yield curve, VIX, fed funds).
    /// Applied as a gate multiplier in the scoring engine. 1.0 = neutral market conditions.
    /// Null when macro data is unavailable (falls back to 1.0).
    /// </summary>
    public double? MacroRegimeMultiplier { get; set; }
}

