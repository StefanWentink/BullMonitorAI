using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Backtest.Infrastructure.EarlyTrend;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Fast bucket backtest for early-trend candidates. Each variant ranks all stocks per Monday into deciles;
/// the actual outcome (highest high / lowest low / range in wk3-5, wk6-10, wk10-15, plus volatility-free variants)
/// is bucketed the same way. Runs a plain mode and a volatility-neutral mode (deciles inside Vol60 quintiles).
/// The prices are loaded once and cached on disk, so re-runs only cost seconds.
/// Delete <see cref="EarlyTrendDataLoader.CachePath"/> to force a rebuild.
/// </summary>
[Collection("Backtest")]
public sealed class EarlyTrendBucketScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    [Fact(DisplayName = "EarlyTrend: bucket calibration of all variants")]
    public async Task EarlyTrend_BucketCalibration()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var set = await new EarlyTrendDataLoader(Fixture.Factory).LoadAsync(CancellationToken.None);
        Output.WriteLine($"Loaded {set.Count:N0} observations in {watch.Elapsed.TotalSeconds:0.0}s");

        set.EnsureRanks();
        var variants = EarlyTrendVariants.All;
        var scores = variants.Select(variant => (variant.Name, Score: variant.Score(set))).ToList();

        var modes = new List<EvaluatedMode>();
        foreach (var neutral in new[] { false, true })
        {
            var evaluator = new BucketEvaluator(set, neutral);
            var predictions = scores
                .Select(s => (s.Name, Predicted: evaluator.AssignDeciles(s.Score, 1, 0)))
                .ToList();

            modes.Add(new EvaluatedMode(neutral ? "volNeutral" : "plain", evaluator, predictions));
        }

        var path = EarlyTrendReportWriter.Write(set, variants.Count, modes);
        Output.WriteLine($"Report: {path}");
        Output.WriteLine($"Total {watch.Elapsed.TotalSeconds:0.0}s");

        Assert.True(set.Count > 1000, "Too few observations; check the price data.");
    }
}
