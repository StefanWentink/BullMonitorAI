namespace BullMonitor.Mine.Abstractions.YahooFinance;

/// <summary>
/// Price-only Yahoo Finance payload for benchmark ETFs (SPY, SPDR sector ETFs, etc.).
/// Benchmark symbols have no analyst coverage, so the quote-summary endpoint returns
/// errors. This model carries only what the chart endpoint provides.
/// </summary>
public sealed class YahooFinanceBenchmarkData
{
    /// <summary>Latest session price extracted from the chart endpoint meta.</summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>Full OHLCV history from the chart endpoint (up to 5 years).</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];
}
