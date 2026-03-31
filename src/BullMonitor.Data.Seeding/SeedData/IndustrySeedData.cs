namespace BullMonitor.Data.Seeding.SeedData;

/// <summary>
/// Simplified industry seed data (25 major industries)
/// Mapped to GICS sectors - simplified from full 160 GICS industries
/// </summary>
public static class IndustrySeedData
{
    public static IEnumerable<(string SectorCode, string Code, string Name, string Description, int DisplayOrder)> GetIndustries()
    {
        return new[]
        {
            // Energy (10-15)
            ("ENERGY", "OIL_GAS_PROD", "Oil & Gas Exploration & Production", "Upstream energy companies", 10),
            ("ENERGY", "OIL_GAS_REFINE", "Oil & Gas Refining & Marketing", "Downstream energy companies", 11),
            ("ENERGY", "OIL_GAS_EQUIP", "Oil & Gas Equipment & Services", "Energy services and equipment", 12),

            // Materials (15-20)
            ("MATERIALS", "CHEMICALS", "Chemicals", "Industrial and specialty chemicals", 15),
            ("MATERIALS", "METALS_MINING", "Metals & Mining", "Base metals, precious metals, coal", 16),
            ("MATERIALS", "CONSTRUCTION", "Construction Materials", "Cement, aggregates, building materials", 17),

            // Industrials (20-30)
            ("INDUSTRIALS", "AEROSPACE_DEF", "Aerospace & Defense", "Aircraft manufacturers, defense contractors", 20),
            ("INDUSTRIALS", "MACHINERY", "Machinery", "Industrial machinery and equipment", 21),
            ("INDUSTRIALS", "TRANSPORTATION", "Transportation", "Airlines, railroads, trucking, marine", 22),
            ("INDUSTRIALS", "CONSTRUCTION_ENG", "Construction & Engineering", "Construction firms, engineering services", 23),

            // Consumer Discretionary (25-35)
            ("CONSUMER_DISC", "AUTOMOBILES", "Automobiles & Components", "Auto manufacturers, parts suppliers", 25),
            ("CONSUMER_DISC", "RETAIL", "Specialty Retail", "Apparel, home improvement, specialty stores", 26),
            ("CONSUMER_DISC", "HOTELS_REST", "Hotels, Restaurants & Leisure", "Hospitality and leisure services", 27),
            ("CONSUMER_DISC", "MEDIA", "Media & Entertainment", "Broadcasting, cable, movies, publishing", 28),

            // Consumer Staples (30-40)
            ("CONSUMER_STAP", "FOOD_BEVERAGES", "Food & Beverages", "Food producers, brewers, distillers", 30),
            ("CONSUMER_STAP", "HOUSEHOLD", "Household Products", "Personal care, household goods", 31),
            ("CONSUMER_STAP", "FOOD_RETAIL", "Food & Staples Retailing", "Supermarkets, drugstores", 32),

            // Health Care (35-45)
            ("HEALTHCARE", "PHARMA", "Pharmaceuticals", "Drug manufacturers", 35),
            ("HEALTHCARE", "BIOTECH", "Biotechnology", "Biopharmaceutical companies", 36),
            ("HEALTHCARE", "HEALTH_EQUIP", "Healthcare Equipment & Supplies", "Medical devices, equipment", 37),
            ("HEALTHCARE", "HEALTH_PROVIDERS", "Healthcare Providers & Services", "Hospitals, health insurers", 38),

            // Financials (40-50)
            ("FINANCIALS", "BANKS", "Banks", "Commercial banks, investment banks", 40),
            ("FINANCIALS", "INSURANCE", "Insurance", "Life, property, casualty insurance", 41),
            ("FINANCIALS", "CAP_MARKETS", "Capital Markets", "Investment banking, brokerage", 42),

            // Technology (45-55)
            ("TECHNOLOGY", "SOFTWARE", "Software", "Application software, systems software", 45),
            ("TECHNOLOGY", "SEMICONDUCTORS", "Semiconductors", "Chip manufacturers, equipment", 46),
            ("TECHNOLOGY", "IT_SERVICES", "IT Services", "IT consulting, data processing", 47),
            ("TECHNOLOGY", "HARDWARE", "Technology Hardware", "PCs, servers, peripherals", 48),

            // Communication Services (50-60)
            ("COMMUNICATION", "TELECOM", "Telecommunication Services", "Wireless, wireline carriers", 50),
            ("COMMUNICATION", "MEDIA_ENT", "Media & Entertainment", "Cable, satellite, entertainment", 51),

            // Utilities (55-65)
            ("UTILITIES", "ELECTRIC", "Electric Utilities", "Electric power generation, distribution", 55),
            ("UTILITIES", "GAS", "Gas Utilities", "Natural gas distribution", 56),

            // Real Estate (60-70)
            ("REAL_ESTATE", "REITS", "Real Estate Investment Trusts", "Equity REITs", 60),
            ("REAL_ESTATE", "RE_MGMT", "Real Estate Management & Development", "Property management, development", 61),

            // Unknown fallback — one per sector for unclassified stocks
            ("ENERGY",        "ENERGY_UNKNOWN",     "Unknown", "Unclassified energy stock",                  99),
            ("MATERIALS",     "MATERIALS_UNKNOWN",  "Unknown", "Unclassified materials stock",               99),
            ("INDUSTRIALS",   "INDUSTRIALS_UNKNOWN","Unknown", "Unclassified industrials stock",             99),
            ("CONSUMER_DISC", "CONSUMER_DISC_UNKNOWN","Unknown","Unclassified consumer discretionary stock", 99),
            ("CONSUMER_STAP", "CONSUMER_STAP_UNKNOWN","Unknown","Unclassified consumer staples stock",       99),
            ("HEALTHCARE",    "HEALTHCARE_UNKNOWN", "Unknown", "Unclassified healthcare stock",              99),
            ("FINANCIALS",    "FINANCIALS_UNKNOWN", "Unknown", "Unclassified financials stock",              99),
            ("TECHNOLOGY",    "TECHNOLOGY_UNKNOWN", "Unknown", "Unclassified technology stock",              99),
            ("COMMUNICATION", "COMMUNICATION_UNKNOWN","Unknown","Unclassified communication stock",          99),
            ("UTILITIES",     "UTILITIES_UNKNOWN",  "Unknown", "Unclassified utilities stock",               99),
            ("REAL_ESTATE",   "REAL_ESTATE_UNKNOWN","Unknown", "Unclassified real estate stock",             99),
            ("UNKNOWN",       "UNKNOWN",            "Unknown", "Stock not yet assigned to any sector",       99),
        };
    }
}

