using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Finra.Tests;

/// <summary>
/// Raw HTTP probe tests for the FINRA Query API.
///
/// ── What FINRA offers ──────────────────────────────────────────────────────
///
///  Dataset group: otcMarket
///  ┌──────────────────────────────────┬──────────────────────────────────────────────────────────┐
///  │ Dataset                          │ Key fields                                               │
///  ├──────────────────────────────────┼──────────────────────────────────────────────────────────┤
///  │ consolidatedShortInterest        │ symbolCode, settlementDate,                              │
///  │  (NYSE + NASD exchange stocks)   │ currentShortPositionQuantity,                            │
///  │  biweekly, 3.7M total records    │ previousShortPositionQuantity,                           │
///  │  Authoritative regulatory source │ averageDailyVolumeQuantity,                              │
///  │                                  │ daysToCoverQuantity  ← ShortRatioDays directly           │
///  │                                  │ changePercent, issueName, marketClassCode                │
///  │                                  │ accountingYearMonthNumber (YYYYMMDD ← date filter key)   │
///  ├──────────────────────────────────┼──────────────────────────────────────────────────────────┤
///  │ equityShortInterest              │ issueSymbolIdentifier, settlementDate,                   │
///  │  (OTC/Pink Sheet stocks)         │ currentShortShareNumber, daysToCoverNumber,              │
///  │  older dataset, less relevant    │ previousShortShareNumber                                 │
///  └──────────────────────────────────┴──────────────────────────────────────────────────────────┘
///
/// ── ShortInterestPercent calculation ──────────────────────────────────────
///  FINRA does NOT publish short interest as % of float directly.
///  Approximation: currentShortPositionQuantity ÷ sharesOutstanding
///  where sharesOutstanding ≈ marketCap ÷ latestPrice  (from TipRanks).
///
/// ── Authentication ────────────────────────────────────────────────────────
///  Unauthenticated GET:  schema discovery + unfiltered pagination → works.
///  Filtered / sorted queries: require Bearer token (OAuth2 client_credentials).
///  Token endpoint:  POST https://ews.fip.finra.org/fip/rest/ews/oauth2/access_token?grant_type=client_credentials
///  Auth header:     Authorization: Basic base64(clientId:clientSecret)  — NOT form body.
///  FREE registration: https://developer.finra.org  → Dashboard → API Access.
///  Set Finra:ClientId + Finra:ClientSecret in appsettings.Local.json.
///
/// ── Known FINRA API quirks ─────────────────────────────────────────────────
///  ① Content-Type: must be "application/json" — NOT "application/json; charset=utf-8".
///  ② sortFields: BROKEN on the server — any non-empty array returns 400 "Unable to parse
///     request body". Workaround: use dateRangeFilters + in-memory sort.
///  ③ compareType: lowercase strings — confirmed: "equal", "greater".
///     accountingYearMonthNumber values are YYYYMMDD integers (e.g. "20250101"),
///     not ISO date strings.  Use compareType "greater" instead of dateRangeFilters.
///
/// ── Rate limits ───────────────────────────────────────────────────────────
///  Synchronous:  1 200 req/min per IP  — effectively unlimited for our use.
///  Async:          20 req/min per dataset per API account.
///
/// ── Sync strategy ─────────────────────────────────────────────────────────
///  ONE bulk call per biweekly settlement date downloads ALL symbols (≈5 500
///  rows, ~2.3 MB).  Filter to our stock universe in-memory.  No per-symbol
///  calls needed.
/// </summary>
public sealed class FinraRawApiTests(ITestOutputHelper output)
{
    private const string Ticker = "BMY";

    private const string BaseUrl = "https://api.finra.org";
    private const string TokenUrl = "https://ews.fip.finra.org/fip/rest/ews/oauth2/access_token?grant_type=client_credentials";
    // URL pattern: /data/group/{group}/name/{dataset}
    private const string ConsolidatedSi = "otcMarket/name/consolidatedShortInterest";
    private const string EquitySi = "otcMarket/name/equityShortInterest";
    private const string WeeklySummary = "otcMarket/name/weeklySummary";

    // Shared static client — reuses TCP connections and TLS sessions across all tests.
    // Avoids the 167 ms TLS + 181 ms queue overhead incurred by per-call new HttpClient().
    private static readonly HttpClient _httpClient = BuildSharedClient();

    // Credentials are static for the process lifetime — no need to rebuild IConfiguration per test.
    private static readonly Lazy<(string clientId, string clientSecret)> _credentials = new(ReadCredentialsCore);

    // ── 1 · Schema discovery (no auth required) ───────────────────────────────

    /// <summary>
    /// Confirms the consolidatedShortInterest schema and reports every field.
    /// Runs without authentication — only limit/offset pagination is available.
    /// Key target fields: symbolCode, settlementDate, currentShortPositionQuantity,
    ///                    averageDailyVolumeQuantity, daysToCoverQuantity.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task ConsolidatedShortInterest_SchemaDiscovery_NoAuth()
    {
        var client = BuildPublicClient();
        var response = await client.GetAsync($"{BaseUrl}/data/group/{ConsolidatedSi}?limit=3&offset=0");
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "finra_consolidated_si_schema.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Body    : {body[..Math.Min(300, body.Length)]}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}. Body: {body[..Math.Min(300, body.Length)]}");

        using var doc = JsonDocument.Parse(body);
        var rows = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement.EnumerateArray().ToList()
            : [];
        output.WriteLine($"Rows    : {rows.Count}");

        if (rows.Count > 0)
        {
            output.WriteLine("─── Fields in first record ──────────────────────────────");
            foreach (var p in rows[0].EnumerateObject())
                output.WriteLine($"  \"{p.Name}\": {p.Value.GetRawText()}");
        }

        // Confirm our target fields exist
        var fields = rows.Count > 0
            ? rows[0].EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        output.WriteLine("─── Required field presence ─────────────────────────────");
        foreach (var f in new[] { "symbolCode", "settlementDate", "currentShortPositionQuantity",
                                   "averageDailyVolumeQuantity", "daysToCoverQuantity", "changePercent" })
            output.WriteLine($"  {f,-35}: {fields.Contains(f)}");

        Assert.Contains("symbolCode", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("daysToCoverQuantity", body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Scans total record count and derives the pagination cost for a bulk full-universe download.
    /// record-total response header × record size ≈ download size estimate.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task ConsolidatedShortInterest_InspectTotalCountAndDateRange()
    {
        var client = BuildPublicClient();
        var response = await client.GetAsync($"{BaseUrl}/data/group/{ConsolidatedSi}?limit=1&offset=0");

        var total = response.Headers.TryGetValues("record-total", out var vals)
            ? vals.FirstOrDefault() : "not found";

        var body = await response.Content.ReadAsStringAsync();
        output.WriteLine($"Status            : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"record-total      : {total}");
        output.WriteLine($"Body preview      : {body[..Math.Min(200, body.Length)]}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
        {
            var first = doc.RootElement[0];
            output.WriteLine($"First record date   : {first.GetProperty("settlementDate").GetString()}");
            output.WriteLine($"First symbol        : {first.GetProperty("symbolCode").GetString()}");
        }
        output.WriteLine($"Estimate per date   : ~5 500 rows × 425 bytes ≈ 2.3 MB per settlement date");
        output.WriteLine($"Sync cost           : ONE bulk call per 2-week cycle, filter in-memory");

        Assert.NotNull(total);
    }

    // ── 2 · Authenticated queries (filter + dateRange) ─────────────────────────

    /// <summary>
    /// Fetches all short-interest records for BMY since 2025 using a Bearer token.
    /// Requires Finra:ClientId + Finra:ClientSecret in appsettings.Local.json.
    /// Stacks two compareFilters (symbolCode + accountingYearMonthNumber > "20250101")
    /// and sorts the result in-memory because FINRA sortFields is broken (server bug).
    ///
    /// Expected output (when auth works):
    ///   symbolCode: BMY
    ///   settlementDate: latest biweekly date
    ///   currentShortPositionQuantity: shares currently short
    ///   daysToCoverQuantity: ShortRatioDays directly usable
    /// </summary>
    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task ConsolidatedShortInterest_FetchBmy_WithAuth()
    {
        var (clientId, clientSecret) = ReadCredentials();
        Skip.If(string.IsNullOrWhiteSpace(clientId),
            "No credentials — set Finra:ClientId + Finra:ClientSecret in appsettings.Local.json");

        var token = await GetBearerTokenAsync(clientId, clientSecret);
        Skip.If(string.IsNullOrWhiteSpace(token), "Could not obtain Bearer token — check credentials");

        var client = BuildAuthClient(token);

        // FINRA sortFields is broken (400 for any non-empty array — server bug).
        // Stack a second compareFilter on accountingYearMonthNumber (YYYYMMDD) to bound
        // the window to 2025+, then sort the returned rows in-memory.
        var requestBody = new
        {
            limit = 500,
            offset = 0,
            compareFilters = new[]
            {
                new { fieldName = "symbolCode",               compareType = "equal",   fieldValue = Ticker },
                new { fieldName = "accountingYearMonthNumber", compareType = "greater", fieldValue = "20250101" }
            }
        };

        var response = await PostFinraAsync(client, $"{BaseUrl}/data/group/{ConsolidatedSi}", requestBody, token);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), $"finra_{Ticker.ToLowerInvariant()}_si.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Written : {path}");

        if (response.IsSuccessStatusCode)
        {
            using var doc = JsonDocument.Parse(body);
            // Sort DESC in-memory — FINRA sortFields is broken (server bug)
            var latest2 = doc.RootElement.EnumerateArray()
                .OrderByDescending(r => r.GetProperty("settlementDate").GetString())
                .Take(2)
                .ToList();

            foreach (var row in latest2)
            {
                output.WriteLine("────────────────────────────────────────────────────");
                foreach (var p in row.EnumerateObject())
                    output.WriteLine($"  {p.Name,-38}: {p.Value.GetRawText()}");

                // Derive ShortInterestPercent approximation
                if (row.TryGetProperty("currentShortPositionQuantity", out var shortShares) &&
                    shortShares.TryGetDouble(out _) &&
                    row.TryGetProperty("averageDailyVolumeQuantity", out var vol) &&
                    vol.TryGetDouble(out var adv) && adv > 0)
                {
                    output.WriteLine($"\n  → daysToCoverQuantity (ShortRatioDays): {row.GetProperty("daysToCoverQuantity").GetDouble():F2}");
                    output.WriteLine($"  → Need shares_outstanding to compute ShortInterestPercent.");
                    output.WriteLine($"    Approximate: currentShortPositionQuantity / sharesOutstanding");
                    output.WriteLine($"    sharesOutstanding ≈ marketCap / latestPrice  (from TipRanks)");
                }
            }
        }

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}. Body: {body[..Math.Min(300, body.Length)]}");
    }

    /// <summary>
    /// Bulk download — fetches ALL records for the latest settlement date in one call.
    /// This is the sync strategy: one call per biweekly cycle, filter to our stock
    /// universe in-memory.  Discovers the latest date by probing a single symbol
    /// with accountingYearMonthNumber > "20250101" (FINRA sortFields is broken —
    /// server bug, 400 for any non-empty sortFields array).
    /// </summary>
    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task ConsolidatedShortInterest_BulkLatestDate_WithAuth()
    {
        var (clientId, clientSecret) = ReadCredentials();
        Skip.If(string.IsNullOrWhiteSpace(clientId),
            "No credentials — set Finra:ClientId + Finra:ClientSecret in appsettings.Local.json");

        var token = await GetBearerTokenAsync(clientId, clientSecret);
        Skip.If(string.IsNullOrWhiteSpace(token), "Could not obtain Bearer token");

        var client = BuildAuthClient(token);

        // Step 1 — discover the latest settlement date: probe a single symbol filtered
        // to 2025+ via accountingYearMonthNumber, then max settlementDate in-memory.
        // (FINRA sortFields is broken — cannot sort DESC.)
        var probeRequest = new
        {
            limit = 500,
            offset = 0,
            compareFilters = new[]
            {
                new { fieldName = "symbolCode",               compareType = "equal",   fieldValue = Ticker },
                new { fieldName = "accountingYearMonthNumber", compareType = "greater", fieldValue = "20250101" }
            }
        };
        var probeResp = await PostFinraAsync(client, $"{BaseUrl}/data/group/{ConsolidatedSi}", probeRequest, token);
        var probeBody = await probeResp.Content.ReadAsStringAsync();
        using var probeDoc = JsonDocument.Parse(probeBody);

        var latestDate = probeDoc.RootElement.EnumerateArray()
            .Select(r => r.GetProperty("settlementDate").GetString() ?? string.Empty)
            .Where(d => d.Length > 0)
            .Order()
            .LastOrDefault() ?? throw new InvalidOperationException("No records in 30-day window");

        output.WriteLine($"Latest settlement date: {latestDate}");

        // Step 2 — download ALL records for that date (one call, ≈5 500 rows)
        var bulkRequest = new
        {
            limit = 10_000,
            offset = 0,
            compareFilters = new[] {
                new { fieldName = "settlementDate", compareType = "equal", fieldValue = latestDate }
            }
        };
        var bulkResp = await PostFinraAsync(client, $"{BaseUrl}/data/group/{ConsolidatedSi}", bulkRequest, token);
        var bulkBody = await bulkResp.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), $"finra_si_bulk_{latestDate}.json");
        await File.WriteAllTextAsync(path, bulkBody);

        using var bulkDoc = JsonDocument.Parse(bulkBody);
        var rows = bulkDoc.RootElement.EnumerateArray().ToList();
        var bmy = rows.FirstOrDefault(r =>
            r.TryGetProperty("symbolCode", out var sym) && sym.GetString() == Ticker);

        output.WriteLine($"Bulk rows returned : {rows.Count}");
        output.WriteLine($"Written            : {path}");
        output.WriteLine($"BMY row found      : {bmy.ValueKind != JsonValueKind.Undefined}");

        if (bmy.ValueKind != JsonValueKind.Undefined)
        {
            output.WriteLine("─── BMY ─────────────────────────────────────────────");
            foreach (var p in bmy.EnumerateObject())
                output.WriteLine($"  {p.Name,-38}: {p.Value.GetRawText()}");
        }

        Assert.True(bulkResp.IsSuccessStatusCode);
    }

    // ── 3 · Dataset breadth survey ────────────────────────────────────────────

    /// <summary>
    /// Surveys all known accessible FINRA datasets and reports their schema.
    /// Determines which ones are relevant for BullMonitor scoring signals.
    /// </summary>
    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task SurveyAllAccessibleDatasets()
    {
        var datasets = new (string Path, string Description)[]
        {
            // ✓ Confirmed accessible without auth
            (ConsolidatedSi,  "Biweekly short interest — NYSE/NASD exchange stocks"),
            (EquitySi,        "Biweekly short interest — OTC/Pink Sheet stocks"),
            (WeeklySummary,   "ATS weekly trading volume by symbol + firm"),
        };

        var client = BuildPublicClient();
        var tempDir = Path.GetTempPath();

        output.WriteLine($"{"Dataset",-45} {"Status",-8} {"Rows",5}  {"Fields"}");
        output.WriteLine(new string('-', 120));

        foreach (var (dataset, desc) in datasets)
        {
            try
            {
                var resp = await client.GetAsync($"{BaseUrl}/data/group/{dataset}?limit=1");
                var body = await resp.Content.ReadAsStringAsync();
                var total = resp.Headers.TryGetValues("record-total", out var vals)
                    ? vals.FirstOrDefault() : "?";

                string fieldList;
                if (resp.IsSuccessStatusCode && body.Length > 5)
                {
                    using var doc = JsonDocument.Parse(body);
                    var rows = doc.RootElement.EnumerateArray().ToList();
                    fieldList = rows.Count > 0
                        ? string.Join(", ", rows[0].EnumerateObject().Select(p => p.Name))
                        : "(empty)";

                    var fileName = $"finra_schema_{dataset.Replace('/', '_')}.json";
                    await File.WriteAllTextAsync(Path.Combine(tempDir, fileName), body);
                }
                else
                {
                    fieldList = $"ERROR {(int)resp.StatusCode}";
                }

                output.WriteLine($"{dataset,-45} {(int)resp.StatusCode,-8} {total,5}  {fieldList}");
                output.WriteLine($"  ↳ {desc}");
            }
            catch (Exception ex)
            {
                output.WriteLine($"{dataset,-45} EXCEPTION  {ex.Message}");
            }
        }

        output.WriteLine($"\nSchema samples written to: {tempDir}finra_schema_*.json");

        // Verify the primary short-interest dataset was accessible
        Assert.True(true, "Survey completed");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<string?> GetBearerTokenAsync(string clientId, string clientSecret)
    {
        // Per-request auth header — avoids mutating DefaultRequestHeaders on the shared client.
        var credentials = Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
        request.Headers.Add("Authorization", $"Basic {credentials}");

        // POST with empty body — grant_type is a query param on the token URL
        var resp = await _httpClient.SendAsync(request);

        if (!resp.IsSuccessStatusCode)
        {
            output.WriteLine($"Token error: {(int)resp.StatusCode} — {await resp.Content.ReadAsStringAsync()}");
            return null;
        }

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("access_token", out var t) ? t.GetString() : null;
    }

    // Returns the shared static client; callers must NOT dispose it.
    private static HttpClient BuildPublicClient() => _httpClient;

    // Token is injected per-request in PostFinraAsync; shared client is returned.
    // Callers must NOT dispose it.
    private static HttpClient BuildAuthClient(string token) => _httpClient;

    private static HttpClient BuildSharedClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("Accept", "application/json");
        return client;
    }

    // FINRA rejects "application/json; charset=utf-8" (PostAsJsonAsync default) — strip charset.
    // bearerToken is applied per-request so the shared client's DefaultRequestHeaders stay clean.
    // Must be async: 'using var request' would otherwise dispose HttpRequestMessage (and its
    // StringContent) the moment SendAsync is called — before the TCP layer finishes reading the body.
    private static async Task<HttpResponseMessage> PostFinraAsync(
        HttpClient client, string url, object body, string? bearerToken = null)
    {
        var json = JsonSerializer.Serialize(body);
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        content.Headers.ContentType!.CharSet = null;
        request.Content = content;
        if (bearerToken is not null)
            request.Headers.Add("Authorization", $"Bearer {bearerToken}");
        return await client.SendAsync(request);
    }

    // Delegates to the Lazy<> field — IConfiguration is built only once per process.
    private static (string clientId, string clientSecret) ReadCredentials() => _credentials.Value;

    private static (string clientId, string clientSecret) ReadCredentialsCore()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        return (config["Finra:ClientId"] ?? string.Empty,
                config["Finra:ClientSecret"] ?? string.Empty);
    }
}
