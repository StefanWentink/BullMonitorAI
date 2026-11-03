using System.Collections.Concurrent;
using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Data.Analysis.Models;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Rolling weekly backtest scenarios — v2 scoring engine.
/// Each test ranks stocks by a different criterion (pillar, sub-pillar, or signal) and measures
/// if top-N picks outperform the universe median over the following 14/30 days.
///
/// <para><b>Three-level dimension tree:</b></para>
/// <list type="bullet">
///   <item><b>Pillar</b> (4): Foundation, CurrentSignal, SignalMomentum, RelativePositioning</item>
///   <item><b>Sub-pillar</b> (~32): EarningsPower, Profitability, AnalystConsensus, etc.</item>
///   <item><b>Signal</b> (~168): EpsBeatRate4Q, GrossProfitMargin, SmartScoreDelta, etc.</item>
/// </list>
///
/// <para><b>Test inventory:</b></para>
/// <list type="bullet">
///   <item><b>Composite</b>: ConvictionScore (final gate-adjusted)</item>
///   <item><b>Pillars</b> (4): Foundation, CurrentSignal, SignalMomentum, RelativePositioning</item>
///   <item><b>Velocity</b> (3): VelocityAdjustedScore, QualityGatedVelocityScore, PureVelocityScore</item>
///   <item><b>Contrarian</b>: Lowest RelativePositioning (oversold recovery)</item>
///   <item><b>Discovery</b>: AllSubPillars, AllSignals — auto-discovers from dimension tree, writes CSVs</item>
/// </list>
///
/// <para><b>Removed tests (superseded):</b></para>
/// <list type="bullet">
///   <item>FourPillar.ConvictionScore — near-duplicate of ConvictionScore; only differs when gate fires</item>
///   <item>Foundation+CurrentSignal avg — ad-hoc pre-composite experiment, superseded by weighted composite</item>
///   <item>SignalMomentum×RelativePositioning product — same, superseded</item>
/// </list>
///
/// <para><b>Backlogged tests (not yet implemented — require additional infrastructure):</b></para>
/// <list type="bullet">
///   <item>Regime-conditional analysis (bull/bear/sideways splits)</item>
///   <item>Sector concentration check (sector-adjusted alpha)</item>
///   <item>Walk-forward validation (out-of-sample holdout)</item>
/// </list>
///
/// <para><b>Interpretation guide:</b></para>
/// <list type="bullet">
///   <item><b>Avg Excess Return</b>: picks minus universe median (alpha)</item>
///   <item><b>Hit Rate</b>: % of picks that beat the universe median (&gt;50% = better than random)</item>
///   <item><b>Top 10% Rate</b>: % of picks in the top decile (&gt;10% = significant)</item>
/// </list>
/// </summary>
[Collection("Backtest")]
public class RollingBacktestScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private static readonly DateOnly EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-16);
    private const int TopN = 20;
    private static readonly ConcurrentBag<Models.ScenarioSummary> AllSummaries = [];

    // Data dependency shorthands
    private const DataDependency Core = DataDependency.CoreData;
    private const DataDependency TR = DataDependency.TipRanks;
    private const DataDependency TRΔ = DataDependency.TipRanksDeltas;
    private const DataDependency ZK = DataDependency.Zacks;
    private const DataDependency FV = DataDependency.Finviz;
    private const DataDependency AllSources = Core | TR | TRΔ | ZK | FV;

    private static double? SubPillarScore(FourPillarResult? fp, string pillar, string subPillar) =>
        fp?.Pillars.FirstOrDefault(d => d.Name.Equals(pillar, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(subPillar, StringComparison.OrdinalIgnoreCase))?.Score;

    private static double? SignalScore(FourPillarResult? fp, string pillar, string subPillar, string signal) =>
        fp?.Pillars.FirstOrDefault(d => d.Name.Equals(pillar, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(subPillar, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(signal, StringComparison.OrdinalIgnoreCase))?.Score;

    // ═══════════════════════════════════════════════════════════════════════════════
    // COMPOSITE SCORES
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Composite: ConvictionScore (final gate-adjusted)")]
    public async Task TopN_ByConvictionScore()
    {
        PrintSummary(await RunScenario(s => s.ConvictionScore, "ConvictionScore", AllSources));
    }

    [Fact(DisplayName = "Baseline: naive top RS rating (E-31)")]
    public async Task TopN_ByRsRating_Baseline()
    {
        PrintSummary(await RunScenario(s => s.RsRating, "Baseline_RsRating", AllSources));
    }

    [Fact(DisplayName = "Baseline: naive momentum, furthest above 200d average (E-31)")]
    public async Task TopN_ByTrendMomentum_Baseline()
    {
        PrintSummary(await RunScenario(
            s => s.RiskInput?.Sma200Distance,
            "Baseline_TrendMomentum",
            AllSources));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // PILLAR-LEVEL SCORES (4 pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Pillar: Foundation (15%)")]
    public async Task TopN_ByFoundation()
    {
        PrintSummary(await RunScenario(s => s.FoundationScore, "Foundation", Core));
    }

    [Fact(DisplayName = "Pillar: CurrentSignal (20%)")]
    public async Task TopN_ByCurrentSignal()
    {
        PrintSummary(await RunScenario(s => s.CurrentSignalScore, "CurrentSignal", AllSources));
    }

    [Fact(DisplayName = "Pillar: SignalMomentum (30%)")]
    public async Task TopN_BySignalMomentum()
    {
        PrintSummary(await RunScenario(s => s.SignalMomentumScore, "SignalMomentum", AllSources));
    }

    [Fact(DisplayName = "Pillar: RelativePositioning (35%)")]
    public async Task TopN_ByRelativePositioning()
    {
        PrintSummary(await RunScenario(s => s.RelativePositioningScore, "RelativePositioning", Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // VELOCITY-AWARE SCENARIOS
    // Ranks by VelocityAdjustedScore: 0.45 × FinalScore + velocity bonuses.
    // Requires StockScoreHistory rows in the DB — weeks with no history fall back to
    // static FinalScore ordering (VelocityAdjustedScore will match ConvictionScore * 0.45).
    //
    // Four variants:
    //   VelocityAdjustedScore       — rebalanced composite (velocity 55%, base 45%)
    //   QualityGatedVelocityScore   — same + Foundation ≥ 40, PillarConvergence ≥ 2, RS ≥ 50
    //                                 → primary "pick top 5 from top 10" filter
    //   PureVelocityScore           — ranks on ScoreDelta30d; Foundation ≥ 40, RS ≥ 50, delta > 0
    //                                 → upper-bound experiment for trajectory-only ranking
    //   TwoStageVelocityScore       — quality pool (top 30 by ConvictionScore), then velocity rank
    //                                 → mirrors real workflow: screen quality, pick by momentum
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Velocity: VelocityAdjustedScore (0.45 base + RP/SM velocity bonuses)")]
    public async Task TopN_ByVelocityAdjustedScore()
    {
        PrintSummary(await RunScenario(
            s => s.VelocityAdjustedScore ?? s.ConvictionScore,
            "VelocityAdjustedScore",
            AllSources));
    }

    [Fact(DisplayName = "Velocity: QualityGatedVelocityScore (Foundation ≥ 40, RS ≥ 50, ≥2 pillars rising)")]
    public async Task TopN_ByQualityGatedVelocityScore()
    {
        PrintSummary(await RunScenario(
            s => s.QualityGatedVelocityScore ?? s.VelocityAdjustedScore ?? s.ConvictionScore,
            "QualityGatedVelocityScore",
            AllSources));
    }

    [Fact(DisplayName = "Velocity: PureVelocityScore (ScoreDelta30d, Foundation ≥ 40, RS ≥ 50, delta > 0)")]
    public async Task TopN_ByPureVelocityScore()
    {
        PrintSummary(await RunScenario(
            s => s.PureVelocityScore ?? s.ConvictionScore,
            "PureVelocityScore",
            AllSources));
    }

    [Fact(DisplayName = "Velocity: TwoStageVelocityScore (top 30 quality pool → velocity re-rank)")]
    public async Task TopN_ByTwoStageVelocityScore()
    {
        // Pool of top 30 by ConvictionScore, then pick top N by VelocityAdjustedScore within pool.
        // The scoredHook updates TwoStagePoolThreshold each week from the live scored universe.
        const int PoolSize = 30;
        PrintSummary(await RunScenario(
            s => s.TwoStageVelocityScore,
            "TwoStageVelocityScore (pool=30)",
            AllSources,
            scoredHook: scored =>
            {
                var ordered = scored
                    .Where(s => s.ConvictionScore.HasValue)
                    .OrderByDescending(s => s.ConvictionScore!.Value)
                    .ToList();
                ScoredStock.TwoStagePoolThreshold = ordered.Count >= PoolSize
                    ? ordered[PoolSize - 1].ConvictionScore!.Value
                    : 0;
            }));
    }

    [Fact(DisplayName = "Two-Stage: ConvictionScore pool → RelativePositioning re-rank")]
    public async Task TopN_ByTwoStageRelativePositioningScore()
    {
        // Pool of top 30 by ConvictionScore (quality/gate filter), then pick top N by
        // RelativePositioning within pool. RelativePositioning is the strongest single pillar
        // (best excess return + top-10% hit rate), so this tests whether pairing it with a
        // quality gate improves on either pillar alone.
        const int PoolSize = 30;
        PrintSummary(await RunScenario(
            s => s.TwoStageRelativePositioningScore,
            "TwoStage: ConvictionScore→RelativePositioning (pool=30)",
            AllSources,
            scoredHook: scored =>
            {
                var ordered = scored
                    .Where(s => s.ConvictionScore.HasValue)
                    .OrderByDescending(s => s.ConvictionScore!.Value)
                    .ToList();
                ScoredStock.TwoStagePoolThreshold = ordered.Count >= PoolSize
                    ? ordered[PoolSize - 1].ConvictionScore!.Value
                    : 0;
            }));
    }

    [Fact(DisplayName = "Intersection: ConvictionScore ∩ RelativePositioning (both top-30% percentile)")]
    public async Task TopN_ByDualPercentileIntersection()
    {
        // TRUE 2D intersection — unlike the sequential two-stage (gate then re-rank), this requires
        // a stock to independently rank in the top 30% (percentile ≥ 0.70) on BOTH ConvictionScore
        // AND RelativePositioning simultaneously. No rescue: a stock weak on either axis is
        // disqualified regardless of how strong the other axis is. Ranked within the qualifying
        // set by summed percentile, so the "best of both worlds" stocks surface first.
        PrintSummary(await RunScenario(
            s => s.DualPercentileScore,
            "Intersection: ConvictionScore∩RelativePositioning (p70)",
            AllSources,
            scoredHook: scored => AssignDualPercentiles(scored, 0.70)));
    }

    [Fact(DisplayName = "Intersection: ConvictionScore ∩ RelativePositioning (both top-20% percentile, p80)")]
    public async Task TopN_ByDualPercentileIntersection_P80()
    {
        // Tighter cut: fewer, more elite picks. Tests whether raising the bar on both axes
        // improves hit rate / top-10% rate at the cost of pool size.
        PrintSummary(await RunScenario(
            s => s.DualPercentileScore,
            "Intersection: ConvictionScore∩RelativePositioning (p80)",
            AllSources,
            scoredHook: scored => AssignDualPercentiles(scored, 0.80)));
    }

    [Fact(DisplayName = "Intersection: ConvictionScore ∩ RelativePositioning (both top-15% percentile, p85)")]
    public async Task TopN_ByDualPercentileIntersection_P85()
    {
        // Even tighter cut — the elite-of-elite intersection. Risk: some weeks may not have
        // enough qualifying stocks to fill TopN; RunWeeklyBacktest skips weeks with < 5 picks.
        PrintSummary(await RunScenario(
            s => s.DualPercentileScore,
            "Intersection: ConvictionScore∩RelativePositioning (p85)",
            AllSources,
            scoredHook: scored => AssignDualPercentiles(scored, 0.85)));
    }

    [Fact(DisplayName = "Intersection: ConvictionScore ∩ RelativePositioning ∩ SignalMomentum (top-30%, p70)")]
    public async Task TopN_ByTriplePercentileIntersection()
    {
        // Adds SignalMomentum (38% weight — the heaviest single pillar) as a third required axis.
        // A stock must clear the p70 bar on ALL THREE simultaneously: ConvictionScore (quality/gate),
        // RelativePositioning (peer-relative strength), AND SignalMomentum (momentum/acceleration).
        // Tests whether the extra axis filters out false positives that the 2D intersection misses.
        PrintSummary(await RunScenario(
            s => s.TriplePercentileScore,
            "Intersection: ConvictionScore∩RelativePositioning∩SignalMomentum (p70)",
            AllSources,
            scoredHook: scored => AssignTriplePercentiles(scored, 0.70)));
    }

    /// <summary>
    /// Computes per-week percentile rank (0–1, higher = better) for a given score selector across
    /// the scored universe, and returns a lookup by list index. Stocks with a null score for this
    /// axis are excluded from the percentile computation entirely (not assigned rank 0).
    /// </summary>
    private static Dictionary<int, double> ComputePercentiles(
        List<ScoredStock> scored,
        Func<ScoredStock, double?> selector)
    {
        var ordered = scored
            .Select((s, i) => (s, i))
            .Where(x => selector(x.s).HasValue)
            .OrderBy(x => selector(x.s)!.Value)
            .Select((x, rank) => (x.i, rank))
            .ToList();

        var count = ordered.Count;
        return count > 1
            ? ordered.ToDictionary(x => x.i, x => (double)x.rank / (count - 1))
            : [];
    }

    private static void AssignDualPercentiles(List<ScoredStock> scored, double threshold)
    {
        ScoredStock.DualPercentileThreshold = threshold;

        var byConviction = ComputePercentiles(scored, s => s.ConvictionScore);
        var byRp = ComputePercentiles(scored, s => s.RelativePositioningScore);

        for (var i = 0; i < scored.Count; i++)
        {
            scored[i] = scored[i] with
            {
                ConvictionScorePercentile = byConviction.TryGetValue(i, out var c) ? c : null,
                RelativePositioningPercentile = byRp.TryGetValue(i, out var r) ? r : null,
            };
        }
    }

    private static void AssignTriplePercentiles(List<ScoredStock> scored, double threshold)
    {
        ScoredStock.DualPercentileThreshold = threshold;

        var byConviction = ComputePercentiles(scored, s => s.ConvictionScore);
        var byRp = ComputePercentiles(scored, s => s.RelativePositioningScore);
        var bySm = ComputePercentiles(scored, s => s.SignalMomentumScore);

        for (var i = 0; i < scored.Count; i++)
        {
            scored[i] = scored[i] with
            {
                ConvictionScorePercentile = byConviction.TryGetValue(i, out var c) ? c : null,
                RelativePositioningPercentile = byRp.TryGetValue(i, out var r) ? r : null,
                SignalMomentumPercentile = bySm.TryGetValue(i, out var m) ? m : null,
            };
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // CONTRARIAN / COMBINATION SCENARIOS


    [Fact(DisplayName = "Contrarian: LOWEST RelativePositioning (oversold)")]
    public async Task TopN_ByLowestRelativePositioning()
    {
        PrintSummary(await RunScenario(
            s => s.RelativePositioningScore.HasValue ? 100.0 - s.RelativePositioningScore.Value : null,
            "Inverted RelativePositioning (contrarian)",
            Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // DYNAMIC SUB-PILLAR DISCOVERY
    // Auto-discovers all sub-pillars from the dimension tree and tests each one.
    // Writes subpillar-alpha-report.csv — no manual maintenance needed.
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Discovery: All sub-pillars — per-sub-pillar alpha report")]
    public async Task AllSubPillars_DiscoveryReport()
    {
        var queryService = new BacktestQueryService(Fixture.Factory);
        var engine = new BacktestEngine(queryService);
        var startDate = DataAvailability.EarliestStartDate(AllSources);

        // Discover all sub-pillar paths from a single scored universe snapshot
        var sampleUniverse = await queryService.GetScoredUniverse(EndDate, CancellationToken.None);
        var subPillarPaths = DiscoverSubPillarPaths(sampleUniverse);

        Output.WriteLine($"Discovered {subPillarPaths.Count} unique sub-pillar paths from {sampleUniverse.Count} stocks.\n");

        var results = new List<(string Path, Models.ScenarioSummary Summary)>();

        foreach (var (pillar, subPillar) in subPillarPaths)
        {
            var path = $"{pillar}.{subPillar}";
            try
            {
                var summary = await engine.RunWeeklyBacktest(
                    startDate, EndDate, TopN,
                    s => SubPillarScore(s.FourPillar, pillar, subPillar),
                    path,
                    msg => Output.WriteLine(msg),
                    CancellationToken.None);

                results.Add((path, summary));
                PrintSummary(summary);
            }
            catch
            {
                Output.WriteLine($"  ⚠ SKIPPED: {path} (insufficient data)");
            }
        }

        WriteDiscoveryReport(results, "SUB-PILLAR", "subpillar-alpha-report.csv");
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // DYNAMIC SIGNAL-LEVEL DISCOVERY
    // Auto-discovers all individual signals (~168) from the dimension tree.
    // Writes signal-alpha-report.csv — the most granular alpha analysis.
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Discovery: All signals — per-signal alpha report")]
    public async Task AllSignals_DiscoveryReport()
    {
        var queryService = new BacktestQueryService(Fixture.Factory);
        var engine = new BacktestEngine(queryService);
        var startDate = DataAvailability.EarliestStartDate(AllSources);

        // Discover all signal paths from a single scored universe snapshot
        var sampleUniverse = await queryService.GetScoredUniverse(EndDate, CancellationToken.None);
        var signalPaths = DiscoverSignalPaths(sampleUniverse);

        Output.WriteLine($"Discovered {signalPaths.Count} unique signal paths from {sampleUniverse.Count} stocks.\n");

        var results = new List<(string Path, Models.ScenarioSummary Summary)>();

        foreach (var (pillar, subPillar, signal) in signalPaths)
        {
            var path = $"{pillar}.{subPillar}.{signal}";
            try
            {
                var summary = await engine.RunWeeklyBacktest(
                    startDate, EndDate, TopN,
                    s => SignalScore(s.FourPillar, pillar, subPillar, signal),
                    path,
                    _ => { }, // suppress per-week output for signal-level
                    CancellationToken.None);

                results.Add((path, summary));
            }
            catch
            {
                Output.WriteLine($"  ⚠ SKIPPED: {path} (insufficient data)");
            }
        }

        WriteDiscoveryReport(results, "SIGNAL", "signal-alpha-report.csv");
    }

    /// <summary>
    /// Discovers all (Pillar, SubPillar) paths from scored stocks.
    /// </summary>
    private static List<(string Pillar, string SubPillar)> DiscoverSubPillarPaths(
        IReadOnlyList<ScoredStock> universe)
    {
        var paths = new HashSet<(string, string)>();

        foreach (var stock in universe)
        {
            if (stock.FourPillar?.Pillars is not { } pillars) continue;

            foreach (var pillar in pillars)
            {
                foreach (var subPillar in pillar.SubScores)
                {
                    paths.Add((pillar.Name, subPillar.Name));
                }
            }
        }

        return paths.OrderBy(p => p.Item1).ThenBy(p => p.Item2).ToList();
    }

    /// <summary>
    /// Discovers all (Pillar, SubPillar, Signal) paths from scored stocks.
    /// </summary>
    private static List<(string Pillar, string SubPillar, string Signal)> DiscoverSignalPaths(
        IReadOnlyList<ScoredStock> universe)
    {
        var paths = new HashSet<(string, string, string)>();

        foreach (var stock in universe)
        {
            if (stock.FourPillar?.Pillars is not { } pillars) continue;

            foreach (var pillar in pillars)
            {
                foreach (var subPillar in pillar.SubScores)
                {
                    foreach (var signal in subPillar.SubScores)
                    {
                        paths.Add((pillar.Name, subPillar.Name, signal.Name));
                    }
                }
            }
        }

        return paths.OrderBy(p => p.Item1).ThenBy(p => p.Item2).ThenBy(p => p.Item3).ToList();
    }

    /// <summary>
    /// Writes a consolidated discovery report (shared by sub-pillar and signal discovery).
    /// </summary>
    private void WriteDiscoveryReport(
        List<(string Path, Models.ScenarioSummary Summary)> results,
        string levelName,
        string fileName)
    {
        var ranked = results
            .OrderByDescending(r => r.Summary.MedianExcessReturn30d)
            .ToList();

        Output.WriteLine($"\n╔══════════════════════════════════════════════════════════════════════════════════╗");
        Output.WriteLine($"║  {levelName}-LEVEL ALPHA REPORT — sorted by Median Excess 30d{new string(' ', 54 - levelName.Length)}║");
        Output.WriteLine("╠═══════════════════════════════════════════════════════════════╤═════════╤════════╣");
        Output.WriteLine("║  Path                                                        │ Excess  │ Hit %  ║");
        Output.WriteLine("╠═══════════════════════════════════════════════════════════════╪═════════╪════════╣");

        foreach (var (path, summary) in ranked)
        {
            var excess = summary.MedianExcessReturn30d;
            var hit = summary.HitRate;
            var indicator = excess > 0.005 ? "✓" : excess < -0.005 ? "✗" : "─";
            Output.WriteLine($"║  {indicator} {path,-57}│ {excess,6:+0.0%;-0.0%} │ {hit,5:P0} ║");
        }

        Output.WriteLine("╚═══════════════════════════════════════════════════════════════╧═════════╧════════╝");

        // Write machine-readable CSV
        var reportLines = new List<string> { "Path,MedianExcess30d,HitRate30d,MeanExcess30d,MeanExcess14d,HitRate14d,WeeksWithData,Grade" };
        foreach (var (path, summary) in ranked)
        {
            reportLines.Add($"{path},{summary.MedianExcessReturn30d:F4},{summary.HitRate:F3},{summary.AvgExcessReturn30d:F4},{summary.AvgExcessReturn14d:F4},{summary.HitRate14d:F3},{summary.WeeksWithData},{BacktestResultWriter.Grade(summary)}");
        }
        var reportPath = Path.Combine(AppContext.BaseDirectory, fileName);
        File.WriteAllLines(reportPath, reportLines);
        Output.WriteLine($"\n  Report written to: {reportPath}");

        // Summary stats
        var positive = ranked.Count(r => r.Summary.MedianExcessReturn30d > 0.005);
        var negative = ranked.Count(r => r.Summary.MedianExcessReturn30d < -0.005);
        var neutral = ranked.Count - positive - negative;
        Output.WriteLine($"\n  {levelName}s with positive alpha: {positive}");
        Output.WriteLine($"  {levelName}s with negative alpha: {negative}");
        Output.WriteLine($"  {levelName}s neutral (±0.5%):     {neutral}");
        Output.WriteLine($"  Total tested:                {ranked.Count}");
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // INFRASTRUCTURE
    // ═══════════════════════════════════════════════════════════════════════════════

    private async Task<Models.ScenarioSummary> RunScenario(
        Func<ScoredStock, double?> criterion,
        string criterionName,
        DataDependency dependencies,
        Action<List<ScoredStock>>? scoredHook = null)
    {
        var startDate = DataAvailability.EarliestStartDate(dependencies);
        var queryService = new BacktestQueryService(Fixture.Factory);
        var engine = new BacktestEngine(queryService);

        Output.WriteLine($"═══════════════════════════════════════════════════════");
        Output.WriteLine($"  BACKTEST: Top {TopN} by {criterionName}");
        Output.WriteLine($"  Period: {startDate:yyyy-MM-dd} → {EndDate:yyyy-MM-dd}");
        Output.WriteLine($"  Data deps: {dependencies}");
        Output.WriteLine($"═══════════════════════════════════════════════════════");

        return await engine.RunWeeklyBacktest(
            startDate, EndDate, TopN,
            criterion, criterionName,
            msg => Output.WriteLine(msg),
            CancellationToken.None,
            scoredHook: scoredHook);
    }

    private void PrintSummary(Models.ScenarioSummary summary)
    {
        Output.WriteLine("");
        Output.WriteLine($"╔══════════════════════════════════════════════════════════════╗");
        Output.WriteLine($"║  SUMMARY: {summary.ScenarioName,-48}║");
        Output.WriteLine($"╠══════════════════════════════════════════════════════════════╣");
        Output.WriteLine($"║  Weeks evaluated:       {summary.WeeksEvaluated,6}                           ║");
        Output.WriteLine($"║  Weeks with data:       {summary.WeeksWithData,6}                           ║");
        Output.WriteLine($"╠══ 14-day horizon ═════════════════════════════════════════════╣");
        Output.WriteLine($"║  Mean Excess 14d:       {summary.AvgExcessReturn14d,9:+0.00%;-0.00%}   ← ALPHA 14d         ║");
        Output.WriteLine($"║  Median Excess 14d:     {summary.MedianExcessReturn14d,9:+0.00%;-0.00%}   ← ROBUST 14d        ║");
        Output.WriteLine($"║  Hit Rate 14d:          {summary.HitRate14d,9:P1}                           ║");
        Output.WriteLine($"╠══ 30-day horizon ═════════════════════════════════════════════╣");
        Output.WriteLine($"║  Mean Excess 30d:       {summary.AvgExcessReturn30d,9:+0.00%;-0.00%}   ← ALPHA 30d         ║");
        Output.WriteLine($"║  Median Excess 30d:     {summary.MedianExcessReturn30d,9:+0.00%;-0.00%}   ← ROBUST 30d        ║");
        Output.WriteLine($"║  Hit Rate 30d:          {summary.HitRate,9:P1}                           ║");
        Output.WriteLine($"╠══════════════════════════════════════════════════════════════╣");
        Output.WriteLine($"║  Top 10% Rate (30d):    {summary.Top10PctRate,9:P1}                           ║");
        Output.WriteLine($"║  Score Tie Rate:        {summary.ScoreTieRate,9:P0}                           ║");
        Output.WriteLine($"╚══════════════════════════════════════════════════════════════╝");

        Output.WriteLine($"\n  GRADE: {BacktestResultWriter.Grade(summary)}\n");

        BacktestResultWriter.WriteScenarioResult(summary);
        AllSummaries.Add(summary);
        BacktestResultWriter.WriteConsolidatedSummary([.. AllSummaries]);
    }
}

/// <summary>
/// Collection definition for backtests that share a DB connection.
/// </summary>
[CollectionDefinition("Backtest")]
public class BacktestCollection : ICollectionFixture<BacktestDbFixture>;
