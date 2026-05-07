namespace BullMonitor.Api.Contracts;

/// <summary>A paged list of items returned by ranked-stock queries.</summary>
public record PagedResult<T>(int Total, int Page, int PageSize, IReadOnlyList<T> Items);

/// <summary>A single daily OHLC price point returned by price-history queries.</summary>
public record StockPricePoint(
    DateOnly Date,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

/// <summary>A single daily score snapshot returned by score-history queries.</summary>
public record ScoreHistoryPoint(
    DateOnly Date,
    double? OverallScore,
    double? FoundationScore,
    double? OpportunityScore,
    double? MomentumScore,
    double? FundamentalScore,
    double? GrowthScore,
    double? FourPillarFoundationScore,
    double? TrajectoryScore,
    double? TimingScore,
    double? EnvironmentScore,
    double? ConvictionScore);

/// <summary>
/// A single daily four-pillar snapshot returned by pillar-history queries.
/// Used for charting pillar trends and velocities over time.
/// </summary>
public record PillarHistoryPoint(
    DateOnly Date,
    double? FoundationScore,
    double? TrajectoryScore,
    double? TimingScore,
    double? EnvironmentScore,
    double? ConvictionScore,
    double? FoundationVelocity,
    double? TrajectoryVelocity,
    double? TimingVelocity,
    double? EnvironmentVelocity);
