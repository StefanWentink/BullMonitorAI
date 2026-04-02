using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Interfaces;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksRatingProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetCurrentConsensus_ForBMY_ReturnsZacksRank()
    {
        var provider = new ZacksIntegrationFixture<IRatingProvider>().Create();
        var consensus = await provider.GetCurrentConsensus(Symbol, CancellationToken.None);

        Skip.If(consensus is null, "No consensus data returned from Zacks.");

        output.WriteLine($"Consensus : {consensus.ConsensusRating}");
        output.WriteLine($"Buy       : {consensus.BuyCount}");
        output.WriteLine($"Hold      : {consensus.HoldCount}");
        output.WriteLine($"Sell      : {consensus.SellCount}");
        output.WriteLine($"Total     : {consensus.TotalAnalysts}");

        consensus.Symbol.Should().Be(Symbol);
        consensus.ConsensusRating.Should().NotBeNullOrWhiteSpace();
        consensus.TotalAnalysts.Should().Be(1);
    }

    [SkippableFact]
    public async Task GetCurrentConsensus_ConsensusRatingIsValidZacksLabel()
    {
        var provider = new ZacksIntegrationFixture<IRatingProvider>().Create();
        var consensus = await provider.GetCurrentConsensus(Symbol, CancellationToken.None);

        Skip.If(consensus is null, "No consensus data returned from Zacks.");

        var validLabels = new[] { "strongBuy", "moderateBuy", "hold", "moderateSell", "strongSell" };
        consensus.ConsensusRating.Should().BeOneOf(validLabels);
    }

    [SkippableFact]
    public async Task GetRatingHistory_ForBMY_ReturnsCurrentRankEvent()
    {
        var provider = new ZacksIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Provider : {result.ProviderName}");
        output.WriteLine($"Events   : {result.Events.Count}");

        foreach (var e in result.Events)
            output.WriteLine($"  [{e.Date:yyyy-MM-dd}] {e.AnalystFirm} — {e.NewRating} ({e.Action})");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
        result.Events.Should().NotBeEmpty();
    }

    [SkippableFact]
    public async Task GetRatingHistory_AllEvents_HaveRequiredFields()
    {
        var provider = new ZacksIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.Events.Should().OnlyContain(e =>
            !string.IsNullOrWhiteSpace(e.Symbol) &&
            !string.IsNullOrWhiteSpace(e.AnalystFirm) &&
            !string.IsNullOrWhiteSpace(e.NewRating));
    }

    [SkippableFact]
    public async Task GetRatingHistory_ProviderNameIsZacksRank()
    {
        var provider = new ZacksIntegrationFixture<IRatingProvider>().Create();
        var result = await provider.GetRatingHistory(Symbol, startDate: null, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.ProviderName.Should().Be(ProviderName.ZacksRank);
    }
}
