using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Zacks;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksRatingProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    private static ZacksIntegrationFixture<IExternalDataProvider<ProviderResult<ZacksData>>> CreateFixture()
        => new();

    [SkippableFact]
    public async Task GetSnapshot_RatingConsensus_ReturnsZacksRank()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var consensus = result.Result!.RatingConsensus!;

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
    public async Task GetSnapshot_RatingConsensus_IsValidZacksLabel()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var consensus = result.Result!.RatingConsensus!;
        var validLabels = new[] { "strongBuy", "moderateBuy", "hold", "moderateSell", "strongSell" };
        consensus.ConsensusRating.Should().BeOneOf(validLabels);
    }

    [SkippableFact]
    public async Task GetSnapshot_RatingEvent_ReturnsCurrentRankEvent()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var ev = result.Result!.RatingEvent!;

        output.WriteLine($"Provider  : {result.ProviderName}");
        output.WriteLine($"Date      : {ev.Date:yyyy-MM-dd}");
        output.WriteLine($"Firm      : {ev.AnalystFirm}");
        output.WriteLine($"Rating    : {ev.NewRating} ({ev.Action})");

        result.Symbol.Should().Be(Symbol);
        ev.Should().NotBeNull();
    }

    [SkippableFact]
    public async Task GetSnapshot_RatingEvent_HasRequiredFields()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var ev = result.Result!.RatingEvent!;
        ev.Symbol.Should().NotBeNullOrWhiteSpace();
        ev.AnalystFirm.Should().NotBeNullOrWhiteSpace();
        ev.NewRating.Should().NotBeNullOrWhiteSpace();
    }

    [SkippableFact]
    public async Task GetSnapshot_ProviderNameIsZacksRank()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        result.ProviderName.Should().Be(ProviderName.ZacksRank);
    }
}
