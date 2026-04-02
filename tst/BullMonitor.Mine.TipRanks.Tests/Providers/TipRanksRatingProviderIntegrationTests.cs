using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

[Trait("Category", "Integration")]
public sealed class TipRanksRatingProviderIntegrationTests(ITestOutputHelper output)
{
    private const string Symbol = "BMY";

    private static TipRanksProviderIntegrationFixture<IExternalDataProvider<ProviderResult<TipRanksData>>> CreateFixture()
        => new();

    // ── Full payload ──────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_ForBMY_ReturnsSuccess()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result is null, "No result returned from TipRanks.");
        Skip.If(!result.IsSuccess, $"API call did not succeed: {result.ErrorMessage}");

        var data = result.Result!;

        output.WriteLine($"Symbol       : {result.Symbol}");
        output.WriteLine($"SmartScore   : {data.SmartScore?.Value}");
        output.WriteLine($"Consensus    : {data.RatingConsensus?.ConsensusRating}  B:{data.RatingConsensus?.BuyCount} H:{data.RatingConsensus?.HoldCount} S:{data.RatingConsensus?.SellCount}");
        output.WriteLine($"AI score     : {data.Snapshot?.AiScore}  ({data.Snapshot?.AiRating})");
        output.WriteLine($"Technical    : {data.Technical?.Score}  ({data.Technical?.RatingId})");
        output.WriteLine($"Fundamental  : {data.Fundamentals?.Score}");
        output.WriteLine($"Sentiment    : {data.Sentiment?.SentimentLabel}  score={data.Sentiment?.Score:F3}");
        output.WriteLine($"Blogger      : {data.BloggerSentiment?.Signal}  pos={data.BloggerSentiment?.RatioPositive:P0}");
        output.WriteLine($"Investor     : {data.InvestorActivity?.Sentiment}  score={data.InvestorActivity?.Score:F3}");
        output.WriteLine($"LatestPrice  : {data.LatestPrice?.Close}  vol={data.LatestPrice?.Volume}");
        output.WriteLine($"RatingEvents : {data.RatingEvents.Count}");
        output.WriteLine($"PriceTargets : {data.PriceTargetHistory.Count}");

        result.IsSuccess.Should().BeTrue();
        result.Symbol.Should().Be(Symbol);
        result.Result.Should().NotBeNull();
    }

    // ── Smart Score ───────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_SmartScore_IsInOneToTenRange()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        Skip.If(result!.Result!.SmartScore?.Value is null, "SmartScore not present in response.");

        var score = result.Result!.SmartScore!.Value!.Value;
        output.WriteLine($"SmartScore: {score}");

        score.Should().BeInRange(1, 10, because: "TipRanks Smart Score is a 1–10 composite");
    }

    // ── Analyst consensus ─────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_AnalystConsensus_HasPositiveTotalAndValidLabel()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var consensus = result!.Result!.RatingConsensus;
        Skip.If(consensus is null, "Consensus not present in response.");

        output.WriteLine($"Label: {consensus!.ConsensusRating}  B:{consensus.BuyCount} H:{consensus.HoldCount} S:{consensus.SellCount}");
        output.WriteLine($"Avg PT: {consensus.AveragePriceTarget}  Upside: {consensus.UpsidePercent:P1}");
        output.WriteLine($"Best: {consensus.BestConsensusRating}  B:{consensus.BestBuyCount} H:{consensus.BestHoldCount} S:{consensus.BestSellCount}");

        consensus.TotalAnalysts.Should().BeGreaterThan(0,
            because: "at least one analyst must be covering the stock");

        var validLabels = new[] { "Strong Buy", "Moderate Buy", "Hold", "Moderate Sell", "Strong Sell" };
        consensus.ConsensusRating.Should().BeOneOf(validLabels);
    }

    [SkippableFact]
    public async Task GetSnapshot_AnalystPriceTarget_HighIsAtLeastLow()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var consensus = result!.Result!.RatingConsensus;
        Skip.If(consensus?.HighPriceTarget is null || consensus.LowPriceTarget is null,
            "High/low price targets are not present.");

        output.WriteLine($"High PT: {consensus!.HighPriceTarget}  Low PT: {consensus.LowPriceTarget}");

        consensus.HighPriceTarget.Should().BeGreaterOrEqualTo(consensus.LowPriceTarget!.Value,
            because: "high price target must be >= low");
    }

    // ── AI analysis ───────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_AiScore_IsInZeroToHundredRange()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        Skip.If(result!.Result!.Snapshot?.AiScore is null, "AI score not present.");

        var score = result.Result!.Snapshot!.AiScore!.Value;
        output.WriteLine($"AI score: {score}");

        score.Should().BeInRange(0, 100, because: "TipRanks AI score is 0–100");
    }

    [SkippableFact]
    public async Task GetSnapshot_AiComponentScores_AreEachInRange()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var snap = result!.Result!.Snapshot;
        Skip.If(snap?.AiFinancialScore is null, "AI component scores not present.");

        output.WriteLine($"Financial: {snap!.AiFinancialScore}  Technical: {snap.AiTechnicalScore}  Valuation: {snap.AiValuationScore}  EarningsCall: {snap.AiEarningsCallScore}");

        snap.AiFinancialScore.Should().BeInRange(0, 100);
        snap.AiTechnicalScore.Should().BeInRange(0, 100);
        snap.AiValuationScore.Should().BeInRange(0, 100);
        snap.AiEarningsCallScore.Should().BeInRange(0, 100);
    }

    // ── Technical ─────────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_Technical_HasScoreAndValidRating()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var tech = result!.Result!.Technical;
        Skip.If(tech is null, "Technical data not present.");

        output.WriteLine($"Score: {tech!.Score}  Rating: {tech.RatingId}  Momentum12M: {tech.MomentumTwelveMonths:P2}");
        output.WriteLine($"SMA21: {tech.Sma21:F2}  SMA50: {tech.Sma50:F2}  SMA200: {tech.Sma200:F2}");

        tech.Score.Should().BeInRange(0, 100);
        new[] { "positive", "neutral", "negative" }.Should().Contain(tech.RatingId);
    }

    // ── Fundamentals ──────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_Fundamentals_HasScore()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var fund = result!.Result!.Fundamentals;
        Skip.If(fund is null, "Fundamentals not present.");

        output.WriteLine($"Score: {fund!.Score}  PE: {fund.Pe:F2}  PEG: {fund.PegRatio:F2}  PB: {fund.PriceToBook:F2}  PS: {fund.PriceToSales:F2}");
        output.WriteLine($"Yield: {fund.Yield:P2}  ROE: {fund.ReturnOnEquity:P2}  RevGrowth: {fund.RevenueGrowth:P2}  MktCap: {fund.MarketCap}");

        fund.Score.Should().BeInRange(0, 100);
    }

    // ── News sentiment ────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_NewsSentiment_ScoreIsInValidRange()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var sentiment = result!.Result!.Sentiment;
        Skip.If(sentiment?.Score is null, "Sentiment score not present.");

        output.WriteLine($"Score: {sentiment!.Score:F3}  Label: {sentiment.SentimentLabel}  Positive: {sentiment.PositiveRatio:P1}  Negative: {sentiment.NegativeRatio:P1}");

        sentiment.Score.Should().BeInRange(0, 1,
            because: "sentiment score is normalized 0–1");
    }

    [SkippableFact]
    public async Task GetSnapshot_NewsSentiment_LabelIsValid()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var sentiment = result!.Result!.Sentiment;
        Skip.If(string.IsNullOrEmpty(sentiment?.SentimentLabel), "Sentiment label not present.");

        output.WriteLine($"Label: {sentiment!.SentimentLabel}");

        new[] { "positive", "neutral", "negative" }.Should().Contain(sentiment.SentimentLabel);
    }

    [SkippableFact]
    public async Task GetSnapshot_NewsSentiment_BuzzRatioIsPositiveWhenPresent()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var buzz = result!.Result!.Sentiment?.Buzz;
        Skip.If(buzz is null, "Buzz data not present.");

        output.WriteLine($"Articles last week: {buzz!.ArticlesInLastWeek}  Weekly avg: {buzz.WeeklyAverage:F1}  Ratio: {buzz.BuzzRatio:F2}");

        buzz.BuzzRatio.Should().BeGreaterThan(0);
    }

    // ── Blogger sentiment ─────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_BloggerSentiment_HasValidSignal()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var blogger = result!.Result!.BloggerSentiment;
        Skip.If(blogger is null, "Blogger sentiment not present.");

        output.WriteLine($"Signal: {blogger!.Signal}  Positive: {blogger.PositiveCount}  Negative: {blogger.NegativeCount}  Ratio: {blogger.RatioPositive:P0}");

        new[] { "positive", "neutral", "negative" }.Should().Contain(blogger.Signal);
        blogger.RatioPositive.Should().BeInRange(0, 1);
    }

    // ── Investor activity ─────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_InvestorActivity_HasValidSentiment()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var investor = result!.Result!.InvestorActivity;
        Skip.If(investor is null, "Investor activity not present.");

        output.WriteLine($"Sentiment: {investor!.Sentiment}  Score: {investor.Score:F3}  Holding: {investor.Holding}");
        output.WriteLine($"Change7D: {investor.Change7Days:P2}  Change30D: {investor.Change30Days:P2}");

        new[] { "positive", "neutral", "negative" }.Should().Contain(investor.Sentiment);
        investor.Score.Should().BeInRange(0, 1);
    }

    // ── Latest price ──────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_LatestPrice_IsPositive()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var price = result!.Result!.LatestPrice;
        Skip.If(price is null, "Latest price not present.");

        output.WriteLine($"Date: {price!.Date:yyyy-MM-dd}  Close: {price.Close}  Volume: {price.Volume}");

        price.Close.Should().BeGreaterThan(0, because: "a live stock price must be positive");
        price.Volume.Should().BeGreaterThanOrEqualTo(0);
    }

    // ── Rating events ─────────────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_RatingEvents_AllHaveRequiredFields()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var events = result!.Result!.RatingEvents;
        Skip.If(!events.Any(), "No rating events returned.");

        output.WriteLine($"Events: {events.Count}");
        output.WriteLine($"Latest: {events[0].Date:yyyy-MM-dd} — {events[0].AnalystFirm} → {events[0].NewRating}");

        events.Should().OnlyContain(e =>
            !string.IsNullOrWhiteSpace(e.Symbol) &&
            !string.IsNullOrWhiteSpace(e.AnalystFirm) &&
            !string.IsNullOrWhiteSpace(e.NewRating) &&
            e.Date > DateTime.MinValue);
    }

    // ── Price target history ──────────────────────────────────────────────────

    [SkippableFact]
    public async Task GetSnapshot_PriceTargetHistory_IsOrderedDescending()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var history = result!.Result!.PriceTargetHistory;
        Skip.If(history.Count < 2, "Not enough price target snapshots to verify order.");

        output.WriteLine($"Snapshots: {history.Count}  Latest: {history[0].Date:yyyy-MM-dd} PT={history[0].PriceTarget}");

        history.Should().BeInDescendingOrder(s => s.Date);
    }

    [SkippableFact]
    public async Task GetSnapshot_PriceTargetHistory_MostRecentHasPositivePriceTarget()
    {
        var result = await CreateFixture().Create().GetSnapshot(Symbol, CancellationToken.None);

        Skip.If(result?.IsSuccess != true, "API call did not succeed.");
        var history = result!.Result!.PriceTargetHistory;
        Skip.If(!history.Any(), "No price target history returned.");

        var latest = history[0];
        output.WriteLine($"Date: {latest.Date:yyyy-MM-dd}  PT: {latest.PriceTarget}  Avg: {latest.AveragePriceTarget}  Analysts: {latest.NumberOfAnalysts}");

        var pt = latest.PriceTarget ?? latest.AveragePriceTarget;
        pt.Should().BeGreaterThan(0);
    }
}
