using System.Collections.Concurrent;
using BullMonitor.Backtest.Infrastructure;
using BullMonitor.Data.Analysis.Models;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Rolling weekly backtest scenarios — v2 scoring engine.
/// Each test ranks stocks by a different criterion (pillar or leaf) and measures
/// if top-N picks outperform the universe median over the following 14/30 days.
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

    private static double? PillarScore(FourPillarResult? fp, string pillar) =>
        fp?.Pillars.FirstOrDefault(d => d.Name.Equals(pillar, StringComparison.OrdinalIgnoreCase))?.Score;

    private static double? LeafScore(FourPillarResult? fp, string pillar, string leaf) =>
        fp?.Pillars.FirstOrDefault(d => d.Name.Equals(pillar, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(leaf, StringComparison.OrdinalIgnoreCase))?.Score;

    private static double? SignalScore(FourPillarResult? fp, string pillar, string leaf, string signal) =>
        fp?.Pillars.FirstOrDefault(d => d.Name.Equals(pillar, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(leaf, StringComparison.OrdinalIgnoreCase))
            ?.SubScores.FirstOrDefault(s => s.Name.Equals(signal, StringComparison.OrdinalIgnoreCase))?.Score;

    // ═══════════════════════════════════════════════════════════════════════════════
    // COMPOSITE SCORES
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Composite: ConvictionScore (final gate-adjusted)")]
    public async Task TopN_ByConvictionScore()
    {
        PrintSummary(await RunScenario(s => s.ConvictionScore, "ConvictionScore", AllSources));
    }

    [Fact(DisplayName = "Composite: FourPillar.ConvictionScore")]
    public async Task TopN_ByFourPillarConvictionScore()
    {
        PrintSummary(await RunScenario(s => s.FourPillar?.ConvictionScore, "FourPillar.ConvictionScore", AllSources));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // PILLAR-LEVEL SCORES (4 pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Pillar: Foundation (15%)")]
    public async Task TopN_ByFoundation()
    {
        PrintSummary(await RunScenario(s => s.FoundationScore, "Foundation", Core));
    }

    [Fact(DisplayName = "Pillar: CurrentSignal (25%)")]
    public async Task TopN_ByCurrentSignal()
    {
        PrintSummary(await RunScenario(s => s.CurrentSignalScore, "CurrentSignal", AllSources));
    }

    [Fact(DisplayName = "Pillar: SignalMomentum (35%)")]
    public async Task TopN_BySignalMomentum()
    {
        PrintSummary(await RunScenario(s => s.SignalMomentumScore, "SignalMomentum", AllSources));
    }

    [Fact(DisplayName = "Pillar: RelativePositioning (25%)")]
    public async Task TopN_ByRelativePositioning()
    {
        PrintSummary(await RunScenario(s => s.RelativePositioningScore, "RelativePositioning", Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // FOUNDATION LEAVES (6 sub-pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Foundation.EarningsPower")]
    public async Task Leaf_Foundation_EarningsPower()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "EarningsPower"), "Foundation.EarningsPower", Core));
    }

    [Fact(DisplayName = "Foundation.Profitability")]
    public async Task Leaf_Foundation_Profitability()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "Profitability"), "Foundation.Profitability", Core));
    }

    [Fact(DisplayName = "Foundation.RevenueStability")]
    public async Task Leaf_Foundation_RevenueStability()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "RevenueStability"), "Foundation.RevenueStability", Core));
    }

    [Fact(DisplayName = "Foundation.BalanceSheet")]
    public async Task Leaf_Foundation_BalanceSheet()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "BalanceSheet"), "Foundation.BalanceSheet", Core));
    }

    [Fact(DisplayName = "Foundation.CapitalEfficiency")]
    public async Task Leaf_Foundation_CapitalEfficiency()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "CapitalEfficiency"), "Foundation.CapitalEfficiency", Core));
    }

    [Fact(DisplayName = "Foundation.ShareholderReturns")]
    public async Task Leaf_Foundation_ShareholderReturns()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "Foundation", "ShareholderReturns"), "Foundation.ShareholderReturns", Core));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // CURRENT SIGNAL LEAVES (11 sub-pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "CurrentSignal.AnalystConsensus")]
    public async Task Leaf_CurrentSignal_AnalystConsensus()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "AnalystConsensus"), "CurrentSignal.AnalystConsensus", Core | TR));
    }

    [Fact(DisplayName = "CurrentSignal.PriceTarget")]
    public async Task Leaf_CurrentSignal_PriceTarget()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "PriceTarget"), "CurrentSignal.PriceTarget", Core | TR));
    }

    [Fact(DisplayName = "CurrentSignal.CompositeScores")]
    public async Task Leaf_CurrentSignal_CompositeScores()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "CompositeScores"), "CurrentSignal.CompositeScores", TR | ZK));
    }

    [Fact(DisplayName = "CurrentSignal.InsiderPosition")]
    public async Task Leaf_CurrentSignal_InsiderPosition()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "InsiderPosition"), "CurrentSignal.InsiderPosition", Core | TR));
    }

    [Fact(DisplayName = "CurrentSignal.InstitutionalPositioning")]
    public async Task Leaf_CurrentSignal_InstitutionalPositioning()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "InstitutionalPositioning"), "CurrentSignal.InstitutionalPositioning", TR));
    }

    [Fact(DisplayName = "CurrentSignal.OptionsFlow")]
    public async Task Leaf_CurrentSignal_OptionsFlow()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "OptionsFlow"), "CurrentSignal.OptionsFlow", TR));
    }

    [Fact(DisplayName = "CurrentSignal.InvestorCrowd")]
    public async Task Leaf_CurrentSignal_InvestorCrowd()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "InvestorCrowd"), "CurrentSignal.InvestorCrowd", TR));
    }

    [Fact(DisplayName = "CurrentSignal.NewsSentiment")]
    public async Task Leaf_CurrentSignal_NewsSentiment()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "NewsSentiment"), "CurrentSignal.NewsSentiment", TR));
    }

    [Fact(DisplayName = "CurrentSignal.ShortInterest")]
    public async Task Leaf_CurrentSignal_ShortInterest()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "ShortInterest"), "CurrentSignal.ShortInterest", Core | FV));
    }

    [Fact(DisplayName = "CurrentSignal.Valuation")]
    public async Task Leaf_CurrentSignal_Valuation()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "Valuation"), "CurrentSignal.Valuation", Core | FV));
    }

    [Fact(DisplayName = "CurrentSignal.TechnicalPosition")]
    public async Task Leaf_CurrentSignal_TechnicalPosition()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "CurrentSignal", "TechnicalPosition"), "CurrentSignal.TechnicalPosition", Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // SIGNAL MOMENTUM LEAVES (11 sub-pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "SignalMomentum.ConsensusMomentum")]
    public async Task Leaf_SignalMomentum_ConsensusMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "ConsensusMomentum"), "SignalMomentum.ConsensusMomentum", Core | TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.PriceTargetMomentum")]
    public async Task Leaf_SignalMomentum_PriceTargetMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "PriceTargetMomentum"), "SignalMomentum.PriceTargetMomentum", Core | TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.ScoreMomentum")]
    public async Task Leaf_SignalMomentum_ScoreMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "ScoreMomentum"), "SignalMomentum.ScoreMomentum", TR | TRΔ | ZK));
    }

    [Fact(DisplayName = "SignalMomentum.InsiderMomentum")]
    public async Task Leaf_SignalMomentum_InsiderMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "InsiderMomentum"), "SignalMomentum.InsiderMomentum", Core | TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.InstitutionalMomentum")]
    public async Task Leaf_SignalMomentum_InstitutionalMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "InstitutionalMomentum"), "SignalMomentum.InstitutionalMomentum", TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.OptionsMomentum")]
    public async Task Leaf_SignalMomentum_OptionsMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "OptionsMomentum"), "SignalMomentum.OptionsMomentum", TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.SentimentMomentum")]
    public async Task Leaf_SignalMomentum_SentimentMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "SentimentMomentum"), "SignalMomentum.SentimentMomentum", TR | TRΔ));
    }

    [Fact(DisplayName = "SignalMomentum.ShortMomentum")]
    public async Task Leaf_SignalMomentum_ShortMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "ShortMomentum"), "SignalMomentum.ShortMomentum", Core | FV));
    }

    [Fact(DisplayName = "SignalMomentum.PriceMomentum")]
    public async Task Leaf_SignalMomentum_PriceMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "PriceMomentum"), "SignalMomentum.PriceMomentum", Core | FV));
    }

    [Fact(DisplayName = "SignalMomentum.EarningsMomentum")]
    public async Task Leaf_SignalMomentum_EarningsMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "EarningsMomentum"), "SignalMomentum.EarningsMomentum", Core | ZK));
    }

    [Fact(DisplayName = "SignalMomentum.ValuationMomentum")]
    public async Task Leaf_SignalMomentum_ValuationMomentum()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "SignalMomentum", "ValuationMomentum"), "SignalMomentum.ValuationMomentum", Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // RELATIVE POSITIONING LEAVES (4 sub-pillars)
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "RelativePositioning.MarketPosition")]
    public async Task Leaf_RelativePositioning_MarketPosition()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "RelativePositioning", "MarketPosition"), "RelativePositioning.MarketPosition", Core | FV));
    }

    [Fact(DisplayName = "RelativePositioning.QualityRanking")]
    public async Task Leaf_RelativePositioning_QualityRanking()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "RelativePositioning", "QualityRanking"), "RelativePositioning.QualityRanking", Core | FV));
    }

    [Fact(DisplayName = "RelativePositioning.MomentumRanking")]
    public async Task Leaf_RelativePositioning_MomentumRanking()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "RelativePositioning", "MomentumRanking"), "RelativePositioning.MomentumRanking", Core | FV));
    }

    [Fact(DisplayName = "RelativePositioning.RiskPosition")]
    public async Task Leaf_RelativePositioning_RiskPosition()
    {
        PrintSummary(await RunScenario(s => LeafScore(s.FourPillar, "RelativePositioning", "RiskPosition"), "RelativePositioning.RiskPosition", Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // CONTRARIAN / COMBINATION SCENARIOS
    // ═══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Combo: Foundation + CurrentSignal average")]
    public async Task TopN_ByFoundationPlusCurrentSignal()
    {
        PrintSummary(await RunScenario(
            s => s.FoundationScore.HasValue && s.CurrentSignalScore.HasValue
                ? (s.FoundationScore.Value + s.CurrentSignalScore.Value) / 2.0
                : null,
            "Foundation + CurrentSignal avg",
            AllSources));
    }

    [Fact(DisplayName = "Combo: SignalMomentum × RelativePositioning product")]
    public async Task TopN_ByMomentumTimesPositioning()
    {
        PrintSummary(await RunScenario(
            s => s.SignalMomentumScore.HasValue && s.RelativePositioningScore.HasValue
                ? s.SignalMomentumScore.Value * s.RelativePositioningScore.Value / 100.0
                : null,
            "SignalMomentum × RelativePositioning",
            AllSources));
    }

    [Fact(DisplayName = "Contrarian: LOWEST RelativePositioning (oversold)")]
    public async Task TopN_ByLowestRelativePositioning()
    {
        PrintSummary(await RunScenario(
            s => s.RelativePositioningScore.HasValue ? 100.0 - s.RelativePositioningScore.Value : null,
            "Inverted RelativePositioning (contrarian)",
            Core | FV));
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // DYNAMIC SIGNAL-LEVEL DISCOVERY
    // Tests every individual signal (innermost scoring atom) by discovering the
    // dimension tree from the first scored universe. Writes a consolidated report.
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

        var signalResults = new List<(string Path, Models.ScenarioSummary Summary)>();

        foreach (var (pillar, leaf, signal) in signalPaths)
        {
            var path = $"{pillar}.{leaf}.{signal}";
            try
            {
                var summary = await engine.RunWeeklyBacktest(
                    startDate, EndDate, TopN,
                    s => SignalScore(s.FourPillar, pillar, leaf, signal),
                    path,
                    _ => { }, // suppress per-week output for signal-level
                    CancellationToken.None);

                signalResults.Add((path, summary));
            }
            catch
            {
                Output.WriteLine($"  ⚠ SKIPPED: {path} (insufficient data)");
            }
        }

        // Sort by alpha (best to worst) and print consolidated report
        var ranked = signalResults
            .OrderByDescending(r => r.Summary.MedianExcessReturn30d)
            .ToList();

        Output.WriteLine("\n╔══════════════════════════════════════════════════════════════════════════════════╗");
        Output.WriteLine("║  SIGNAL-LEVEL ALPHA REPORT — sorted by Median Excess 30d                       ║");
        Output.WriteLine("╠═══════════════════════════════════════════════════════════════╤═════════╤════════╣");
        Output.WriteLine("║  Signal Path                                                 │ Excess  │ Hit %  ║");
        Output.WriteLine("╠═══════════════════════════════════════════════════════════════╪═════════╪════════╣");

        foreach (var (path, summary) in ranked)
        {
            var excess = summary.MedianExcessReturn30d;
            var hit = summary.HitRate;
            var indicator = excess > 0.005 ? "✓" : excess < -0.005 ? "✗" : "─";
            Output.WriteLine($"║  {indicator} {path,-57}│ {excess,6:+0.0%;-0.0%} │ {hit,5:P0} ║");
        }

        Output.WriteLine("╚═══════════════════════════════════════════════════════════════╧═════════╧════════╝");

        // Write machine-readable report
        var reportLines = new List<string> { "Signal,MedianExcess30d,HitRate30d,MeanExcess30d,MeanExcess14d,HitRate14d,WeeksWithData,Grade" };
        foreach (var (path, summary) in ranked)
        {
            reportLines.Add($"{path},{summary.MedianExcessReturn30d:F4},{summary.HitRate:F3},{summary.AvgExcessReturn30d:F4},{summary.AvgExcessReturn14d:F4},{summary.HitRate14d:F3},{summary.WeeksWithData},{BacktestResultWriter.Grade(summary)}");
        }
        var reportPath = Path.Combine(AppContext.BaseDirectory, "signal-alpha-report.csv");
        await File.WriteAllLinesAsync(reportPath, reportLines);
        Output.WriteLine($"\n  Report written to: {reportPath}");

        // Summary stats
        var positive = ranked.Count(r => r.Summary.MedianExcessReturn30d > 0.005);
        var negative = ranked.Count(r => r.Summary.MedianExcessReturn30d < -0.005);
        var neutral = ranked.Count - positive - negative;
        Output.WriteLine($"\n  Signals with positive alpha: {positive}");
        Output.WriteLine($"  Signals with negative alpha: {negative}");
        Output.WriteLine($"  Signals neutral (±0.5%):     {neutral}");
        Output.WriteLine($"  Total signals tested:        {ranked.Count}");
    }

    /// <summary>
    /// Discovers all (Pillar, Leaf, Signal) paths from scored stocks.
    /// Scans the FourPillar dimension tree of all stocks and collects unique signal paths.
    /// </summary>
    private static List<(string Pillar, string Leaf, string Signal)> DiscoverSignalPaths(
        IReadOnlyList<ScoredStock> universe)
    {
        var paths = new HashSet<(string, string, string)>();

        foreach (var stock in universe)
        {
            if (stock.FourPillar?.Pillars is not { } pillars) continue;

            foreach (var pillar in pillars)
            {
                foreach (var leaf in pillar.SubScores)
                {
                    foreach (var signal in leaf.SubScores)
                    {
                        paths.Add((pillar.Name, leaf.Name, signal.Name));
                    }
                }
            }
        }

        return paths.OrderBy(p => p.Item1).ThenBy(p => p.Item2).ThenBy(p => p.Item3).ToList();
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // INFRASTRUCTURE
    // ═══════════════════════════════════════════════════════════════════════════════

    private async Task<Models.ScenarioSummary> RunScenario(
        Func<ScoredStock, double?> criterion,
        string criterionName,
        DataDependency dependencies)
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
            CancellationToken.None);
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
