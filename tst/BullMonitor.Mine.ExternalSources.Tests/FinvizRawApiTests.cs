using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.ExternalSources.Tests;

/// <summary>
/// Raw HTTP probe tests for Finviz.
///
/// ── What Finviz offers ───────────────────────────────────────────────────────
///
/// Finviz has no official API. Data is embedded in the HTML of two pages:
///
/// 1. Quote page   https://finviz.com/quote.ashx?t={TICKER}&ty=c&ta=1&p=d
///    Contains a flat "snapshot" table (id="snapshot-table2") with ~70 current
///    metrics: valuation, growth rates, margins, ownership, short interest, etc.
///
/// 2. Screener API https://finviz.com/screener.ashx?v=111&f=...&ft=4&o=-marketcap
///    Returns tabular HTML or JSON (with ft=4 → JSON-ish rows). Used by the
///    screener but can be queried for specific filters.
///
/// ── Snapshot (quote page) fields ────────────────────────────────────────────
///
///  Valuation         : P/E, Fwd P/E, PEG, P/S, P/B, P/C, P/FCF, EV/EBITDA
///  Earnings          : EPS(ttm), EPS next Y, EPS next Q, EPS this Y, EPS next 5Y,
///                      EPS past 5Y, Sales past 5Y, EPS Q/Q, Sales Q/Q
///  Profitability     : Profit Margin, Oper. Margin, Gross Margin, ROA, ROE, ROI
///  Balance sheet     : Debt/Eq, LT Debt/Eq, Current Ratio, Quick Ratio
///  Dividends         : Dividend %, Dividend, Ex-Dividend, Payout Ratio
///  Shares            : Shares Outstanding, Float, Insider Own %, Inst Own %,
///                      Short Float %, Short Ratio, Short Interest
///  Technical         : 52W High, 52W Low, 52W Range, RSI (14), SMA20, SMA50, SMA200,
///                      Beta, ATR, Perf Week/Month/Quarter/Half/Year/YTD
///  Analyst           : Target Price, Analyst Recom (1.0–5.0), # Analysts
///  Market            : Market Cap, Volume, Avg Volume, Prev Close, Price, Change
///
/// ── Snapshot vs time series ──────────────────────────────────────────────────
/// Finviz is SNAPSHOT ONLY — all values are current/TTM, no historical series.
/// For time series you need EDGAR (see EdgarRawApiTests).
///
/// ── Bot protection ───────────────────────────────────────────────────────────
/// Finviz uses Cloudflare, but significantly less aggressive than Zacks Imperva.
/// A realistic User-Agent with Accept headers is sufficient for low-rate requests.
/// Adding a Referer: https://finviz.com/ helps.
/// Rate: stay below 1 req/sec to be safe; 0.5 req/sec recommended for bulk.
/// </summary>
public sealed class FinvizRawApiTests(ITestOutputHelper output)
{
    private const string Ticker  = "NVDA";
    private const string Ticker2 = "BMY";   // pharma, high dividend, different metric set
    private const string Ticker3 = "TSLA";  // negative/zero PE, high short interest

    private static string QuoteUrl(string ticker) =>
        $"https://finviz.com/quote.ashx?t={ticker}&ty=c&ta=1&p=d";

    // ── Tests ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Fetch full HTML for NVDA and parse ALL snapshot table fields.
    /// Saves the raw HTML and a clean TSV of field=value pairs.
    /// This test documents every field Finviz exposes so we know exactly
    /// what's available before writing a production parser.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Finviz_Quote_Nvda_AllFields()
        => await FetchAndParseAllFields(Ticker);

    /// <summary>BMY — pharma sector, high dividend, lots of debt. Tests different field coverage.</summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Finviz_Quote_Bmy_AllFields()
        => await FetchAndParseAllFields(Ticker2);

    /// <summary>TSLA — tests edge cases: high short interest, high valuation, EPS volatility.</summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Finviz_Quote_Tsla_AllFields()
        => await FetchAndParseAllFields(Ticker3);

    /// <summary>
    /// Focused test: verify the exact HTML structure of the snapshot table so
    /// we know whether a regex or an HTML parser is needed for production.
    /// Extracts raw table HTML and prints the first 5 rows.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Finviz_Quote_Nvda_SnapshotTableStructure()
    {
        using var client = BuildClient();
        var html = await FetchHtml(client, QuoteUrl(Ticker));

        if (html.Length < 1000) { output.WriteLine($"⚠ Short response ({html.Length} bytes) — likely blocked"); return; }

        // Extract the full snapshot table HTML
        var tableMatch = Regex.Match(html,
            @"<table[^>]+id=[""']snapshot-table2[""'][^>]*>(.*?)</table>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!tableMatch.Success)
        {
            output.WriteLine("⚠ snapshot-table2 not found — Finviz may have changed structure");
            output.WriteLine($"Page size: {html.Length} bytes");

            // Try to find any table near the ticker symbol
            var altMatch = Regex.Match(html, @"<table[^>]*class=[""'][^""']*snapshot[^""']*[""'][^>]*>",
                RegexOptions.IgnoreCase);
            output.WriteLine($"Alt table match: {altMatch.Success} — {(altMatch.Success ? altMatch.Value[..Math.Min(200, altMatch.Value.Length)] : "none")}");
            return;
        }

        var tableHtml = tableMatch.Groups[1].Value;
        output.WriteLine($"Table found: {tableHtml.Length} chars");

        // Parse rows: the table is a 12×6 grid of label/value cell pairs
        var rows = Regex.Matches(tableHtml, @"<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        output.WriteLine($"Rows: {rows.Count}");

        foreach (Match row in rows.Take(5))
        {
            var cells = Regex.Matches(row.Groups[1].Value,
                @"<td[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            var values = cells.Select(c => StripTags(c.Groups[1].Value).Trim()).ToArray();
            output.WriteLine($"  Row: [{string.Join(" | ", values)}]");
        }
    }

    /// <summary>
    /// Probe whether Finviz exposes any JSON endpoint or embedded JSON in the page
    /// (e.g. window.__data = {...}) that would be more reliable than HTML parsing.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task Finviz_Quote_CheckForEmbeddedJson()
    {
        using var client = BuildClient();
        var html = await FetchHtml(client, QuoteUrl(Ticker));

        if (html.Length < 1000) { output.WriteLine("⚠ Blocked"); return; }

        // Look for JSON data islands in script tags
        var jsonMatches = Regex.Matches(html,
            @"(?:window\.\w+|var \w+)\s*=\s*(\{[^;]{100,})\s*;",
            RegexOptions.Singleline);

        output.WriteLine($"JSON data islands found: {jsonMatches.Count}");
        foreach (Match m in jsonMatches.Take(5))
            output.WriteLine($"  Length={m.Groups[1].Value.Length}: {m.Groups[1].Value[..Math.Min(200, m.Groups[1].Value.Length)]}...");

        // Check for fetch/XHR calls to discover any AJAX endpoints
        var fetchUrls = Regex.Matches(html, @"fetch\(['""]([^'""]+)['""]", RegexOptions.IgnoreCase);
        var xhrUrls   = Regex.Matches(html, @"\.open\(['""](?:GET|POST)['""],\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase);

        output.WriteLine($"\nfetch() calls: {fetchUrls.Count}");
        foreach (Match m in fetchUrls.Take(10)) output.WriteLine($"  {m.Groups[1].Value}");

        output.WriteLine($"\nXHR.open() calls: {xhrUrls.Count}");
        foreach (Match m in xhrUrls.Take(10)) output.WriteLine($"  {m.Groups[1].Value}");
    }

    // ── Core implementation ───────────────────────────────────────────────────

    private async Task FetchAndParseAllFields(string ticker)
    {
        using var client = BuildClient();
        var html = await FetchHtml(client, QuoteUrl(ticker));
        var htmlPath = Save(html, $"finviz_quote_{ticker.ToLower()}.html");

        output.WriteLine($"── {ticker} ────────────────────────────────────────────");
        output.WriteLine($"Page size : {html.Length:N0} bytes");

        if (html.Length < 1000)
        {
            output.WriteLine("⚠ Response too short — likely blocked by Cloudflare");
            return;
        }

        var fields = ParseSnapshotFields(html);

        if (fields.Count == 0)
        {
            output.WriteLine("⚠ No fields parsed — table structure may have changed");
            output.WriteLine("  First 500 chars of response:");
            output.WriteLine("  " + html[..Math.Min(500, html.Length)]);
            return;
        }

        output.WriteLine($"Fields    : {fields.Count}");
        output.WriteLine($"Saved HTML: {htmlPath}");

        // Save clean TSV
        var tsv = string.Join("\n", fields.Select(kv => $"{kv.Key}\t{kv.Value}"));
        var tsvPath = Save(tsv, $"finviz_fields_{ticker.ToLower()}.tsv");
        output.WriteLine($"Saved TSV : {tsvPath}");

        output.WriteLine("\n── All fields ─────────────────────────────────────────");

        // Group fields by semantic category for readability
        var categories = new (string Label, string[] Keys)[]
        {
            ("Valuation",    ["P/E", "Forward P/E", "PEG", "P/S", "P/B", "P/C", "P/FCF", "EV/EBITDA"]),
            ("Earnings/EPS", ["EPS (ttm)", "EPS next Y", "EPS next Q", "EPS this Y", "EPS next 5Y", "EPS past 5Y", "EPS Q/Q", "Sales Q/Q", "Sales past 5Y"]),
            ("Profitability", ["Profit Margin", "Oper. Margin", "Gross Margin", "ROA", "ROE", "ROI"]),
            ("Balance Sheet", ["Debt/Eq", "LT Debt/Eq", "Current Ratio", "Quick Ratio"]),
            ("Dividends",    ["Dividend %", "Dividend", "Ex-Dividend", "Payout Ratio"]),
            ("Shares",       ["Shares Outstanding", "Float", "Insider Own", "Inst Own", "Short Float", "Short Ratio", "Short Interest"]),
            ("Technicals",   ["52W High", "52W Low", "52W Range", "RSI (14)", "SMA20", "SMA50", "SMA200", "Beta", "ATR (14)", "Volatility"]),
            ("Performance",  ["Perf Week", "Perf Month", "Perf Quarter", "Perf Half Y", "Perf Year", "Perf YTD"]),
            ("Analyst",      ["Target Price", "Recom", "Avg Volume", "Rel Volume"]),
            ("Market",       ["Market Cap", "Income", "Sales", "Price", "Change", "Volume", "Prev Close"]),
        };

        var categorised = new HashSet<string>();
        foreach (var (label, keys) in categories)
        {
            var found = fields.Where(kv => keys.Any(k =>
                kv.Key.Equals(k, StringComparison.OrdinalIgnoreCase) ||
                kv.Key.Contains(k, StringComparison.OrdinalIgnoreCase))).ToList();

            if (found.Count == 0) continue;
            output.WriteLine($"\n  {label}:");
            foreach (var kv in found)
            {
                output.WriteLine($"    {kv.Key,-28} = {kv.Value}");
                categorised.Add(kv.Key);
            }
        }

        var uncategorised = fields.Where(kv => !categorised.Contains(kv.Key)).ToList();
        if (uncategorised.Count > 0)
        {
            output.WriteLine($"\n  Uncategorised ({uncategorised.Count}):");
            foreach (var kv in uncategorised)
                output.WriteLine($"    {kv.Key,-28} = {kv.Value}");
        }
    }

    /// <summary>
    /// Parses the Finviz snapshot table into a field→value dictionary.
    /// The table is structured as rows of alternating label/value td pairs:
    ///   [label][value][label][value][label][value]  per row (6 cells = 3 pairs).
    /// </summary>
    private static Dictionary<string, string> ParseSnapshotFields(string html)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var tableMatch = Regex.Match(html,
            @"<table[^>]+id=[""']snapshot-table2[""'][^>]*>(.*?)</table>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!tableMatch.Success) return result;

        var cells = Regex.Matches(tableMatch.Groups[1].Value,
            @"<td[^>]*>(.*?)</td>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        var values = cells
            .Select(c => StripTags(c.Groups[1].Value).Trim())
            .ToList();

        // Cells alternate: label, value, label, value …
        for (var i = 0; i + 1 < values.Count; i += 2)
        {
            var label = values[i];
            var value = values[i + 1];
            if (!string.IsNullOrWhiteSpace(label) && label.Length < 60)
                result[label] = value;
        }

        return result;
    }

    private static string StripTags(string html)
        => Regex.Replace(html, @"<[^>]+>", "").Trim();

    private static async Task<string> FetchHtml(HttpClient client, string url)
    {
        try
        {
            var response = await client.GetAsync(url);
            return await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            return $"ERROR: {ex.Message}";
        }
    }

    private static HttpClient BuildClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
            "AppleWebKit/537.36 (KHTML, like Gecko) " +
            "Chrome/136.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("Accept",
            "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8");
        client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        client.DefaultRequestHeaders.Add("Referer", "https://finviz.com/");
        client.Timeout = TimeSpan.FromSeconds(20);
        return client;
    }

    private static string Save(string content, string filename)
    {
        var path = Path.Combine(Path.GetTempPath(), filename);
        File.WriteAllText(path, content, System.Text.Encoding.UTF8);
        return path;
    }
}
