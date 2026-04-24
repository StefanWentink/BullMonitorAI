namespace BullMonitor.ML.Data;

/// <summary>
/// Maps sector names (from <c>Sector.Name</c>) to their representative SPDR ETF symbol.
/// Used to compute sector-relative return features and labels.
/// If a stock's sector has no mapped ETF, market-relative (SPY) features are used as fallback.
/// </summary>
public static class SectorEtfMap
{
    private static readonly Dictionary<string, string> _map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Technology"]             = "XLK",
        ["Information Technology"] = "XLK",
        ["Healthcare"]             = "XLV",
        ["Health Care"]            = "XLV",
        ["Financials"]             = "XLF",
        ["Financial Services"]     = "XLF",
        ["Consumer Discretionary"] = "XLY",
        ["Consumer Staples"]       = "XLP",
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
        => sectorName is not null && _map.TryGetValue(sectorName, out var etf) ? etf : null;

    /// <summary>All distinct ETF symbols that may need to be loaded from <c>StockPrice</c>.</summary>
    public static IReadOnlyCollection<string> AllEtfSymbols
        => _map.Values.Distinct().ToArray();
}
