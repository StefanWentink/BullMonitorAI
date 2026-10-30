using BullMonitor.Backtest.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Tests every leaf individually on how well it predicts the highest price in three forward windows
/// (3–5, 7–9 and 10–15 weeks after the signal). Results go to <c>docs/BacktestResults/LeafPeak/</c>.
/// </summary>
[Collection("Backtest")]
public sealed class LeafPeakScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    [Fact(DisplayName = "Leaf peak: every leaf vs highest price at 3-5, 7-9 and 10-15 weeks")]
    public async Task LeafPeakAnalysis()
    {
        var snapshotService = new SkipPeriodQueryService(Fixture.Factory);
        var engine = new LeafPeakEngine(Fixture.Factory, snapshotService);

        var startDate = new DateOnly(2025, 1, 27);
        var endDate = LastUsableMonday(weeksForward: 15);

        Output.WriteLine($"Leaf peak backtest: {startDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}");

        var (observations, results, grids) = await engine.RunAsync(
            startDate, endDate, deltaWeeks: 4,
            output: Output.WriteLine,
            cancellationToken: CancellationToken.None);

        Assert.True(observations > 0, "No leaf observations were produced.");

        Output.WriteLine($"CSV: {LeafPeakResultWriter.WriteCsv(results)}");
        Output.WriteLine($"MD:  {LeafPeakResultWriter.WriteMarkdown(results, grids)}");

        foreach (var window in LeafPeakEngine.Windows)
        {
            Output.WriteLine("");
            Output.WriteLine($"── {window.Name} — top 10 leaves (Level) by normalised IC ──");
            foreach (var r in results
                .Where(r => r.SignalType == "Level" && r.Window == window.Name)
                .OrderByDescending(r => r.IcNorm)
                .Take(10))
            {
                Output.WriteLine($"  {r.LeafName,-35} icRaw={r.IcRaw:+0.000;-0.000}  icNorm={r.IcNorm:+0.000;-0.000} (t={r.TNorm:0.0})  icRes={r.IcResidual:+0.000;-0.000} (t={r.TResidual:0.0})  [{r.Verdict}]");
            }
        }
    }

    private static DateOnly LastUsableMonday(int weeksForward)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-weeksForward * 7);
        while (cutoff.DayOfWeek != DayOfWeek.Monday)
            cutoff = cutoff.AddDays(-1);
        return cutoff;
    }
}
