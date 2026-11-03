using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Backtest.Models;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// E-33: correlation matrix across all leaves, to detect one signal being weighted several times.
/// Analysis only; changes no weights. Output: docs/BacktestResults/LeafAnalysis/leaf_correlation.md.
/// </summary>
[Collection("Backtest")]
public sealed class LeafCorrelationScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private const int MondayCount = 8;
    private const int MondaySpacingWeeks = 2;
    private const double StrongThreshold = 0.80;

    [Fact]
    public async Task LeafCorrelationMatrix()
    {
        var queryService = new SkipPeriodQueryService(Fixture.Factory);

        var last = LastMonday();
        var first = last.AddDays(-7 * MondaySpacingWeeks * (MondayCount - 1));
        var snapshots = await queryService.LoadMondaySnapshots(first, last, CancellationToken.None);

        var chosenMondays = snapshots.Keys
            .Where(m => (m.DayNumber - first.DayNumber) / 7 % MondaySpacingWeeks == 0)
            .OrderBy(m => m)
            .ToList();

        var observations = chosenMondays
            .SelectMany(m => snapshots[m])
            .Select(LeafCorrelationAnalysis.ExtractLeaves)
            .Where(o => o.Count > 0)
            .ToList();

        Output.WriteLine($"{chosenMondays.Count} Mondays, {observations.Count} stock-weeks");
        Assert.NotEmpty(observations);

        var pairs = LeafCorrelationAnalysis.Correlate(observations);
        var markdown = LeafCorrelationAnalysis.ToMarkdown(pairs, observations.Count, chosenMondays.Count, StrongThreshold);

        var directory = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "BacktestResults", "LeafAnalysis"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "leaf_correlation.md");
        await File.WriteAllTextAsync(path, markdown);

        Output.WriteLine($"{pairs.Count(p => Math.Abs(p.Correlation) >= StrongThreshold)} strong pairs. Written to {path}");
    }

    private static DateOnly LastMonday()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        while (day.DayOfWeek != DayOfWeek.Monday)
            day = day.AddDays(-1);
        return day;
    }
}
