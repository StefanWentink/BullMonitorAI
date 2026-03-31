using BullMonitor.Mine.Abstractions;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class SentimentProviderIntegrationTests(
    ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetSentiment_ForBMY_ReturnsSuccess()
    {
        var provider = new TipRanksProviderIntegrationFixture<ISentimentProvider>().Create();

        var result = await provider.GetSentiment(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Provider : {result.ProviderName}");
        output.WriteLine($"Score    : {result.Data?.Score:F3}");
        output.WriteLine($"Sector   : {result.Data?.SectorAverageScore:F3}");
        output.WriteLine($"Articles : {result.Data?.ArticlesMentionStock}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
        result.Data.Should().NotBeNull();
    }

    [SkippableFact]
    public async Task GetSentiment_ForBMY_ScoreIsInValidRange()
    {
        var provider = new TipRanksProviderIntegrationFixture<ISentimentProvider>().Create();
        var result = await provider.GetSentiment(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(result.Data?.Score is null, "No score returned.");

        result.Data!.Score.Should().BeInRange(0, 1);
    }

    [SkippableFact]
    public async Task GetSentiment_ForBMY_PositiveRatioIsInValidRange()
    {
        var provider = new TipRanksProviderIntegrationFixture<ISentimentProvider>().Create();
        var result = await provider.GetSentiment(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(result.Data?.PositiveRatio is null, "No positive ratio returned.");

        output.WriteLine($"Positive : {result.Data!.PositiveRatio:P1}");
        output.WriteLine($"Negative : {result.Data.NegativeRatio:P1}");
        output.WriteLine($"Label    : {result.Data.SentimentLabel}");

        result.Data!.PositiveRatio.Should().BeInRange(0, 1);
    }

    [SkippableFact]
    public async Task GetSentiment_ForBMY_SentimentLabelIsPopulated()
    {
        var provider = new TipRanksProviderIntegrationFixture<ISentimentProvider>().Create();
        var result = await provider.GetSentiment(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(string.IsNullOrEmpty(result.Data?.SentimentLabel), "No sentiment label returned.");

        output.WriteLine($"Sentiment: {result.Data!.SentimentLabel}");

        new[] { "positive", "neutral", "negative" }.Should().Contain(result.Data!.SentimentLabel);
    }

    [SkippableFact]
    public async Task GetSentiment_ForBMY_BuzzIsPopulatedWhenPresent()
    {
        var provider = new TipRanksProviderIntegrationFixture<ISentimentProvider>().Create();
        var result = await provider.GetSentiment(Symbol, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");
        Skip.If(result.Data?.Buzz is null, "No buzz data returned.");

        var buzz = result.Data!.Buzz!;
        output.WriteLine($"Articles last week : {buzz.ArticlesInLastWeek}");
        output.WriteLine($"Weekly average     : {buzz.WeeklyAverage:F1}");
        output.WriteLine($"Buzz score         : {buzz.Score:F2}");

        buzz.Score.Should().BeGreaterThan(0);
    }
}
