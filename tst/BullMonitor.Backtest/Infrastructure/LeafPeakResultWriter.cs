using System.Globalization;
using System.Text;

namespace BullMonitor.Backtest.Infrastructure;

internal static class LeafPeakResultWriter
{
    private static string OutputDirectory()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, ".git")))
            dir = Path.GetDirectoryName(dir);
        var path = Path.Combine(dir ?? AppContext.BaseDirectory, "docs", "BacktestResults", "LeafPeak");
        Directory.CreateDirectory(path);
        return path;
    }

    private static string F(double v, string format = "0.0000") =>
        double.IsNaN(v) ? "" : v.ToString(format, CultureInfo.InvariantCulture);

    internal static string WriteCsv(IReadOnlyList<LeafPeakResult> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Leaf,Pillar,SubPillar,Weight,Signal,Window,Weeks,MeanStocks,IcRaw,TRaw,IcNorm,TNorm,WeeksPositiveNorm,IcResidual,TResidual,IcDrawdown,TDrawdown,TopPeakDiff,TopHitDiff,CorrMomentum,CorrVolatility,Coverage,PositivePeriods,EvaluatedPeriods,WindowsAgreeing,Verdict");
        foreach (var r in results.OrderBy(r => r.Window).ThenBy(r => r.SignalType).ThenByDescending(r => r.IcNorm))
        {
            sb.AppendLine(string.Join(',',
                r.LeafKey, r.PillarName, r.SubPillarName, F(r.Weight, "0.00"), r.SignalType, r.Window, r.Weeks,
                F(r.MeanStocks, "0"), F(r.IcRaw), F(r.TRaw, "0.00"), F(r.IcNorm), F(r.TNorm, "0.00"),
                F(r.ShareWeeksPositiveNorm, "0.00"), F(r.IcResidual), F(r.TResidual, "0.00"),
                F(r.IcDrawdown), F(r.TDrawdown, "0.00"), F(r.TopPeakDiff),
                F(r.TopHitDiff), F(r.CorrMomentum, "0.00"), F(r.CorrVolatility, "0.00"),
                F(r.Coverage, "0.00"), r.PositivePeriods, r.EvaluatedPeriods, r.WindowsAgreeing, r.Verdict));
        }

        var path = Path.Combine(OutputDirectory(), "leaf_peak_analysis.csv");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    internal static string WriteMarkdown(IReadOnlyList<LeafPeakResult> results, IReadOnlyList<LeafGridResult> grids)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Leaf peak analysis");
        sb.AppendLine();
        sb.AppendLine("Weekly cross-sectional rank IC against the excess peak price (vs SPY). Norm = volatility-neutral; Residual = after removing 12m-1m momentum and 60d volatility.");
        sb.AppendLine();

        foreach (var window in LeafPeakEngine.Windows)
        {
            foreach (var signal in new[] { "Level", "Delta" })
            {
                var rows = results.Where(r => r.Window == window.Name && r.SignalType == signal).ToList();
                sb.AppendLine($"## {window.Name} — {signal}");
                sb.AppendLine();
                sb.AppendLine("| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (var r in rows.OrderByDescending(r => r.IcNorm).Take(25))
                    sb.AppendLine($"| {r.LeafKey} | {r.Weeks} | {F(r.IcRaw, "+0.000;-0.000")} | {F(r.IcNorm, "+0.000;-0.000")} | {F(r.TNorm, "0.0")} | {F(r.IcResidual, "+0.000;-0.000")} | {F(r.TResidual, "0.0")} | {F(r.IcDrawdown, "+0.000;-0.000")} | {F(r.Coverage, "0.00")} | {r.PositivePeriods}/{r.EvaluatedPeriods} | {r.WindowsAgreeing} | {r.Verdict} |");
                sb.AppendLine();
            }
        }

        sb.AppendLine("## Level × Delta grids (strong leaves)");
        sb.AppendLine();
        var strong = results.Where(r => r.Verdict == "Sterk").Select(r => (r.LeafKey, r.Window)).ToHashSet();
        foreach (var g in grids.Where(g => strong.Contains((g.LeafKey, g.Window))).OrderBy(g => g.Window).ThenBy(g => g.LeafKey))
        {
            sb.AppendLine($"### {g.LeafKey} — {g.Window}");
            sb.AppendLine();
            sb.AppendLine("| Level \\ Delta | Low | Mid | High |");
            sb.AppendLine("|---|---|---|---|");
            var names = new[] { "Low", "Mid", "High" };
            for (var l = 0; l < 3; l++)
                sb.AppendLine($"| {names[l]} | {F(g.Mean[l * 3], "+0.00;-0.00")} | {F(g.Mean[l * 3 + 1], "+0.00;-0.00")} | {F(g.Mean[l * 3 + 2], "+0.00;-0.00")} |");
            sb.AppendLine();
        }

        var path = Path.Combine(OutputDirectory(), "leaf_peak_analysis.md");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
