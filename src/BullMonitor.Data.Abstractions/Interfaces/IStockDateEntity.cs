namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Marks a stock-related time-series entity that carries a single primary date
/// and belongs to a stock via <see cref="StockId"/>.
///
/// Implemented by <c>TipRanksAnalystRating</c>, <c>TipRanksInsiderTransaction</c>,
/// <c>TipRanksConsensusSnapshot</c>, <c>TipRanksOptionsActivity</c>,
/// <c>TipRanksHedgeFundActivity</c>, <c>TipRanksDividend</c>,
/// <c>TipRanksRating</c>, <c>FmpRating</c>, <c>YahooRating</c>, <c>ZacksRating</c>,
/// <c>StockPrice</c>, <c>FinraShortInterest</c>, <c>FinraShortVolumeDaily</c>
/// and <c>FinraThresholdList</c>.
///
/// Entities with a nullable primary date (e.g. <c>TipRanksEarningsRecord.Date</c>)
/// are excluded — their <c>Date</c> property is <c>DateOnly?</c>.
/// </summary>
public interface IStockDateEntity
    : IStockIdEntity
{
    long Id { get; }
    DateOnly Date { get; set; }
}
