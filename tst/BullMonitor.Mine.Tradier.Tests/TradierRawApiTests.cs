using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Tradier.Tests;

/// <summary>
/// Raw HTTP probe tests for the Tradier market-data API.
///
/// Goal: confirm whether <c>/v1/markets/quotes</c> carries <c>short_interest</c> (shares short)
/// and whether a float field is available to compute <c>ShortInterestPercent</c>.
///
/// Authentication: Bearer access token from a Tradier developer or brokerage account.
/// Set <c>Tradier:AccessToken</c> in <c>appsettings.Local.json</c> to run.
/// Free sandbox token: https://developer.tradier.com  (register → Dashboard → API Access)
///
/// Sandbox base URL  : https://sandbox.tradier.com
/// Production base URL: https://api.tradier.com
/// </summary>
public sealed class TradierRawApiTests(ITestOutputHelper output)
{
    private const string Ticker = "BMY";

    // Sandbox and production base URLs — swap as needed
    private const string BaseUrl = "https://sandbox.tradier.com";

    // GET /v1/markets/quotes — real-time or delayed quote; includes short_interest on equity types
    private static string QuotesUrl =>
        $"{BaseUrl}/v1/markets/quotes?symbols={Ticker}&greeks=false";

    // GET /v1/markets/fundamentals/company — company profile with shares-outstanding / float
    private static string FundamentalsCompanyUrl =>
        $"{BaseUrl}/v1/markets/fundamentals/company?symbols={Ticker}";

    // GET /v1/markets/fundamentals/statistics — key stats including short percent of float
    private static string FundamentalsStatisticsUrl =>
        $"{BaseUrl}/v1/markets/fundamentals/statistics?symbols={Ticker}";

    // ── Quote endpoint ────────────────────────────────────────────────────────

    /// <summary>
    /// Probes /v1/markets/quotes and reports every field on the quote object.
    /// Key fields to look for: <c>short_interest</c>, <c>average_volume</c>.
    /// ShortInterestPercent = short_interest / shares_outstanding (need a second source for shares).
    /// </summary>
    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetQuotes_WriteFullBodyAndReportShortInterest()
    {
        var token = ReadToken();
        Skip.If(string.IsNullOrWhiteSpace(token),
            "No token configured — set Tradier:AccessToken in appsettings.Local.json");

        using var client = BuildClient(token);
        var response = await client.GetAsync(QuotesUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tradier_quotes.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"URL     : {QuotesUrl}");
        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");

        if (response.IsSuccessStatusCode && body.Length > 2)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var quote = doc.RootElement
                    .GetProperty("quotes")
                    .GetProperty("quote");

                output.WriteLine("─── All quote fields ─────────────────────────────────────");
                foreach (var prop in quote.EnumerateObject())
                    output.WriteLine($"  \"{prop.Name}\": {prop.Value.GetRawText()}");

                // Short-interest candidates
                var shortInterest = TryGetDouble(quote, "short_interest");
                var avgVolume     = TryGetDouble(quote, "average_volume");
                var sharesOut     = TryGetDouble(quote, "shares_outstanding");

                output.WriteLine("─── Short-interest analysis ──────────────────────────────");
                output.WriteLine($"  short_interest      : {shortInterest?.ToString() ?? "NOT PRESENT"}");
                output.WriteLine($"  average_volume      : {avgVolume?.ToString() ?? "NOT PRESENT"}");
                output.WriteLine($"  shares_outstanding  : {sharesOut?.ToString() ?? "NOT PRESENT"}");

                if (shortInterest is not null && sharesOut is not null && sharesOut > 0)
                    output.WriteLine($"  → ShortInterestPercent (si/so): {shortInterest / sharesOut:P2}");

                if (shortInterest is not null && avgVolume is not null && avgVolume > 0)
                    output.WriteLine($"  → ShortRatioDays (si/vol):      {shortInterest / avgVolume:F2}");
            }
            catch (Exception ex) { output.WriteLine($"Parse error: {ex.Message}"); }
        }

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    // ── Fundamentals: statistics ──────────────────────────────────────────────

    /// <summary>
    /// Probes /v1/markets/fundamentals/statistics — SharesStats block expected to contain:
    ///   sharesshort, shortpercent_of_float, shortratio, sharesfloat, sharesoutstanding.
    /// This is the most direct source for <c>ShortInterestPercent</c> and <c>ShortRatioDays</c>.
    /// Note: fundamentals endpoints may require a higher Tradier plan tier.
    /// </summary>
    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetFundamentalsStatistics_WriteFullBodyAndReportSharesStats()
    {
        var token = ReadToken();
        Skip.If(string.IsNullOrWhiteSpace(token),
            "No token configured — set Tradier:AccessToken in appsettings.Local.json");

        using var client = BuildClient(token);
        var response = await client.GetAsync(FundamentalsStatisticsUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tradier_fundamentals_statistics.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"URL     : {FundamentalsStatisticsUrl}");
        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");

        // Field presence scan
        foreach (var key in new[] {
            "sharesshort", "shortpercent_of_float", "shortratio",
            "sharesfloat", "sharesoutstanding", "SharesStats" })
        {
            output.WriteLine($"  {key,-30}: {body.Contains(key, StringComparison.OrdinalIgnoreCase)}");
        }

        if (response.IsSuccessStatusCode && body.Length > 2)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                PrintSharesStats(doc.RootElement);
            }
            catch (Exception ex) { output.WriteLine($"Parse error: {ex.Message}"); }
        }

        // 404 / 403 is expected if the plan doesn't include fundamentals — not a hard failure.
        output.WriteLine(response.IsSuccessStatusCode
            ? "✓ Fundamentals endpoint accessible"
            : $"✗ {(int)response.StatusCode} — plan may not include fundamentals");

        Assert.True(response.IsSuccessStatusCode || response.StatusCode is
            System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden,
            $"Unexpected status {(int)response.StatusCode}");
    }

    // ── Fundamentals: company ─────────────────────────────────────────────────

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task GetFundamentalsCompany_WriteFullBodyToTempFile()
    {
        var token = ReadToken();
        Skip.If(string.IsNullOrWhiteSpace(token),
            "No token configured — set Tradier:AccessToken in appsettings.Local.json");

        using var client = BuildClient(token);
        var response = await client.GetAsync(FundamentalsCompanyUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "tradier_fundamentals_company.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Preview : {(body.Length > 500 ? body[..500] : body)}");

        Assert.True(response.IsSuccessStatusCode || response.StatusCode is
            System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden,
            $"Unexpected status {(int)response.StatusCode}");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void PrintSharesStats(JsonElement root)
    {
        // fundamentals/statistics wraps results in an array: results[n].attributes.*
        // Walk the tree to find any element containing "SharesStats"
        static JsonElement? FindSharesStats(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.Object)
            {
                if (el.TryGetProperty("type", out var t) && t.GetString() == "SharesStats")
                    return el.TryGetProperty("attributes", out var a) ? a : el;
                foreach (var p in el.EnumerateObject())
                { var r = FindSharesStats(p.Value); if (r.HasValue) return r; }
            }
            if (el.ValueKind == JsonValueKind.Array)
                foreach (var item in el.EnumerateArray())
                { var r = FindSharesStats(item); if (r.HasValue) return r; }
            return null;
        }

        var stats = FindSharesStats(root);
        if (stats is null)
        {
            output.WriteLine("  ✗ SharesStats block not found — inspect written file.");
            return;
        }

        output.WriteLine("─── SharesStats attributes ───────────────────────────────");
        foreach (var p in stats.Value.EnumerateObject())
            output.WriteLine($"  \"{p.Name}\": {p.Value.GetRawText()}");
    }

    private static double? TryGetDouble(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop)) return null;
        return prop.ValueKind switch
        {
            JsonValueKind.Number => prop.GetDouble(),
            JsonValueKind.String when double.TryParse(prop.GetString(), out var d) => d,
            _ => null
        };
    }

    private static HttpClient BuildClient(string token)
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        client.DefaultRequestHeaders.Add("Accept", "application/json");
        return client;
    }

    private static string ReadToken()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        return config["Tradier:AccessToken"] ?? string.Empty;
    }
}
