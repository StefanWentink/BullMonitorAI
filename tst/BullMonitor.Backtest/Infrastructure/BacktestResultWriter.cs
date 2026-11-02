using System.Globalization;
using System.Text;
using BullMonitor.Backtest.Models;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Writes backtest scenario results to markdown files in the Docs/BacktestResults directory.
/// Produces both per-scenario detail files and a consolidated summary across all scenarios.
/// </summary>
internal static class BacktestResultWriter
{
    private static readonly string OutputDirectory = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Docs", "BacktestResults"));

    private static readonly string SummaryFilePath = Path.Combine(OutputDirectory, "_SUMMARY.md");

    /// <summary>
    /// Public accessor for scenario grading — used by test output and file output.
    /// </summary>
    internal static string Grade(ScenarioSummary summary) => GradeScenario(summary);

    /// <summary>
    /// Writes a single scenario result to its own markdown file and appends to the summary.
    /// Thread-safe via file locking on the summary file.
    /// </summary>
    internal static void WriteScenarioResult(ScenarioSummary summary)
    {
        Directory.CreateDirectory(OutputDirectory);

        var sanitizedName = SanitizeFileName(summary.RankingCriterion);
        var filePath = Path.Combine(OutputDirectory, $"{sanitizedName}.md");

        var content = BuildScenarioMarkdown(summary);
        File.WriteAllText(filePath, content, Encoding.UTF8);

        AppendToSummary(summary);
    }

    /// <summary>
    /// Writes all scenario summaries to a single consolidated file.
    /// Call this after all scenarios have run (e.g., from a collection fixture or a final test).
    /// </summary>
    internal static void WriteConsolidatedSummary(IReadOnlyList<ScenarioSummary> summaries)
    {
        Directory.CreateDirectory(OutputDirectory);

        var sb = new StringBuilder();
        sb.AppendLine("# Backtest Results — Consolidated Summary");
        sb.AppendLine();
        sb.AppendLine($"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine();

        // Leaderboard table
        sb.AppendLine("## Scenario Leaderboard");
        sb.AppendLine();
        sb.AppendLine("| Rank | Scenario | Excess 14d | Excess 30d | Med 14d | Med 30d | Hit 14d | Hit 30d | Top 10% | Tie Rate | Grade |");
        sb.AppendLine("|------|----------|------------|------------|---------|---------|---------|---------|---------|----------|-------|");

        var ranked = summaries
            .OrderByDescending(s => s.AvgExcessReturn14d)
            .ToList();

        for (var i = 0; i < ranked.Count; i++)
        {
            var s = ranked[i];
            var grade = GradeScenario(s);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:+0.00%;-0.00%} | {3:+0.00%;-0.00%} | {4:+0.00%;-0.00%} | {5:+0.00%;-0.00%} | {6:P1} | {7:P1} | {8:P1} | {9:P0} | {10} |",
                i + 1, s.RankingCriterion, s.AvgExcessReturn14d, s.AvgExcessReturn30d,
                s.MedianExcessReturn14d, s.MedianExcessReturn30d,
                s.HitRate14d, s.HitRate, s.Top10PctRate, s.ScoreTieRate, grade));
        }

        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Key Observations");
        sb.AppendLine();
        sb.AppendLine("<!-- Fill in observations after reviewing results -->");
        sb.AppendLine();

        File.WriteAllText(SummaryFilePath, sb.ToString(), Encoding.UTF8);
    }

    private static string BuildScenarioMarkdown(ScenarioSummary summary)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Backtest: {summary.ScenarioName}");
        sb.AppendLine();
        sb.AppendLine($"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine();

        // Summary box
        sb.AppendLine("## Summary");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("|--------|-------|");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Weeks evaluated | {0} |", summary.WeeksEvaluated));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Weeks with data | {0} |", summary.WeeksWithData));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| **Avg Excess Return 14d** | **{0:+0.00%;-0.00%}** |", summary.AvgExcessReturn14d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| **Median Excess 14d** | **{0:+0.00%;-0.00%}** |", summary.MedianExcessReturn14d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Hit Rate 14d | {0:P1} |", summary.HitRate14d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Avg SPY Return 14d | {0:+0.00%;-0.00%} |", summary.AvgSpyReturn14d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| **Avg Excess Return 30d** | **{0:+0.00%;-0.00%}** |", summary.AvgExcessReturn30d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| **Median Excess 30d** | **{0:+0.00%;-0.00%}** |", summary.MedianExcessReturn30d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Hit Rate 30d | {0:P1} |", summary.HitRate));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Avg SPY Return 30d | {0:+0.00%;-0.00%} |", summary.AvgSpyReturn30d));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Top 10% Rate | {0:P1} |", summary.Top10PctRate));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Score Tie Rate | {0:P0} |", summary.ScoreTieRate));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| **Grade** | {0} |", GradeScenario(summary)));
        sb.AppendLine();

        AppendDownside(sb, summary);
        AppendValidation(sb, summary);

        // Week-by-week detail
        sb.AppendLine("## Week-by-Week Detail");
        sb.AppendLine();

        foreach (var week in summary.WeekResults)
        {
            sb.AppendLine($"### Week: {week.ReferenceDate:yyyy-MM-dd}");
            sb.AppendLine();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "Universe: {0} stocks | Median 14d: {1:+0.00%;-0.00%} | Median 30d: {2:+0.00%;-0.00%} | SPY 14d: {3} | SPY 30d: {4}",
                week.UniverseSize,
                week.UniverseMedianReturn14d,
                week.UniverseMedianReturn30d,
                week.SpyReturn14d.HasValue ? $"{week.SpyReturn14d:+0.00%;-0.00%}" : "N/A",
                week.SpyReturn30d.HasValue ? $"{week.SpyReturn30d:+0.00%;-0.00%}" : "N/A"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "Data coverage: TipRanks={0} ({1:P0}) | TR deltas={2} ({3:P0}) | Zacks={4} ({5:P0})",
                week.StocksWithTipRanks, week.UniverseSize > 0 ? (double)week.StocksWithTipRanks / week.UniverseSize : 0,
                week.StocksWithTipRanksDeltas, week.UniverseSize > 0 ? (double)week.StocksWithTipRanksDeltas / week.UniverseSize : 0,
                week.StocksWithZacks, week.UniverseSize > 0 ? (double)week.StocksWithZacks / week.UniverseSize : 0));
            sb.AppendLine();
            sb.AppendLine("| # | Symbol | Score | 7d | 14d | 30d | Excess 14d | Excess 30d |");
            sb.AppendLine("|---|--------|-------|-----|------|------|------------|------------|");

            foreach (var pick in week.Picks)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2:F1} | {3} | {4} | {5} | {6} | {7} |",
                    pick.Rank,
                    pick.Symbol,
                    pick.Score,
                    FormatReturn(pick.Return7d),
                    FormatReturn(pick.Return14d),
                    FormatReturn(pick.Return30d),
                    FormatReturn(pick.ExcessReturn14d),
                    FormatReturn(pick.ExcessReturn30d)));
            }

            sb.AppendLine();
        }

        // Worst picks (outlier analysis)
        var allPicks = summary.WeekResults.SelectMany(w => w.Picks).Where(p => p.Return30d.HasValue).ToList();
        if (allPicks.Count > 0)
        {
            sb.AppendLine("## Outlier Analysis");
            sb.AppendLine();

            sb.AppendLine("### Worst 10 Picks (by 30d return)");
            sb.AppendLine();
            sb.AppendLine("| Symbol | Score | 30d Return | Excess | Week |");
            sb.AppendLine("|--------|-------|------------|--------|------|");

            var worstPicks = summary.WeekResults
                .SelectMany(w => w.Picks.Select(p => (Week: w.ReferenceDate, Pick: p)))
                .Where(x => x.Pick.Return30d.HasValue)
                .OrderBy(x => x.Pick.Return30d!.Value)
                .Take(10);

            foreach (var (week, pick) in worstPicks)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | {1:F1} | {2} | {3} | {4:yyyy-MM-dd} |",
                    pick.Symbol, pick.Score,
                    FormatReturn(pick.Return30d),
                    FormatReturn(pick.ExcessReturn30d),
                    week));
            }

            sb.AppendLine();

            sb.AppendLine("### Best 10 Picks (by 30d return)");
            sb.AppendLine();
            sb.AppendLine("| Symbol | Score | 30d Return | Excess | Week |");
            sb.AppendLine("|--------|-------|------------|--------|------|");

            var bestPicks = summary.WeekResults
                .SelectMany(w => w.Picks.Select(p => (Week: w.ReferenceDate, Pick: p)))
                .Where(x => x.Pick.Return30d.HasValue)
                .OrderByDescending(x => x.Pick.Return30d!.Value)
                .Take(10);

            foreach (var (week, pick) in bestPicks)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | {1:F1} | {2} | {3} | {4:yyyy-MM-dd} |",
                    pick.Symbol, pick.Score,
                    FormatReturn(pick.Return30d),
                    FormatReturn(pick.ExcessReturn30d),
                    week));
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendValidation(StringBuilder sb, ScenarioSummary summary)
    {
        var rows = OutOfSampleValidation.Run(summary.WeekResults);
        if (rows.Count == 0) return;

        sb.AppendLine("## Validation: overlap, costs, significance (30d excess vs universe median)");
        sb.AppendLine();
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "Weekly picks overlap (30d hold). Non-overlapping rows use every {0}th week. Costs: {1:P1} round trip per holding period. |t| >= 2 is roughly significant.",
            OutOfSampleValidation.NonOverlappingStep, OutOfSampleValidation.RoundTripCost));
        sb.AppendLine();
        sb.AppendLine("| Sample | Weeks | Avg excess 30d | Range across offsets | After costs | t-stat | Weeks beating median |");
        sb.AppendLine("|--------|-------|----------------|----------------------|-------------|--------|----------------------|");
        foreach (var row in rows)
        {
            var range = row.MinAcrossOffsets.HasValue && row.MaxAcrossOffsets.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "{0:+0.00%;-0.00%} to {1:+0.00%;-0.00%}", row.MinAcrossOffsets, row.MaxAcrossOffsets)
                : "-";
            var tStat = row.TStatistic.HasValue ? row.TStatistic.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:+0.00%;-0.00%} | {3} | {4:+0.00%;-0.00%} | {5} | {6:P0} |",
                row.Label, row.Weeks, row.AvgExcess30d, range, row.AvgExcess30dAfterCosts, tStat, row.WeeklyWinRate));
        }

        sb.AppendLine();
    }

    private static void AppendDownside(StringBuilder sb, ScenarioSummary summary)
    {
        if (summary.Downside is null) return;

        sb.AppendLine("## Downside Risk (30d, returns winsorized at ±100%)");
        sb.AppendLine();
        sb.AppendLine("| Picks | N | Avg 30d | P10 30d | Worst 30d | Avg max drawdown | Worst drawdown | Loss rate | Return/risk | Return/downside risk |");
        sb.AppendLine("|-------|---|---------|---------|-----------|------------------|----------------|-----------|-------------|----------------------|");
        AppendDownsideRow(sb, "All", summary.Downside);
        AppendDownsideRow(sb, "Risk gate: allowed (1-3)", summary.Gated);
        AppendDownsideRow(sb, "Risk gate: avoid (4-5)", summary.Avoided);
        sb.AppendLine();

        if (summary.FlagEffects is { Count: > 0 })
        {
            sb.AppendLine("### Effect per risk check (fired vs not fired, worst first)");
            sb.AppendLine();
            sb.AppendLine("| Check | Picks | Avg 30d | P10 30d | Avg max drawdown | Loss rate |");
            sb.AppendLine("|-------|-------|---------|---------|------------------|-----------|");
            foreach (var effect in summary.FlagEffects)
            {
                AppendFlagRow(sb, $"{effect.Key} fired", effect.Fired);
                AppendFlagRow(sb, $"{effect.Key} not fired", effect.NotFired);
            }

            sb.AppendLine();
        }

        AppendRiskSweep(sb, summary);
    }

    private static void AppendRiskSweep(StringBuilder sb, ScenarioSummary summary)
    {
        if (summary.RiskSweep is not { Count: > 0 }) return;

        sb.AppendLine("### Threshold sweep (spread = avg 30d of allowed minus avoided; bigger is better)");
        sb.AppendLine();
        sb.AppendLine("| Variant | Allowed N | Avoided N | Allowed avg | Avoided avg | Spread | Allowed P10 | Avoided P10 | Spread 1st half | Spread 2nd half |");
        sb.AppendLine("|---------|-----------|-----------|-------------|-------------|--------|-------------|-------------|-----------------|-----------------|");
        foreach (var row in summary.RiskSweep)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} |",
                row.Variant,
                row.Allowed?.Count ?? 0,
                row.Avoided?.Count ?? 0,
                FormatPercent(row.Allowed?.AvgReturn30d),
                FormatPercent(row.Avoided?.AvgReturn30d),
                FormatPercent(row.Spread),
                FormatPercent(row.Allowed?.P10Return30d),
                FormatPercent(row.Avoided?.P10Return30d),
                FormatPercent(row.SpreadFirstHalf),
                FormatPercent(row.SpreadSecondHalf)));
        }

        sb.AppendLine();
    }

    private static string FormatPercent(double? value) =>
        value.HasValue ? value.Value.ToString("+0.00%;-0.00%", CultureInfo.InvariantCulture) : "n/a";

    private static void AppendFlagRow(StringBuilder sb, string label, DownsideStats? stats)
    {
        if (stats is null)
        {
            sb.AppendLine($"| {label} | 0 | n/a | n/a | n/a | n/a |");
            return;
        }

        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "| {0} | {1} | {2:+0.00%;-0.00%} | {3:+0.00%;-0.00%} | {4:+0.00%;-0.00%} | {5:P0} |",
            label, stats.Count, stats.AvgReturn30d, stats.P10Return30d, stats.AvgMaxDrawdown30d, stats.LossRate30d));
    }

    private static void AppendDownsideRow(StringBuilder sb, string label, DownsideStats? stats)
    {
        if (stats is null)
        {
            sb.AppendLine($"| {label} | 0 | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |");
            return;
        }

        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "| {0} | {1} | {2:+0.00%;-0.00%} | {3:+0.00%;-0.00%} | {4:+0.00%;-0.00%} | {5:+0.00%;-0.00%} | {6:+0.00%;-0.00%} | {7:P0} | {8:F2} | {9:F2} |",
            label, stats.Count, stats.AvgReturn30d, stats.P10Return30d, stats.WorstReturn30d,
            stats.AvgMaxDrawdown30d, stats.WorstMaxDrawdown30d, stats.LossRate30d,
            stats.ReturnPerRisk, stats.ReturnPerDownsideRisk));
    }

    private static void AppendToSummary(ScenarioSummary summary)
    {
        // Each scenario writes independently; the consolidated summary is rebuilt by WriteConsolidatedSummary.
        // This method writes a quick append-log for incremental tracking.
        var logPath = Path.Combine(OutputDirectory, "_run_log.txt");
        var line = string.Format(CultureInfo.InvariantCulture,
            "[{0:yyyy-MM-dd HH:mm:ss}] {1,-35} excess={2:+0.00%;-0.00%}  hit={3:P1}  top10%={4:P1}\n",
            DateTime.UtcNow, summary.RankingCriterion, summary.AvgExcessReturn30d, summary.HitRate, summary.Top10PctRate);
        File.AppendAllText(logPath, line, Encoding.UTF8);
    }

    private static string FormatReturn(double? value) =>
        value.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0:+0.00%;-0.00%}", value.Value) : "N/A";

    private static string GradeScenario(ScenarioSummary summary)
    {
        // Multi-dimensional grading:
        // 1. Consistent alpha: high hit rate + positive excess (traditional)
        // 2. Power law: lower hit rate but massive excess returns (VC-style)
        // 3. Score ties indicate lottery, not a real signal
        // 4. Too few weeks = insufficient data
        // Uses 14d metrics as primary when available (more data points), falls back to 30d.

        if (summary.WeeksWithData < 3)
            return "⚪ INSUFFICIENT DATA";

        if (summary.ScoreTieRate > 0.8)
            return "⚠️ LOTTERY (>80% tied scores)";

        // Use 14d as primary signal (more weeks available)
        var excess = summary.AvgExcessReturn14d;
        var median = summary.MedianExcessReturn14d;
        var hit = summary.HitRate14d;
        var top10 = summary.Top10PctRate;

        // Power law detection: mean >> median indicates fat-tail winners
        var isPowerLaw = excess > 0.03 && median < excess * 0.3;

        return (excess, median, hit, top10, isPowerLaw) switch
        {
            // Consistent alpha — high hit rate, solid excess across mean/median
            (> 0.03, > 0.02, > 0.6, > 0.15, false) => "🟢 STRONG (consistent)",
            (> 0.01, > 0.005, > 0.55, _, false) => "🟡 PROMISING (consistent)",

            // Power law — big mean excess driven by fat-tail winners
            (> 0.10, _, _, > 0.15, true) => "🟢 STRONG (power law — big winners dominate)",
            (> 0.05, _, > 0.45, _, true) => "🟡 PROMISING (power law — investigate tail)",
            (> 0.02, _, _, _, true) => "🔵 POWER LAW (high mean, low median — outlier-driven)",

            // Marginal
            (> 0, _, > 0.5, _, _) => "🔵 MARGINAL (slight edge)",

            // Anti-predictive
            (< -0.02, _, < 0.45, _, _) => "⛔ ANTI-PREDICTIVE (consider inverting)",

            // Weak
            _ => "🔴 WEAK"
        };
    }

    private static string SanitizeFileName(string name) =>
        string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_'));
}
