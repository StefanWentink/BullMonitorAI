using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Backtest.Models;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Skip-period leaf backtest: identifies which signals predict returns AFTER skipping the
/// first 2–3 weeks of momentum drift. Signals that only work at 0-4w but die at skip-2w-to-12w
/// are trailing-price autocorrelation. Signals that survive or strengthen are genuinely predictive.
/// <para>
/// Runs 3 delta variants (1w, 2w, 3w lookback) to find the optimal change-detection window.
/// </para>
/// <para>
/// Output: CSV + markdown comparing standard vs skip-period spreads per leaf.
/// </para>
/// </summary>
[Collection("Backtest")]
public sealed class SkipPeriodLeafBacktestScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private static readonly DateOnly StartDate = new(2025, 1, 27);

    private static DateOnly GetEndDate(int forwardWeeks)
        => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-forwardWeeks * 7 - 2);

    /// <summary>
    /// Main scenario: 4-week delta lookback (matches original leaf backtest for comparison).
    /// </summary>
    [Fact(DisplayName = "Skip-Period: 4-week delta")]
    public async Task SkipPeriod_Delta4w()
    {
        await RunAndReport(deltaWeeks: 4, "Delta4w");
    }

    /// <summary>
    /// 1-week delta: most sensitive to rapid signal changes.
    /// </summary>
    [Fact(DisplayName = "Skip-Period: 1-week delta")]
    public async Task SkipPeriod_Delta1w()
    {
        await RunAndReport(deltaWeeks: 1, "Delta1w");
    }

    /// <summary>
    /// 2-week delta: balanced sensitivity.
    /// </summary>
    [Fact(DisplayName = "Skip-Period: 2-week delta")]
    public async Task SkipPeriod_Delta2w()
    {
        await RunAndReport(deltaWeeks: 2, "Delta2w");
    }

    /// <summary>
    /// 3-week delta: captures slower-developing inflections.
    /// </summary>
    [Fact(DisplayName = "Skip-Period: 3-week delta")]
    public async Task SkipPeriod_Delta3w()
    {
        await RunAndReport(deltaWeeks: 3, "Delta3w");
    }

    private async Task RunAndReport(int deltaWeeks, string label)
    {
        var queryService = new SkipPeriodQueryService(Fixture.Factory);
        var engine = new SkipPeriodLeafBacktestEngine(queryService);

        var endDate = GetEndDate(forwardWeeks: 12);

        Output.WriteLine($"Skip-Period Leaf Backtest [{label}]: {StartDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}");
        Output.WriteLine($"  Delta lookback: {deltaWeeks} week(s)");
        Output.WriteLine("");

        var (observationCount, results) = await engine.RunAsync(
            StartDate, endDate, deltaWeeks,
            output: msg => Output.WriteLine(msg),
            cancellationToken: CancellationToken.None);

        // Write results to file
        var outputDir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "BacktestResults", "SkipPeriod");
        Directory.CreateDirectory(outputDir);

        WriteCsv(results, Path.Combine(outputDir, $"SkipPeriod_{label}_Quintiles.csv"));
        var mdPath = WriteMarkdown(results, observationCount, deltaWeeks, Path.Combine(outputDir, $"SkipPeriod_{label}_Summary.md"));

        Output.WriteLine($"\nResults written to: {outputDir}");
        Output.WriteLine("");

        // Print the key comparison: which signals GAIN predictive power with skip?
        PrintComparisonSummary(results, "Level");
        PrintComparisonSummary(results, $"Delta{deltaWeeks}w");
    }

    private void PrintComparisonSummary(IReadOnlyList<LeafQuintileResult> results, string signalType)
    {
        Output.WriteLine($"═══ {signalType} signals: Standard vs Skip-Period Spread Comparison ═══");
        Output.WriteLine($"{"Leaf",-35} {"0-4w",8} {"0-12w",8} {"S2-8w",8} {"S2-12w",8} {"S3-12w",8} {"D1Hit",6} {"Q1Hit",6} {"Verdict",-18}");
        Output.WriteLine(new string('─', 120));

        var byLeaf = results
            .Where(r => r.SignalType == signalType && r.Spread.HasValue)
            .GroupBy(r => r.LeafName)
            .Where(g => g.Count() >= 4) // Need at least standard + skip horizons
            .OrderByDescending(g =>
            {
                var skip2to12 = g.FirstOrDefault(r => r.HorizonWeeks == 212)?.Spread ?? 0;
                var std4w = g.FirstOrDefault(r => r.HorizonWeeks == 4)?.Spread ?? 0;
                return skip2to12 - std4w; // Rank by how much BETTER the signal is at skip vs standard
            })
            .Take(30);

        foreach (var group in byLeaf)
        {
            var std4w = group.FirstOrDefault(r => r.HorizonWeeks == 4)?.Spread;
            var std12w = group.FirstOrDefault(r => r.HorizonWeeks == 12)?.Spread;
            var skip2to8 = group.FirstOrDefault(r => r.HorizonWeeks == 28)?.Spread;
            var skip2to12 = group.FirstOrDefault(r => r.HorizonWeeks == 212)?.Spread;
            var skip3to12 = group.FirstOrDefault(r => r.HorizonWeeks == 312)?.Spread;

            // Use skip2to12 horizon for hit rates (most meaningful for breakout detection)
            var skip2to12Result = group.FirstOrDefault(r => r.HorizonWeeks == 212);
            var d1Hit = skip2to12Result?.D1HitRate;
            var q1Hit = skip2to12Result?.Q1HitRate;

            var verdict = ClassifySignal(std4w, std12w, skip2to12);
            var pillar = group.First().PillarName;

            Output.WriteLine($"  {group.Key,-33} {Fmt(std4w),8} {Fmt(std12w),8} {Fmt(skip2to8),8} {Fmt(skip2to12),8} {Fmt(skip3to12),8} {FmtPct(d1Hit),6} {FmtPct(q1Hit),6} {verdict,-18} [{pillar}]");
        }

        Output.WriteLine("");
    }

    private static string ClassifySignal(double? std4w, double? std12w, double? skip2to12)
    {
        if (!std4w.HasValue || !skip2to12.HasValue) return "insufficient";

        var s4 = std4w.Value;
        var s12 = skip2to12.Value;

        // Signal that works at skip-period = genuinely predictive
        if (s12 > 0.005 && s12 > s4 * 0.5) return "✅ PREDICTIVE";
        // Signal that works at 0-4w but dies at skip = autocorrelation
        if (s4 > 0.005 && s12 < 0.002) return "⚠️ AUTOCORRELATION";
        // Signal that works at both = momentum factor (use with caution)
        if (s4 > 0.005 && s12 > 0.002) return "🔄 MOMENTUM";
        // Signal that doesn't work at either = noise
        if (s4 < 0.002 && s12 < 0.002) return "❌ NOISE";
        // Negative spread = inverse signal
        if (s12 < -0.005) return "🔻 CONTRARIAN";

        return "—";
    }

    private static string Fmt(double? value)
        => value.HasValue ? $"{value.Value * 100:+0.00;-0.00}%" : "  N/A  ";

    private static string FmtPct(double? value)
        => value.HasValue ? $"{value.Value * 100:0}%" : " N/A";

    private static void WriteCsv(IReadOnlyList<LeafQuintileResult> results, string path)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var lines = new List<string>
        {
            "LeafName,PillarName,SubPillarName,SignalType,Weight,HorizonWeeks,ObservationCount,Q1Return,Q5Return,Spread,Monotonicity,Q1HitRate,D1Return,D10Return,D1Spread,D1HitRate,Q1,Q2,Q3,Q4,Q5"
        };

        foreach (var r in results.OrderBy(r => r.LeafName).ThenBy(r => r.SignalType).ThenBy(r => r.HorizonWeeks))
        {
            var qr = r.QuintileReturns;
            lines.Add(string.Join(",",
                r.LeafName, r.PillarName, r.SubPillarName, r.SignalType,
                r.Weight.ToString("F4", inv),
                r.HorizonWeeks,
                r.ObservationCount,
                r.Q1ExcessReturn?.ToString("F6", inv) ?? "",
                r.Q5ExcessReturn?.ToString("F6", inv) ?? "",
                r.Spread?.ToString("F6", inv) ?? "",
                r.Monotonicity.ToString("F2", inv),
                r.Q1HitRate?.ToString("F4", inv) ?? "",
                r.D1ExcessReturn?.ToString("F6", inv) ?? "",
                r.D10ExcessReturn?.ToString("F6", inv) ?? "",
                r.D1Spread?.ToString("F6", inv) ?? "",
                r.D1HitRate?.ToString("F4", inv) ?? "",
                qr.Count > 0 ? qr[0]?.ToString("F6", inv) ?? "" : "",
                qr.Count > 1 ? qr[1]?.ToString("F6", inv) ?? "" : "",
                qr.Count > 2 ? qr[2]?.ToString("F6", inv) ?? "" : "",
                qr.Count > 3 ? qr[3]?.ToString("F6", inv) ?? "" : "",
                qr.Count > 4 ? qr[4]?.ToString("F6", inv) ?? "" : ""));
        }

        File.WriteAllLines(path, lines);
    }

    private static string WriteMarkdown(IReadOnlyList<LeafQuintileResult> results, long observations, int deltaWeeks, string path)
    {
        var lines = new List<string>
        {
            "# Skip-Period Leaf Backtest Results",
            "",
            $"**Delta lookback**: {deltaWeeks} week(s)",
            $"**Total observations**: {observations:N0}",
            $"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC",
            "",
            "## Key: Signals that predict skip-period returns (genuinely forward-looking)",
            "",
            "| Leaf | Pillar | Type | 0-4w Spread | Skip-2w-to-12w Spread | Verdict | N |",
            "|------|--------|------|-------------|------------------------|---------|---|",
        };

        var byLeaf = results
            .Where(r => r.Spread.HasValue)
            .GroupBy(r => (r.LeafName, r.SignalType))
            .Where(g => g.Count() >= 4)
            .Select(g =>
            {
                var std4w = g.FirstOrDefault(r => r.HorizonWeeks == 4)?.Spread;
                var skip2to12 = g.FirstOrDefault(r => r.HorizonWeeks == 212)?.Spread;
                var n = g.First().ObservationCount;
                var verdict = ClassifySignal(std4w, g.FirstOrDefault(r => r.HorizonWeeks == 12)?.Spread, skip2to12);
                return (g.Key.LeafName, g.Key.SignalType, Pillar: g.First().PillarName, Std4w: std4w, Skip2to12: skip2to12, Verdict: verdict, N: n);
            })
            .OrderByDescending(x => x.Skip2to12 ?? -999)
            .ToList();

        foreach (var item in byLeaf.Take(50))
        {
            lines.Add($"| {item.LeafName} | {item.Pillar} | {item.SignalType} | {Fmt(item.Std4w)} | {Fmt(item.Skip2to12)} | {item.Verdict} | {item.N} |");
        }

        lines.Add("");
        lines.Add("## Interpretation");
        lines.Add("");
        lines.Add("- **✅ PREDICTIVE**: Signal predicts returns even after skipping first 2 weeks. Use in scoring engine.");
        lines.Add("- **⚠️ AUTOCORRELATION**: Signal only works at 0-4w, dies at skip. This is trailing-price contamination.");
        lines.Add("- **🔄 MOMENTUM**: Works at both. Legitimate momentum factor but partially contaminated.");
        lines.Add("- **❌ NOISE**: No predictive power at any horizon.");
        lines.Add("- **🔻 CONTRARIAN**: Negative skip spread — high signal = worse future returns.");

        File.WriteAllLines(path, lines);
        return path;
    }
}
