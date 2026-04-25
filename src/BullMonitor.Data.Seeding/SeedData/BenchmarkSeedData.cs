namespace BullMonitor.Data.Seeding.SeedData;

/// <summary>
/// Static seed data for benchmark ETFs required by the ML training pipeline.
/// SPY is the market benchmark; SPDR sector ETFs are the sector benchmarks.
/// These must exist as Stock rows so that StockPriceImportService.SyncAll() fetches
/// their price history automatically — no custom price-fetch logic is needed.
/// </summary>
public static class BenchmarkSeedData
{
    /// <summary>
    /// SPY + SPDR sector ETFs.
    /// Symbol, display name, and the sector code used to look up the Industry row.
    /// All benchmarks use the "CAP_MARKETS" industry (Capital Markets / Financials).
    /// </summary>
    public static IReadOnlyList<(string Symbol, string Name)> GetBenchmarks() =>
    [
        // Market benchmark
        ("SPY",  "SPDR S&P 500 ETF Trust"),

        // SPDR sector ETFs — must match SectorEtfMap.AllEtfSymbols
        ("XLK",  "Technology Select Sector SPDR Fund"),
        ("XLV",  "Health Care Select Sector SPDR Fund"),
        ("XLF",  "Financial Select Sector SPDR Fund"),
        ("XLY",  "Consumer Discretionary Select Sector SPDR Fund"),
        ("XLP",  "Consumer Staples Select Sector SPDR Fund"),
        ("XLE",  "Energy Select Sector SPDR Fund"),
        ("XLI",  "Industrial Select Sector SPDR Fund"),
        ("XLB",  "Materials Select Sector SPDR Fund"),
        ("XLRE", "Real Estate Select Sector SPDR Fund"),
        ("XLU",  "Utilities Select Sector SPDR Fund"),
        ("XLC",  "Communication Services Select Sector SPDR Fund"),
    ];
}
