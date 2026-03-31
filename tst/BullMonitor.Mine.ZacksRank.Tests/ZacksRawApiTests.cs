using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.ZacksRank.Tests;

public sealed class ZacksRawApiTests(ITestOutputHelper output)
{
    private const string Ticker = "BMY";

    // data_handler/charts — EPS estimates + price target consensus by year
    private static string ChartDataUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=price_and_eps_estimates_consensus" +
        $"&addl_settings=time_period=2023,2024,2025,2026,2027";

    // quote-feed — real-time/delayed quote data
    private static string QuoteFeedUrl =>
        $"https://quote-feed.zacks.com/index.php?t={Ticker}";

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetChartData_WriteFullBodyToTempFile()
    {
        using var client = BuildClient("https://www.zacks.com/");

        var response = await client.GetAsync(ChartDataUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "zacks_chart_data.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"URL         : {ChartDataUrl}");
        output.WriteLine($"Status      : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Content-Type: {response.Content.Headers.ContentType}");
        output.WriteLine($"Length      : {body.Length} chars");
        output.WriteLine($"Written     : {path}");
        output.WriteLine($"Preview     : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}: {body[..Math.Min(200, body.Length)]}");
    }

    [Fact]
    [Trait("Category", "Diagnostic")]
    public async Task GetQuoteFeed_WriteFullBodyToTempFile()
    {
        using var client = BuildClient("https://quote-feed.zacks.com/");

        var response = await client.GetAsync(QuoteFeedUrl);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "zacks_quote_feed.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"URL         : {QuoteFeedUrl}");
        output.WriteLine($"Status      : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Content-Type: {response.Content.Headers.ContentType}");
        output.WriteLine($"Length      : {body.Length} chars");
        output.WriteLine($"Written     : {path}");
        output.WriteLine($"Preview     : {(body.Length > 600 ? body[..600] : body)}");

        Assert.True(response.IsSuccessStatusCode,
            $"Expected 2xx but got {(int)response.StatusCode}: {body[..Math.Min(200, body.Length)]}");
    }

    private static HttpClient BuildClient(string referer)
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
            "AppleWebKit/537.36 (KHTML, like Gecko) " +
            "Chrome/136.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("Accept",
            "application/json, text/javascript, */*; q=0.01");
        client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        client.DefaultRequestHeaders.Add("Referer", referer);
        client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
        return client;
    }
}
