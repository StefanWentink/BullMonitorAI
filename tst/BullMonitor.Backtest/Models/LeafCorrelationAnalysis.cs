using System.Globalization;
using System.Text;
using System.Text.Json;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Backtest.Models;

/// <summary>One leaf pair and how strongly their scores move together (Pearson, -1 to +1).</summary>
internal sealed record LeafPairCorrelation(string LeafA, string LeafB, double Correlation, int Observations, double WeightA, double WeightB);

/// <summary>
/// E-33: finds leaves that carry the same underlying signal, so one idea is not weighted several times.
/// Pure calculation: no database access, so it can be unit tested.
/// </summary>
internal static class LeafCorrelationAnalysis
{
    internal const int MinimumObservations = 200;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Leaf key (Pillar.SubPillar.Leaf) to weight and score for one stock snapshot.</summary>
    internal static Dictionary<string, (double Weight, double? Score)> ExtractLeaves(StockScoreHistory snapshot)
    {
        var result = new Dictionary<string, (double, double?)>(StringComparer.Ordinal);
        Add(snapshot.FoundationBreakdown, "Foundation", result);
        Add(snapshot.CurrentSignalBreakdown, "CurrentSignal", result);
        Add(snapshot.SignalMomentumBreakdown, "SignalMomentum", result);
        Add(snapshot.RelativePositioningBreakdown, "RelativePositioning", result);
        return result;
    }

    /// <summary>All pairs with at least <see cref="MinimumObservations"/> shared observations, strongest |r| first.</summary>
    internal static IReadOnlyList<LeafPairCorrelation> Correlate(
        IReadOnlyList<Dictionary<string, (double Weight, double? Score)>> observations)
    {
        var keys = observations.SelectMany(o => o.Keys).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var weights = new double[keys.Length];
        var columns = new double?[keys.Length][];

        for (var k = 0; k < keys.Length; k++)
        {
            columns[k] = new double?[observations.Count];
            for (var i = 0; i < observations.Count; i++)
            {
                if (observations[i].TryGetValue(keys[k], out var leaf))
                {
                    columns[k][i] = leaf.Score;
                    weights[k] = leaf.Weight;
                }
            }
        }

        var pairs = new List<LeafPairCorrelation>();
        for (var a = 0; a < keys.Length; a++)
        {
            for (var b = a + 1; b < keys.Length; b++)
            {
                var (correlation, count) = Pearson(columns[a], columns[b]);
                if (correlation.HasValue && count >= MinimumObservations)
                    pairs.Add(new LeafPairCorrelation(keys[a], keys[b], correlation.Value, count, weights[a], weights[b]));
            }
        }

        return pairs.OrderByDescending(p => Math.Abs(p.Correlation)).ToList();
    }

    internal static (double? Correlation, int Count) Pearson(double?[] x, double?[] y)
    {
        double sumX = 0, sumY = 0, sumXX = 0, sumYY = 0, sumXY = 0;
        var count = 0;

        for (var i = 0; i < x.Length; i++)
        {
            if (x[i] is not { } xi || y[i] is not { } yi) continue;
            count++;
            sumX += xi;
            sumY += yi;
            sumXX += xi * xi;
            sumYY += yi * yi;
            sumXY += xi * yi;
        }

        if (count < 2) return (null, count);

        var varianceX = sumXX - sumX * sumX / count;
        var varianceY = sumYY - sumY * sumY / count;
        if (varianceX <= 1e-9 || varianceY <= 1e-9) return (null, count);

        return ((sumXY - sumX * sumY / count) / Math.Sqrt(varianceX * varianceY), count);
    }

    internal static string ToMarkdown(IReadOnlyList<LeafPairCorrelation> pairs, int observationCount, int mondayCount, double threshold)
    {
        var strong = pairs.Where(p => Math.Abs(p.Correlation) >= threshold).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("# Leaf redundancy (E-33)");
        sb.AppendLine();
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC | {mondayCount} Mondays, {observationCount} stock-weeks | {pairs.Count} leaf pairs compared | {strong.Count} with |r| >= {threshold:0.00}"));
        sb.AppendLine();
        sb.AppendLine("Pearson correlation of leaf scores (0-100) across the same stock-weeks. A high value means the two leaves mostly say the same thing. Combined weight is what the score pays for that one idea.");
        sb.AppendLine();
        sb.AppendLine("| Leaf A | Leaf B | r | N | Weight A | Weight B | Combined weight |");
        sb.AppendLine("|--------|--------|---|---|----------|----------|-----------------|");
        foreach (var p in strong.Take(100))
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {p.LeafA} | {p.LeafB} | {p.Correlation:+0.00;-0.00} | {p.Observations} | {p.WeightA:0.###} | {p.WeightB:0.###} | {p.WeightA + p.WeightB:0.###} |"));
        }

        sb.AppendLine();
        sb.AppendLine("## Leaves that appear most often in strong pairs");
        sb.AppendLine();
        sb.AppendLine("| Leaf | Strong partners | Weight |");
        sb.AppendLine("|------|-----------------|--------|");
        var counts = strong
            .SelectMany(p => new[] { (Leaf: p.LeafA, Weight: p.WeightA), (Leaf: p.LeafB, Weight: p.WeightB) })
            .GroupBy(x => x.Leaf)
            .Select(g => (Leaf: g.Key, Count: g.Count(), Weight: g.First().Weight))
            .OrderByDescending(x => x.Count)
            .Take(25);
        foreach (var (leaf, count, weight) in counts)
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {leaf} | {count} | {weight:0.###} |"));

        return sb.ToString();
    }

    private static void Add(string? json, string pillarName, Dictionary<string, (double, double?)> result)
    {
        if (string.IsNullOrWhiteSpace(json)) return;

        ScoreDimension? pillar;
        try { pillar = JsonSerializer.Deserialize<ScoreDimension>(json, JsonOptions); }
        catch (JsonException) { return; }

        if (pillar?.SubScores is null) return;

        foreach (var subPillar in pillar.SubScores)
        {
            if (subPillar.SubScores is null) continue;
            foreach (var leaf in subPillar.SubScores)
                result[$"{pillarName}.{subPillar.Name}.{leaf.Name}"] = (leaf.Weight, leaf.Score);
        }
    }
}
