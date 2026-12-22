using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services.V2;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

public sealed class TipRanksFreshnessProbeTests(ITestOutputHelper Output)
{
    [Fact]
    public void Score_OldAndFreshTipRanksSnapshots_ScoresThemIdentically()
    {
        var baseline = CreateData();
        var fresh = ScoringEngineV2.Score(baseline with { TipRanksRatingHistory = [CreateRating(new DateOnly(2026, 12, 21))] });
        var stale = ScoringEngineV2.Score(baseline with { TipRanksRatingHistory = [CreateRating(new DateOnly(2020, 1, 1))] });
        var without = ScoringEngineV2.Score(baseline);

        Output.WriteLine($"Fresh: {fresh.FinalScore}; stale: {stale.FinalScore}; without TipRanks: {without.FinalScore}");
        Output.WriteLine($"Analyst consensus: fresh={Find(fresh.AllDimensions, "AnalystConsensus")?.Score}, stale={Find(stale.AllDimensions, "AnalystConsensus")?.Score}, absent={Find(without.AllDimensions, "AnalystConsensus")?.Score}");
        stale.FinalScore.Should().Be(fresh.FinalScore);
        Find(stale.AllDimensions, "AnalystConsensus")?.Score.Should().Be(Find(fresh.AllDimensions, "AnalystConsensus")?.Score);
        Find(fresh.AllDimensions, "AnalystConsensus")?.Score.Should().NotBeNull();
        Find(without.AllDimensions, "AnalystConsensus")?.Score.Should().BeNull();
    }

    private static StockAnalysisData CreateData() => new()
    {
        Stock = new Stock { Id = 1, Symbol = "TEST", Name = "Test" },
        FinvizHistory = [new FinvizSnapshot
        {
            StockId = 1, Date = new DateOnly(2026, 12, 21), Rsi14 = 55,
            Sma50Distance = 0.1, Sma200Distance = 0.2, PerfMonth = 0.05,
            PerfQuarter = 0.1, MarketCap = 10_000_000_000m, RelativeVolume = 1.2
        }],
        PriceHistory = [new StockPrice { StockId = 1, Date = new DateOnly(2026, 12, 21), Close = 100m }]
    };

    private static TipRanksRating CreateRating(DateOnly date) => new()
    {
        StockId = 1, Date = date, AnalystBuyCount = 8, AnalystHoldCount = 2,
        AnalystSellCount = 0, BestAnalystBuyCount = 5, BestAnalystHoldCount = 1,
        BestAnalystSellCount = 0, AnalystPriceTarget = 130m, AnalystUpsidePercent = 30
    };

    private static ScoreDimension? Find(IEnumerable<ScoreDimension> dimensions, string name)
    {
        foreach (var dimension in dimensions)
        {
            if (dimension.Name == name) return dimension;
            var child = Find(dimension.SubScores, name);
            if (child is not null) return child;
        }
        return null;
    }
}
