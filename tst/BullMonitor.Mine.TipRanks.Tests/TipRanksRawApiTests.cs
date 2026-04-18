using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests;

public sealed class TipRanksRawApiTests(ITestOutputHelper output)
{
    private const string Ticker = "BMY";

    private static string GetQuotesUrl =>
        $"https://marketsv3.tipranks.com/api/quotes/GetQuotes?app_name=tr&v=2&tickers={Ticker}";

    // OCC format: {SYMBOL}{YYMMDD}{C|P}{STRIKE×1000, 8 digits zero-padded}
    // e.g. BMY260116C00040000 = BMY Call expiring 2026-01-16, strike $40
    private static string GetOptionsQuotesUrl => BuildOptionsQuotesUrl(Ticker, new DateOnly(2026, 1, 16), 'C',
        [30, 35, 40, 45, 50, 55, 60]);

    private static string BuildOptionsQuotesUrl(string symbol, DateOnly expiry, char type, int[] strikes)
    {
        // OCC ticker: SYMBOL + YYMMDD + C/P + strike×1000 zero-padded to 8 digits
        var tickers = strikes
            .Select(s => $"{symbol}{expiry:yyMMdd}{type}{s * 1000:D8}")
            .ToArray();
        return $"https://marketsv3.tipranks.com/api/quotes/GetoptionsQuotes?app_name=tr&v=2&tickers={Uri.EscapeDataString(string.Join(',', tickers))}";
    }

    // Next.js ISR/SSG payload endpoints — NO Cloudflare protection, NO cookie required.
    // URL pattern: /stocks/{SYMBOL_UPPERCASE}/{tab}/payload.json
    // ⚠️  Symbol must be UPPERCASE (BMY, not bmy) — lowercase returns 404.
    private static string GetPayloadCommonUrl =>
        $"https://www.tipranks.com/stocks/{Ticker}/common/payload.json";

    // stock-forecast tab → models.ratings[] (analyst ratings + price targets) + models.stocks[].analystRatings (consensus)
    private static string GetPayloadForecastUrl =>
        $"https://www.tipranks.com/stocks/{Ticker}/stock-forecast/payload.json";

    // stock-news tab → models.stocks[].newsSentiment (sentiment score, buzz, positive/negative ratios)
    private static string GetPayloadNewsUrl =>
        $"https://www.tipranks.com/stocks/{Ticker}/stock-news/payload.json";

    // stock-analysis tab — candidate to replace BOTH stock-forecast and stock-news in a single request.
    // Needs verification: must contain models.ratings[], models.stocks[].analystRatings,
    // models.stocks[].report (AI score) AND models.stocks[].newsSentiment.
    private static string GetPayloadStockAnalysisUrl =>
        $"https://www.tipranks.com/stocks/{Ticker}/stock-analysis/payload.json";

    private static string GetDataUrl =>
        $"https://www.tipranks.com/api/stocks/getData/?name={Ticker.ToLowerInvariant()}&benchmark=1&period=3&break={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

    private static string GetDataMarketsV3Url =>
        $"https://marketsv3.tipranks.com/api/stocks/getData/?name={Ticker.ToLowerInvariant()}&benchmark=1&period=3&break={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetQuotes_RawHttp_ReturnsJson()
    {
        var cookie = ReadCookie();
        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        await AssertJsonResponse(GetQuotesUrl, cookie);
    }

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetQuotes_WriteFullBodyToTempFile()
    {
        var cookie = ReadCookie();
        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        using var client = BuildClient(cookie);
        var response = await client.GetAsync(GetQuotesUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_getquotes.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Full response written to : {path}");
        output.WriteLine($"Body                     : {body}");

        Assert.True(response.IsSuccessStatusCode);
    }

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetOptionsQuotes_RawHttp_ReturnsJson()
    {
        var cookie = ReadCookie();
        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        await AssertJsonResponse(GetOptionsQuotesUrl, cookie);
    }

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetOptionsQuotes_WriteFullBodyToTempFile()
    {
        var cookie = ReadCookie();
        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        output.WriteLine($"URL: {GetOptionsQuotesUrl}");

        using var client = BuildClient(cookie);
        var response = await client.GetAsync(GetOptionsQuotesUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_getoptionsquotes.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Written: {path}");
        output.WriteLine($"Body   : {body}");

        Assert.True(response.IsSuccessStatusCode);
    }

    // Probes the cookie-gated getData API — the original TipRanks endpoint that pre-dates the
    // Next.js payload architecture.  All public payload.json tabs are confirmed to have NO
    // shortSelling object (verified against BMY + MSFT dx files).  This endpoint is the only
    // remaining TipRanks candidate for ShortInterestPercent / ShortRatioDays.
    //
    // Run with a valid cookie and inspect tipranks_getdata.json to find:
    //   stockData.shortSelling.shortPercent  — short interest as fraction of float
    //   stockData.shortSelling.shortRatio    — days to cover
    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetData_WriteFullBodyToTempFile()
    {
        var cookie = ReadCookie();
        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        using var client = BuildClient(cookie);
        var response = await client.GetAsync(GetDataUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_getdata.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");

        // Short-interest candidates
        var hasShortSelling = body.Contains("\"shortSelling\"", StringComparison.Ordinal);
        var hasShortPercent = body.Contains("\"shortPercent\"", StringComparison.Ordinal);
        var hasFloatShort = body.Contains("\"floatShortPercent\"", StringComparison.Ordinal);
        var hasShortRatio = body.Contains("\"shortRatio\"", StringComparison.Ordinal);
        var hasDaysToCover = body.Contains("\"daysToCover\"", StringComparison.Ordinal);

        output.WriteLine("─── Short-interest field presence ───────────────────────");
        output.WriteLine($"  shortSelling      : {hasShortSelling}");
        output.WriteLine($"  shortPercent      : {hasShortPercent}");
        output.WriteLine($"  floatShortPercent : {hasFloatShort}");
        output.WriteLine($"  shortRatio        : {hasShortRatio}");
        output.WriteLine($"  daysToCover       : {hasDaysToCover}");

        if (response.IsSuccessStatusCode && body.Length > 10)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);

                // getData wraps the stock under stockData.shortSelling (legacy path)
                foreach (var candidate in new[] {
                    new[] { "stockData", "shortSelling" },
                    new[] { "shortSelling" } })
                {
                    var el = NavigatePath(doc.RootElement, candidate);
                    if (el.HasValue)
                    {
                        output.WriteLine($"─── {string.Join(".", candidate)} ─────────────────────────────");
                        foreach (var p in el.Value.EnumerateObject())
                            output.WriteLine($"  \"{p.Name}\": {p.Value.GetRawText()}");
                        break;
                    }
                }
            }
            catch (JsonException ex) { output.WriteLine($"JSON parse error: {ex.Message}"); }
        }

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    // No cookie required for payload.json endpoints — Cloudflare does not protect static Next.js data files.
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetPayloadForecast_ReturnsAnalystRatings()
    {
        using var client = BuildClient(cookie: string.Empty);
        var response = await client.GetAsync(GetPayloadForecastUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_stock-forecast.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Preview : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
        Assert.Contains("\"ratings\"", body, StringComparison.Ordinal);
    }

    // Dumps the stock-news payload so we can confirm which fields it carries
    // vs. stock-forecast (specifically: does it carry newsSentiment?)
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetPayloadNews_WriteFullBodyToTempFile()
    {
        using var client = BuildClient(cookie: string.Empty);
        var response = await client.GetAsync(GetPayloadNewsUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_stock-news.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status       : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length       : {body.Length} chars");
        output.WriteLine($"Written      : {path}");
        output.WriteLine($"newsSentiment: {body.Contains("\"newsSentiment\"", StringComparison.Ordinal)}");
        output.WriteLine($"ratings      : {body.Contains("\"ratings\"", StringComparison.Ordinal)}");
        output.WriteLine($"report (AI)  : {body.Contains("\"report\"", StringComparison.Ordinal)}");
        output.WriteLine($"Preview      : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    // Key test: does stock-analysis/payload.json carry ALL fields from BOTH
    // stock-forecast (ratings, analystRatings, report/AI score) AND
    // stock-news (newsSentiment)?  If yes, both providers can be replaced by one call.
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetPayloadStockAnalysis_WriteFullBodyToTempFile()
    {
        using var client = BuildClient(cookie: string.Empty);
        var response = await client.GetAsync(GetPayloadStockAnalysisUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_stock-analysis.json");
        await File.WriteAllTextAsync(path, body);

        // Report which of the critical keys are present so we can decide
        // whether this single endpoint can replace both existing ones.
        var hasRatings = body.Contains("\"ratings\"", StringComparison.Ordinal);
        var hasReport = body.Contains("\"report\"", StringComparison.Ordinal);
        var hasNewsSentiment = body.Contains("\"newsSentiment\"", StringComparison.Ordinal);
        var hasStocksExtra = body.Contains("\"stocks_extra\"", StringComparison.Ordinal);

        output.WriteLine($"Status           : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length           : {body.Length} chars");
        output.WriteLine($"Written          : {path}");
        output.WriteLine($"ratings []       : {hasRatings}      ← required (individual analyst ratings)");
        output.WriteLine($"report (AI score): {hasReport}      ← required (AI score breakdown)");
        output.WriteLine($"newsSentiment    : {hasNewsSentiment} ← required (sentiment + buzz)");
        output.WriteLine($"stocks_extra []  : {hasStocksExtra}  ← required (consensus history)");
        output.WriteLine($"Preview          : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    // Probes stock-historical-prices/payload.json to discover the OHLCV array structure
    // so we can write proper DTOs to replace Yahoo Finance for bulk price sync.
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetPayloadHistoricalPrices_WriteFullBodyToTempFile()
    {
        var url = $"https://www.tipranks.com/stocks/{Ticker}/stock-historical-prices/payload.json";
        using var client = BuildClient(cookie: string.Empty);
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tipranks_stock-historical-prices.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");
        output.WriteLine("─── Field presence ──────────────────────────────");
        foreach (var f in new[] { "priceHistory", "prices", "open", "high", "low", "close", "volume",
                                   "date", "\"d\"", "\"o\"", "\"h\"", "\"l\"", "\"c\"", "\"v\"", "\"t\"" })
            output.WriteLine($"  {f,-16}: {body.Contains($"\"{f.Trim('"')}\"", StringComparison.Ordinal)}");

        if (response.IsSuccessStatusCode && body.Length > 10)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var found = FindFirstPriceArray(doc.RootElement);
                if (found.HasValue)
                {
                    var firstBar = found.Value[0].GetRawText();
                    output.WriteLine("─── First price bar ─────────────────────────────");
                    output.WriteLine(firstBar[..Math.Min(500, firstBar.Length)]);
                    output.WriteLine($"  Array length: {found.Value.GetArrayLength()} bars");
                }
                else
                {
                    output.WriteLine("\u26a0  No OHLCV-like array found \u2014 inspect written file.");
                }
            }
            catch (JsonException ex) { output.WriteLine($"JSON parse error: {ex.Message}"); }
        }

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task ProbeAllCandidatePayloadEndpoints_WriteResultsToTempFiles()
    {
        // Tier 1 — high daily-signal value; strong candidates for a new provider
        // Tier 2 — medium value; worth inspecting before deciding
        // Tier 3 — lower priority / already covered by other sources
        var endpoints = new (string Tab, string Tier, string Purpose)[]
        {
            // ── Tier 1 ────────────────────────────────────────────────────────
            ("stock-aianalyst",          "1", "Detailed AI narrative + sub-scores (richer than stock-forecast report?)"),
            ("stock-insider-trading",    "1", "Insider buy/sell transactions — strong alpha signal"),
            ("stock-technical-analysis", "1", "RSI, MACD, moving averages, support/resistance levels"),
            ("stock-statistics",         "1", "Key valuation stats: P/E, P/B, EV/EBITDA, short interest"),
            // ── Tier 2 ────────────────────────────────────────────────────────
            ("stock-hedge-funds",        "2", "Hedge-fund position changes — institutional flow"),
            ("stock-investors",          "2", "All institutional ownership changes"),
            ("stock-financials",         "2", "Income statement / balance sheet / cash flow"),
            ("stock-ratios",             "2", "Historical financial ratios (P/E trend, ROE, etc.)"),
            ("stock-earnings-calendar",  "2", "Upcoming earnings dates + EPS/revenue estimates"),
            // ── Tier 3 ────────────────────────────────────────────────────────
            ("stock-dividends",          "3", "Dividend history + forward yield"),
            ("stock-buybacks",           "3", "Share buyback programmes"),
            ("stock-marketcap",          "3", "Market-cap history (already derivable from price × shares)"),
            ("stock-historical-prices",  "3", "Price history (already covered by Yahoo Finance + Zacks chart)"),
            ("stock-revenue",            "3", "Revenue actuals + consensus estimates"),
            ("stock-risk-factors",       "3", "AI-generated risk factor narrative"),
            ("stock-options-activity",   "3", "Unusual options flow — put/call ratio"),
            ("stock-ownership",          "3", "Institutional ownership % changes"),
            // ── Others found unclassified yet ────────────────────────────────────────────────────────
            ("stock-options",          "9", "Unclassified yet"),
            ("stock-exposure",          "9", "Unclassified yet"),
            ("stock-drug-pipeline",          "9", "Unclassified yet"),
            ("stock-stock-chart-advanced",          "9", "Unclassified yet"),
            ("stock-news",          "9", "Unclassified yet"),
            ("stock-forecast",          "9", "Unclassified yet"),
        };

        using var client = BuildClient(cookie: string.Empty);
        var tempDir = Path.GetTempPath();

        output.WriteLine($"{"Tier",-4} {"Tab",-30} {"Status",-8} {"KB",6}  {"Purpose"}");
        output.WriteLine(new string('-', 110));

        foreach (var (tab, tier, purpose) in endpoints)
        {
            var url = $"https://www.tipranks.com/stocks/{Ticker}/{tab}/payload.json";
            var response = await client.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();
            var kb = body.Length / 1024;
            var status = (int)response.StatusCode;

            if (response.IsSuccessStatusCode && body.Length > 2)
            {
                var fileName = $"tipranks_{tab}.json";
                await File.WriteAllTextAsync(Path.Combine(tempDir, fileName), body);
            }

            output.WriteLine($"{tier,-4} {tab,-30} {status,-8} {kb,5}K  {purpose}");
        }

        // Reminder: open the temp files in a JSON viewer to inspect structure.
        output.WriteLine($"\nAll files written to: {tempDir}tipranks_*.json");
    }

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetPayloadCommon_ReturnsJson()
    {
        using var client = BuildClient(cookie: string.Empty);
        var response = await client.GetAsync(GetPayloadCommonUrl);
        var body = await response.Content.ReadAsStringAsync();

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Preview : {(body.Length > 400 ? body[..400] : body)}");

        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task DiagnoseNullFields_InspectAllMissingDataPaths()
    {
        // No cookie required — all payload.json endpoints are public Next.js static files.
        // Run this test once and read the output to identify which JSON keys actually exist
        // at each data path responsible for the 24 null DB columns.
        using var client = BuildClient(cookie: string.Empty);
        var tmp = Path.GetTempPath();

        output.WriteLine($"Ticker : {Ticker}");
        output.WriteLine(new string('═', 80));

        // ── 1 · stock-aianalyst → models.stocks[n].fundamentals ──────────────────
        {
            var body = await client.GetStringAsync(
                $"https://www.tipranks.com/stocks/{Ticker}/stock-aianalyst/payload.json");
            await File.WriteAllTextAsync(Path.Combine(tmp, "tipranks_dx_aianalyst.json"), body);

            output.WriteLine("\n[1] stock-aianalyst  →  models.stocks[0].fundamentals");
            output.WriteLine("    Expected keys: beta, epsGrowth, epsTtm, payoutRatio,");
            output.WriteLine("                   priceFreeCashFlowRatio, enterpriseValue, yieldForward");
            PrintPathKeys(body, "models", "stocks", "0", "fundamentals");
        }

        // ── 2 · stock-statistics → financial, shortSelling, fundamentals ─────────
        {
            var body = await client.GetStringAsync(
                $"https://www.tipranks.com/stocks/{Ticker}/stock-statistics/payload.json");
            await File.WriteAllTextAsync(Path.Combine(tmp, "tipranks_dx_statistics.json"), body);

            output.WriteLine("\n[2a] stock-statistics  →  models.stocks[0].financial");
            output.WriteLine("     DTO path: financial.ttm.ratios");
            output.WriteLine("     Expected keys: grossProfitMargin, operatingProfitMargin, netProfitMargin,");
            output.WriteLine("                    debtToEquityRatio, currentRatio, returnOnAssets");
            PrintPathKeys(body, "models", "stocks", "0", "financial");

            output.WriteLine("\n[2b] stock-statistics  →  models.stocks[0].shortSelling");
            output.WriteLine("     Expected keys: shortPercent (or floatShortPercent), shortRatio");
            PrintPathKeys(body, "models", "stocks", "0", "shortSelling");

            output.WriteLine("\n[2c] stock-statistics  →  models.stocks[0].fundamentals");
            output.WriteLine("     (supplementary source for beta, epsGrowth, etc.)");
            PrintPathKeys(body, "models", "stocks", "0", "fundamentals");
        }

        // ── 3 · stock-insider-trading → models.ratings sample ────────────────────
        {
            var body = await client.GetStringAsync(
                $"https://www.tipranks.com/stocks/{Ticker}/stock-insider-trading/payload.json");
            await File.WriteAllTextAsync(Path.Combine(tmp, "tipranks_dx_insider.json"), body);

            output.WriteLine("\n[3] stock-insider-trading  →  models.ratings (first 5 entries)");
            output.WriteLine("    Old filter: action=informativeBuy/informativeSell  (now: holding != null)");
            PrintInsiderRatingsSample(body, sampleCount: 5);
        }

        // ── 4 · stock-technical-analysis → indicators ────────────────────────────
        {
            var body = await client.GetStringAsync(
                $"https://www.tipranks.com/stocks/{Ticker}/stock-technical-analysis/payload.json");
            await File.WriteAllTextAsync(Path.Combine(tmp, "tipranks_dx_technical.json"), body);

            output.WriteLine("\n[4] stock-technical-analysis  →  models.stocks_extra[0].technical.day.indicators");
            output.WriteLine("    DTO keys: rsI_14, macD_12_26  (case-insensitive matching is now active)");
            PrintPathKeys(body, "models", "stocks_extra", "0", "technical", "day", "indicators");
        }

        output.WriteLine($"\n  All files written to {tmp}tipranks_dx_*.json");
    }

    private void PrintPathKeys(string json, params string[] path)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var el = NavigatePath(doc.RootElement, path);

            var pathStr = string.Join(" → ", path);
            if (el is null)
            {
                output.WriteLine($"    ✗ [{pathStr}] NOT FOUND");
                return;
            }

            if (el.Value.ValueKind == JsonValueKind.Object)
            {
                var props = el.Value.EnumerateObject().ToList();
                output.WriteLine($"    ✓ [{pathStr}] — {props.Count} keys:");
                foreach (var p in props)
                {
                    var preview = p.Value.ValueKind switch
                    {
                        JsonValueKind.Object => $"{{...{p.Value.EnumerateObject().Count()} props}}",
                        JsonValueKind.Array => $"[{p.Value.GetArrayLength()} items]",
                        JsonValueKind.Null => "null",
                        _ => p.Value.GetRawText()
                    };
                    output.WriteLine($"      \"{p.Name}\": {preview}");
                }
            }
            else
            {
                output.WriteLine($"    ✓ [{pathStr}] ({el.Value.ValueKind}): "
                    + el.Value.GetRawText()[..Math.Min(200, el.Value.GetRawText().Length)]);
            }
        }
        catch (JsonException ex)
        {
            output.WriteLine($"    ✗ JSON parse error: {ex.Message}");
        }
    }

    private void PrintInsiderRatingsSample(string json, int sampleCount)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var ratingsEl = NavigatePath(doc.RootElement, "models", "ratings");

            if (ratingsEl is null)
            {
                output.WriteLine("    ✗ models.ratings NOT FOUND");
                return;
            }

            var arr = ratingsEl.Value;
            output.WriteLine($"    Total entries in models.ratings: {arr.GetArrayLength()}");

            var i = 0;
            foreach (var r in arr.EnumerateArray())
            {
                if (i++ >= sampleCount) break;

                string? action = null, holdingDesc = null;
                var hasHolding = false;

                if (r.TryGetProperty("action", out var ap)) action = ap.GetString();
                if (r.TryGetProperty("holding", out var hp) && hp.ValueKind == JsonValueKind.Object)
                {
                    hasHolding = true;
                    if (hp.TryGetProperty("description", out var dp)) holdingDesc = dp.GetString();
                }

                output.WriteLine($"    [{i - 1}]  action={action ?? "null",-20}  "
                    + $"holding={hasHolding}  holding.description={holdingDesc ?? "null"}");
            }
        }
        catch (JsonException ex)
        {
            output.WriteLine($"    ✗ JSON parse error: {ex.Message}");
        }
    }

    private static JsonElement? NavigatePath(JsonElement root, params string[] path)
    {
        var current = root;
        foreach (var segment in path)
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                if (!current.TryGetProperty(segment, out var next)) return null;
                current = next;
            }
            else if (current.ValueKind == JsonValueKind.Array)
            {
                if (!int.TryParse(segment, out var idx) || idx >= current.GetArrayLength()) return null;
                current = current[idx];
            }
            else
            {
                return null;
            }
        }
        return current;
    }

    private async Task AssertJsonResponse(string url, string cookie)
    {
        output.WriteLine($"URL          : {url}");

        using var client = BuildClient(cookie);

        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        output.WriteLine($"Status       : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Content-Type : {response.Content.Headers.ContentType}");
        output.WriteLine($"Body preview : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}. Body: {body[..Math.Min(300, body.Length)]}");

        Assert.Contains("json",
            response.Content.Headers.ContentType?.MediaType ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
    }

    // Keys used to fingerprint OHLCV-like arrays (TipRanks uses both full names and single-char shorthands)
    private static readonly HashSet<string> _ohlcvKeys =
        new(StringComparer.OrdinalIgnoreCase)
        { "open", "high", "low", "close", "volume", "date", "d", "o", "h", "l", "c", "v", "t" };

    // Walks any JsonElement tree to find the first array whose first element looks like an OHLCV bar.
    private static JsonElement? FindFirstPriceArray(JsonElement root)
    {
        static JsonElement? Search(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.Array && el.GetArrayLength() > 0)
            {
                var first = el[0];
                if (first.ValueKind == JsonValueKind.Object)
                {
                    var hits = first.EnumerateObject().Count(p => _ohlcvKeys.Contains(p.Name));
                    if (hits >= 2) return el;
                }
            }
            if (el.ValueKind == JsonValueKind.Object)
                foreach (var prop in el.EnumerateObject())
                { var r = Search(prop.Value); if (r.HasValue) return r; }
            if (el.ValueKind == JsonValueKind.Array)
                foreach (var item in el.EnumerateArray())
                { var r = Search(item); if (r.HasValue) return r; }
            return null;
        }
        return Search(root);
    }

    private static HttpClient BuildClient(string cookie)
    {
        var client = new HttpClient();

        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
        client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        client.DefaultRequestHeaders.Add("Referer", "https://www.tipranks.com/");
        client.DefaultRequestHeaders.Add("Origin", "https://www.tipranks.com");
        if (!string.IsNullOrEmpty(cookie))
            client.DefaultRequestHeaders.Add("Cookie", cookie);

        return client;
    }

    private static string ReadCookie()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        return config["TipRanks:Cookie"] ?? string.Empty;
    }
}
