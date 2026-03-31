using BullMonitor.Mine.Abstractions;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class RatingProviderIntegrationTests(
    ITestOutputHelper output)
{
    private const string Symbol = "BMY";


    [SkippableFact]
    public async Task GetRatingHistory_ForBMY_ReturnsSuccess()
    {
        var provider = new TipRanksProviderIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Provider : {result.ProviderName}");
        output.WriteLine($"Events   : {result.Events.Count}");
        output.WriteLine($"Raw JSON : {result.RawDataJson?[..Math.Min(200, result.RawDataJson.Length)]}…");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
        result.Events.Should().NotBeEmpty();
    }

    [SkippableFact]
    public async Task GetRatingHistory_WithStartDate_FiltersOldEvents()
    {
        var cutoff = DateTime.UtcNow.AddYears(-1);

        var provider = new TipRanksProviderIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: cutoff, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Events after {cutoff:yyyy-MM-dd}: {result.Events.Count}");

        result.Events.Should().OnlyContain(e => e.Date >= cutoff);
    }

    [SkippableFact]
    public async Task GetRatingHistory_AllEvents_HaveRequiredFields()
    {
        var provider = new TipRanksProviderIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.Events.Should().OnlyContain(e =>
            !string.IsNullOrWhiteSpace(e.Symbol) &&
            !string.IsNullOrWhiteSpace(e.AnalystFirm) &&
            !string.IsNullOrWhiteSpace(e.NewRating) &&
            e.Date > DateTime.MinValue);
    }

    [SkippableFact]
    public async Task GetCurrentConsensus_ForBMY_ReturnsConsensus()
    {
        var provider = new TipRanksProviderIntegrationFixture<IRatingProvider>().Create();
        var consensus = await provider.GetCurrentConsensus(Symbol, CancellationToken.None);

        Skip.If(consensus is null, "No consensus data returned from API.");

        output.WriteLine($"Rating  : {consensus.ConsensusRating}");
        output.WriteLine($"Buy     : {consensus.BuyCount}");
        output.WriteLine($"Hold    : {consensus.HoldCount}");
        output.WriteLine($"Sell    : {consensus.SellCount}");
        output.WriteLine($"Avg PT  : {consensus.AveragePriceTarget}");

        consensus.Symbol.Should().Be(Symbol);
        consensus.TotalAnalysts.Should().BeGreaterThan(0);
        consensus.ConsensusRating.Should().NotBeNullOrWhiteSpace();
    }
}
