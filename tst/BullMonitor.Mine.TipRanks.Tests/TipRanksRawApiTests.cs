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
