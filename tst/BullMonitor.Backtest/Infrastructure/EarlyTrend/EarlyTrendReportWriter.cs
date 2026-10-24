using System.Globalization;
using System.Text;

namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

internal sealed record EvaluatedMode(string Label, BucketEvaluator Evaluator, IReadOnlyList<(string Name, byte[] Predicted)> Predictions);

internal static class EarlyTrendReportWriter
{
    private const int TopRows = 12;

    private static readonly string OutputDirectory = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "BacktestResults", "EarlyTrend"));

    private static readonly string[] PeriodNames = ["train (<2025)", "test (>=2025)"];

    internal static string Write(ObservationSet set, int variantCount, IReadOnlyList<EvaluatedMode> modes)
    {
        Directory.CreateDirectory(OutputDirectory);
        var filePath = Path.Combine(OutputDirectory, "EarlyTrend_Summary.md");
        var csvPath = Path.Combine(OutputDirectory, "EarlyTrend_All.csv");

        var csv = new StringBuilder("Mode,Outcome,Variant,RhoTrain,RhoTest,LiftTrain,LiftTest,ExactTest,WithinOneTest,FarTest,NTest\n");
        var evaluated = new List<(EvaluatedMode Mode, int Outcome, List<(byte[] Predicted, VariantEvaluation Evaluation)> Rows)>();

        foreach (var mode in modes)
        {
            for (var outcome = 0; outcome < EarlyTrendOutcomes.Count; outcome++)
            {
                var rows = mode.Predictions
                    .Select(p => (p.Predicted, Evaluation: mode.Evaluator.Evaluate(p.Name, p.Predicted, outcome)))
                    .OrderByDescending(r => double.IsNaN(r.Evaluation.Spearman(0)) ? -1 : Math.Abs(r.Evaluation.Spearman(0)))
                    .ToList();

                foreach (var (_, e) in rows)
                {
                    csv.AppendLine(string.Create(CultureInfo.InvariantCulture,
                        $"{mode.Label},{EarlyTrendOutcomes.Name(outcome)},{e.Name},{e.Spearman(0):0.0000},{e.Spearman(1):0.0000},{e.Lift(0):0.0000},{e.Lift(1):0.0000},{e.Exact(1):0.0000},{e.WithinOne(1):0.0000},{e.Far(1):0.0000},{e.Count(1)}"));
                }

                evaluated.Add((mode, outcome, rows));
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Early trend bucket backtest (volatility-controlled)");
        sb.AppendLine();
        sb.AppendLine($"Observations: {set.Count:N0} (stock x Monday, liquid universe), Mondays: {set.Groups.Length}, variants: {variantCount}.");
        sb.AppendLine("Modes: **plain** = deciles over all stocks per Monday; **volNeutral** = deciles inside Vol60 quintiles per Monday (volatility cannot explain a score).");
        sb.AppendLine("Outcomes: Potential/Spread/Downside are raw; PotentialNorm/MeanNorm/DownsideNorm are divided by Vol60*sqrt(horizon); UpsideShare = (maxHigh-start)/(maxHigh-minLow).");
        sb.AppendLine("Rho = Spearman between predicted and actual decile. Lift = mean outcome of top predicted decile minus bottom decile. Rows are sorted by |Rho train| only (no test peeking); test is shown for confirmation.");
        sb.AppendLine("A signal counts only when Rho has the same sign and similar size in train and test. Negative Rho = inverse signal. Windows overlap, so effective sample size is far smaller than N.");
        sb.AppendLine();

        WriteConfirmed(sb, evaluated);
        WriteYearly(sb, modes);

        foreach (var (mode, outcome, rows) in evaluated)
        {
            WriteOutcome(sb, mode, outcome, rows);
        }

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
        return filePath;
    }

    private static void WriteConfirmed(
        StringBuilder sb,
        List<(EvaluatedMode Mode, int Outcome, List<(byte[] Predicted, VariantEvaluation Evaluation)> Rows)> evaluated)
    {
        sb.AppendLine("## Confirmed signals (volNeutral, same sign train/test, |Rho| >= 0.03 in both)");
        sb.AppendLine();
        sb.AppendLine("| Outcome | Variant | Rho train | Rho test | Lift test |");
        sb.AppendLine("|---|---|---:|---:|---:|");

        var any = false;
        foreach (var (mode, outcome, rows) in evaluated.Where(e => e.Mode.VolatilityNeutral()))
        {
            foreach (var (_, e) in rows.Where(r => IsConfirmed(r.Evaluation)).Take(4))
            {
                any = true;
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {EarlyTrendOutcomes.Name(outcome)} | {e.Name} | {e.Spearman(0):0.000} | {e.Spearman(1):0.000} | {EarlyTrendOutcomes.FormatValue(outcome, e.Lift(1))} |"));
            }
        }

        if (!any)
        {
            sb.AppendLine("| none | | | | |");
        }

        sb.AppendLine();
    }

    private static readonly string[] YearlyVariants =
    [
        "Ret12m1", "DistHigh52Norm", "Combo MomHigh", "Combo MomHigh+Ret52w", "Combo MomHighNorm",
        "Combo RankRise26w", "Combo RankRise39w", "Combo LaggardToLeader", "Combo EmergingLeader",
        "Combo EarlyBreakout", "Combo Everything"
    ];

    private static readonly int[] YearlyOutcomes =
    [
        (EarlyTrendOutcomes.MeanNorm * 3) + 1,
        (EarlyTrendOutcomes.MeanNorm * 3) + 2,
        (EarlyTrendOutcomes.DownsideNorm * 3) + 1,
        (EarlyTrendOutcomes.PotentialNorm * 3) + 2
    ];

    private static void WriteYearly(StringBuilder sb, IReadOnlyList<EvaluatedMode> modes)
    {
        var mode = modes.First(m => m.Evaluator.VolatilityNeutral);
        var years = Enumerable.Range(2022, 5).ToArray();

        sb.AppendLine("## Per year stability (volNeutral): Rho (lift = top minus bottom decile) per calendar year");
        sb.AppendLine("A real signal keeps its sign in most years, including 2022 (bear market). 2026 is a partial year.");
        sb.AppendLine();

        foreach (var outcome in YearlyOutcomes)
        {
            sb.AppendLine($"### {EarlyTrendOutcomes.Name(outcome)}");
            sb.AppendLine();
            sb.AppendLine("| Variant | " + string.Join(" | ", years) + " |");
            sb.AppendLine("|---|" + string.Concat(years.Select(_ => "---:|")));

            foreach (var name in YearlyVariants)
            {
                var prediction = mode.Predictions.FirstOrDefault(p => p.Name == name);
                if (prediction.Predicted is null)
                {
                    continue;
                }

                var byYear = mode.Evaluator.ByYear(prediction.Predicted, outcome);
                var cells = years.Select(year => byYear.TryGetValue(year, out var v)
                    ? string.Create(CultureInfo.InvariantCulture, $"{v.Rho:0.000} ({v.Lift:+0.00;-0.00})")
                    : "-");

                sb.AppendLine($"| {name} | {string.Join(" | ", cells)} |");
            }

            sb.AppendLine();
        }
    }

    private static bool IsConfirmed(VariantEvaluation e)
    {
        var train = e.Spearman(0);
        var test = e.Spearman(1);
        return !double.IsNaN(train) && !double.IsNaN(test)
            && Math.Sign(train) == Math.Sign(test)
            && Math.Abs(train) >= 0.03
            && Math.Abs(test) >= 0.03;
    }

    private static bool VolatilityNeutral(this EvaluatedMode mode) => mode.Evaluator.VolatilityNeutral;

    private static void WriteOutcome(
        StringBuilder sb,
        EvaluatedMode mode,
        int outcome,
        List<(byte[] Predicted, VariantEvaluation Evaluation)> rows)
    {
        sb.AppendLine($"## [{mode.Label}] {EarlyTrendOutcomes.Name(outcome)}");
        sb.AppendLine();
        sb.AppendLine("| Variant | Rho train | Rho test | Lift train | Lift test | Exact test | +-1 test | Far test |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");

        foreach (var (_, e) in rows.Take(TopRows))
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {e.Name} | {e.Spearman(0):0.000} | {e.Spearman(1):0.000} | {EarlyTrendOutcomes.FormatValue(outcome, e.Lift(0))} | {EarlyTrendOutcomes.FormatValue(outcome, e.Lift(1))} | {e.Exact(1):P1} | {e.WithinOne(1):P1} | {e.Far(1):P1} |"));
        }

        sb.AppendLine();

        var (predicted, evaluation) = rows[0];
        WriteDetail(sb, mode, predicted, evaluation, outcome);
    }

    private static void WriteDetail(StringBuilder sb, EvaluatedMode mode, byte[] predicted, VariantEvaluation evaluation, int outcome)
    {
        var labels = EarlyTrendOutcomes.AbsoluteLabels(outcome);

        for (var period = 0; period < 2; period++)
        {
            sb.AppendLine($"### [{mode.Label}] {evaluation.Name} - {EarlyTrendOutcomes.Name(outcome)} - {PeriodNames[period]}");
            sb.AppendLine();
            sb.Append("| Pred | N | P10 | P50 | P90 |");
            foreach (var label in labels)
            {
                sb.Append($" {label} |");
            }

            sb.AppendLine();
            sb.Append("|---:|---:|---:|---:|---:|");
            sb.AppendLine(string.Concat(Enumerable.Repeat("---:|", labels.Length)));

            var quantiles = mode.Evaluator.Quantiles(predicted, outcome, period);
            for (var decile = BucketEvaluator.Deciles - 1; decile >= 0; decile--)
            {
                var (p10, p50, p90, count) = quantiles[decile];
                sb.Append(string.Create(CultureInfo.InvariantCulture,
                    $"| {decile} | {count:N0} | {EarlyTrendOutcomes.FormatValue(outcome, p10)} | {EarlyTrendOutcomes.FormatValue(outcome, p50)} | {EarlyTrendOutcomes.FormatValue(outcome, p90)} |"));

                for (var bucket = 0; bucket < labels.Length; bucket++)
                {
                    var share = count == 0 ? 0 : (double)evaluation.Absolute[period, decile, bucket] / count;
                    sb.Append(string.Create(CultureInfo.InvariantCulture, $" {share:P0} |"));
                }

                sb.AppendLine();
            }

            sb.AppendLine();
        }
    }
}
