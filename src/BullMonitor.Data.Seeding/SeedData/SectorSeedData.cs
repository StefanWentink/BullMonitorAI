namespace BullMonitor.Data.Seeding.SeedData;

/// <summary>
/// Static seed data for GICS (Global Industry Classification Standard) sectors
/// 11 sectors as defined by MSCI and S&P Dow Jones Indices
/// </summary>
public static class SectorSeedData
{
    public static IEnumerable<(string Code, string Name, string Description, int DisplayOrder)> GetSectors()
    {
        return new[]
        {
            (
                Code: "ENERGY",
                Name: "Energy",
                Description: "Companies engaged in exploration, production, and distribution of oil, gas, and consumable fuels",
                DisplayOrder: 10
            ),
            (
                Code: "MATERIALS",
                Name: "Materials",
                Description: "Companies engaged in chemicals, construction materials, metals & mining, and paper & forest products",
                DisplayOrder: 15
            ),
            (
                Code: "INDUSTRIALS",
                Name: "Industrials",
                Description: "Capital goods, commercial services, transportation, aerospace & defense, machinery",
                DisplayOrder: 20
            ),
            (
                Code: "CONSUMER_DISC",
                Name: "Consumer Discretionary",
                Description: "Automobiles, consumer durables, hotels, restaurants, leisure, media, and retail",
                DisplayOrder: 25
            ),
            (
                Code: "CONSUMER_STAP",
                Name: "Consumer Staples",
                Description: "Food, beverages, tobacco, household products, and personal products",
                DisplayOrder: 30
            ),
            (
                Code: "HEALTHCARE",
                Name: "Health Care",
                Description: "Healthcare equipment, services, pharmaceuticals, biotechnology, and life sciences",
                DisplayOrder: 35
            ),
            (
                Code: "FINANCIALS",
                Name: "Financials",
                Description: "Banks, diversified financials, insurance, and real estate (REITs)",
                DisplayOrder: 40
            ),
            (
                Code: "TECHNOLOGY",
                Name: "Information Technology",
                Description: "Software, hardware, semiconductors, IT services, and communications equipment",
                DisplayOrder: 45
            ),
            (
                Code: "COMMUNICATION",
                Name: "Communication Services",
                Description: "Telecommunication services, media, entertainment, and interactive media",
                DisplayOrder: 50
            ),
            (
                Code: "UTILITIES",
                Name: "Utilities",
                Description: "Electric utilities, gas utilities, water utilities, and independent power producers",
                DisplayOrder: 55
            ),
            (
                Code: "REAL_ESTATE",
                Name: "Real Estate",
                Description: "Equity REITs, real estate management, and real estate development",
                DisplayOrder: 60
            ),
            (
                Code: "UNKNOWN",
                Name: "Unknown",
                Description: "Stocks not yet classified into a known sector",
                DisplayOrder: 99
            )
        };
    }
}

