using System.Globalization;
using System.Text;
using BullMonitor.Backtest.Models;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Writes leaf-level backtest results to CSV and markdown files for analysis.
/// </summary>
internal static class LeafBacktestResultWriter
{
    private static readonly string OutputDirectory = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "BacktestResults", "LeafAnalysis"));

    /// <summary>
    /// Writes the quintile analysis results to a CSV file sorted by spread (best predictors first).
    /// </summary>
    internal static string WriteQuintileCsv(IReadOnlyList<LeafQuintileResult> results)
    {
        Directory.CreateDirectory(OutputDirectory);
        var filePath = Path.Combine(OutputDirectory, "leaf_quintile_analysis.csv");

        var sb = new StringBuilder();
        sb.AppendLine("LeafName,PillarName,SubPillarName,SignalType,Weight,HorizonWeeks,ObservationCount," +
                       "Q1_ExcessReturn,Q2_ExcessReturn,Q3_ExcessReturn,Q4_ExcessReturn,Q5_ExcessReturn," +
                       "Spread,Monotonicity,Q1_HitRate");

        foreach (var r in results.OrderByDescending(r => r.Spread ?? 0))
        {
            var qr = r.QuintileReturns;
            sb.AppendLine(string.Join(",",
                r.LeafName,
                r.PillarName,
                r.SubPillarName,
                r.SignalType,
                Fmt(r.Weight),
                r.HorizonWeeks,
                r.ObservationCount,
                Fmt(qr.Count > 0 ? qr[0] : null),
                Fmt(qr.Count > 1 ? qr[1] : null),
                Fmt(qr.Count > 2 ? qr[2] : null),
                Fmt(qr.Count > 3 ? qr[3] : null),
                Fmt(qr.Count > 4 ? qr[4] : null),
                Fmt(r.Spread),
                Fmt(r.Monotonicity),
                Fmt(r.Q1HitRate)));
        }

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        return filePath;
    }

    /// <summary>
    /// Writes all leaf observations to a CSV file for external analysis (Excel/Python).
    /// </summary>
    internal static string WriteObservationsCsv(IReadOnlyList<LeafObservation> observations)
    {
        Directory.CreateDirectory(OutputDirectory);
        var filePath = Path.Combine(OutputDirectory, "leaf_observations.csv");

        using var writer = new StreamWriter(filePath, false, Encoding.UTF8, bufferSize: 1 << 16);
        writer.WriteLine("StockId,Symbol,ReferenceDate,LeafName,PillarName,SubPillarName,Weight," +
                         "Level,Delta,ExcessReturn4w,ExcessReturn8w,ExcessReturn12w");

        foreach (var o in observations)
        {
            writer.Write(o.StockId); writer.Write(',');
            writer.Write(EscapeCsv(o.Symbol)); writer.Write(',');
            writer.Write(o.ReferenceDate.ToString("yyyy-MM-dd")); writer.Write(',');
            writer.Write(o.LeafName); writer.Write(',');
            writer.Write(o.PillarName); writer.Write(',');
            writer.Write(o.SubPillarName); writer.Write(',');
            writer.Write(Fmt(o.Weight)); writer.Write(',');
            writer.Write(Fmt(o.Level)); writer.Write(',');
            writer.Write(Fmt(o.Delta)); writer.Write(',');
            writer.Write(Fmt(o.ExcessReturn4w)); writer.Write(',');
            writer.Write(Fmt(o.ExcessReturn8w)); writer.Write(',');
            writer.WriteLine(Fmt(o.ExcessReturn12w));
        }

        return filePath;
    }

    /// <summary>
    /// Writes a markdown summary of the top and bottom performing leaves.
    /// </summary>
    internal static string WriteMarkdownSummary(IReadOnlyList<LeafQuintileResult> results)
    {
        Directory.CreateDirectory(OutputDirectory);
        var filePath = Path.Combine(OutputDirectory, "LEAF_BACKTEST_SUMMARY.md");

        var sb = new StringBuilder();
        sb.AppendLine("# Leaf-Level Backtest Summary");
        sb.AppendLine();
        sb.AppendLine($"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine();

        foreach (var horizon in new[] { 4, 8, 12 })
        {
            foreach (var signalType in new[] { "Level", "Delta" })
            {
                var subset = results
                    .Where(r => r.HorizonWeeks == horizon && r.SignalType == signalType && r.Spread.HasValue)
                    .OrderByDescending(r => r.Spread!.Value)
                    .ToList();

                if (subset.Count == 0) continue;

                sb.AppendLine($"## {signalType} Signals — {horizon}-Week Forward Excess Return");
                sb.AppendLine();

                // Top 20 best predictors
                sb.AppendLine("### Top 20 Predictors (highest Q1−Q5 spread)");
                sb.AppendLine();
                sb.AppendLine("| Leaf | Pillar | Sub-Pillar | Weight | N | Q1 | Q5 | Spread | Mono | Q1 HR |");
                sb.AppendLine("|------|--------|------------|--------|---|----|----|--------|------|-------|");

                foreach (var r in subset.Take(20))
                {
                    sb.AppendLine($"| {r.LeafName} | {r.PillarName} | {r.SubPillarName} | {r.Weight:P0} " +
                                  $"| {r.ObservationCount} | {Pct(r.Q1ExcessReturn)} | {Pct(r.Q5ExcessReturn)} " +
                                  $"| {Pct(r.Spread)} | {r.Monotonicity:P0} | {Pct(r.Q1HitRate)} |");
                }

                sb.AppendLine();

                // Bottom 10 worst predictors (inverse signal)
                var worst = subset.TakeLast(10).Reverse().ToList();
                if (worst.Any(w => w.Spread < 0))
                {
                    sb.AppendLine("### Bottom 10 Inverse Predictors (negative spread — consider removing or inverting)");
                    sb.AppendLine();
                    sb.AppendLine("| Leaf | Pillar | Sub-Pillar | Weight | N | Q1 | Q5 | Spread | Mono |");
                    sb.AppendLine("|------|--------|------------|--------|---|----|----|--------|------|");

                    foreach (var r in worst.Where(w => w.Spread < 0))
                    {
                        sb.AppendLine($"| {r.LeafName} | {r.PillarName} | {r.SubPillarName} | {r.Weight:P0} " +
                                      $"| {r.ObservationCount} | {Pct(r.Q1ExcessReturn)} | {Pct(r.Q5ExcessReturn)} " +
                                      $"| {Pct(r.Spread)} | {r.Monotonicity:P0} |");
                    }

                    sb.AppendLine();
                }
            }
        }

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        return filePath;
    }

    private static string Fmt(double? value) =>
        value.HasValue ? value.Value.ToString("F6", CultureInfo.InvariantCulture) : "";

    private static string Pct(double? value) =>
        value.HasValue ? $"{value.Value * 100:+0.00;-0.00;0.00}%" : "–";

    private static string EscapeCsv(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
