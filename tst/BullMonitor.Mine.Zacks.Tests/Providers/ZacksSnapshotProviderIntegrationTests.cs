using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Zacks;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.Zacks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class ZacksSnapshotProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    private static ZacksIntegrationFixture<IExternalDataProvider<ProviderResult<ZacksData>>> CreateFixture()
        => new();

    // ── Full payload ──────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_ForBMY_ReturnsSuccess()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        output.WriteLine($"Symbol       : {result.Symbol}");
        output.WriteLine($"ZacksRank    : {snapshot.ZacksRank} ({snapshot.ZacksRankText})");
        output.WriteLine($"Last         : {snapshot.Last}");
        output.WriteLine($"Change       : {snapshot.Change} ({snapshot.ChangePercent}%)");
        output.WriteLine($"Volume       : {snapshot.Volume}");
        output.WriteLine($"MarketCap    : {snapshot.MarketCap}");
        output.WriteLine($"ForwardPE    : {snapshot.ForwardPeRatio}");
        output.WriteLine($"TrailingEPS  : {snapshot.TrailingEps}");
        output.WriteLine($"DivYield     : {snapshot.DividendYield}");
        output.WriteLine($"52W High/Low : {snapshot.FiftyTwoWeekHigh} / {snapshot.FiftyTwoWeekLow}");
        output.WriteLine($"Volatility   : {snapshot.Volatility}");
        output.WriteLine($"NextEarnings : {snapshot.NextEarningsDate:yyyy-MM-dd}");

        result.Symbol.Should().Be(Symbol);
    }

    [SkippableFact]
    public async Task GetSnapshot_ZacksRank_IsInValidRange()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        Skip.If(snapshot.ZacksRank is null, "ZacksRank is not present in response.");

        snapshot.ZacksRank.Should().BeInRange(1, 5,
            because: "Zacks Rank must be 1 (Strong Buy) through 5 (Strong Sell)");
    }

    [SkippableFact]
    public async Task GetSnapshot_ZacksRankText_MatchesRankNumber()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        Skip.If(snapshot.ZacksRank is null, "ZacksRank is not present.");
        Skip.If(snapshot.ZacksRankText is null, "ZacksRankText is not present.");

        var expected = snapshot.ZacksRank switch
        {
            1 => "Strong Buy",
            2 => "Buy",
            3 => "Hold",
            4 => "Sell",
            5 => "Strong Sell",
            _ => null
        };

        snapshot.ZacksRankText.Should().Be(expected,
            because: $"rank {snapshot.ZacksRank} should produce '{expected}'");
    }

    [SkippableFact]
    public async Task GetSnapshot_LastPrice_IsPositive()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        Skip.If(snapshot.Last is null, "Last price is not present.");

        snapshot.Last.Should().BeGreaterThan(0, because: "the last trade price must be positive");
    }

    [SkippableFact]
    public async Task GetSnapshot_FiftyTwoWeekRange_HighIsAtLeastLow()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        Skip.If(snapshot.FiftyTwoWeekHigh is null || snapshot.FiftyTwoWeekLow is null,
            "52-week high/low not present.");

        snapshot.FiftyTwoWeekHigh.Should()
            .BeGreaterOrEqualTo(snapshot.FiftyTwoWeekLow!.Value,
                because: "52-week high must be >= low");
    }

    [SkippableFact]
    public async Task GetSnapshot_Volatility_IsDecimalFraction()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from Zacks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var snapshot = result.Result!.Snapshot!;

        Skip.If(snapshot.Volatility is null, "Volatility is not present.");

        snapshot.Volatility.Should().BeInRange(0.001m, 1.0m,
            because: "volatility is stored as a decimal fraction not a percentage");
    }
}
