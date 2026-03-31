namespace BullMonitor.Data.Seeding.SeedData;

/// <summary>
/// Seed data for currencies
/// </summary>
public static class CurrencySeedData
{
    public static List<(string Code, string Name, string Symbol, int DecimalPlaces)> GetCurrencies()
    {
        return
        [
            ("USD", "US Dollar", "$", 2),
            ("EUR", "Euro", "€", 2),
            ("GBP", "British Pound", "£", 2),
            ("JPY", "Japanese Yen", "¥", 0),
            ("CHF", "Swiss Franc", "CHF", 2),
            ("CAD", "Canadian Dollar", "C$", 2),
            ("AUD", "Australian Dollar", "A$", 2),
            ("CNY", "Chinese Yuan", "¥", 2),
            ("HKD", "Hong Kong Dollar", "HK$", 2),
            ("SEK", "Swedish Krona", "kr", 2),
            ("NOK", "Norwegian Krone", "kr", 2),
            ("DKK", "Danish Krone", "kr", 2)
        ];
    }

    /// <summary>
    /// Get mapping of exchange codes to default currency codes
    /// </summary>
    public static Dictionary<string, string> GetExchangeDefaultCurrencies()
    {
        return new Dictionary<string, string>
        {
            { "NYSE", "USD" },
            { "NASDAQ", "USD" },
            { "EURONEXT_AMS", "EUR" },
            { "LSE", "GBP" },
            { "TSX", "CAD" },
            { "ASX", "AUD" },
            { "HKEX", "HKD" },
            { "JPX", "JPY" },
            { "SSE", "CNY" },
            { "SIX", "CHF" }
        };
    }
}

