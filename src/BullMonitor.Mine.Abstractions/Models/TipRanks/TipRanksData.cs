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

    // TipRanksStatisticsExtensions — stock-statistics/payload.json
    public ShortInterestData? ShortInterest { get; init; }
}
