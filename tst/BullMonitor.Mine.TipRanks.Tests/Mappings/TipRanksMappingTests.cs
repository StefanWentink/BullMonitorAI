using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.TipRanks.Tests.Mappings;

/// <summary>
/// Unit tests verifying that TipRanks payload DTOs map correctly to
/// <see cref="BullMonitor.Mine.Abstractions.TipRanksSnapshotData"/>.
/// Uses in-memory DTO instances matching the real API response shape — no network calls needed.
/// </summary>
public sealed class TipRanksMappingTests
{
    private const string Symbol = "BMY";

    // ── DTO factories ─────────────────────────────────────────────────────────

    private static TipRanksPayloadModelsDto ForecastModels(
        int allBuy        = 12, int allHold = 5, int allSell = 3,
        string allId      = "moderateBuy",
        decimal allPt     = 61.50m, decimal allHigh = 75m, decimal allLow = 48m,
        double allUpside  = 0.136,
        int bestBuy       = 8, int bestHold = 2, int bestSell = 1,
        string bestId     = "moderateBuy",
        decimal bestPt    = 63m, double bestUpside = 0.163,
        int aiScore       = 78, string aiRating = "outperform",
        decimal price     = 54.12m, decimal priceChange = 0.27m,
        double priceChangePct = 0.005, long volume = 12_000_000L,
        string ticker     = Symbol)
        => new()
        {
            Stocks =
            [
                new TipRanksStockPayloadDto
                {
                    Ticker = ticker,
                    AnalystRatings = new TipRanksAnalystRatingsDto
                    {
                        All = new TipRanksRatingBreakdownDto
                        {
                            Buy  = allBuy,  Hold = allHold, Sell = allSell,
                            Id   = allId,
                            PriceTarget     = new TipRanksPriceTargetWithUpsideDto { Value = allPt, Upside = allUpside },
                            HighPriceTarget = allHigh,
                            LowPriceTarget  = allLow,
                        },
                        Best = new TipRanksRatingBreakdownDto
                        {
                            Buy = bestBuy, Hold = bestHold, Sell = bestSell,
                            Id  = bestId,
                            PriceTarget = new TipRanksPriceTargetWithUpsideDto { Value = bestPt, Upside = bestUpside },
                        },
                        LastRating = new TipRanksLastRatingRefDto { Date = "2025-04-10T00:00:00" },
                    },
                    Report = new TipRanksAiReportDto
                    {
                        Score    = aiScore,
                        RatingId = aiRating,
                        ScoreBreakdown = new TipRanksAiScoreBreakdownDto
                        {
                            FinancialPerformance = new TipRanksAiScoreComponentDto { Score = 80 },
                            TechnicalAnalysis    = new TipRanksAiScoreComponentDto { Score = 72 },
                            Valuation            = new TipRanksAiScoreComponentDto { Score = 65 },
                            EarningsCall         = new TipRanksAiScoreComponentDto { Score = 88 },
                        },
                    },
                    Earning = new TipRanksEarningDto
                    {
                        ReportedEps    = 0.89,
                        EpsEstimate    = 0.85,
                        EpsForecast    = 3.40,
                        ForwardPeRatio = 15.2,
                        ForwardPsRatio = 2.1,
                    },
                    Quotes = new TipRanksQuotesDto
                    {
                        Open = new TipRanksQuoteSessionDto
                        {
                            Price  = price,
                            Volume = volume,
                            Change = new TipRanksQuoteChangeDto { Amount = priceChange, Percent = priceChangePct },
                        },
                    },
                },
            ],
        };

    private static TipRanksPayloadModelsDto NewsModels(
        double score    = 0.72, double positive = 0.65, double negative = 0.18,
        string label    = "positive",
        double buzzVal  = 1.4,  int lastWeek = 35, int weeklyAvg = 25,
        string ticker   = Symbol)
        => new()
        {
            Stocks =
            [
                new TipRanksStockPayloadDto
                {
                    Ticker = ticker,
                    NewsSentiment = new TipRanksNewsSentimentDto
                    {
                        Score     = score,
                        Positive  = positive,
                        Negative  = negative,
                        Sentiment = label,
                        Buzz = new TipRanksBuzzDto
                        {
                            Value     = buzzVal,
                            LastWeek  = lastWeek,
                            WeeklyAvg = weeklyAvg,
                        },
                    },
                },
            ],
        };

    // ── All-analyst consensus ─────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_AllAnalystConsensus_MapsCountsAndPriceTarget()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(), null)!;

        data.AllBuyCount.Should().Be(12);
        data.AllHoldCount.Should().Be(5);
        data.AllSellCount.Should().Be(3);
        data.AllPriceTarget.Should().Be(61.50m);
        data.AllHighPriceTarget.Should().Be(75m);
        data.AllLowPriceTarget.Should().Be(48m);
        data.AllUpsidePercent.Should().Be(0.136);
    }

    // ── Best-analyst consensus ────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_BestAnalystConsensus_MapsCountsAndPriceTarget()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(), null)!;

        data.BestBuyCount.Should().Be(8);
        data.BestHoldCount.Should().Be(2);
        data.BestSellCount.Should().Be(1);
        data.BestPriceTarget.Should().Be(63m);
        data.BestUpsidePercent.Should().Be(0.163);
    }

    // ── Consensus label normalization ─────────────────────────────────────────

    [Theory]
    [InlineData("strongBuy",    "Strong Buy")]
    [InlineData("moderateBuy",  "Moderate Buy")]
    [InlineData("hold",         "Hold")]
    [InlineData("moderateSell", "Moderate Sell")]
    [InlineData("strongSell",   "Strong Sell")]
    public void ToSnapshotData_ConsensusId_NormalisedToHumanLabel(string apiId, string expected)
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(
            Symbol, ForecastModels(allId: apiId, bestId: apiId), null)!;

        data.AllConsensus.Should().Be(expected);
        data.BestConsensus.Should().Be(expected);
    }

    // ── AI report scores ──────────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_AiReport_MapsOverallAndComponentScores()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(aiScore: 78, aiRating: "outperform"), null)!;

        data.AiScore.Should().Be(78);
        data.AiRating.Should().Be("outperform");
        data.AiFinancialScore.Should().Be(80);
        data.AiTechnicalScore.Should().Be(72);
        data.AiValuationScore.Should().Be(65);
        data.AiEarningsCallScore.Should().Be(88);
    }

    // ── News sentiment ────────────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_NewsSentiment_MappedFromNewsPayload()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, null, NewsModels())!;

        data.SentimentScore.Should().Be(0.72);
        data.SentimentPositiveRatio.Should().Be(0.65);
        data.SentimentNegativeRatio.Should().Be(0.18);
        data.SentimentLabel.Should().Be("positive");
        data.BuzzRatio.Should().Be(1.4);
        data.BuzzArticlesLastWeek.Should().Be(35);
        data.BuzzWeeklyAvg.Should().Be(25);
    }

    // ── Current price quote ───────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_PriceQuote_MapsAllPriceFields()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(
            Symbol,
            ForecastModels(price: 54.12m, priceChange: 0.27m, priceChangePct: 0.005, volume: 12_000_000L),
            null)!;

        data.CurrentPrice.Should().Be(54.12m);
        data.PriceChange.Should().Be(0.27m);
        data.PriceChangePercent.Should().Be(0.005);
        data.CurrentVolume.Should().Be(12_000_000L);
    }

    // ── Earnings snapshot ─────────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_Earnings_MapsEpsAndRatios()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(), null)!;

        data.EpsReported.Should().Be(0.89);
        data.EpsEstimate.Should().Be(0.85);
        data.EpsForecast.Should().Be(3.40);
        data.ForwardPeRatio.Should().Be(15.2);
        data.ForwardPsRatio.Should().Be(2.1);
    }

    // ── Combined forecast + news ──────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_BothPayloads_MergesConsensusAndSentiment()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(), NewsModels())!;

        // Consensus from forecast
        data.AllBuyCount.Should().BeGreaterThan(0);
        data.CurrentPrice.Should().BeGreaterThan(0);
        // Sentiment from news
        data.SentimentLabel.Should().Be("positive");
    }

    // ── Symbol is always preserved ────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_Symbol_AlwaysMatchesInput()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, ForecastModels(), NewsModels())!;

        data.Symbol.Should().Be(Symbol);
    }

    // ── Null handling ─────────────────────────────────────────────────────────

    [Fact]
    public void ToSnapshotData_BothPayloadsNull_ReturnsNull()
    {
        var data = TipRanksSnapshotExtensions.ToSnapshotData(Symbol, null, null);

        data.Should().BeNull();
    }

    [Fact]
    public void ToSnapshotData_NoMatchingTicker_FieldsAreNull()
    {
        // Stock list in the payload is for a different ticker
        var data = TipRanksSnapshotExtensions.ToSnapshotData(
            Symbol, ForecastModels(ticker: "AAPL"), null)!;

        data.Should().NotBeNull();
        data.AllBuyCount.Should().BeNull();
        data.CurrentPrice.Should().BeNull();
        data.AiScore.Should().BeNull();
    }
}
