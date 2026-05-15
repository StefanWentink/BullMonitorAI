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

/// <summary>A single pillar score with optional velocity.</summary>
public record PillarScoreEntry(string Name, string Label, double? Score, double? Velocity);

/// <summary>A single daily score snapshot returned by score-history queries. Pillars are dynamic.</summary>
public record ScoreHistoryPoint(
    DateOnly Date,
    double? FinalScore,
    IReadOnlyList<PillarScoreEntry> Pillars);

/// <summary>
/// A single daily four-pillar snapshot returned by pillar-history queries.
/// Used for charting pillar trends and velocities over time.
/// </summary>
public record PillarHistoryPoint(
    DateOnly Date,
    double? FinalScore,
    IReadOnlyList<PillarScoreEntry> Pillars);
