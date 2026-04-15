namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// One FINRA <c>consolidatedShortInterest</c> record for a single symbol / settlement date.
/// Sourced from a single bulk POST per biweekly cycle; fields map 1-to-1 from the API response.
/// </summary>
public sealed class FinraShortInterestData
{
    public required string Symbol { get; init; }

    /// <summary>Biweekly settlement date for this short-interest snapshot.</summary>
    public DateOnly SettlementDate { get; init; }

    /// <summary>
    /// Number of shares currently held short.
    /// Divide by sharesOutstanding (= marketCap / latestPrice from TipRanks) to get ShortInterestPercent.
    /// </summary>
    public long? CurrentShortPositionQuantity { get; init; }

    /// <summary>Shares short as of the previous settlement date.</summary>
    public long? PreviousShortPositionQuantity { get; init; }

    /// <summary>Average daily share volume used to compute DaysToCover.</summary>
    public long? AverageDailyVolumeQuantity { get; init; }

    /// <summary>
    /// Days to cover = currentShortPositionQuantity ÷ averageDailyVolumeQuantity.
    /// Maps directly to the ShortRatioDays scoring signal.
    /// </summary>
    public decimal? DaysToCoverQuantity { get; init; }

    /// <summary>Percent change in short position relative to the previous settlement date.</summary>
    public decimal? ChangePercent { get; init; }

    /// <summary>Market class code (e.g. "N" = NYSE, "Q" = Nasdaq).</summary>
    public string? MarketClassCode { get; init; }
}
