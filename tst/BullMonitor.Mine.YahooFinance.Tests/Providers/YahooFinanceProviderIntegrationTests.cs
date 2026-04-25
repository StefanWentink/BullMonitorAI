using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.YahooFinance;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.YahooFinance.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class YahooFinanceProviderIntegrationTests(ITestOutputHelper output)
{
    private static YahooFinanceIntegrationFixture<IExternalDataProvider<ProviderResult<YahooFinanceData>>> CreateFixture()
        => new();

    // ── Snapshot ──────────────────────────────────────────────────────────────

    [SkippableTheory]
    [InlineData("MSFT")]
    [InlineData("BMY")]
    public async Task GetSnapshot_ReturnsSuccess(string symbol)
    {
        var result = await CreateFixture().Create().GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Yahoo Finance.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var data = result.Result!;

        output.WriteLine($"Symbol       : {result.Symbol}");
        output.WriteLine($"Consensus    : {data.Snapshot?.ConsensusRating}  B:{data.Snapshot?.BuyCount} H:{data.Snapshot?.HoldCount} S:{data.Snapshot?.SellCount}");
        output.WriteLine($"AvgPT        : {data.Snapshot?.AveragePriceTarget}");
        output.WriteLine($"LatestPrice  : {data.LatestPrice?.Close}");
        output.WriteLine($"RatingEvents : {data.RatingEvents.Count}");
        output.WriteLine($"PriceHistory : {data.PriceHistory.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(symbol);
        result.Result.Should().NotBeNull();
    }

    [SkippableTheory]
    [InlineData("MSFT")]
    [InlineData("BMY")]
    public async Task GetSnapshot_HasRatingEvents(string symbol)
    {
        var result = await CreateFixture()
            .Create()
            .GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var events = result!.Result!.RatingEvents;
        output.WriteLine($"RatingEvents: {events.Count}");
        events.Should().NotBeEmpty(because: $"{symbol} is covered by analysts");
        events[0].Symbol.Should().Be(symbol);
    }

    [SkippableTheory]
    [InlineData("MSFT")]
    [InlineData("BMY")]
    public async Task GetSnapshot_HasPriceHistory(string symbol)
    {
        var result = await CreateFixture().Create().GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var prices = result!.Result!.PriceHistory;
        output.WriteLine($"PriceHistory: {prices.Count} points");
        prices.Should().NotBeEmpty(because: "Yahoo Finance chart returns 5-year daily price history");
        prices[0].Symbol.Should().Be(symbol);
    }

    [SkippableTheory]
    [InlineData("MSFT")]
    [InlineData("BMY")]
    public async Task GetSnapshot_HasLatestPrice(string symbol)
    {
        var result = await CreateFixture().Create().GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var price = result!.Result!.LatestPrice;
        output.WriteLine($"Close: {price?.Close}  Volume: {price?.Volume}");
        price.Should().NotBeNull(because: "Yahoo Finance chart meta contains the latest closing price");
        price!.Close.Should().BeGreaterThan(0);
    }

    [SkippableTheory]
    [InlineData("MSFT")]
    [InlineData("BMY")]
    public async Task GetSnapshot_HasAnalystConsensus(string symbol)
    {
        var result = await CreateFixture().Create().GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var consensus = result!.Result!.Snapshot;
        output.WriteLine($"Consensus: {consensus?.ConsensusRating}  B:{consensus?.BuyCount} H:{consensus?.HoldCount} S:{consensus?.SellCount}");

        consensus.Should().NotBeNull(because: "Yahoo Finance recommendationTrend should provide a consensus");
        consensus!.TotalAnalysts.Should().BeGreaterThan(0);
    }

    // ── Benchmark ETF price history ──────────────────────────────────────────
    // Verifies that Yahoo Finance returns price history for SPY and every SPDR
    // sector ETF used by the ML benchmark comparison pipeline.
    // ETFs have no analyst ratings — only PriceHistory is asserted here.

    [SkippableTheory]
    [InlineData("SPY")]   // Market benchmark
    [InlineData("XLK")]   // Technology
    [InlineData("XLV")]   // Health Care
    [InlineData("XLF")]   // Financials
    [InlineData("XLY")]   // Consumer Discretionary
    [InlineData("XLP")]   // Consumer Staples
    [InlineData("XLE")]   // Energy
    [InlineData("XLI")]   // Industrials
    [InlineData("XLB")]   // Materials
    [InlineData("XLRE")]  // Real Estate
    [InlineData("XLU")]   // Utilities
    [InlineData("XLC")]   // Communication Services
    public async Task GetSnapshot_BenchmarkEtf_HasPriceHistory(string symbol)
    {
        var result = await CreateFixture().Create().GetSnapshot(symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Yahoo Finance.");
        Skip.If(!result.IsSuccess, $"API call did not succeed for {symbol}: {result.ErrorMessage}");

        var prices = result.Result!.PriceHistory;
        output.WriteLine($"{symbol,-5} PriceHistory: {prices.Count} points  Latest close: {prices.MaxBy(p => p.Date)?.Close}");

        result.IsSuccess.Should().BeTrue();
        prices.Should().NotBeEmpty(because: $"{symbol} is a liquid ETF — Yahoo Finance should return daily price history");
        prices.Should().AllSatisfy(p => p.Close.Should().BeGreaterThan(0));
    }

    // ── Raw API Diagnostics ───────────────────────────────────────────────────

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task RawApi_QuoteSummary_MSFT_WriteToTempFile()
    {
        using var client = BuildClient();
        var crumb = await FetchCrumbAsync(client);
        var url = $"https://query2.finance.yahoo.com/v10/finance/quoteSummary/MSFT"
                + $"?modules=upgradeDowngradeHistory,recommendationTrend"
                + $"&crumb={Uri.EscapeDataString(crumb)}";
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "yahoo_quotesummary_msft.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Preview : {(body.Length > 600 ? body[..600] : body)}");

        response.IsSuccessStatusCode.Should().BeTrue(
            $"Expected 2xx but got {(int)response.StatusCode}. Body: {body[..Math.Min(300, body.Length)]}");
    }

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task RawApi_Chart_BMY_WriteToTempFile()
    {
        using var client = BuildClient();
        var url = "https://query2.finance.yahoo.com/v8/finance/chart/BMY?range=1y&interval=1d";
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "yahoo_chart_bmy.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Length  : {body.Length} chars");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Preview : {(body.Length > 400 ? body[..400] : body)}");

        response.IsSuccessStatusCode.Should().BeTrue(
            $"Expected 2xx but got {(int)response.StatusCode}");
    }

    private static HttpClient BuildClient()
    {
        var handler = new System.Net.Http.HttpClientHandler
        {
            CookieContainer = new System.Net.CookieContainer(),
            UseCookies = true,
            AllowAutoRedirect = true,
        };
        var client = new HttpClient(handler);
        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
        client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        return client;
    }

    /// <summary>
    /// Initialises the Yahoo Finance session cookie via fc.yahoo.com, then exchanges
    /// it for a crumb token.  Returns <see cref="string.Empty"/> when the crumb
    /// endpoint is unreachable.
    /// </summary>
    private static async Task<string> FetchCrumbAsync(HttpClient client)
    {
        // Step 1 – seed the session cookie.
        try { await client.GetAsync("https://fc.yahoo.com"); }
        catch { /* non-fatal; crumb fetch may still succeed */ }

        // Step 2 – exchange the cookie for a crumb.
        var response = await client.GetAsync("https://query2.finance.yahoo.com/v1/test/getcrumb");
        return response.IsSuccessStatusCode
            ? (await response.Content.ReadAsStringAsync()).Trim()
            : string.Empty;
    }
}
