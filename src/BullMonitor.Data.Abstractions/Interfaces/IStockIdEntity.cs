namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Marks a stock-related time-series entity that carries a single primary date
/// and belongs to a stock via <see cref="StockId"/>.
///
/// Implemented by <c>TipRanksAnalystRating</c>, <c>TipRanksInsiderTransaction</c>,
/// <c>TipRanksConsensusSnapshot</c>, <c>TipRanksOptionsActivity</c>,
/// <c>TipRanksHedgeFundActivity</c>, <c>StockPrice</c> and <c>FinraShortInterest</c>.
///
/// Entities with multiple meaningful dates (e.g. <c>TipRanksDividend</c> ExDate/PayDate)
/// or a nullable primary date (e.g. <c>TipRanksEarningsRecord</c>) are excluded.
/// </summary>
public interface IStockIdEntity
{
    int StockId { get; }
}
