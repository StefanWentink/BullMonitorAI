namespace SignalForge.Application.Research;

public static class GetResearchTracks
{
    public static IReadOnlyList<ResearchTrack> Execute() =>
    [
        new(
            "Historical prices",
            "Investigate daily prices, volume, adjustments and historical coverage.",
            "Massive documents its daily market summary and custom bars on Stocks Basic with two years of history.",
            "Account access, coverage, retention and AI rights remain unverified. Split adjustment is not dividend adjustment.",
            new Uri("https://massive.com/docs/rest/stocks/aggregates/custom-bars")),
        new(
            "Company fundamentals",
            "Investigate financial statements with filing provenance and publication dates.",
            "SEC EDGAR documents company filings and XBRL facts; an Alpha Vantage public demo returned an income statement.",
            "SEC access returned HTTP 403 from the research environment. Fiscal period end does not prove publication date.",
            new Uri("https://www.sec.gov/search-filings/edgar-application-programming-interfaces"))
    ];
}
