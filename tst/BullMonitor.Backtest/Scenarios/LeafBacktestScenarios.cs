using BullMonitor.Backtest.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Leaf-level backtest: for each Monday from 2025-01-27 to 12 weeks before the last available Monday,
/// extracts every leaf score (level + 4-week delta) from persisted <c>StockScoreHistory</c> breakdowns
/// and measures correlation with forward excess returns (stock − SPY) at 4/8/12 week horizons.
/// <para>
/// Uses <see cref="SkipPeriodLeafBacktestEngine"/> (unified engine) with standard horizons only.
/// Output: quintile analysis per leaf showing Q1−Q5 spread, monotonicity, and hit rate.
/// Files written to <c>docs/BacktestResults/LeafAnalysis/</c>.
/// </para>
/// </summary>
[Collection("Backtest")]
public sealed class LeafBacktestScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    /// <summary>
    /// Runs the full leaf-level backtest and writes results to CSV + markdown.
    /// </summary>
    [Fact]
    public async Task LeafQuintileAnalysis()
    {
        var queryService = new SkipPeriodQueryService(Fixture.Factory);
        var engine = new SkipPeriodLeafBacktestEngine(queryService);

        var startDate = new DateOnly(2025, 1, 27);
        var endDate = GetLastUsableMonday(weeksForward: 12);

        Output.WriteLine($"Leaf backtest: {startDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}");
        Output.WriteLine($"  Signal Mondays: ~{(endDate.DayNumber - startDate.DayNumber) / 7}");
        Output.WriteLine("");

        var (observationCount, quintileResults) = await engine.RunAsync(
            startDate, endDate, deltaWeeks: 4,
            output: msg => Output.WriteLine(msg),
            cancellationToken: CancellationToken.None);

        // Filter to standard horizons only (4w, 8w, 12w) for the leaf analysis output
        var standardResults = quintileResults
            .Where(r => r.HorizonWeeks is 4 or 8 or 12)
            .ToList();

        // Write results
        var csvPath = LeafBacktestResultWriter.WriteQuintileCsv(standardResults);
        Output.WriteLine($"Quintile CSV: {csvPath}");

        var mdPath = LeafBacktestResultWriter.WriteMarkdownSummary(standardResults);
        Output.WriteLine($"Summary MD: {mdPath}");

        // Print top-level summary
        Output.WriteLine("");
        Output.WriteLine("═══════════════════════════════════════════════════════════════");
        Output.WriteLine("  LEAF BACKTEST SUMMARY");
        Output.WriteLine("═══════════════════════════════════════════════════════════════");
        Output.WriteLine("");

        foreach (var horizon in new[] { 4, 8, 12 })
        {
            Output.WriteLine($"── {horizon}-Week Forward Horizon ──");
            Output.WriteLine("");

            // Level signals
            var levelTop = quintileResults
                .Where(r => r.HorizonWeeks == horizon && r.SignalType == "Level" && r.Spread.HasValue)
                .OrderByDescending(r => r.Spread!.Value)
                .Take(10)
                .ToList();

            if (levelTop.Count > 0)
            {
                Output.WriteLine("  Level signals (top 10 by spread):");
                foreach (var r in levelTop)
                {
                    var s = r.Spread!.Value;
                    Output.WriteLine($"    {r.LeafName,-35} spread={s * 100:+0.00;-0.00}%  mono={r.Monotonicity:P0}  Q1HR={r.Q1HitRate * 100:0}%  N={r.ObservationCount}  [{r.PillarName}/{r.SubPillarName}]");
                }
                Output.WriteLine("");
            }

            // Delta signals
            var deltaTop = quintileResults
                .Where(r => r.HorizonWeeks == horizon && r.SignalType == "Delta" && r.Spread.HasValue)
                .OrderByDescending(r => r.Spread!.Value)
                .Take(10)
                .ToList();

            if (deltaTop.Count > 0)
            {
                Output.WriteLine("  Delta signals (top 10 by spread):");
                foreach (var r in deltaTop)
                {
                    var s = r.Spread!.Value;
                    Output.WriteLine($"    {r.LeafName,-35} spread={s * 100:+0.00;-0.00}%  mono={r.Monotonicity:P0}  Q1HR={r.Q1HitRate * 100:0}%  N={r.ObservationCount}  [{r.PillarName}/{r.SubPillarName}]");
                }
                Output.WriteLine("");
            }

            // Worst signals (negative spread)
            var worst = quintileResults
                .Where(r => r.HorizonWeeks == horizon && r.SignalType == "Level" && r.Spread < 0)
                .OrderBy(r => r.Spread!.Value)
                .Take(5)
                .ToList();

            if (worst.Count > 0)
            {
                Output.WriteLine("  ⚠ Inverse signals (trim candidates):");
                foreach (var r in worst)
                {
                    var s = r.Spread!.Value;
                    Output.WriteLine($"    {r.LeafName,-35} spread={s * 100:+0.00;-0.00}%  weight={r.Weight:P0}  [{r.PillarName}/{r.SubPillarName}]");
                }
                Output.WriteLine("");
            }
        }

        // Assertions — just ensure we got data
        Assert.True(observationCount > 1000, $"Expected >1000 observations, got {observationCount}");
        Assert.True(quintileResults.Count > 50, $"Expected >50 quintile results, got {quintileResults.Count}");
    }

    /// <summary>
    /// Quick smoke test that loads a single Monday and verifies leaf extraction works.
    /// </summary>
    [Fact]
    public async Task LeafExtraction_SmokeTest()
    {
        var queryService = new SkipPeriodQueryService(Fixture.Factory);

        var monday = GetLastUsableMonday(weeksForward: 0);
        var snapshots = await queryService.LoadMondaySnapshots(monday, monday, CancellationToken.None);

        Output.WriteLine($"Monday {monday:yyyy-MM-dd}: {snapshots.Values.Sum(v => v.Count)} snapshots");

        foreach (var (date, snaps) in snapshots.OrderBy(kv => kv.Key))
        {
            Output.WriteLine($"  {date:yyyy-MM-dd}: {snaps.Count} stocks");

            // Check first stock's breakdowns
            var first = snaps.FirstOrDefault(s => s.FoundationBreakdown is not null);
            if (first is not null)
            {
                Output.WriteLine($"    Sample stock ID {first.StockId}:");
                Output.WriteLine($"      Foundation breakdown: {first.FoundationBreakdown?.Length ?? 0} chars");
                Output.WriteLine($"      CurrentSignal breakdown: {first.CurrentSignalBreakdown?.Length ?? 0} chars");
                Output.WriteLine($"      SignalMomentum breakdown: {first.SignalMomentumBreakdown?.Length ?? 0} chars");
                Output.WriteLine($"      RelativePositioning breakdown: {first.RelativePositioningBreakdown?.Length ?? 0} chars");
            }
        }

        Assert.NotEmpty(snapshots);
    }

    private static DateOnly GetLastUsableMonday(int weeksForward)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(-weeksForward * 7);
        while (cutoff.DayOfWeek != DayOfWeek.Monday)
            cutoff = cutoff.AddDays(-1);
        return cutoff;
    }
}
