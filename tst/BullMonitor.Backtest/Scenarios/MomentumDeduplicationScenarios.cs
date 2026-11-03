using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Data.Analysis.Models;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// E-33 analysis-only experiment: does removing duplicated price-momentum leaves change ConvictionScore ranking quality?
/// Production weights are untouched. The variant is a PROXY: ConvictionScore + first-order delta obtained by
/// zeroing the duplicate leaves inside their sub-pillar weighted average (ignores gem boost, stretch and gate
/// multipliers), then propagating through the declared sub-pillar and pillar weights.
/// </summary>
[Collection("Backtest")]
public sealed class MomentumDeduplicationScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private static readonly DateOnly EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-16);
    private const int TopN = 20;
    private const DataDependency AllSources = DataDependency.CoreData | DataDependency.TipRanks
        | DataDependency.TipRanksDeltas | DataDependency.Zacks | DataDependency.Finviz;

    private const int SignalMomentumIndex = 2;
    private const int RelativePositioningIndex = 3;
    private const double SignalMomentumWeight = 0.38;
    private const double RelativePositioningWeight = 0.25;

    // Duplicates of PerfQuarter/PerfHalfYear (r=1.00) and of RsRating in SignalMomentum.
    private static readonly HashSet<string> RelativePositioningDuplicates =
        new(["Perf6MRanking", "PerfRanking", "RsRating"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SignalMomentumDuplicates =
        new(["RsRating"], StringComparer.OrdinalIgnoreCase);

    [Fact(DisplayName = "E-33 experiment: ConvictionScore vs de-duplicated momentum (proxy)")]
    public async Task ConvictionVersusDeduplicated()
    {
        var current = await Run(s => s.ConvictionScore, "E33_Current");
        var variant = await Run(Deduplicated, "E33_DedupMomentumProxy");

        Output.WriteLine("");
        Output.WriteLine($"{"Scenario",-26} {"Avg30d",9} {"Med30d",9} {"Hit30d",8} {"Avg14d",9}");
        foreach (var s in new[] { current, variant })
        {
            Output.WriteLine($"{s.ScenarioName,-26} {s.AvgExcessReturn30d,9:+0.00%;-0.00%} {s.MedianExcessReturn30d,9:+0.00%;-0.00%} {s.HitRate,8:P1} {s.AvgExcessReturn14d,9:+0.00%;-0.00%}");
        }

        Assert.True(current.WeeksWithData > 0);
    }

    private static double? Deduplicated(ScoredStock stock)
    {
        if (stock.ConvictionScore is not double conviction) return null;
        var pillars = stock.FourPillar?.Pillars;
        if (pillars is null || pillars.Count <= RelativePositioningIndex) return conviction;

        return conviction
            + SignalMomentumWeight * PillarDelta(pillars[SignalMomentumIndex], SignalMomentumDuplicates)
            + RelativePositioningWeight * PillarDelta(pillars[RelativePositioningIndex], RelativePositioningDuplicates);
    }

    private static double PillarDelta(ScoreDimension pillar, HashSet<string> duplicates)
    {
        double totalSubWeight = pillar.SubScores.Sum(s => s.Weight);
        if (totalSubWeight <= 0) return 0;

        double delta = 0;
        foreach (var sub in pillar.SubScores)
        {
            delta += sub.Weight / totalSubWeight * SubPillarDelta(sub, duplicates);
        }

        return delta;
    }

    private static double SubPillarDelta(ScoreDimension sub, HashSet<string> duplicates)
    {
        var scored = sub.SubScores.Where(l => l.Score.HasValue && l.Weight > 0).ToList();
        double total = scored.Sum(l => l.Weight);
        var kept = scored.Where(l => !duplicates.Contains(l.Name)).ToList();
        double keptTotal = kept.Sum(l => l.Weight);

        if (total <= 0 || keptTotal <= 0 || kept.Count == scored.Count) return 0;

        double before = scored.Sum(l => l.Weight * l.Score!.Value) / total;
        double after = kept.Sum(l => l.Weight * l.Score!.Value) / keptTotal;
        return after - before;
    }

    private async Task<Models.ScenarioSummary> Run(Func<ScoredStock, double?> criterion, string name)
    {
        var startDate = DataAvailability.EarliestStartDate(AllSources);
        var engine = new BacktestEngine(new BacktestQueryService(Fixture.Factory));
        return await engine.RunWeeklyBacktest(
            startDate, EndDate, TopN, criterion, name,
            msg => Output.WriteLine(msg), CancellationToken.None);
    }
}
