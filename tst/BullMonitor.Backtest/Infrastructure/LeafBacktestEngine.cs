using System.Text.Json;
using BullMonitor.Backtest.Models;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Orchestrates leaf-level backtesting using persisted <see cref="StockScoreHistory"/> snapshots.
/// For each Monday, extracts all leaf scores from the serialized breakdown JSONs, computes
/// 4-week deltas, and correlates with forward excess returns at 4/8/12 week horizons.
/// <para>
/// Memory-efficient: accumulates compact (signal, return) tuples per leaf instead of
/// materializing full observation records for all 40M+ data points.
/// </para>
/// </summary>
internal sealed class LeafBacktestEngine(LeafBacktestQueryService QueryService)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Compact data point for quintile computation — 40 bytes vs ~300 for LeafObservation.</summary>
    private readonly record struct DataPoint(double Signal, double Return4w, double Return8w, double Return12w);

    /// <summary>Metadata for a leaf, captured once from the first observation.</summary>
    private sealed record LeafMeta(string PillarName, string SubPillarName, double Weight);

    /// <summary>
    /// Runs the full leaf-level backtest and returns per-leaf quintile analysis.
    /// </summary>
    internal async Task<(long ObservationCount, IReadOnlyList<LeafQuintileResult> QuintileResults)> RunAsync(
        DateOnly startDate,
        DateOnly endDate,
        Action<string> output,
        CancellationToken cancellationToken)
    {
        output($"Loading Monday snapshots from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}...");

        var lookbackStart = startDate.AddDays(-35);
        var allSnapshots = await QueryService.LoadMondaySnapshots(lookbackStart, endDate, cancellationToken);
        output($"  Loaded {allSnapshots.Values.Sum(v => v.Count)} snapshots across {allSnapshots.Count} Mondays");

        var signalMondays = allSnapshots.Keys
            .Where(m => m >= startDate && m <= endDate)
            .OrderBy(m => m)
            .ToList();

        output($"  Signal Mondays: {signalMondays.Count} ({signalMondays.FirstOrDefault():yyyy-MM-dd} to {signalMondays.LastOrDefault():yyyy-MM-dd})");

        output("Loading forward prices...");
        var forwardPrices = await QueryService.LoadForwardPricesForMondays(signalMondays, cancellationToken);
        var spyPrices = await QueryService.LoadSpyForwardPricesForMondays(signalMondays, cancellationToken);
        output("  Forward prices loaded.");

        // Accumulate per-leaf: separate buckets for level and delta signals
        // Key = leaf name (e.g. "Momentum12M")
        var levelData = new Dictionary<string, List<DataPoint>>(StringComparer.Ordinal);
        var deltaData = new Dictionary<string, List<DataPoint>>(StringComparer.Ordinal);
        var leafMeta = new Dictionary<string, LeafMeta>(StringComparer.Ordinal);
        long observationCount = 0;

        output("Extracting leaf data...");

        // Build prior snapshot lookup (StockId → leaves) per Monday to avoid repeated FirstOrDefault
        var priorLeafCache = new Dictionary<DateOnly, Dictionary<int, Dictionary<string, LeafInfo>>>();

        foreach (var monday in signalMondays)
        {
            if (!allSnapshots.TryGetValue(monday, out var currentSnapshots) || currentSnapshots.Count == 0)
                continue;

            var priorMonday = monday.AddDays(-28);
            var priorSnapshots = FindClosestMonday(allSnapshots, priorMonday);

            // Build StockId → leaves lookup for prior week (cached)
            Dictionary<int, Dictionary<string, LeafInfo>>? priorByStock = null;
            if (priorSnapshots is not null)
            {
                var priorKey = priorSnapshots == allSnapshots.GetValueOrDefault(priorMonday) ? priorMonday : monday.AddDays(-28);
                if (!priorLeafCache.TryGetValue(priorKey, out priorByStock))
                {
                    priorByStock = new Dictionary<int, Dictionary<string, LeafInfo>>(priorSnapshots.Count);
                    foreach (var ps in priorSnapshots)
                        priorByStock[ps.StockId] = ExtractAllLeaves(ps);
                    priorLeafCache[priorKey] = priorByStock;
                }
            }

            var spy = spyPrices.GetValueOrDefault(monday);
            var stockPrices = forwardPrices.GetValueOrDefault(monday) ?? [];

            foreach (var snapshot in currentSnapshots)
            {
                if (!stockPrices.TryGetValue(snapshot.StockId, out var fwd))
                    continue;

                double? excess4w = fwd.Return4w.HasValue && spy?.Return4w.HasValue == true
                    ? fwd.Return4w.Value - spy.Return4w.Value : null;
                double? excess8w = fwd.Return8w.HasValue && spy?.Return8w.HasValue == true
                    ? fwd.Return8w.Value - spy.Return8w.Value : null;
                double? excess12w = fwd.Return12w.HasValue && spy?.Return12w.HasValue == true
                    ? fwd.Return12w.Value - spy.Return12w.Value : null;

                // At least one return horizon needed
                if (!excess4w.HasValue && !excess8w.HasValue && !excess12w.HasValue)
                    continue;

                var currentLeaves = ExtractAllLeaves(snapshot);
                Dictionary<string, LeafInfo> priorLeaves = [];
                priorByStock?.TryGetValue(snapshot.StockId, out priorLeaves);
                priorLeaves ??= [];

                foreach (var (key, leaf) in currentLeaves)
                {
                    observationCount++;

                    // Register metadata once
                    if (!leafMeta.ContainsKey(leaf.Name))
                        leafMeta[leaf.Name] = new LeafMeta(leaf.PillarName, leaf.SubPillarName, leaf.Weight);

                    // Level data point
                    if (leaf.Score.HasValue)
                    {
                        if (!levelData.TryGetValue(leaf.Name, out var levelList))
                        {
                            levelList = new List<DataPoint>(512);
                            levelData[leaf.Name] = levelList;
                        }
                        levelList.Add(new DataPoint(
                            leaf.Score.Value,
                            excess4w ?? double.NaN, excess8w ?? double.NaN, excess12w ?? double.NaN));
                    }

                    // Delta data point
                    if (leaf.Score.HasValue && priorLeaves.TryGetValue(key, out var priorLeaf) && priorLeaf.Score.HasValue)
                    {
                        if (!deltaData.TryGetValue(leaf.Name, out var deltaList))
                        {
                            deltaList = new List<DataPoint>(512);
                            deltaData[leaf.Name] = deltaList;
                        }
                        deltaList.Add(new DataPoint(
                            leaf.Score.Value - priorLeaf.Score.Value,
                            excess4w ?? double.NaN, excess8w ?? double.NaN, excess12w ?? double.NaN));
                    }
                }
            }
        }

        // Free snapshot memory before computing results
        priorLeafCache.Clear();

        output($"  Processed {observationCount:N0} leaf observations ({levelData.Count} leaves with level data, {deltaData.Count} with delta data)");

        // Compute quintile analysis
        output("Computing quintile analysis...");
        var results = new List<LeafQuintileResult>();

        foreach (var (leafName, points) in levelData)
        {
            var meta = leafMeta[leafName];
            foreach (var horizon in new[] { 4, 8, 12 })
            {
                var result = ComputeQuintiles(points, leafName, meta, "Level", horizon);
                if (result is not null) results.Add(result);
            }
        }

        foreach (var (leafName, points) in deltaData)
        {
            var meta = leafMeta[leafName];
            foreach (var horizon in new[] { 4, 8, 12 })
            {
                var result = ComputeQuintiles(points, leafName, meta, "Delta", horizon);
                if (result is not null) results.Add(result);
            }
        }

        output($"  Computed {results.Count} quintile results");

        return (observationCount, results);
    }

    // ── Leaf extraction from JSON breakdowns ──────────────────────────────────

    private record struct LeafInfo(string Name, string PillarName, string SubPillarName, double Weight, double? Score);

    private static Dictionary<string, LeafInfo> ExtractAllLeaves(StockScoreHistory snapshot)
    {
        var result = new Dictionary<string, LeafInfo>(StringComparer.Ordinal);

        ExtractLeavesFromBreakdown(snapshot.FoundationBreakdown, "Foundation", result);
        ExtractLeavesFromBreakdown(snapshot.CurrentSignalBreakdown, "CurrentSignal", result);
        ExtractLeavesFromBreakdown(snapshot.SignalMomentumBreakdown, "SignalMomentum", result);
        ExtractLeavesFromBreakdown(snapshot.RelativePositioningBreakdown, "RelativePositioning", result);

        return result;
    }

    private static void ExtractLeavesFromBreakdown(
        string? json,
        string pillarName,
        Dictionary<string, LeafInfo> result)
    {
        if (string.IsNullOrWhiteSpace(json)) return;

        ScoreDimension? pillar;
        try
        {
            pillar = JsonSerializer.Deserialize<ScoreDimension>(json, JsonOptions);
        }
        catch
        {
            return;
        }

        if (pillar?.SubScores is null) return;

        foreach (var subPillar in pillar.SubScores)
        {
            if (subPillar.SubScores is null) continue;

            foreach (var leaf in subPillar.SubScores)
            {
                var key = $"{pillarName}.{subPillar.Name}.{leaf.Name}";
                result[key] = new LeafInfo(leaf.Name, pillarName, subPillar.Name, leaf.Weight, leaf.Score);
            }
        }
    }

    private static List<StockScoreHistory>? FindClosestMonday(
        Dictionary<DateOnly, List<StockScoreHistory>> allSnapshots,
        DateOnly targetMonday)
    {
        if (allSnapshots.TryGetValue(targetMonday, out var exact) && exact.Count > 0)
            return exact;

        var near = allSnapshots.Keys
            .Where(m => Math.Abs(m.DayNumber - targetMonday.DayNumber) <= 7)
            .MinBy(m => Math.Abs(m.DayNumber - targetMonday.DayNumber));

        return near != default && allSnapshots.TryGetValue(near, out var nearby) ? nearby : null;
    }

    // ── Quintile analysis ─────────────────────────────────────────────────────

    private static LeafQuintileResult? ComputeQuintiles(
        List<DataPoint> points,
        string leafName, LeafMeta meta,
        string signalType, int horizonWeeks)
    {
        Func<DataPoint, double> returnSelector = horizonWeeks switch
        {
            4 => p => p.Return4w,
            8 => p => p.Return8w,
            _ => p => p.Return12w,
        };

        // Filter to valid (non-NaN) signal+return pairs
        var valid = points
            .Where(p => !double.IsNaN(returnSelector(p)))
            .OrderBy(p => p.Signal)
            .ToList();

        if (valid.Count < 25) return null;

        var quintileSize = valid.Count / 5;
        var quintileReturns = new double?[5];
        var q1Hits = 0;
        var q1Count = 0;

        // Decile analysis (top 10% / bottom 10%)
        var decileSize = valid.Count / 10;
        var d1Hits = 0;
        var d1Count = 0;
        double? d1Return = null;
        double? d10Return = null;

        var allReturns = valid.Select(returnSelector).OrderBy(r => r).ToList();
        var medianReturn = allReturns[allReturns.Count / 2];

        if (decileSize > 0)
        {
            var d1Slice = valid.GetRange(valid.Count - decileSize, decileSize);
            d1Return = d1Slice.Average(returnSelector);
            d1Count = d1Slice.Count;
            d1Hits = d1Slice.Count(p => returnSelector(p) > medianReturn);

            var d10Slice = valid.GetRange(0, decileSize);
            d10Return = d10Slice.Average(returnSelector);
        }

        for (var q = 0; q < 5; q++)
        {
            var start = q * quintileSize;
            var end = q == 4 ? valid.Count : (q + 1) * quintileSize;
            var slice = valid.GetRange(start, end - start);

            if (slice.Count == 0) continue;

            quintileReturns[q] = slice.Average(returnSelector);

            if (q == 4) // Top quintile (highest signal)
            {
                q1Count = slice.Count;
                q1Hits = slice.Count(p => returnSelector(p) > medianReturn);
            }
        }

        // Reverse so Q1 = highest signal
        Array.Reverse(quintileReturns);

        int correctPairs = 0, totalPairs = 0;
        for (var i = 0; i < 4; i++)
        {
            if (quintileReturns[i].HasValue && quintileReturns[i + 1].HasValue)
            {
                totalPairs++;
                if (quintileReturns[i]!.Value >= quintileReturns[i + 1]!.Value)
                    correctPairs++;
            }
        }

        return new LeafQuintileResult(
            LeafName: leafName,
            PillarName: meta.PillarName,
            SubPillarName: meta.SubPillarName,
            SignalType: signalType,
            Weight: meta.Weight,
            ObservationCount: valid.Count,
            Q1ExcessReturn: quintileReturns[0],
            Q5ExcessReturn: quintileReturns[4],
            Spread: quintileReturns[0].HasValue && quintileReturns[4].HasValue
                ? quintileReturns[0].Value - quintileReturns[4].Value : null,
            Monotonicity: totalPairs > 0 ? (double)correctPairs / totalPairs : 0,
            Q1HitRate: q1Count > 0 ? (double)q1Hits / q1Count : null,
            QuintileReturns: quintileReturns,
            D1ExcessReturn: d1Return,
            D10ExcessReturn: d10Return,
            D1Spread: d1Return.HasValue && d10Return.HasValue ? d1Return - d10Return : null,
            D1HitRate: d1Count > 0 ? (double)d1Hits / d1Count : null,
            HorizonWeeks: horizonWeeks);
    }
}
