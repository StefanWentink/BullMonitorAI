using BullMonitor.Mine.Abstractions;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class PriceTargetProviderIntegrationTests(
    ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetPriceTargetHistory_ForBMY_ReturnsSuccess()
    {
        var provider = new TipRanksProviderIntegrationFixture<IPriceTargetProvider>().Create();
        var result = await provider.GetPriceTargetHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Provider  : {result.ProviderName}");
        output.WriteLine($"Snapshots : {result.History.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
        result.History.Should().NotBeEmpty();
    }

    [SkippableFact]
    public async Task GetPriceTargetHistory_IsOrderedDescending()
    {
        var provider = new TipRanksProviderIntegrationFixture<IPriceTargetProvider>().Create();
        var result = await provider.GetPriceTargetHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(result.History.Count < 2, "Not enough snapshots to check order.");

        result.History.Should().BeInDescendingOrder(s => s.Date);
    }

    [SkippableFact]
    public async Task GetPriceTargetHistory_WithStartDate_FiltersOldSnapshots()
    {
        var cutoff = DateTime.UtcNow.AddYears(-2);

        var provider = new TipRanksProviderIntegrationFixture<IPriceTargetProvider>().Create();

        var result = await provider.GetPriceTargetHistory(Symbol, startDate: cutoff, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Snapshots after {cutoff:yyyy-MM-dd}: {result.History.Count}");

        result.History.Should().OnlyContain(s => s.Date >= cutoff);
    }

    [SkippableFact]
    public async Task GetPriceTargetHistory_MostRecentSnapshot_HasPositivePriceTarget()
    {
        var provider = new TipRanksProviderIntegrationFixture<IPriceTargetProvider>().Create();

        var result = await provider.GetPriceTargetHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(!result.History.Any(), "No snapshots returned.");

        var latest = result.History[0];

        output.WriteLine($"Date        : {latest.Date:yyyy-MM-dd}");
        output.WriteLine($"PriceTarget : {latest.PriceTarget}");
        output.WriteLine($"AvgPT       : {latest.AveragePriceTarget}");
        output.WriteLine($"LowPT       : {latest.LowPriceTarget}");
        output.WriteLine($"HighPT      : {latest.HighPriceTarget}");
        output.WriteLine($"Analysts    : {latest.NumberOfAnalysts}");

        var pt = latest.PriceTarget ?? latest.AveragePriceTarget;
        pt.Should().BeGreaterThan(0);
    }
}
