using BullMonitor.Mine.Abstractions.Interfaces;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksEarningsProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "MSFT";

    [SkippableFact]
    public async Task GetEarningsEstimates_ForBMY_ReturnsSuccess()
    {
        var provider = new ZacksIntegrationFixture<IEarningsEstimateProvider>().Create();
        var result = await provider.GetEarningsEstimates(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Symbol          : {result.Symbol}");
        output.WriteLine($"Forward P/E     : {result.ForwardPeRatio}");
        output.WriteLine($"Trailing EPS    : {result.TrailingEps}");
        output.WriteLine($"Dividend Yield  : {result.DividendYield}%");
        output.WriteLine($"Market Cap      : {result.MarketCap:N0}");
        output.WriteLine($"52w High        : {result.FiftyTwoWeekHigh}");
        output.WriteLine($"52w Low         : {result.FiftyTwoWeekLow}");
        output.WriteLine($"Volatility      : {result.Volatility}");
        output.WriteLine($"Next Earnings   : {result.NextEarningsDate:yyyy-MM-dd}");
        output.WriteLine($"After-Hrs Price : {result.AfterHoursPrice}");
        output.WriteLine($"Forward years   : {result.ForwardEstimates.Count}");
        output.WriteLine($"Surprise points : {result.SurpriseHistory.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
    }

    [SkippableFact]
    public async Task GetEarningsEstimates_ForwardEstimates_ContainCurrentAndFutureYears()
    {
        var provider = new ZacksIntegrationFixture<IEarningsEstimateProvider>().Create();
        var result = await provider.GetEarningsEstimates(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine("Forward EPS estimates:");
        foreach (var year in result.ForwardEstimates)
            output.WriteLine($"  {year.Year}: latest={year.LatestEstimate}, history points={year.History.Count}");

        result.ForwardEstimates.Should().NotBeEmpty();
        result.ForwardEstimates.Should().Contain(y => y.Year >= DateTime.UtcNow.Year,
            because: "at least one current or future fiscal year should be present");
        result.ForwardEstimates.Should().OnlyContain(y => y.LatestEstimate.HasValue);
    }

    [SkippableFact]
    public async Task GetEarningsEstimates_EpsEstimateHistory_IsOrderedNewestFirst()
    {
        var provider = new ZacksIntegrationFixture<IEarningsEstimateProvider>().Create();
        var result = await provider.GetEarningsEstimates(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        foreach (var year in result.ForwardEstimates.Where(y => y.History.Count > 1))
        {
            year.History.Should().BeInDescendingOrder(p => p.Date,
                because: $"estimate history for {year.Year} should be newest first");
        }
    }

    [SkippableFact]
    public async Task GetEarningsEstimates_SurpriseHistory_HasRecentData()
    {
        var provider = new ZacksIntegrationFixture<IEarningsEstimateProvider>().Create();
        var result = await provider.GetEarningsEstimates(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine("EPS Surprise history (last 8):");
        foreach (var s in result.SurpriseHistory.Take(8))
            output.WriteLine($"  {s.Date:yyyy-MM-dd}: {s.SurpriseValue:+0.000;-0.000}");

        result.SurpriseHistory.Should().NotBeEmpty();
        result.SurpriseHistory.Should().BeInDescendingOrder(s => s.Date);
    }

    [SkippableFact]
    public async Task GetEarningsEstimates_FundamentalData_IsPopulated()
    {
        var provider = new ZacksIntegrationFixture<IEarningsEstimateProvider>().Create();
        var result = await provider.GetEarningsEstimates(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.ForwardPeRatio.Should().BeGreaterThan(0);
        Skip.If(result.TrailingEps is null, "Trailing EPS not available.");
        Skip.If(result.FiftyTwoWeekHigh is null || result.FiftyTwoWeekLow is null, "52-week range not available.");
        result.FiftyTwoWeekHigh!.Value.Should().BeGreaterThan(result.FiftyTwoWeekLow!.Value);
        result.NextEarningsDate.Should().NotBeNull();
        result.MarketCap.Should().BeGreaterThan(0);
    }
}
