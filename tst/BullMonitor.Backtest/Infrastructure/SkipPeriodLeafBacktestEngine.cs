using System.Text.Json;
using BullMonitor.Backtest.Models;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Skip-period leaf backtest engine. Identical to <see cref="LeafBacktestEngine"/> except
/// it measures forward returns with a skip window (skip first 2–3 weeks, then measure).
/// <para>
/// If a signal predicts returns in the skip-window, it is genuinely forward-looking.
/// If it only predicts standard 0-4w returns but not skip-period returns, it's autocorrelation.
/// </para>
/// </summary>
internal sealed class SkipPeriodLeafBacktestEngine(SkipPeriodQueryService QueryService)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>6 horizons: 3 standard + 3 skip-period.</summary>
    internal static readonly (string Name, int WeeksLabel)[] Horizons =
    [
        ("0to4w", 4),
        ("0to8w", 8),
        ("0to12w", 12),
        ("skip2w_to_8w", 28),   // WeeksLabel 28 = sentinel for skip-2w-to-8w
        ("skip2w_to_12w", 212), // 212 = sentinel for skip-2w-to-12w
        ("skip3w_to_12w", 312), // 312 = sentinel for skip-3w-to-12w
    ];

    private readonly record struct DataPoint(double Signal, double Return0to4w, double Return0to8w, double Return0to12w, double ReturnSkip2to8, double ReturnSkip2to12, double ReturnSkip3to12);
    private sealed record LeafMeta(string PillarName, string SubPillarName, double Weight);
    private record struct LeafInfo(string Name, string PillarName, string SubPillarName, double Weight, double? Score);

    /// <summary>
    /// Runs the full skip-period leaf backtest.
    /// </summary>
    /// <param name="startDate">First signal Monday.</param>
    /// <param name="endDate">Last signal Monday (must leave 12+ weeks for forward returns).</param>
    /// <param name="deltaWeeks">Lookback in weeks for computing leaf deltas.</param>
    /// <param name="minimumPrice">Minimum stock price at reference date to include (filters penny stocks). Default $7.</param>
    /// <param name="maxDrawdownThreshold">Exclude stocks whose 12-month trailing max drawdown exceeded this (e.g. 0.75 = 75% drop from peak). Default 0.75.</param>
    /// <param name="output">Logger.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    internal async Task<(long ObservationCount, IReadOnlyList<LeafQuintileResult> Results)> RunAsync(
        DateOnly startDate,
        DateOnly endDate,
        int deltaWeeks,
        Action<string> output,
        CancellationToken cancellationToken,
        decimal minimumPrice = 7m,
        double maxDrawdownThreshold = 0.75)
    {
        output($"Loading Monday snapshots from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}...");
        output($"Delta lookback: {deltaWeeks} week(s)");

        var lookbackStart = startDate.AddDays(-deltaWeeks * 7 - 7);
        var allSnapshots = await QueryService.LoadMondaySnapshots(lookbackStart, endDate, cancellationToken);
        output($"  Loaded {allSnapshots.Values.Sum(v => v.Count)} snapshots across {allSnapshots.Count} Mondays");

        var signalMondays = allSnapshots.Keys
            .Where(m => m >= startDate && m <= endDate)
            .OrderBy(m => m)
            .ToList();

        output($"  Signal Mondays: {signalMondays.Count} ({signalMondays.FirstOrDefault():yyyy-MM-dd} to {signalMondays.LastOrDefault():yyyy-MM-dd})");

        output("Loading all stock prices (single query for forward returns + drawdown)...");
        var allStockPrices = await QueryService.LoadAllPrices(signalMondays, cancellationToken);
        output($"  Loaded prices for {allStockPrices.Count} stocks.");

        output("Computing forward prices (including skip-period)...");
        var forwardPrices = SkipPeriodQueryService.ComputeForwardPricesForMondays(signalMondays, allStockPrices);
        var spyPrices = await QueryService.LoadSpyForwardPricesForMondays(signalMondays, cancellationToken);
        output("  Forward prices computed.");

        output($"Computing 12-month trailing drawdowns (threshold={maxDrawdownThreshold * 100:0}%)...");
        var excludedByDrawdown = SkipPeriodQueryService.ComputeExcludedStocksByDrawdown(signalMondays, maxDrawdownThreshold, allStockPrices);
        var totalExcluded = excludedByDrawdown.Values.Sum(s => s.Count);
        output($"  Excluded {totalExcluded} stock-week observations for excessive drawdown.");        output($"  Filters: min price=${minimumPrice}, max 12M drawdown={maxDrawdownThreshold * 100:0}%");

        var levelData = new Dictionary<string, List<DataPoint>>(StringComparer.Ordinal);
        var deltaData = new Dictionary<string, List<DataPoint>>(StringComparer.Ordinal);
        var leafMeta = new Dictionary<string, LeafMeta>(StringComparer.Ordinal);
        long observationCount = 0;

        output("Extracting leaf data...");

        var priorLeafCache = new Dictionary<DateOnly, Dictionary<int, Dictionary<string, LeafInfo>>>();

        foreach (var monday in signalMondays)
        {
            if (!allSnapshots.TryGetValue(monday, out var currentSnapshots) || currentSnapshots.Count == 0)
                continue;

            var priorMonday = monday.AddDays(-deltaWeeks * 7);
            var priorSnapshots = FindClosestMonday(allSnapshots, priorMonday);

            Dictionary<int, Dictionary<string, LeafInfo>>? priorByStock = null;
            if (priorSnapshots is not null)
            {
                var priorKey = priorMonday;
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
            var excluded = excludedByDrawdown.GetValueOrDefault(monday) ?? [];

            foreach (var snapshot in currentSnapshots)
            {
                if (!stockPrices.TryGetValue(snapshot.StockId, out var fwd))
                    continue;

                // Filter: minimum price (removes penny stocks)
                if (fwd.ReferencePrice < minimumPrice)
                    continue;

                // Filter: exclude stocks with >75% drawdown in trailing 12 months (unstable)
                if (excluded.Contains(snapshot.StockId))
                    continue;

                // Compute excess returns (stock - SPY) for each horizon
                double excess0to4w = ComputeExcess(fwd.Return4w, spy?.Return4w);
                double excess0to8w = ComputeExcess(fwd.Return8w, spy?.Return8w);
                double excess0to12w = ComputeExcess(fwd.Return12w, spy?.Return12w);
                double excessSkip2to8 = ComputeExcess(fwd.Return_Skip2w_to_8w, spy?.Return_Skip2w_to_8w);
                double excessSkip2to12 = ComputeExcess(fwd.Return_Skip2w_to_12w, spy?.Return_Skip2w_to_12w);
                double excessSkip3to12 = ComputeExcess(fwd.Return_Skip3w_to_12w, spy?.Return_Skip3w_to_12w);

                // Need at least one valid return
                if (double.IsNaN(excess0to4w) && double.IsNaN(excessSkip2to8) && double.IsNaN(excessSkip2to12))
                    continue;

                var currentLeaves = ExtractAllLeaves(snapshot);
                Dictionary<string, LeafInfo> priorLeaves = [];
                priorByStock?.TryGetValue(snapshot.StockId, out priorLeaves);
                priorLeaves ??= [];

                foreach (var (key, leaf) in currentLeaves)
                {
                    observationCount++;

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
                        levelList.Add(new DataPoint(leaf.Score.Value, excess0to4w, excess0to8w, excess0to12w, excessSkip2to8, excessSkip2to12, excessSkip3to12));
                    }

                    // Delta data point
                    if (leaf.Score.HasValue && priorLeaves.TryGetValue(key, out var priorLeaf) && priorLeaf.Score.HasValue)
                    {
                        if (!deltaData.TryGetValue(leaf.Name, out var deltaList))
                        {
                            deltaList = new List<DataPoint>(512);
                            deltaData[leaf.Name] = deltaList;
                        }
                        deltaList.Add(new DataPoint(leaf.Score.Value - priorLeaf.Score.Value, excess0to4w, excess0to8w, excess0to12w, excessSkip2to8, excessSkip2to12, excessSkip3to12));
                    }
                }
            }
        }

        priorLeafCache.Clear();
        output($"  Processed {observationCount:N0} leaf observations ({levelData.Count} leaves with level data, {deltaData.Count} with delta data)");

        // Compute quintile analysis for all horizons
        output("Computing quintile analysis for 6 horizons...");
        var results = new List<LeafQuintileResult>();

        foreach (var (leafName, points) in levelData)
        {
            var meta = leafMeta[leafName];
            foreach (var (horizonName, horizonLabel) in Horizons)
            {
                var result = ComputeQuintiles(points, leafName, meta, "Level", horizonName, horizonLabel);
                if (result is not null) results.Add(result);
            }
        }

        foreach (var (leafName, points) in deltaData)
        {
            var meta = leafMeta[leafName];
            foreach (var (horizonName, horizonLabel) in Horizons)
            {
                var result = ComputeQuintiles(points, leafName, meta, $"Delta{deltaWeeks}w", horizonName, horizonLabel);
                if (result is not null) results.Add(result);
            }
        }

        output($"  Computed {results.Count} quintile results");
        return (observationCount, results);
    }

    private static double ComputeExcess(double? stockReturn, double? spyReturn)
    {
        if (!stockReturn.HasValue) return double.NaN;
        if (!spyReturn.HasValue) return stockReturn.Value;
        return stockReturn.Value - spyReturn.Value;
    }

    private static LeafQuintileResult? ComputeQuintiles(
        List<DataPoint> points,
        string leafName, LeafMeta meta,
        string signalType, string horizonName, int horizonLabel)
    {
        Func<DataPoint, double> returnSelector = horizonName switch
        {
            "0to4w" => p => p.Return0to4w,
            "0to8w" => p => p.Return0to8w,
            "0to12w" => p => p.Return0to12w,
            "skip2w_to_8w" => p => p.ReturnSkip2to8,
            "skip2w_to_12w" => p => p.ReturnSkip2to12,
            "skip3w_to_12w" => p => p.ReturnSkip3to12,
            _ => p => p.Return0to12w,
        };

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

        // Top decile (highest signal = last 10%)
        if (decileSize > 0)
        {
            var d1Slice = valid.GetRange(valid.Count - decileSize, decileSize);
            d1Return = d1Slice.Average(returnSelector);
            d1Count = d1Slice.Count;
            d1Hits = d1Slice.Count(p => returnSelector(p) > medianReturn);

            // Bottom decile (lowest signal = first 10%)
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
                if (quintileReturns[i] >= quintileReturns[i + 1])
                    correctPairs++;
            }
        }

        var monotonicity = totalPairs > 0 ? (double)correctPairs / totalPairs : 0;
        var spread = quintileReturns[0].HasValue && quintileReturns[4].HasValue
            ? quintileReturns[0] - quintileReturns[4] : null;
        var hitRate = q1Count > 0 ? (double)q1Hits / q1Count : (double?)null;
        var d1Spread = d1Return.HasValue && d10Return.HasValue ? d1Return - d10Return : null;
        var d1HitRate = d1Count > 0 ? (double)d1Hits / d1Count : (double?)null;

        return new LeafQuintileResult(
            LeafName: leafName,
            PillarName: meta.PillarName,
            SubPillarName: meta.SubPillarName,
            SignalType: signalType,
            Weight: meta.Weight,
            ObservationCount: valid.Count,
            Q1ExcessReturn: quintileReturns[0],
            Q5ExcessReturn: quintileReturns[4],
            Spread: spread,
            Monotonicity: monotonicity,
            Q1HitRate: hitRate,
            QuintileReturns: quintileReturns,
            D1ExcessReturn: d1Return,
            D10ExcessReturn: d10Return,
            D1Spread: d1Spread,
            D1HitRate: d1HitRate,
            HorizonWeeks: horizonLabel);
    }

    // ── Leaf extraction ───────────────────────────────────────────────────────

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
        try { pillar = JsonSerializer.Deserialize<ScoreDimension>(json, JsonOptions); }
        catch { return; }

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
}
