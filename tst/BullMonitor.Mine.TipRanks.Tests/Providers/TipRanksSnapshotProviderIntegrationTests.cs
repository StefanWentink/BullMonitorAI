using BullMonitor.Mine.Abstractions;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class TipRanksSnapshotProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetSnapshot_ForBMY_ReturnsNonNullSnapshot()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned from TipRanks.");

        output.WriteLine($"Symbol           : {snapshot.Symbol}");
        output.WriteLine($"AllConsensus     : {snapshot.AllConsensus}  (B:{snapshot.AllBuyCount} H:{snapshot.AllHoldCount} S:{snapshot.AllSellCount})");
        output.WriteLine($"AllPriceTarget   : {snapshot.AllPriceTarget}  Upside:{snapshot.AllUpsidePercent:P1}");
        output.WriteLine($"BestConsensus    : {snapshot.BestConsensus}  (B:{snapshot.BestBuyCount} H:{snapshot.BestHoldCount} S:{snapshot.BestSellCount})");
        output.WriteLine($"AiScore          : {snapshot.AiScore}  ({snapshot.AiRating})");
        output.WriteLine($"AiFinancial      : {snapshot.AiFinancialScore}");
        output.WriteLine($"AiTechnical      : {snapshot.AiTechnicalScore}");
        output.WriteLine($"AiValuation      : {snapshot.AiValuationScore}");
        output.WriteLine($"AiEarningsCall   : {snapshot.AiEarningsCallScore}");
        output.WriteLine($"Sentiment        : {snapshot.SentimentLabel}  score={snapshot.SentimentScore:F2}  pos={snapshot.SentimentPositiveRatio:P0}");
        output.WriteLine($"BuzzRatio        : {snapshot.BuzzRatio}  lastWeek={snapshot.BuzzArticlesLastWeek}  avg={snapshot.BuzzWeeklyAvg}");
        output.WriteLine($"EPS reported/est : {snapshot.EpsReported} / {snapshot.EpsEstimate}");
        output.WriteLine($"Forward PE/PS    : {snapshot.ForwardPeRatio} / {snapshot.ForwardPsRatio}");
        output.WriteLine($"CurrentPrice     : {snapshot.CurrentPrice}  Δ{snapshot.PriceChange} ({snapshot.PriceChangePercent:P2})  vol={snapshot.CurrentVolume}");

        snapshot.Symbol.Should().Be(Symbol);
    }

    [SkippableFact]
    public async Task GetSnapshot_AllAnalystConsensus_HasPositiveTotalAndValidLabel()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.AllBuyCount is null && snapshot.AllHoldCount is null,
            "All-analyst consensus counts are not present.");

        var total = (snapshot.AllBuyCount ?? 0)
                  + (snapshot.AllHoldCount ?? 0)
                  + (snapshot.AllSellCount ?? 0);

        total.Should().BeGreaterThan(0, because: "at least one analyst must be covering the stock");

        var validLabels = new[] { "Strong Buy", "Moderate Buy", "Hold", "Moderate Sell", "Strong Sell" };
        snapshot.AllConsensus.Should().BeOneOf(validLabels);
    }

    [SkippableFact]
    public async Task GetSnapshot_AiScore_IsInZeroToHundredRange()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.AiScore is null, "AI score not present in response.");

        snapshot.AiScore.Should().BeInRange(0, 100,
            because: "TipRanks AI score is 0-100");
    }

    [SkippableFact]
    public async Task GetSnapshot_AiComponentScores_AreEachInRange()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.AiFinancialScore is null, "AI breakdown not present.");

        snapshot.AiFinancialScore.Should().BeInRange(0, 100);
        snapshot.AiTechnicalScore.Should().BeInRange(0, 100);
        snapshot.AiValuationScore.Should().BeInRange(0, 100);
        snapshot.AiEarningsCallScore.Should().BeInRange(0, 100);
    }

    [SkippableFact]
    public async Task GetSnapshot_SentimentRatios_SumToAtMostOne()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.SentimentPositiveRatio is null, "Sentiment not present.");

        var sum = (snapshot.SentimentPositiveRatio ?? 0)
                + (snapshot.SentimentNegativeRatio ?? 0);

        sum.Should().BeLessOrEqualTo(1.0,
            because: "positive + negative ratios must be ≤ 1 (remainder is neutral)");
    }

    [SkippableFact]
    public async Task GetSnapshot_PriceQuote_CurrentPriceIsPositive()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.CurrentPrice is null, "Price quote not present in response.");

        snapshot.CurrentPrice.Should().BeGreaterThan(0, because: "a live stock price must be positive");
    }

    [SkippableFact]
    public async Task GetSnapshot_AllPriceTarget_IsHigherThanLow()
    {
        var provider = new TipRanksProviderIntegrationFixture<IExternalDataProvider<TipRanksSnapshotData>>().Create();
        var snapshot = await provider.GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(snapshot is null, "No snapshot data returned.");
        Skip.If(snapshot.AllHighPriceTarget is null || snapshot.AllLowPriceTarget is null,
            "High/low price targets are not present.");

        snapshot.AllHighPriceTarget.Should()
            .BeGreaterOrEqualTo(snapshot.AllLowPriceTarget!.Value,
                because: "high price target must be >= low");
    }
}

[Trait("Category", "Integration")]
public sealed class TipRanksPriceProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    [SkippableFact]
    public async Task GetLatestPrice_ForBMY_ReturnsValidPrice()
    {
        var provider = new TipRanksProviderIntegrationFixture<IStockPriceProvider>().Create();
        var price = await provider.GetLatestPrice(Symbol, CancellationToken.None);

        Skip.If(price is null, "No price data returned from TipRanks.");

        output.WriteLine($"Symbol : {price.Symbol}");
        output.WriteLine($"Date   : {price.Date:yyyy-MM-dd}");
        output.WriteLine($"Close  : {price.Close}");
        output.WriteLine($"Volume : {price.Volume}");

        price.Symbol.Should().Be(Symbol);
        price.Close.Should().BeGreaterThan(0);
        price.Date.Should().Be(DateTime.UtcNow.Date);
    }

    [SkippableFact]
    public async Task GetHistoricalPrices_DateRangeIncludingToday_ReturnsTodaysPrice()
    {
        var provider = new TipRanksProviderIntegrationFixture<IStockPriceProvider>().Create();
        var today = DateTime.UtcNow.Date;

        var result = await provider.GetHistoricalPrices(Symbol, today, today, CancellationToken.None);

        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        output.WriteLine($"Prices returned : {result.Prices.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Prices.Should().ContainSingle(p => p.Date == today,
            because: "today's date is within the requested range");
    }

    [SkippableFact]
    public async Task GetHistoricalPrices_DateRangeExcludingToday_ReturnsEmpty()
    {
        var provider = new TipRanksProviderIntegrationFixture<IStockPriceProvider>().Create();
        var pastStart = DateTime.UtcNow.Date.AddDays(-30);
        var pastEnd = DateTime.UtcNow.Date.AddDays(-1);

        var result = await provider.GetHistoricalPrices(Symbol, pastStart, pastEnd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue(
            because: "TipRanks returns success even when no historical series is available");
        result.Prices.Should().BeEmpty(
            because: "TipRanks only has the current-day price, which is outside the requested range");
    }
}
