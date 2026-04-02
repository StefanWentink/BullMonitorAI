using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Zacks;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksStockPriceProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    private static ZacksIntegrationFixture<IExternalDataProvider<ProviderResult<ZacksData>>> CreateFixture()
        => new();

    [SkippableFact]
    public async Task GetSnapshot_LatestPrice_IsValid()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var price = result.Result!.LatestPrice!;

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
    public async Task GetSnapshot_PriceHistory_IsNotEmpty()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var history = result.Result!.PriceHistory;

        output.WriteLine($"Symbol : {result.Symbol}");
        output.WriteLine($"Points : {history.Count}");

        if (history.Count > 0)
        {
            output.WriteLine($"First  : {history[0].Date:yyyy-MM-dd} @ {history[0].Close}");
            output.WriteLine($"Last   : {history[^1].Date:yyyy-MM-dd} @ {history[^1].Close}");
        }

        history.Should().NotBeEmpty();
    }

    [SkippableFact]
    public async Task GetSnapshot_PriceHistory_IsOrderedByDateAscending()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.Result!.PriceHistory.Should().BeInAscendingOrder(p => p.Date);
    }

    [SkippableFact]
    public async Task GetSnapshot_PriceHistory_AllClosePricesArePositive()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var history = result.Result!.PriceHistory;
        output.WriteLine($"Prices in history: {history.Count}");

        history.Should().OnlyContain(p => p.Close > 0);
    }
}
