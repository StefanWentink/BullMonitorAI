namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Returns the latest stored watermark per TipRanks time-series table for a given stock
/// in a single database round-trip. Used by <c>TipRanksTimeSeriesService</c> to
/// skip incoming rows that are already persisted without per-table dedup queries.
/// </summary>
public interface ITipRanksTimeSeriesWatermarkQuery
{
    Task<TipRanksTimeSeriesWatermarks> GetWatermarks(int stockId, CancellationToken cancellationToken);
}

/// <summary>
/// Latest stored date (or equivalent) per TipRanks time-series table.
/// Null means the table has no rows for this stock — everything is new.
/// </summary>
public sealed record TipRanksTimeSeriesWatermarks
{
    // Date-only tables — skip all incoming rows ≤ watermark
    public DateOnly? ConsensusMaxDate { get; init; }
    public DateOnly? InsiderMonthlyMaxDate { get; init; }
    public DateOnly? HedgeFundMaxDate { get; init; }
    public DateOnly? DividendMaxDate { get; init; }
    public DateOnly? OptionsMaxDate { get; init; }
    public DateOnly? BuybackMaxDate { get; init; }
    public DateOnly? MediaCoverageMaxDate { get; init; }
    public DateOnly? KpiMaxDate { get; init; }

    // Fiscal-based tables
    public DateOnly? EarningsMaxDate { get; init; }
    public DateOnly? QuarterlyRatioMaxDate { get; init; }

    // ExternalId tables — use date as pre-filter, then dedup by ID
    public DateOnly? AnalystRatingMaxDate { get; init; }
    public DateOnly? InsiderTransactionMaxDate { get; init; }
    public DateOnly? BloggerPostMaxDate { get; init; }
}
