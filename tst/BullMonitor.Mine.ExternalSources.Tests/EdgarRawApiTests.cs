using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.ExternalSources.Tests;

/// <summary>
/// Raw HTTP probe tests for the SEC EDGAR public API.
///
/// ── What EDGAR offers (no auth, 10 req/sec) ─────────────────────────────────
///
/// Base URLs:
///   https://data.sec.gov/         — structured XBRL data (JSON)
///   https://efts.sec.gov/         — full-text search index
///   https://www.sec.gov/cgi-bin/  — legacy CGI (returns XML/ATOM/HTML)
///
/// Key endpoints:
///   /submissions/{CIK}.json            — all filings for a company (10-K, 10-Q, 13F, Form 4, 8-K …)
///   /api/xbrl/companyfacts/{CIK}.json  — every XBRL financial fact ever reported (time series)
///   /api/xbrl/companyconcept/{CIK}/{taxonomy}/{concept}.json — single concept time series
///   /api/xbrl/frames/{taxonomy}/{concept}/{unit}/CY{year}Q{q}I.json — cross-sectional snapshot
///
/// CIK lookup (single 5 MB download, cache locally):
///   https://www.sec.gov/files/company_tickers.json
///
/// ── Taxonomy / concept naming ────────────────────────────────────────────────
/// Taxonomy: "us-gaap" for US GAAP concepts, "dei" for document entity info.
/// Concept names use CamelCase XBRL names, e.g.:
///   us-gaap / NetIncomeLoss, Revenues, OperatingCashFlow, EarningsPerShareBasic,
///   LongTermDebt, StockholdersEquity, CommonStockSharesOutstanding …
/// dei / EntityCommonStockSharesOutstanding — shares outstanding (timely, quarterly)
///
/// ── Snapshot vs time-series ──────────────────────────────────────────────────
/// - companyfacts  → time series (all filings, all periods, all units)
/// - companyconcept → time series for one concept
/// - frames        → cross-sectional snapshot (all companies for one concept in one period)
///
/// ── Rate limit ────────────────────────────────────────────────────────────────
/// 10 req/sec from a single IP; add User-Agent with contact email to avoid 429s.
/// </summary>
public sealed class EdgarRawApiTests(ITestOutputHelper output)
{
    // NVDA is chosen: large-cap, regular filer, good for field discovery.
    // EDGAR requires zero-padded 10-digit CIK. NVDA CIK = 1045810.
    private const string Ticker = "NVDA";
    private const string Cik    = "0001045810";

    // BMY as second sample: different sector (pharma), high dividend, lots of debt.
    private const string Ticker2 = "BMY";
    private const string Cik2    = "0000014272";

    private static readonly JsonSerializerOptions _jsonOpts = new() { WriteIndented = true };

    // ── Endpoint URL builders ─────────────────────────────────────────────────

    /// <summary>All filings + company metadata. Tells us exactly what forms are available.</summary>
    private static string SubmissionsUrl(string cik) =>
        $"https://data.sec.gov/submissions/CIK{cik}.json";

    /// <summary>
    /// Every XBRL financial fact ever reported for the company — the richest endpoint.
    /// Response structure: { facts: { "us-gaap": { ConceptName: { label, description,
    ///   units: { "USD": [ { end, val, accn, fy, fp, form, filed, frame } ] } } } } }
    /// </summary>
    private static string CompanyFactsUrl(string cik) =>
        $"https://data.sec.gov/api/xbrl/companyfacts/CIK{cik}.json";

    /// <summary>Single concept time series — lighter than companyfacts for targeted queries.</summary>
    private static string CompanyConceptUrl(string cik, string taxonomy, string concept) =>
        $"https://data.sec.gov/api/xbrl/companyconcept/CIK{cik}/{taxonomy}/{concept}.json";

    /// <summary>
    /// Cross-sectional snapshot: all companies' value for one concept in one calendar quarter.
    /// Format: CY{year}Q{q}I = instant (point-in-time), CY{year}Q{q} = duration (period).
    /// </summary>
    private static string FramesUrl(string taxonomy, string concept, string unit, string period) =>
        $"https://data.sec.gov/api/xbrl/frames/{taxonomy}/{concept}/{unit}/{period}.json";

    /// <summary>CIK lookup map: ticker → { cik_str, title, ticker }.</summary>
    private const string TickerToCikUrl = "https://www.sec.gov/files/company_tickers.json";

    // ── Tests ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Download the full ticker→CIK map. This is needed for production to resolve
    /// a stock symbol to its EDGAR CIK without a separate API call per stock.
    /// Expect: ~5 MB JSON, ~13 000 companies, no auth required.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Edgar_TickerToCik_Map()
    {
        using var client = BuildClient();
        var (body, status) = await FetchRaw(client, TickerToCikUrl);

        var path = Save(body, "edgar_ticker_cik_map.json");
        output.WriteLine($"Status  : {status}");
        output.WriteLine($"Size    : {body.Length:N0} bytes");
        output.WriteLine($"Saved   : {path}");

        if (body.Length > 10)
        {
            var doc = JsonSerializer.Deserialize<JsonNode>(body);
            var count = doc?.AsObject().Count ?? 0;
            output.WriteLine($"Entries : {count:N0} companies");
            // Show a few entries
            foreach (var (key, val) in doc!.AsObject().Take(5))
                output.WriteLine($"  [{key}] {val}");
        }

        Assert.True(status == 200, $"Expected 200, got {status}");
    }

    /// <summary>
    /// Submissions for NVDA — shows all filed forms, including 10-K, 10-Q, 13F, Form 4, 8-K.
    /// Also includes company metadata: SIC code, addresses, fiscal year end.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Edgar_Submissions_Nvda()
    {
        using var client = BuildClient();
        var (body, status) = await FetchRaw(client, SubmissionsUrl(Cik));

        var path = Save(body, $"edgar_submissions_{Ticker.ToLower()}.json");
        output.WriteLine($"Status : {status}");
        output.WriteLine($"Size   : {body.Length:N0} bytes");
        output.WriteLine($"Saved  : {path}");

        if (body.Length > 10)
        {
            var doc = JsonSerializer.Deserialize<JsonNode>(body)!;
            output.WriteLine($"\n── Company metadata ───────────────────────────────");
            output.WriteLine($"Name          : {doc["name"]}");
            output.WriteLine($"CIK           : {doc["cik"]}");
            output.WriteLine($"SIC           : {doc["sic"]} ({doc["sicDescription"]})");
            output.WriteLine($"FY End        : {doc["fiscalYearEnd"]}");
            output.WriteLine($"State         : {doc["stateOfIncorporation"]}");
            output.WriteLine($"EIN           : {doc["ein"]}");

            var filings = doc["filings"]?["recent"];
            if (filings is not null)
            {
                var forms   = filings["form"]?.AsArray().Select(x => x?.GetValue<string>()).ToList() ?? [];
                var dates   = filings["filingDate"]?.AsArray().Select(x => x?.GetValue<string>()).ToList() ?? [];
                var counts  = forms.GroupBy(f => f).ToDictionary(g => g.Key, g => g.Count());

                output.WriteLine($"\n── Filing counts ──────────────────────────────────");
                foreach (var (form, count) in counts.OrderByDescending(x => x.Value).Take(20))
                    output.WriteLine($"  {form,-12} : {count,4} filings");

                output.WriteLine($"\n── 5 most recent filings ──────────────────────────");
                for (var i = 0; i < Math.Min(5, forms.Count); i++)
                    output.WriteLine($"  {dates[i]}  {forms[i]}");
            }
        }

        Assert.True(status == 200, $"Expected 200, got {status}");
    }

    /// <summary>
    /// Full companyfacts for NVDA — the richest endpoint. Maps every XBRL concept to
    /// a time series of reported values across all 10-K and 10-Q filings.
    /// This is a large payload (~2–5 MB). We enumerate the top-level concepts and
    /// show a representative sample so we know exactly what's available.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Edgar_CompanyFacts_Nvda_FieldInventory()
    {
        using var client = BuildClient();
        var (body, status) = await FetchRaw(client, CompanyFactsUrl(Cik));

        var path = Save(body, $"edgar_companyfacts_{Ticker.ToLower()}.json");
        output.WriteLine($"Status : {status}");
        output.WriteLine($"Size   : {body.Length:N0} bytes  (~{body.Length / 1024} KB)");
        output.WriteLine($"Saved  : {path}");

        if (body.Length > 10)
        {
            var doc   = JsonSerializer.Deserialize<JsonNode>(body)!;
            var facts = doc["facts"];

            foreach (var taxonomy in new[] { "us-gaap", "dei", "ifrs-full" })
            {
                var ns = facts?[taxonomy];
                if (ns is null) { output.WriteLine($"\n  (no {taxonomy} namespace)"); continue; }

                var concepts = ns.AsObject().Select(kv => kv.Key).OrderBy(k => k).ToList();
                output.WriteLine($"\n── {taxonomy} ({concepts.Count} concepts) ──────────────────────────────");

                // Group by prefix to understand the shape
                var groups = concepts
                    .GroupBy(c => c.Length > 6 ? c[..6] : c)
                    .OrderByDescending(g => g.Count())
                    .Take(30);
                foreach (var g in groups)
                    output.WriteLine($"  {g.Key,-12} … {g.Count(),3} concepts  (e.g. {g.First()})");

                // Show the most data-rich concepts (highest filing count)
                output.WriteLine($"\n  Top 20 concepts by data point count:");
                var top20 = ns.AsObject()
                    .Select(kv =>
                    {
                        var unitArrays = kv.Value?["units"]?.AsObject()
                            .SelectMany(u => u.Value?.AsArray() ?? [])
                            .Count() ?? 0;
                        return (Name: kv.Key, Count: unitArrays);
                    })
                    .OrderByDescending(x => x.Count)
                    .Take(20);

                foreach (var (name, count) in top20)
                    output.WriteLine($"    {name,-55} {count,5} data points");
            }
        }

        Assert.True(status == 200, $"Expected 200, got {status}");
    }

    /// <summary>
    /// Deep-dive into the most scoring-relevant us-gaap concepts individually.
    /// Each call is cheap (~5–30 KB). Shows the time series so we can assess
    /// how many years of history are available and at what granularity (annual / quarterly).
    /// </summary>
    [Theory]
    [Trait("Category", "Diagnostic")]
    // ── Income statement ──────────────────────────────────────────────────────
    [InlineData("Revenues",                          "USD",   "Revenue / Net Sales")]
    [InlineData("RevenueFromContractWithCustomerExcludingAssessedTax", "USD", "Revenue (ASC 606)")]
    [InlineData("NetIncomeLoss",                     "USD",   "Net Income")]
    [InlineData("GrossProfit",                       "USD",   "Gross Profit")]
    [InlineData("OperatingIncomeLoss",               "USD",   "Operating Income")]
    [InlineData("EarningsPerShareBasic",             "USD/shares", "EPS Basic")]
    [InlineData("EarningsPerShareDiluted",           "USD/shares", "EPS Diluted")]
    [InlineData("ResearchAndDevelopmentExpense",     "USD",   "R&D Expense")]
    // ── Cash flow ─────────────────────────────────────────────────────────────
    [InlineData("NetCashProvidedByUsedInOperatingActivities", "USD", "Operating Cash Flow")]
    [InlineData("NetCashProvidedByUsedInInvestingActivities", "USD", "Investing Cash Flow")]
    [InlineData("NetCashProvidedByUsedInFinancingActivities", "USD", "Financing Cash Flow")]
    [InlineData("CapitalExpenditureDiscontinuedOperations",   "USD", "CapEx (alt)")]
    [InlineData("PaymentsToAcquirePropertyPlantAndEquipment", "USD", "CapEx")]
    // ── Balance sheet ─────────────────────────────────────────────────────────
    [InlineData("Assets",                            "USD",   "Total Assets")]
    [InlineData("Liabilities",                       "USD",   "Total Liabilities")]
    [InlineData("StockholdersEquity",                "USD",   "Shareholders Equity")]
    [InlineData("LongTermDebt",                      "USD",   "Long-Term Debt")]
    [InlineData("CashAndCashEquivalentsAtCarryingValue", "USD", "Cash & Equivalents")]
    [InlineData("CommonStockSharesOutstanding",      "shares", "Shares Outstanding")]
    // ── Derived / ratios ──────────────────────────────────────────────────────
    [InlineData("RetainedEarningsAccumulatedDeficit","USD",   "Retained Earnings")]
    [InlineData("DividendsCommonStockCash",          "USD",   "Dividends Paid")]
    [InlineData("ShareBasedCompensation",            "USD",   "Stock-Based Compensation")]
    public async Task Edgar_Concept_TimeSeries_Nvda(string concept, string unit, string label)
    {
        using var client = BuildClient();
        var url = CompanyConceptUrl(Cik, "us-gaap", concept);
        var (body, status) = await FetchRaw(client, url);

        if (status == 404)
        {
            output.WriteLine($"[{label}] {concept} → NOT FOUND (concept may have different name)");
            return;
        }

        var path = Save(body, $"edgar_concept_{Ticker.ToLower()}_{concept.ToLower()}.json");

        var doc = JsonSerializer.Deserialize<JsonNode>(body)!;
        var units = doc["units"]?.AsObject();

        if (units is null)
        {
            output.WriteLine($"[{label}] {concept} → no units object");
            return;
        }

        output.WriteLine($"\n── {label} ({concept}) ───────────────────────────");
        foreach (var (unitKey, arr) in units)
        {
            var rows = arr?.AsArray().ToList() ?? [];
            if (rows.Count == 0) { output.WriteLine($"  unit={unitKey}: 0 rows"); continue; }

            var forms    = rows.Select(r => r?["form"]?.GetValue<string>()).Distinct().OrderBy(x => x).ToList();
            var dates    = rows.Select(r => r?["end"]?.GetValue<string>()).Where(d => d != null).OrderBy(d => d).ToList();
            var earliest = dates.FirstOrDefault() ?? "?";
            var latest   = dates.LastOrDefault()  ?? "?";

            // Annual (10-K) vs quarterly (10-Q) breakdown
            var annual = rows.Count(r => r?["form"]?.GetValue<string>() == "10-K");
            var qtrly  = rows.Count(r => r?["form"]?.GetValue<string>() == "10-Q");

            output.WriteLine($"  unit={unitKey}: {rows.Count} data points  ({earliest} → {latest})");
            output.WriteLine($"    10-K={annual}  10-Q={qtrly}  forms={string.Join(",", forms)}");

            // Show the last 6 values
            var recent = rows
                .Where(r => r?["end"] != null)
                .OrderByDescending(r => r!["end"]!.GetValue<string>())
                .Take(6)
                .Reverse()
                .ToList();

            output.WriteLine($"    Recent values:");
            foreach (var row in recent)
            {
                var end  = row?["end"]?.GetValue<string>() ?? "?";
                var val  = row?["val"];
                var form = row?["form"]?.GetValue<string>() ?? "?";
                var fp   = row?["fp"]?.GetValue<string>()   ?? "?";
                output.WriteLine($"      {end}  {form,-5} {fp,-3}  {val}");
            }
        }

        output.WriteLine($"  Saved: {path}");
    }

    /// <summary>
    /// DEI (Document Entity Info) concepts — shares outstanding, fiscal year info.
    /// These update with every 10-K/10-Q filing so they're a reliable time series
    /// even for companyfacts queries.
    /// </summary>
    [Theory]
    [Trait("Category", "Diagnostic")]
    [InlineData("EntityCommonStockSharesOutstanding", "shares", "Shares Outstanding (DEI)")]
    [InlineData("EntityPublicFloat",                  "USD",    "Public Float (DEI)")]
    public async Task Edgar_Concept_Dei_Nvda(string concept, string unit, string label)
    {
        using var client = BuildClient();
        var (body, status) = await FetchRaw(client, CompanyConceptUrl(Cik, "dei", concept));

        if (status == 404) { output.WriteLine($"[{label}] NOT FOUND"); return; }

        var doc  = JsonSerializer.Deserialize<JsonNode>(body)!;
        var rows = doc["units"]?.AsObject().FirstOrDefault().Value?.AsArray().ToList() ?? [];
        var sorted = rows.OrderByDescending(r => r?["filed"]?.GetValue<string>()).Take(8).Reverse().ToList();

        output.WriteLine($"── {label} ── {rows.Count} total data points");
        foreach (var r in sorted)
            output.WriteLine($"  filed={r?["filed"]}  end={r?["end"]}  val={r?["val"]}  form={r?["form"]}");
    }

    /// <summary>
    /// Cross-sectional "frames" snapshot: every company's value for ONE concept
    /// in ONE reporting period. Extremely powerful for sector normalisation
    /// (score a stock relative to its peers in the same filing period).
    /// </summary>
    [Theory]
    [Trait("Category", "Diagnostic")]
    [InlineData("NetIncomeLoss",                              "USD",    "CY2024Q4I", "Net Income Q4 2024 — all companies")]
    [InlineData("Revenues",                                   "USD",    "CY2024Q4I", "Revenue Q4 2024 — all companies")]
    [InlineData("EarningsPerShareDiluted",                    "USD/shares", "CY2024Q4I", "EPS Diluted Q4 2024")]
    [InlineData("CommonStockSharesOutstanding",               "shares", "CY2024Q4I", "Shares Q4 2024")]
    public async Task Edgar_Frames_CrossSectional_Snapshot(string concept, string unit, string period, string label)
    {
        using var client = BuildClient();
        var url = FramesUrl("us-gaap", concept, unit, period);
        var (body, status) = await FetchRaw(client, url);

        var path = Save(body, $"edgar_frames_{concept.ToLower()}_{period.ToLower()}.json");

        output.WriteLine($"\n── {label} ───────────────────────────────");
        output.WriteLine($"URL    : {url}");
        output.WriteLine($"Status : {status}");
        output.WriteLine($"Size   : {body.Length:N0} bytes");
        output.WriteLine($"Saved  : {path}");

        if (status == 200 && body.Length > 10)
        {
            var doc   = JsonSerializer.Deserialize<JsonNode>(body)!;
            var data  = doc["data"]?.AsArray().ToList() ?? [];
            var entityCols = doc["entityName"]?.GetValue<string>();

            output.WriteLine($"Companies : {data.Count:N0}");
            // data is array of arrays: [accn, cik, entityName, loc, end, val]
            var sorted = data.OrderByDescending(r => Math.Abs(TryGetDouble(r?[5]) ?? 0)).Take(10);
            output.WriteLine($"Top 10 by absolute value:");
            foreach (var r in sorted)
                output.WriteLine($"  {r?[2],-40} {r?[5]}");
        }
        else if (status == 404)
        {
            output.WriteLine("⚠ Frame not available — period may not be published yet or concept mismatch.");
        }
    }

    /// <summary>
    /// Run the same companyfacts concept checks for BMY to verify the field
    /// names are consistent across sectors (pharma vs. tech).
    /// </summary>
    [Theory]
    [Trait("Category", "Diagnostic")]
    [InlineData("Revenues",                                     "USD", "Revenue")]
    [InlineData("NetIncomeLoss",                                "USD", "Net Income")]
    [InlineData("NetCashProvidedByUsedInOperatingActivities",   "USD", "Operating Cash Flow")]
    [InlineData("LongTermDebt",                                 "USD", "Long-Term Debt")]
    [InlineData("DividendsCommonStockCash",                     "USD", "Dividends Paid")]
    [InlineData("CommonStockSharesOutstanding",                 "shares", "Shares Outstanding")]
    public async Task Edgar_Concept_TimeSeries_Bmy(string concept, string unit, string label)
    {
        using var client = BuildClient();
        var (body, status) = await FetchRaw(client, CompanyConceptUrl(Cik2, "us-gaap", concept));

        if (status == 404) { output.WriteLine($"[{label}] {concept} NOT FOUND for {Ticker2}"); return; }

        var doc   = JsonSerializer.Deserialize<JsonNode>(body)!;
        var rows  = doc["units"]?.AsObject()
            .FirstOrDefault().Value?.AsArray()
            .Where(r => r?["form"]?.GetValue<string>() is "10-K" or "10-Q")
            .OrderByDescending(r => r!["end"]!.GetValue<string>())
            .Take(6)
            .Reverse()
            .ToList() ?? [];

        output.WriteLine($"── {Ticker2} {label} ── {rows.Count} recent rows");
        foreach (var r in rows)
            output.WriteLine($"  {r?["end"]}  {r?["form"],-5}  {r?["val"]}");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static HttpClient BuildClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };
        var client = new HttpClient(handler);
        // EDGAR requires a User-Agent with contact info to avoid 429 throttling.
        // TryAddWithoutValidation is required because the @ in the email trips the header validator.
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BullMonitor/1.0 research@bullmonitor.local");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        client.Timeout = TimeSpan.FromSeconds(30);
        return client;
    }

    private static async Task<(string Body, int Status)> FetchRaw(HttpClient client, string url)
    {
        try
        {
            var response = await client.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();
            return (body, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            return ($"ERROR: {ex.Message}", 0);
        }
    }

    private static string Save(string body, string filename)
    {
        var path = Path.Combine(Path.GetTempPath(), filename);
        File.WriteAllText(path, body, System.Text.Encoding.UTF8);
        return path;
    }

    private static double? TryGetDouble(JsonNode? node)
    {
        if (node is null) return null;
        if (node.GetValueKind() == System.Text.Json.JsonValueKind.Number)
            return node.GetValue<double>();
        return double.TryParse(node.GetValue<string>(), out var d) ? d : null;
    }
}
