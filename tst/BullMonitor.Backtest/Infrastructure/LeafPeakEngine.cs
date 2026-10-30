using System.Collections.Concurrent;
using System.Text.Json;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>Window (weeks after the signal Monday) in which the peak price is measured.</summary>
internal readonly record struct PeakWindow(string Name, int FromWeek, int ToWeek);

/// <summary>
/// Per leaf, signal type (Level / Delta) and window: cross-sectional information coefficients (IC) averaged over Mondays.
/// <list type="bullet">
///   <item><b>Raw</b>: leaf rank vs. excess peak rank (peak = highest adjusted close in window vs. reference, minus SPY).</item>
///   <item><b>Norm</b>: same, peak divided by 60d volatility × √trading days (volatility-neutral).</item>
///   <item><b>Residual</b>: leaf rank with 12m-1m momentum rank and volatility rank regressed out, vs. normalised peak.</item>
///   <item><b>Drawdown</b>: leaf rank vs. normalised worst close from reference to window end (higher = shallower drawdown).</item>
/// </list>
/// T-values use an effective sample size of weeks / (window length in weeks + 1) because the windows of neighbouring Mondays overlap.
/// </summary>
internal sealed record LeafPeakResult(
    string LeafKey,
    string LeafName,
    string PillarName,
    string SubPillarName,
    double Weight,
    string SignalType,
    string Window,
    int Weeks,
    double MeanStocks,
    double IcRaw,
    double TRaw,
    double IcNorm,
    double TNorm,
    double ShareWeeksPositiveNorm,
    double IcResidual,
    double TResidual,
    double IcDrawdown,
    double TDrawdown,
    double TopPeakDiff,
    double TopHitDiff,
    double CorrMomentum,
    double CorrVolatility,
    double Coverage,
    int PositivePeriods,
    int EvaluatedPeriods,
    int WindowsAgreeing,
    string Verdict);

/// <summary>Level tercile × delta tercile grid. Cells are row-major: index = levelTercile * 3 + deltaTercile (0 = low, 2 = high).
/// Values are the mean normalised peak minus the Monday's mean (so 0 = average).</summary>
internal sealed record LeafGridResult(string LeafKey, string LeafName, string Window, double[] Mean, long[] Count);

/// <summary>
/// Tests every leaf individually on how well it predicts the highest price in three forward windows
/// (3–5, 7–9 and 10–15 weeks after the signal Monday), cross-sectionally per Monday.
/// </summary>
internal sealed class LeafPeakEngine(IFactory<BullMonitorDbContext> DbContextFactory, SkipPeriodQueryService SnapshotService)
{
    internal static readonly PeakWindow[] Windows =
    [
        new("Peak3to5w", 3, 5),
        new("Peak7to9w", 7, 9),
        new("Peak10to15w", 10, 15),
    ];

    private const double HitThreshold = 0.05;
    private const int MinimumStocksPerWeek = 60;
    private const int MinimumStocksForGrid = 90;
    private const int MinimumWeeks = 6;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };
    internal static readonly string[] body = new[] { "Level", "Delta" };

    private readonly record struct LeafInfo(string Name, string PillarName, string SubPillarName, double Weight, double? Score);
    private sealed record LeafMeta(string Name, string PillarName, string SubPillarName, double Weight);

    private sealed class Obs
    {
        public double Mom;
        public double Vol;
        public readonly double[] Peak = new double[3];
        public readonly double[] PeakNorm = new double[3];
        public readonly double[] DdNorm = new double[3];
        public Dictionary<string, LeafInfo> Leaves = [];
    }

    private sealed class Acc
    {
        public readonly List<double> IcRaw = [], IcNorm = [], IcResidual = [], IcDrawdown = [], TopPeak = [], TopHit = [];
        public readonly List<int> Stocks = [];
        public readonly List<double> Coverage = [];
        public readonly List<double> CorrMom = [], CorrVol = [];
        public readonly List<(DateOnly Monday, double Ic)> NormByWeek = [];
    }

    private sealed class GridAcc
    {
        public readonly double[] Sum = new double[9];
        public readonly long[] Count = new long[9];
    }

    internal async Task<(long ObservationCount, IReadOnlyList<LeafPeakResult> Results, IReadOnlyList<LeafGridResult> Grids)> RunAsync(
        DateOnly startDate,
        DateOnly endDate,
        int deltaWeeks,
        Action<string> output,
        CancellationToken cancellationToken,
        decimal minimumPrice = 7m,
        double maxDrawdownThreshold = 0.75)
    {
        output($"Loading Monday snapshots {startDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}...");
        var allSnapshots = await SnapshotService.LoadMondaySnapshots(startDate.AddDays(-deltaWeeks * 7 - 7), endDate, cancellationToken);
        var signalMondays = allSnapshots
            .Keys
            .Where(m => m >= startDate && m <= endDate).OrderBy(m => m)
            .ToList();
        output($"  {signalMondays.Count} signal Mondays, {allSnapshots.Values.Sum(v => v.Count)} snapshots.");

        output("Loading prices...");
        var prices = await LoadPrices(signalMondays, cancellationToken);
        output($"  Prices for {prices.Count} stocks.");

        var spySeries = await LoadSpySeries(signalMondays, cancellationToken);
        var excluded = SkipPeriodQueryService
            .ComputeExcludedStocksByDrawdown(
                signalMondays,
                maxDrawdownThreshold,
                prices);

        var meta = new Dictionary<string, LeafMeta>(StringComparer.Ordinal);
        var accs = new ConcurrentDictionary<(string Leaf, string Signal, int Window), Acc>();
        var grids = new ConcurrentDictionary<(string Leaf, int Window), GridAcc>();
        var priorCache = new Dictionary<DateOnly, Dictionary<int, Dictionary<string, LeafInfo>>>();
        long observations = 0;
        var weeksProcessed = 0;

        foreach (var monday in signalMondays)
        {
            if (!allSnapshots.TryGetValue(monday, out var current) || current.Count == 0)
                continue;

            var priorMonday = monday.AddDays(-deltaWeeks * 7);
            var priorSnapshots = FindClosestMonday(allSnapshots, priorMonday);
            Dictionary<int, Dictionary<string, LeafInfo>>? priorByStock = null;
            if (priorSnapshots is not null && !priorCache.TryGetValue(priorMonday, out priorByStock))
            {
                priorByStock = new Dictionary<int, Dictionary<string, LeafInfo>>(priorSnapshots.Count);
                foreach (var ps in priorSnapshots)
                    priorByStock[ps.StockId] = ExtractAllLeaves(ps);
                priorCache[priorMonday] = priorByStock;
            }

            var spyOutcome = ComputeSpy(spySeries, monday);
            var excludedToday = excluded.GetValueOrDefault(monday) ?? [];

            var weekObs = new List<Obs>(current.Count);
            var deltas = new List<Dictionary<string, double>>(current.Count);

            foreach (var snapshot in current)
            {
                if (excludedToday.Contains(snapshot.StockId)) continue;
                if (!prices.TryGetValue(snapshot.StockId, out var series)) continue;

                var obs = BuildObservation(series, monday, minimumPrice, spyOutcome);
                if (obs is null) continue;

                obs.Leaves = ExtractAllLeaves(snapshot);
                Dictionary<string, LeafInfo> priorLeaves = [];
                priorByStock?.TryGetValue(snapshot.StockId, out priorLeaves);
                priorLeaves ??= [];

                var deltaMap = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var (key, leaf) in obs.Leaves)
                {
                    if (!leaf.Score.HasValue) continue;
                    observations++;
                    meta.TryAdd(key, new LeafMeta(leaf.Name, leaf.PillarName, leaf.SubPillarName, leaf.Weight));
                    if (priorLeaves.TryGetValue(key, out var prior) && prior.Score.HasValue)
                        deltaMap[key] = leaf.Score.Value - prior.Score.Value;
                }

                weekObs.Add(obs);
                deltas.Add(deltaMap);
            }

            if (weekObs.Count < MinimumStocksPerWeek) continue;
            ProcessWeek(monday, weekObs, deltas, accs, grids);
            weeksProcessed++;
        }

        priorCache.Clear();
        output($"  {weeksProcessed} weeks evaluated, {observations:N0} leaf observations, {meta.Count} leaves.");

        var results = new List<LeafPeakResult>();
        foreach (var ((leafKey, signal, window), acc) in accs)
        {
            if (acc.IcNorm.Count < MinimumWeeks) continue;
            var m = meta[leafKey];
            var w = Windows[window];
            var overlap = w.ToWeek - w.FromWeek + 1;

            var icRaw = Mean(acc.IcRaw);
            var tRaw = TValue(acc.IcRaw, overlap);
            var icNorm = Mean(acc.IcNorm);
            var tNorm = TValue(acc.IcNorm, overlap);
            var icRes = Mean(acc.IcResidual);
            var tRes = TValue(acc.IcResidual, overlap);

            var periods = acc.NormByWeek
                .GroupBy(x => x.Monday.Year * 10 + (x.Monday.Month <= 6 ? 1 : 2))
                .Where(g => g.Count() >= 4)
                .Select(g => g.Average(x => x.Ic))
                .ToList();
            var evaluatedPeriods = periods.Count;
            var positivePeriods = periods.Count(v => v > 0);

            results.Add(new LeafPeakResult(
                leafKey, m.Name, m.PillarName, m.SubPillarName, m.Weight, signal, w.Name,
                acc.IcNorm.Count, acc.Stocks.Average(),
                icRaw, tRaw, icNorm, tNorm, acc.IcNorm.Count(v => v > 0) / (double)acc.IcNorm.Count,
                icRes, tRes, Mean(acc.IcDrawdown), TValue(acc.IcDrawdown, overlap),
                Mean(acc.TopPeak), Mean(acc.TopHit), Mean(acc.CorrMom), Mean(acc.CorrVol),
                acc.Coverage.Average(), positivePeriods, evaluatedPeriods, 0,
                WindowVerdict(icRaw, tRaw, icNorm, tNorm, icRes, tRes)));
        }

        results = ApplyRobustness(results);

        var gridResults = new List<LeafGridResult>();
        foreach (var ((leafKey, window), g) in grids)
        {
            if (g.Count.Sum() < 500) continue;
            var mean = new double[9];
            for (var i = 0; i < 9; i++)
                mean[i] = g.Count[i] > 0 ? g.Sum[i] / g.Count[i] : double.NaN;
            gridResults.Add(new LeafGridResult(leafKey, meta[leafKey].Name, Windows[window].Name, mean, g.Count));
        }

        output($"  {results.Count} leaf/signal/window results, {gridResults.Count} grids.");
        return (observations, results, gridResults);
    }

    // ── Verdict ───────────────────────────────────────────────────────────────

    internal static string WindowVerdict(double icRaw, double tRaw, double icNorm, double tNorm, double icRes, double tRes)
    {
        var rawPositive = icRaw > 0 && tRaw > 2;
        var rawNegative = icRaw < 0 && tRaw < -2;
        var normPositive = icNorm > 0 && tNorm > 2;
        var normNegative = icNorm < 0 && tNorm < -2;
        var residualPositive = icRes > 0 && tRes > 2;

        // |t| >= 3 for Sterk: ~1,250 tests are run, so t > 2 alone yields many false positives.
        if (icNorm > 0 && tNorm > 3 && residualPositive) return "Sterk";
        if (normPositive && residualPositive) return "Kandidaat";
        if (normPositive) return "MomentumProxy";
        if (rawPositive) return "VolatilityProxy";
        if (normNegative || rawNegative) return "Inverse";
        return "Ruis";
    }

    /// <summary>Counts agreeing windows per leaf/signal and demotes Sterk results that are unstable over time or only work in one window.</summary>
    private static List<LeafPeakResult> ApplyRobustness(List<LeafPeakResult> results)
    {
        var agreeing = results
            .Where(r => r.IcNorm > 0 && r.TNorm > 2)
            .GroupBy(r => (r.LeafKey, r.SignalType))
            .ToDictionary(g => g.Key, g => g.Count());

        return results.Select(r =>
        {
            var agree = agreeing.GetValueOrDefault((r.LeafKey, r.SignalType));
            var verdict = r.Verdict;
            if (verdict == "Sterk")
            {
                if (r.EvaluatedPeriods >= 2 && r.PositivePeriods < r.EvaluatedPeriods) verdict = "Instabiel";
                else if (agree < 2) verdict = "EenVenster";
            }
            return r with { WindowsAgreeing = agree, Verdict = verdict };
        }).ToList();
    }

    // ── Weekly cross-section ──────────────────────────────────────────────────

    private static void ProcessWeek(
        DateOnly monday,
        List<Obs> obs,
        List<Dictionary<string, double>> deltas,
        ConcurrentDictionary<(string Leaf, string Signal, int Window), Acc> accs,
        ConcurrentDictionary<(string Leaf, int Window), GridAcc> grids)
    {
        var n = obs.Count;
        var momRank = Rank(obs.Select(o => o.Mom).ToArray());
        var volRank = Rank(obs.Select(o => o.Vol).ToArray());

        var rawRank = new double[3][];
        var normRank = new double[3][];
        var ddRank = new double[3][];
        for (var w = 0; w < 3; w++)
        {
            rawRank[w] = RankWithMissing(obs.Select(o => o.Peak[w]).ToArray());
            normRank[w] = RankWithMissing(obs.Select(o => o.PeakNorm[w]).ToArray());
            ddRank[w] = RankWithMissing(obs.Select(o => o.DdNorm[w]).ToArray());
        }

        // leaf → (stock index, level, delta or NaN)
        var byLeaf = new Dictionary<string, List<(int Index, double Level, double Delta)>>(StringComparer.Ordinal);
        for (var i = 0; i < n; i++)
        {
            foreach (var (key, leaf) in obs[i].Leaves)
            {
                if (!leaf.Score.HasValue) continue;
                if (!byLeaf.TryGetValue(key, out var list))
                    byLeaf[key] = list = new List<(int, double, double)>(n);
                list.Add((i, leaf.Score.Value, deltas[i].TryGetValue(key, out var d) ? d : double.NaN));
            }
        }

        Parallel.ForEach(byLeaf, kvp =>
        {
            var (leafKey, items) = (kvp.Key, kvp.Value);

            foreach (var signal in body)
            {
                var selected = signal == "Level" ? items : items.Where(t => !double.IsNaN(t.Delta)).ToList();
                if (selected.Count < MinimumStocksPerWeek) continue;

                for (var w = 0; w < 3; w++)
                {
                    var valid = selected.Where(t => !double.IsNaN(normRank[w][t.Index])).ToArray();
                    if (valid.Length < MinimumStocksPerWeek) continue;

                    var values = valid.Select(t => signal == "Level" ? t.Level : t.Delta).ToArray();
                    var leafRank = Rank(values);
                    var m = valid.Length;

                    var raw = valid.Select(t => rawRank[w][t.Index]).ToArray();
                    var norm = valid.Select(t => normRank[w][t.Index]).ToArray();
                    var dd = valid.Select(t => ddRank[w][t.Index]).ToArray();
                    var mom = valid.Select(t => momRank[t.Index]).ToArray();
                    var vol = valid.Select(t => volRank[t.Index]).ToArray();

                    var acc = accs.GetOrAdd((leafKey, signal, w), _ => new Acc());
                    AddIfFinite(acc.IcRaw, Pearson(leafRank, raw));
                    AddIfFinite(acc.IcNorm, Pearson(leafRank, norm));
                    AddIfFinite(acc.IcDrawdown, Pearson(leafRank, dd));
                    AddIfFinite(acc.IcResidual, Pearson(Residualize(leafRank, mom, vol), Residualize(norm, mom, vol)));
                    AddIfFinite(acc.CorrMom, Pearson(leafRank, mom));
                    AddIfFinite(acc.CorrVol, Pearson(leafRank, vol));
                    acc.Stocks.Add(m);
                    acc.Coverage.Add(selected.Count / (double)n);
                    var weekIc = Pearson(leafRank, norm);
                    if (double.IsFinite(weekIc)) acc.NormByWeek.Add((monday, weekIc));

                    // Top 10% by leaf score vs. the whole Monday (ruwe piek, in procentpunten) — skipped when ties make the group unusable.
                    var topIdx = new List<int>();
                    for (var k = 0; k < m; k++)
                        if ((leafRank[k] - 0.5) / m > 0.9) topIdx.Add(k);
                    if (topIdx.Count >= 5 && topIdx.Count <= m * 0.4)
                    {
                        var peaks = valid.Select(t => obs[t.Index].Peak[w]).ToArray();
                        acc.TopPeak.Add(topIdx.Average(k => peaks[k]) - peaks.Average());
                        acc.TopHit.Add(topIdx.Count(k => peaks[k] > HitThreshold) / (double)topIdx.Count
                                       - peaks.Count(p => p > HitThreshold) / (double)m);
                    }
                }
            }

            // Level × Delta grid for the stocks that have both
            var both = items.Where(t => !double.IsNaN(t.Delta)).ToList();
            if (both.Count >= MinimumStocksForGrid)
            {
                for (var w = 0; w < 3; w++)
                {
                    var valid = both.Where(t => !double.IsNaN(normRank[w][t.Index])).ToArray();
                    if (valid.Length < MinimumStocksForGrid) continue;

                    var levelRank = Rank(valid.Select(t => t.Level).ToArray());
                    var deltaRank = Rank(valid.Select(t => t.Delta).ToArray());
                    var m = valid.Length;
                    var norm = valid.Select(t => obs[t.Index].PeakNorm[w]).ToArray();
                    var average = norm.Average();

                    var g = grids.GetOrAdd((leafKey, w), _ => new GridAcc());
                    for (var k = 0; k < m; k++)
                    {
                        var lt = Tercile(levelRank[k], m);
                        var dt = Tercile(deltaRank[k], m);
                        g.Sum[lt * 3 + dt] += norm[k] - average;
                        g.Count[lt * 3 + dt]++;
                    }
                }
            }
        });
    }

    private static int Tercile(double rank, int n)
    {
        var p = (rank - 0.5) / n;
        return p < 1.0 / 3 ? 0 : p < 2.0 / 3 ? 1 : 2;
    }

    // ── Statistics ────────────────────────────────────────────────────────────

    private static void AddIfFinite(List<double> list, double value)
    {
        if (double.IsFinite(value)) list.Add(value);
    }

    private static double Mean(List<double> values) => values.Count > 0 ? values.Average() : double.NaN;

    private static double TValue(List<double> values, int overlapFactor)
    {
        if (values.Count < MinimumWeeks) return double.NaN;
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        var effective = Math.Max(2.0, values.Count / (double)Math.Max(1, overlapFactor));
        return variance > 0 ? mean / Math.Sqrt(variance / effective) : double.NaN;
    }

    private static double Pearson(double[] x, double[] y)
    {
        var n = x.Length;
        double mx = 0, my = 0;
        for (var i = 0; i < n; i++) { mx += x[i]; my += y[i]; }
        mx /= n; my /= n;
        double sxy = 0, sxx = 0, syy = 0;
        for (var i = 0; i < n; i++)
        {
            var a = x[i] - mx;
            var b = y[i] - my;
            sxy += a * b; sxx += a * a; syy += b * b;
        }
        return sxx > 1e-12 && syy > 1e-12 ? sxy / Math.Sqrt(sxx * syy) : double.NaN;
    }

    /// <summary>Residual of y after regressing it on two covariates (OLS with intercept).</summary>
    private static double[] Residualize(double[] y, double[] x1, double[] x2)
    {
        var n = y.Length;
        double my = y.Average(), m1 = x1.Average(), m2 = x2.Average();
        double s11 = 0, s22 = 0, s12 = 0, s1y = 0, s2y = 0;
        for (var i = 0; i < n; i++)
        {
            var a = x1[i] - m1;
            var b = x2[i] - m2;
            var c = y[i] - my;
            s11 += a * a; s22 += b * b; s12 += a * b; s1y += a * c; s2y += b * c;
        }

        var det = s11 * s22 - s12 * s12;
        if (Math.Abs(det) < 1e-9) return y;

        var b1 = (s22 * s1y - s12 * s2y) / det;
        var b2 = (s11 * s2y - s12 * s1y) / det;
        var result = new double[n];
        for (var i = 0; i < n; i++)
            result[i] = (y[i] - my) - b1 * (x1[i] - m1) - b2 * (x2[i] - m2);
        return result;
    }

    /// <summary>Average ranks (1-based, ties get the mean rank).</summary>
    private static double[] Rank(double[] values)
    {
        var idx = Enumerable.Range(0, values.Length).OrderBy(i => values[i]).ToArray();
        var ranks = new double[values.Length];
        var start = 0;
        while (start < idx.Length)
        {
            var end = start;
            while (end + 1 < idx.Length && values[idx[end + 1]] == values[idx[start]]) end++;
            var rank = (start + end) / 2.0 + 1;
            for (var k = start; k <= end; k++) ranks[idx[k]] = rank;
            start = end + 1;
        }
        return ranks;
    }

    /// <summary>Ranks over the non-NaN values; NaN stays NaN.</summary>
    private static double[] RankWithMissing(double[] values)
    {
        var positions = Enumerable.Range(0, values.Length).Where(i => !double.IsNaN(values[i])).ToArray();
        var ranked = Rank(positions.Select(i => values[i]).ToArray());
        var result = new double[values.Length];
        Array.Fill(result, double.NaN);
        for (var k = 0; k < positions.Length; k++) result[positions[k]] = ranked[k];
        return result;
    }

    // ── Observations / outcomes ───────────────────────────────────────────────

    private static Obs? BuildObservation(
        (DateOnly Date, decimal Close)[] series,
        DateOnly monday,
        decimal minimumPrice,
        double[] spyPeak)
    {
        var refIdx = LastOnOrBefore(series, monday);
        if (refIdx < 60) return null;
        var reference = series[refIdx].Close;
        if (reference <= 0 || reference < minimumPrice) return null;

        // Momentum 12m-1m
        var yearAgo = LastOnOrBefore(series, monday.AddDays(-365));
        var monthAgo = LastOnOrBefore(series, monday.AddDays(-30));
        if (yearAgo < 0 || monthAgo < 0 || series[yearAgo].Close <= 0) return null;
        if (monday.DayNumber - series[yearAgo].Date.DayNumber > 375) return null;
        var momentum = (double)((series[monthAgo].Close - series[yearAgo].Close) / series[yearAgo].Close);

        // 60-day volatility of daily log returns
        double sum = 0, sumSq = 0;
        for (var i = refIdx - 59; i <= refIdx; i++)
        {
            if (series[i - 1].Close <= 0 || series[i].Close <= 0) return null;
            var r = Math.Log((double)(series[i].Close / series[i - 1].Close));
            sum += r;
            sumSq += r * r;
        }
        var meanR = sum / 60;
        var vol = Math.Sqrt(Math.Max(0, sumSq / 60 - meanR * meanR));
        if (vol < 0.001) return null;

        var obs = new Obs { Mom = momentum, Vol = vol };
        var any = false;
        for (var w = 0; w < 3; w++)
        {
            var (peak, drawdown) = Outcome(series, refIdx, reference, monday, Windows[w].FromWeek, Windows[w].ToWeek);
            if (double.IsNaN(peak) || double.IsNaN(spyPeak[w]))
            {
                obs.Peak[w] = obs.PeakNorm[w] = obs.DdNorm[w] = double.NaN;
                continue;
            }

            var scale = vol * Math.Sqrt(5.0 * Windows[w].ToWeek);
            var excess = peak - spyPeak[w];
            obs.Peak[w] = excess;
            obs.PeakNorm[w] = excess / scale;
            obs.DdNorm[w] = drawdown / scale;
            any = true;
        }

        return any ? obs : null;
    }

    private static (double Peak, double Drawdown) Outcome(
        (DateOnly Date, decimal Close)[] series,
        int refIdx,
        decimal reference,
        DateOnly monday,
        int fromWeek,
        int toWeek)
    {
        var fromDate = monday.AddDays(fromWeek * 7);
        var toDate = monday.AddDays(toWeek * 7);
        var start = FirstOnOrAfter(series, fromDate);
        if (start < 0 || series[start].Date > toDate) return (double.NaN, double.NaN);

        var last = LastOnOrBefore(series, toDate);
        if (last < start || toDate.DayNumber - series[last].Date.DayNumber > 5) return (double.NaN, double.NaN);

        var max = decimal.MinValue;
        for (var i = start; i <= last; i++)
            if (series[i].Close > max) max = series[i].Close;

        var min = decimal.MaxValue;
        for (var i = refIdx + 1; i <= last; i++)
            if (series[i].Close < min) min = series[i].Close;

        return ((double)((max - reference) / reference), (double)((min - reference) / reference));
    }

    private static double[] ComputeSpy((DateOnly Date, decimal Close)[] spy, DateOnly monday)
    {
        var result = new[] { double.NaN, double.NaN, double.NaN };
        if (spy.Length == 0) return result;
        var refIdx = LastOnOrBefore(spy, monday);
        if (refIdx < 0 || spy[refIdx].Close <= 0) return result;

        for (var w = 0; w < 3; w++)
            result[w] = Outcome(spy, refIdx, spy[refIdx].Close, monday, Windows[w].FromWeek, Windows[w].ToWeek).Peak;
        return result;
    }

    // ── Data loading ──────────────────────────────────────────────────────────

    private async Task<Dictionary<int, (DateOnly Date, decimal Close)[]>> LoadPrices(
        List<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);
        var earliest = mondays[0].AddDays(-400);
        var latest = mondays[mondays.Count - 1].AddDays(15 * 7 + 5);

        var rows = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= earliest && p.Date <= latest)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => (p.Date, p.Close)).ToArray());
    }

    private async Task<(DateOnly Date, decimal Close)[]> LoadSpySeries(
        List<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);
        var spyId = await db.Stocks
            .Where(s => s.Symbol == "SPY")
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (spyId is null) return [];

        var from = mondays[0].AddDays(-10);
        var to = mondays[mondays.Count - 1].AddDays(15 * 7 + 5);
        var rows = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.StockId == spyId && p.Date >= from && p.Date <= to)
            .Select(p => new { p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        return rows.OrderBy(p => p.Date).Select(p => (p.Date, p.Close)).ToArray();
    }

    private static int FirstOnOrAfter((DateOnly Date, decimal Close)[] series, DateOnly target)
    {
        int lo = 0, hi = series.Length - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (series[mid].Date >= target) { found = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        return found;
    }

    private static int LastOnOrBefore((DateOnly Date, decimal Close)[] series, DateOnly target)
    {
        int lo = 0, hi = series.Length - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (series[mid].Date <= target) { found = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return found;
    }

    // ── Leaf extraction ───────────────────────────────────────────────────────

    private static Dictionary<string, LeafInfo> ExtractAllLeaves(StockScoreHistory snapshot)
    {
        var result = new Dictionary<string, LeafInfo>(StringComparer.Ordinal);
        Extract(snapshot.FoundationBreakdown, "Foundation", result);
        Extract(snapshot.CurrentSignalBreakdown, "CurrentSignal", result);
        Extract(snapshot.SignalMomentumBreakdown, "SignalMomentum", result);
        Extract(snapshot.RelativePositioningBreakdown, "RelativePositioning", result);
        return result;
    }

    private static void Extract(string? json, string pillarName, Dictionary<string, LeafInfo> result)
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
