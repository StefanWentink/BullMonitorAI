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
    public ConsensusWindow? ConsensusMinus14D { get; init; }
    public ConsensusWindow? ConsensusTopNow { get; init; }
    public IReadOnlyList<InsiderEvent> InsiderEvents { get; init; } = [];
    public OptionsSnapshot? Options { get; init; }
    public OptionsSnapshot? OptionsMinus5D { get; init; }
    public IReadOnlyList<OptionsSnapshot> OptionsLast20D { get; init; } = [];
    public HedgeFundSnapshot? HedgeFund { get; init; }
    public HedgeFundSnapshot? HedgeFundPrior { get; init; }
    public EarningsContext Earnings { get; init; } = new();
    public DividendContext? Dividend { get; init; }
    public IReadOnlyList<DailyPrice> Prices30D { get; init; } = [];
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
    long? SharesAmount);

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
}

public sealed record DividendContext(
    double? Yield,
    DateOnly? NextExDate);

public sealed record DailyPrice(
    DateOnly Date,
    decimal Close,
    long Volume);
