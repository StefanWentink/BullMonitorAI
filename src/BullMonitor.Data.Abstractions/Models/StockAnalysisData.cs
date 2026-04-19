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
    public ZacksRating? LatestZacks { get; init; }
    public TipRanksRating? LatestTipRanks { get; init; }
    /// <summary>
    /// Second-most-recent TipRanks snapshot within the staleness window, or null when only
    /// one snapshot is available.  Used exclusively for short-interest trend detection.
    /// </summary>
    public TipRanksRating? PreviousTipRanks { get; init; }
    public StockPrice? LatestPrice { get; init; }
    public FmpRating? LatestFmp { get; init; }
    public YahooRating? LatestYahoo { get; init; }

    /// <summary>Last 8 earnings quarters, most-recent-first. Used for EPS beat-streak scoring.</summary>
    public IReadOnlyList<TipRanksEarningsRecord> EarningsHistory { get; init; } = [];

    /// <summary>Last 4 quarterly hedge-fund snapshots, most-recent-first. Used for institutional accumulation signal.</summary>
    public IReadOnlyList<TipRanksHedgeFundActivity> HedgeFundTrend { get; init; } = [];

    /// <summary>Last 20 daily options-flow aggregates, most-recent-first. Used for put/call sentiment signal.</summary>
    public IReadOnlyList<TipRanksOptionsActivity> OptionsFlow { get; init; } = [];

    /// <summary>Most recent 50 individual analyst rating events, most-recent-first. Used for price-target revision velocity.</summary>
    public IReadOnlyList<TipRanksAnalystRating> RecentAnalystRatings { get; init; } = [];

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
}

