using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Combined TipRanks data payload returned by the provider.
/// Contains the primary snapshot (consensus, AI score, sentiment, current price)
/// and exposes extension points for additional data that implementations
/// may store as separate records.
/// </summary>
public sealed class TipRanksData : IProviderData<TipRanksSnapshotData>
{
    // TipRanksSnapshotExtensions — Models (single payload)
    public TipRanksSnapshotData? Snapshot { get; init; }

    // TipRanksPriceExtensions — Models.Stocks
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>Historical OHLCV bars from Models.Stocks[].PriceHistory — used to fill price table gaps.</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];

    // TipRanksRatingExtensions — Models
    public IReadOnlyList<RatingEvent> RatingEvents { get; init; } = [];
    public RatingConsensus? RatingConsensus { get; init; }
    public IReadOnlyList<ConsensusSnapshot> ConsensusHistory { get; init; } = [];

    // TipRanksPriceTargetExtensions — Models
    public IReadOnlyList<PriceTargetSnapshot> PriceTargetHistory { get; init; } = [];

    // TipRanksSentimentExtensions — Models.Stocks.NewsSentiment
    public SentimentData? Sentiment { get; init; }

    // TipRanksSmartScoreExtensions — Models.Stocks.SmartScore
    public SmartScoreData? SmartScore { get; init; }

    // TipRanksTechnicalExtensions — Models.Stocks.Technical
    public TechnicalData? Technical { get; init; }

    // TipRanksFundamentalsExtensions — Models.Stocks.Fundamentals
    public FundamentalsData? Fundamentals { get; init; }

    // TipRanksBloggerExtensions — Models.Stocks.BloggerOpinions
    public BloggerSentimentData? BloggerSentiment { get; init; }

    // TipRanksInvestorExtensions — Models.Stocks.InvestorActivity
    public InvestorActivityData? InvestorActivity { get; init; }

    // TipRanksInsiderExtensions — Models.InsiderTransactions
    public InsiderActivityData? InsiderActivity { get; init; }

    /// <summary>Individual transactions (separate table — add new, never overwrite).</summary>
    public IReadOnlyList<InsiderTransactionRecord> InsiderTransactions { get; init; } = [];

    // TipRanksStatisticsExtensions — stock-statistics/payload.json
    public ShortInterestData? ShortInterest { get; init; }

    // ── New time-series collections (separate tables) ─────────────────────────

    /// <summary>Historical per-quarter EPS/revenue results — stock-earnings-calendar.</summary>
    public IReadOnlyList<EarningsRecordData> EarningsCalendar { get; init; } = [];

    /// <summary>Quarterly hedge-fund holder changes — stock-hedge-funds.</summary>
    public IReadOnlyList<HedgeFundActivityData> HedgeFundActivity { get; init; } = [];

    /// <summary>Per-payment dividend history — stock-dividends.</summary>
    public IReadOnlyList<DividendData> Dividends { get; init; } = [];

    /// <summary>Daily options put/call flow — stock-options-activity.</summary>
    public IReadOnlyList<OptionsActivityData> OptionsActivity { get; init; } = [];

    /// <summary>Drug pipeline entries — stock-drug-pipeline (pharma/biotech companies only).</summary>
    public IReadOnlyList<DrugPipelineData> DrugPipeline { get; init; } = [];
}
