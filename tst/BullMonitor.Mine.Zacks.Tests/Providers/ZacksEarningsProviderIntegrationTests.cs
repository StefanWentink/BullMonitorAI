using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Zacks;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksEarningsProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "MSFT";

    private static ZacksIntegrationFixture<IExternalDataProvider<ProviderResult<ZacksData>>> CreateFixture()
        => new();

    [SkippableFact]
    public async Task GetSnapshot_EarningsEstimate_ReturnsSuccess()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var earnings = result.Result!.EarningsEstimate!;

        output.WriteLine($"Symbol          : {result.Symbol}");
        output.WriteLine($"Forward P/E     : {earnings.ForwardPeRatio}");
        output.WriteLine($"Trailing EPS    : {earnings.TrailingEps}");
        output.WriteLine($"Dividend Yield  : {earnings.DividendYield}%");
        output.WriteLine($"Market Cap      : {earnings.MarketCap:N0}");
        output.WriteLine($"52w High        : {earnings.FiftyTwoWeekHigh}");
        output.WriteLine($"52w Low         : {earnings.FiftyTwoWeekLow}");
        output.WriteLine($"Volatility      : {earnings.Volatility}");
        output.WriteLine($"Next Earnings   : {earnings.NextEarningsDate:yyyy-MM-dd}");
        output.WriteLine($"After-Hrs Price : {earnings.AfterHoursPrice}");
        output.WriteLine($"Forward years   : {earnings.ForwardEstimates.Count}");
        output.WriteLine($"Surprise points : {earnings.SurpriseHistory.Count}");

        result.Symbol.Should().Be(Symbol);
    }

    [SkippableFact]
    public async Task GetSnapshot_ForwardEstimates_ContainCurrentAndFutureYears()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var estimates = result.Result!.EarningsEstimate!.ForwardEstimates;

        output.WriteLine("Forward EPS estimates:");
        foreach (var year in estimates)
            output.WriteLine($"  {year.Year}: latest={year.LatestEstimate}, history points={year.History.Count}");

        estimates.Should().NotBeEmpty();
        estimates.Should().Contain(y => y.Year >= DateTime.UtcNow.Year,
            because: "at least one current or future fiscal year should be present");
        estimates.Should().OnlyContain(y => y.LatestEstimate.HasValue);
    }

    [SkippableFact]
    public async Task GetSnapshot_EpsEstimateHistory_IsOrderedNewestFirst()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var estimates = result.Result!.EarningsEstimate!.ForwardEstimates;

        foreach (var year in estimates.Where(y => y.History.Count > 1))
        {
            year.History.Should().BeInDescendingOrder(p => p.Date,
                because: $"estimate history for {year.Year} should be newest first");
        }
    }

    [SkippableFact]
    public async Task GetSnapshot_SurpriseHistory_HasRecentData()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var surprises = result.Result!.EarningsEstimate!.SurpriseHistory;

        output.WriteLine("EPS Surprise history (last 8):");
        foreach (var s in surprises.Take(8))
            output.WriteLine($"  {s.Date:yyyy-MM-dd}: {s.SurpriseValue:+0.000;-0.000}");

        surprises.Should().NotBeEmpty();
        surprises.Should().BeInDescendingOrder(s => s.Date);
    }

    [SkippableFact]
    public async Task GetSnapshot_FundamentalData_IsPopulated()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var earnings = result.Result!.EarningsEstimate!;

        earnings.ForwardPeRatio.Should().BeGreaterThan(0);
        // TrailingEps and MarketCap may be absent for some tickers (Zacks returns "N/A") — assert only when present
        if (earnings.TrailingEps.HasValue)
            earnings.TrailingEps.Value.Should().NotBe(0);
        if (earnings.MarketCap.HasValue)
            earnings.MarketCap.Value.Should().BeGreaterThan(0);
        Skip.If(earnings.FiftyTwoWeekHigh is null || earnings.FiftyTwoWeekLow is null, "52-week range not available.");
        earnings.FiftyTwoWeekHigh!.Value.Should().BeGreaterThan(earnings.FiftyTwoWeekLow!.Value);
        earnings.NextEarningsDate.Should().NotBeNull();
    }
}
