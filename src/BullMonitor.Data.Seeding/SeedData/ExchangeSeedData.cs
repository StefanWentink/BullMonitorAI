namespace BullMonitor.Data.Seeding.SeedData;

/// <summary>
/// Static seed data for stock exchanges (Tier 1 - Phase 1)
/// </summary>
public static class ExchangeSeedData
{
    public static IEnumerable<(string Code, string Name, string Country, string Currency, string TimeZone, string Description)> GetExchanges()
    {
        return new[]
        {
            (
                Code: "NYSE",
                Name: "New York Stock Exchange",
                Country: "USA",
                Currency: "USD",
                TimeZone: "America/New_York",
                Description: "Largest stock exchange by market capitalization (~$25 trillion). Home to blue-chip companies and established businesses."
            ),
            (
                Code: "NASDAQ",
                Name: "NASDAQ Stock Market",
                Country: "USA",
                Currency: "USD",
                TimeZone: "America/New_York",
                Description: "Second largest exchange, technology-heavy (~$20 trillion). Known for tech giants like Apple, Microsoft, Amazon."
            ),
            (
                Code: "EURONEXT_AMS",
                Name: "Euronext Amsterdam",
                Country: "Netherlands",
                Currency: "EUR",
                TimeZone: "Europe/Amsterdam",
                Description: "Major Dutch exchange with AEX, AMX, and AScX indices. Home to ASML, ING, Philips, Heineken."
            ),
            (
                Code: "LSE",
                Name: "London Stock Exchange",
                Country: "United Kingdom",
                Currency: "GBP",
                TimeZone: "Europe/London",
                Description: "Largest European exchange (~$3 trillion). FTSE 100 includes BP, HSBC, Shell, AstraZeneca."
            )
        };
    }

    /// <summary>
    /// Gets FMP exchange codes for stock list API
    /// </summary>
    public static Dictionary<string, string> GetFmpExchangeCodes()
    {
        return new Dictionary<string, string>
        {
            ["NYSE"] = "NYSE",
            ["NASDAQ"] = "NASDAQ",
            ["EURONEXT_AMS"] = "AMS",
            ["LSE"] = "LSE"
        };
    }

    /// <summary>
    /// Gets symbol suffixes for each exchange
    /// </summary>
    public static Dictionary<string, string?> GetSymbolSuffixes()
    {
        return new Dictionary<string, string?>
        {
            ["NYSE"] = null,        // No suffix (e.g., AAPL)
            ["NASDAQ"] = null,      // No suffix (e.g., GOOGL)
            ["EURONEXT_AMS"] = "AS", // .AS suffix (e.g., ASML.AS)
            ["LSE"] = "L"           // .L suffix (e.g., BP.L)
        };
    }
}

