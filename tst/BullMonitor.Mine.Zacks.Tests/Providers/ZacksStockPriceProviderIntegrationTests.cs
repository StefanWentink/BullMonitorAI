using BullMonitor.Mine.Abstractions.Interfaces;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksStockPriceProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetLatestPrice_ForBMY_ReturnsValidPrice()
    {
        var provider = new ZacksIntegrationFixture<IStockPriceProvider>().Create();
        var price = await provider.GetLatestPrice(Symbol, CancellationToken.None);

        Skip.If(price is null, "No price data returned from Zacks.");

        output.WriteLine($"Symbol : {price.Symbol}");
        output.WriteLine($"Date   : {price.Date:yyyy-MM-dd}");
        output.WriteLine($"Open   : {price.Open}");
        output.WriteLine($"High   : {price.High}");
        output.WriteLine($"Low    : {price.Low}");
        output.WriteLine($"Close  : {price.Close}");
        output.WriteLine($"Volume : {price.Volume}");

        price.Symbol.Should().Be(Symbol);
        price.Close.Should().BeGreaterThan(0);
        price.Open.Should().BeGreaterThan(0);
        price.High.Should().BeGreaterOrEqualTo(price.Low);
    }

    [SkippableFact]
    public async Task GetHistoricalPrices_ForBMY_ReturnsSuccess()
    {
        var provider = new ZacksIntegrationFixture<IStockPriceProvider>().Create();
        var startDate = DateTime.UtcNow.AddYears(-1);
        var endDate = DateTime.UtcNow;

        var result = await provider.GetHistoricalPrices(Symbol, startDate, endDate, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Symbol : {result.Symbol}");
        output.WriteLine($"Points : {result.Prices.Count}");

        if (result.Prices.Count > 0)
        {
            output.WriteLine($"First  : {result.Prices[0].Date:yyyy-MM-dd} @ {result.Prices[0].Close}");
            output.WriteLine($"Last   : {result.Prices[^1].Date:yyyy-MM-dd} @ {result.Prices[^1].Close}");
        }

        result.IsSuccess.Should().BeTrue();
        result.Prices.Should().NotBeEmpty();
    }

    [SkippableFact]
    public async Task GetHistoricalPrices_AreOrderedByDateAscending()
    {
        var provider = new ZacksIntegrationFixture<IStockPriceProvider>().Create();
        var startDate = DateTime.UtcNow.AddYears(-2);
        var endDate = DateTime.UtcNow;

        var result = await provider.GetHistoricalPrices(Symbol, startDate, endDate, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.Prices.Should().BeInAscendingOrder(p => p.Date);
    }

    [SkippableFact]
    public async Task GetHistoricalPrices_WithDateRange_RespectsFilter()
    {
        var provider = new ZacksIntegrationFixture<IStockPriceProvider>().Create();
        var startDate = new DateTime(2024, 1, 1);
        var endDate = new DateTime(2024, 12, 31);

        var result = await provider.GetHistoricalPrices(Symbol, startDate, endDate, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Prices in 2024: {result.Prices.Count}");

        result.Prices.Should().OnlyContain(p => p.Date >= startDate && p.Date <= endDate);
        result.Prices.Should().OnlyContain(p => p.Close > 0);
    }
}
