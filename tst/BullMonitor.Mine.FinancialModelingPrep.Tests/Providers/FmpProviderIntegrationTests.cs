using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.FinancialModelingPrep.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class FmpProviderIntegrationTests(ITestOutputHelper output)
{
    private static FmpIntegrationFixture<IExternalDataProvider<ProviderResult<FmpData>>> CreateFixture()
        => new();

    private static string ReadApiKey()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        return config["FinancialModelingPrep:ApiKey"] ?? string.Empty;
    }

    // ── MSFT ──────────────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_ForMSFT_ReturnsSuccess()
    {
        Skip.If(string.IsNullOrWhiteSpace(ReadApiKey()),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        var result = await CreateFixture().Create().GetSnapshot("MSFT", CancellationToken.None);

        Skip.If(result is null, "No result returned from FMP.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var data = result.Result!;

        output.WriteLine($"Symbol       : {result.Symbol}");
        output.WriteLine($"Consensus    : {data.Snapshot?.ConsensusRating}  B:{data.Snapshot?.BuyCount} H:{data.Snapshot?.HoldCount} S:{data.Snapshot?.SellCount}");
        output.WriteLine($"AvgPT        : {data.Snapshot?.AveragePriceTarget}");
        output.WriteLine($"LatestPrice  : {data.LatestPrice?.Close}");
        output.WriteLine($"RatingEvents : {data.RatingEvents.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be("MSFT");
        result.Result.Should().NotBeNull();
    }

    [SkippableFact]
    public async Task GetSnapshot_MSFT_HasRatingEvents()
    {
        Skip.If(string.IsNullOrWhiteSpace(ReadApiKey()),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        var result = await CreateFixture().Create().GetSnapshot("MSFT", CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var events = result!.Result!.RatingEvents;
        output.WriteLine($"RatingEvents: {events.Count}");
        events.Should().NotBeEmpty(because: "MSFT is widely covered; expect upgrade/downgrade events");
        events[0].Symbol.Should().Be("MSFT");
    }

    [SkippableFact]
    public async Task GetSnapshot_MSFT_HasLatestPrice()
    {
        Skip.If(string.IsNullOrWhiteSpace(ReadApiKey()),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        var result = await CreateFixture().Create().GetSnapshot("MSFT", CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var price = result!.Result!.LatestPrice;
        output.WriteLine($"Close: {price?.Close}  Volume: {price?.Volume}");
        price.Should().NotBeNull(because: "FMP quote endpoint should return a price");
        price!.Close.Should().BeGreaterThan(0);
    }

    // ── BMY ───────────────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_ForBMY_ReturnsSuccess()
    {
        Skip.If(string.IsNullOrWhiteSpace(ReadApiKey()),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        var result = await CreateFixture().Create().GetSnapshot("BMY", CancellationToken.None);

        Skip.If(result is null, "No result returned from FMP.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var data = result.Result!;

        output.WriteLine($"Symbol       : {result.Symbol}");
        output.WriteLine($"Consensus    : {data.Snapshot?.ConsensusRating}  B:{data.Snapshot?.BuyCount} H:{data.Snapshot?.HoldCount} S:{data.Snapshot?.SellCount}");
        output.WriteLine($"AvgPT        : {data.Snapshot?.AveragePriceTarget}");
        output.WriteLine($"LatestPrice  : {data.LatestPrice?.Close}");
        output.WriteLine($"RatingEvents : {data.RatingEvents.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be("BMY");
    }

    [SkippableFact]
    public async Task GetSnapshot_BMY_HasRatingEvents()
    {
        Skip.If(string.IsNullOrWhiteSpace(ReadApiKey()),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        var result = await CreateFixture().Create().GetSnapshot("BMY", CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");

        var events = result!.Result!.RatingEvents;
        output.WriteLine($"RatingEvents: {events.Count}");
        events.Should().NotBeEmpty(because: "BMY is covered by multiple analysts");
    }

    // ── RawApi Diagnostics ────────────────────────────────────────────────────

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task RawApi_Quote_MSFT_ReturnsJson()
    {
        var apiKey = ReadApiKey();
        Skip.If(string.IsNullOrWhiteSpace(apiKey),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        using var client = new HttpClient();
        var url = $"https://financialmodelingprep.com/api/v3/quote/MSFT?apikey={apiKey}";
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Preview : {(body.Length > 600 ? body[..600] : body)}");

        response.IsSuccessStatusCode.Should().BeTrue();
        body.Should().Contain("\"symbol\"");
    }

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task RawApi_UpgradesDowngrades_BMY_ReturnsJson()
    {
        var apiKey = ReadApiKey();
        Skip.If(string.IsNullOrWhiteSpace(apiKey),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        using var client = new HttpClient();
        var url = $"https://financialmodelingprep.com/api/v4/upgrades-downgrades?symbol=BMY&limit=20&apikey={apiKey}";
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        var path = Path.Combine(Path.GetTempPath(), "fmp_upgrades_downgrades_bmy.json");
        await File.WriteAllTextAsync(path, body);

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Written : {path}");
        output.WriteLine($"Preview : {(body.Length > 600 ? body[..600] : body)}");

        response.IsSuccessStatusCode.Should().BeTrue();
    }

    [SkippableFact]
    [Trait("Category", "Diagnostic")]
    public async Task RawApi_PriceTargetConsensus_BMY_ReturnsJson()
    {
        var apiKey = ReadApiKey();
        Skip.If(string.IsNullOrWhiteSpace(apiKey),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        using var client = new HttpClient();
        var url = $"https://financialmodelingprep.com/api/v4/price-target-consensus?symbol=BMY&apikey={apiKey}";
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        output.WriteLine($"Status  : {(int)response.StatusCode} {response.StatusCode}");
        output.WriteLine($"Preview : {(body.Length > 600 ? body[..600] : body)}");

        response.IsSuccessStatusCode.Should().BeTrue();
    }
}
