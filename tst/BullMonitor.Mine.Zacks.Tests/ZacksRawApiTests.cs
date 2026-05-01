using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests;

public sealed class ZacksRawApiTests(ITestOutputHelper output)
{
    private const string Ticker = "BMY";

    private static readonly int[] EpsYears = [2023, 2024, 2025, 2026, 2027];
    private static string TimePeriod => string.Join(",", EpsYears);

    // ── Known working endpoints ───────────────────────────────────────────────

    private static string ChartDataUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=price_and_eps_estimates_consensus" +
        $"&addl_settings=time_period={TimePeriod}";

    private static string QuoteFeedUrl =>
        $"https://quote-feed.zacks.com/index.php?t={Ticker}";

    // ── Candidate: VGM Style Scores ───────────────────────────────────────────
    private static string TickerInfoUrl =>
        $"https://www.zacks.com/data_handler/ticker_info?t={Ticker}";

    private static string StyleScoreHandlerUrl =>
        $"https://www.zacks.com/data_handler/style_scores?t={Ticker}";

    private static string StyleScoreChartUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=style_scores";

    // ── Candidate: Sales / Revenue consensus by year ──────────────────────────
    private static string SalesEstimatesUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=sales_estimates_consensus&addl_settings=time_period={TimePeriod}";

    private static string SalesEstimatesV2Url =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=price_and_sales_estimates_consensus&addl_settings=time_period={TimePeriod}";

    // ── Candidate: Estimate revision counts ───────────────────────────────────
    private static string EstimateRevisionsUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=estimate_revisions&addl_settings=time_period={TimePeriod}";

    private static string EstimateRevisionsChartUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=estimate_revisions_chart";

    private static string EstimateRevisionsTrendUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=estimate_revision_trend&addl_settings=time_period={TimePeriod}";

    // ── Candidate: Broker / analyst recommendation consensus ──────────────────
    private static string BrokerRecommendationUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=broker_recommendation";

    private static string BrokerRecUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=broker_rec";

    private static string BrokerRecChartUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=broker_rec_chart";

    // ── Candidate: Analyst price target consensus ─────────────────────────────
    private static string PriceTargetsUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=price_targets";

    private static string PriceTargetConsensusUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=price_target_consensus";

    // ── Candidate: EPS actuals series ─────────────────────────────────────────
    private static string EpsActualsUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=earnings_per_share";

    private static string EpsActualsV2Url =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}" +
        $"&wrapper=eps_actuals&addl_settings=time_period={TimePeriod}";

    // ── Candidate: Earnings ESP ───────────────────────────────────────────────
    private static string EarningsEspUrl =>
        $"https://www.zacks.com/data_handler/charts/?ticker={Ticker}&wrapper=earnings_esp";

    private static string EarningsEspHandlerUrl =>
        $"https://www.zacks.com/data_handler/earnings_esp_handler.php?ticker={Ticker}";

    // ── Candidate: Detailed quote feed ────────────────────────────────────────
    private static string QuoteFeedDetailedUrl =>
        $"https://quote-feed.zacks.com/index.php?t={Ticker}&type=detailed";

    // ── Existing tests ────────────────────────────────────────────────────────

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

    // ── Discovery tests ───────────────────────────────────────────────────────

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_TickerInfo_Html()
        => await ProbeAndSave(TickerInfoUrl, "https://www.zacks.com/", "zacks_ticker_info.txt");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_StyleScores_Handler()
        => await ProbeAndSave(StyleScoreHandlerUrl, "https://www.zacks.com/", "zacks_style_scores_handler.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_StyleScores_Chart()
        => await ProbeAndSave(StyleScoreChartUrl, "https://www.zacks.com/", "zacks_style_scores_chart.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_SalesEstimates_V1()
        => await ProbeAndSave(SalesEstimatesUrl, "https://www.zacks.com/", "zacks_sales_estimates_v1.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_SalesEstimates_V2_PriceAndSales()
        => await ProbeAndSave(SalesEstimatesV2Url, "https://www.zacks.com/", "zacks_sales_estimates_v2.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EstimateRevisions_V1()
        => await ProbeAndSave(EstimateRevisionsUrl, "https://www.zacks.com/", "zacks_estimate_revisions_v1.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EstimateRevisions_Chart()
        => await ProbeAndSave(EstimateRevisionsChartUrl, "https://www.zacks.com/", "zacks_estimate_revisions_chart.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EstimateRevisions_Trend()
        => await ProbeAndSave(EstimateRevisionsTrendUrl, "https://www.zacks.com/", "zacks_estimate_revisions_trend.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_BrokerRecommendation_V1()
        => await ProbeAndSave(BrokerRecommendationUrl, "https://www.zacks.com/", "zacks_broker_rec_v1.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_BrokerRec_V2()
        => await ProbeAndSave(BrokerRecUrl, "https://www.zacks.com/", "zacks_broker_rec_v2.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_BrokerRec_Chart()
        => await ProbeAndSave(BrokerRecChartUrl, "https://www.zacks.com/", "zacks_broker_rec_chart.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_PriceTargets_V1()
        => await ProbeAndSave(PriceTargetsUrl, "https://www.zacks.com/", "zacks_price_targets_v1.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_PriceTargets_Consensus()
        => await ProbeAndSave(PriceTargetConsensusUrl, "https://www.zacks.com/", "zacks_price_target_consensus.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EpsActuals_V1()
        => await ProbeAndSave(EpsActualsUrl, "https://www.zacks.com/", "zacks_eps_actuals_v1.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EpsActuals_V2()
        => await ProbeAndSave(EpsActualsV2Url, "https://www.zacks.com/", "zacks_eps_actuals_v2.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EarningsEsp_Chart()
        => await ProbeAndSave(EarningsEspUrl, "https://www.zacks.com/", "zacks_earnings_esp_chart.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_EarningsEsp_Handler()
        => await ProbeAndSave(EarningsEspHandlerUrl, "https://www.zacks.com/", "zacks_earnings_esp_handler.json");

    [Fact] [Trait("Category", "Diagnostic")]
    public async Task Probe_QuoteFeed_Detailed()
        => await ProbeAndSave(QuoteFeedDetailedUrl, "https://quote-feed.zacks.com/", "zacks_quote_feed_detailed.json");

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task ProbeAndSave(string url, string referer, string filename)
    {
        using var client = BuildClient(referer);
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), filename);
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"URL         : {url}");
        output.WriteLine($"Status      : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Content-Type: {response.Content.Headers.ContentType}");
        output.WriteLine($"Length      : {body.Length} chars");
        output.WriteLine($"Written     : {path}");
        output.WriteLine($"Preview     : {(body.Length > 800 ? body[..800] : body)}");

        // Intentionally a warning rather than a failure — 401/403 tells us the endpoint
        // exists but needs auth; 404 tells us the wrapper name is wrong.
        if (!response.IsSuccessStatusCode)
            output.WriteLine($"⚠ Non-2xx — endpoint may require login or wrapper name is incorrect.");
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

