namespace BullMonitor.Data.Abstractions.Constants;

/// <summary>
/// Maps sector names (from <c>Sector.Name</c>) to their representative SPDR sector ETF symbol.
/// Used for sector-relative strength scoring (F27.2).
/// </summary>
public static class SectorEtfMapping
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Technology"]             = "XLK",
        ["Information Technology"] = "XLK",
        ["Healthcare"]             = "XLV",
        ["Health Care"]            = "XLV",
        ["Financials"]             = "XLF",
        ["Financial Services"]     = "XLF",
        ["Consumer Discretionary"] = "XLY",
        ["Consumer Cyclical"]      = "XLY",
        ["Consumer Staples"]       = "XLP",
        ["Consumer Defensive"]     = "XLP",
        ["Energy"]                 = "XLE",
        ["Industrials"]            = "XLI",
        ["Materials"]              = "XLB",
        ["Basic Materials"]        = "XLB",
        ["Real Estate"]            = "XLRE",
        ["Utilities"]              = "XLU",
        ["Communication Services"] = "XLC",
        ["Telecommunications"]     = "XLC",
    };

    /// <summary>Returns the ETF symbol for the given sector name, or null when unmapped.</summary>
    public static string? Resolve(string? sectorName)
        => sectorName is not null && Map.TryGetValue(sectorName, out var etf) ? etf : null;

    /// <summary>All distinct ETF symbols.</summary>
    public static IReadOnlyCollection<string> AllEtfSymbols { get; }
        = Map.Values.Distinct().ToArray();
}
