namespace BullMonitor.ML.Data;

/// <summary>
/// Intermediate row produced by <c>MlTrainingDataQuery</c> before feature engineering.
/// Contains raw entity snapshots per stock per date, plus raw forward-return data
/// so that <c>FeatureBuilder</c> can compute cross-sectional labels.
/// </summary>
public sealed class MlRawTrainingRow
{
    public int StockId { get; init; }
    public string Symbol { get; init; } = string.Empty;
    public DateOnly SnapshotDate { get; init; }

    // ── Forward price outcomes (for label computation) ────────────────────────
    public decimal? PriceAtSnapshot { get; init; }
    public decimal? PriceAt7Days { get; init; }
    public decimal? PriceAt14Days { get; init; }
    public decimal? PriceAt28Days { get; init; }

    // ── Raw entity snapshots ──────────────────────────────────────────────────
    // Note: TipRanksRating and ZacksRating are excluded — only ~3 weeks of history.
    // TipRanksDrugPipeline is a separate model for pharma stocks.
    public IReadOnlyList<AnalystEvent> AnalystEvents { get; init; } = [];
    public ConsensusWindow? ConsensusNow { get; init; }
    public ConsensusWindow? ConsensusMinus7D { get; init; }
    public ConsensusWindow? ConsensusMinus14D { get; init; }
    public ConsensusWindow? ConsensusMinus28D { get; init; }
    public ConsensusWindow? ConsensusTopNow { get; init; }
    public ConsensusWindow? ConsensusTopMinus14D { get; init; }
    public IReadOnlyList<InsiderEvent> InsiderEvents { get; init; } = [];
    public OptionsSnapshot? Options { get; init; }
    public OptionsSnapshot? OptionsMinus5D { get; init; }
    public OptionsSnapshot? OptionsMinus14D { get; init; }
    public IReadOnlyList<OptionsSnapshot> OptionsLast20D { get; init; } = [];
    /// <summary>All HF snapshots available up to the snapshot date, most-recent-first. Used for streak and delta computation.</summary>
    public IReadOnlyList<HedgeFundSnapshot> HedgeFundHistory { get; init; } = [];
    /// <summary>FINRA consolidated short-interest records, most-recent-first. Available since 2017.</summary>
    public IReadOnlyList<ShortInterestEvent> ShortInterestHistory { get; init; } = [];
    public EarningsContext Earnings { get; init; } = new();
    public DividendContext? Dividend { get; init; }
    public IReadOnlyList<DailyPrice> Prices30D { get; init; } = [];
    /// <summary>SPY price history over the same 30-day backward window as <see cref="Prices30D"/>. Used for market-relative return features.</summary>
    public IReadOnlyList<DailyPrice> SpyPrices { get; init; } = [];
    /// <summary>Sector ETF price history over the same 30-day backward window. Used for sector-relative return features.</summary>
    public IReadOnlyList<DailyPrice> SectorPrices { get; init; } = [];
    /// <summary>The SPDR ETF symbol representing this stock's sector (e.g. "XLK"). Empty when the sector is unmapped.</summary>
    public string SectorEtfSymbol { get; init; } = string.Empty;
    /// <summary>SPY close price on or just before the snapshot date. Used to compute market-relative forward label.</summary>
    public decimal? SpyPriceAtSnapshot { get; init; }
    /// <summary>SPY close price ~28 trading days after the snapshot date. Used by <see cref="MarketRelativeReturnStrategy"/>.</summary>
    public decimal? SpyPriceAt28Days { get; init; }
    /// <summary>Sector ETF close price on or just before the snapshot date. Used to compute sector-relative forward label.</summary>
    public decimal? SectorPriceAtSnapshot { get; init; }
    /// <summary>Sector ETF close price ~28 trading days after the snapshot date. Used by <see cref="SectorRelativeReturnStrategy"/>.</summary>
    public decimal? SectorPriceAt28Days { get; init; }
    public double? RsRating { get; init; }

    /// <summary>
    /// True when the stock has active drug pipeline entries.
    /// Used to <b>filter out</b> pharma stocks from the general model — they
    /// belong in a dedicated drug-pipeline model instead.
    /// Not a feature column.
    /// </summary>
    public bool HasDrugPipeline { get; init; }
}

// ── Lightweight projection types (avoid loading full EF entities into ML project) ──

public sealed record AnalystEvent(
    DateOnly RatingDate,
    string NewRating,
    string? Action,
    decimal? PriceTarget,
    decimal? PreviousPriceTarget,
    int? AnalystRank,
    double? AnalystSuccessRate);

public sealed record ConsensusWindow(
    int BuyCount,
    int HoldCount,
    int SellCount,
    bool IsTopAnalysts);

public sealed record InsiderEvent(
    DateOnly TransactionDate,
    string TransactionType,
    string? ActionType,
    long? SharesAmount,
    string? InsiderRole);

public sealed record OptionsSnapshot(
    DateOnly Date,
    double? PutCallRatio,
    long? CallVolume,
    long? PutVolume,
    double? ImpliedVolatility);

public sealed record HedgeFundSnapshot(
    int? TotalHolders,
    int? HoldersChange,
    long? TotalShares,
    long? SharesChange);

public sealed class EarningsContext
{
    public double? LastEpsSurprisePct { get; init; }
    public double? LastRevSurprisePct { get; init; }
    public int EpsBeatStreak { get; init; }
    public int RevBeatStreak { get; init; }
    public DateOnly? LastReportedDate { get; init; }
    public DateOnly? NextExpectedDate { get; init; }
    /// <summary>Average EPS surprise % over the last 3 quarters (quality of beat, not just direction).</summary>
    public double? AvgEpsSurprisePct3Q { get; init; }
    /// <summary>True when both EPS and revenue beat in the most recent quarter.</summary>
    public bool EarningsBothBeat { get; init; }
    /// <summary>
    /// Linear slope of EPS surprise % over the last 3 quarters.
    /// Positive = company beating by more each quarter.
    /// Null when fewer than 2 quarters available.
    /// </summary>
    public double? EpsSurpriseSlopeQ3 { get; init; }
}

public sealed class DividendContext
{
    public double? Yield { get; init; }
    public DateOnly? NextExDate { get; init; }
    /// <summary>Number of consecutive quarterly raises (dividend-aristocrat signal).</summary>
    public int RaiseStreakCount { get; init; }
    /// <summary>% change in the most recent dividend vs the prior one. Null when insufficient history.</summary>
    public double? LastDividendRaisePct { get; init; }
    /// <summary>True when the most recent dividend record is flagged as a special/one-off payment.</summary>
    public bool IsSpecialDividend { get; init; }
}

public sealed record DailyPrice(
    DateOnly Date,
    decimal Close,
    long Volume);

/// <summary>Per-settlement-cycle FINRA consolidated short-interest event (bi-weekly).</summary>
public sealed record ShortInterestEvent(
    DateOnly SettlementDate,
    long? CurrentShortPositionQty,
    long? AverageDailyVolumeQty,
    decimal? DaysToCover,
    decimal? ChangePercent);
