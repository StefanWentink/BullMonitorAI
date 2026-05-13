using System.Collections.Concurrent;
using BullMonitor.Backtest.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Rolling weekly backtest scenarios.
/// Each test ranks stocks by a different criterion and measures if top-N picks
/// outperform the universe median and SPY over the following 30 days.
///
/// <para><b>Interpretation guide:</b></para>
/// <list type="bullet">
///   <item><b>Avg Pick Return 30d</b>: absolute average return of the top-N picks</item>
///   <item><b>Avg Universe Return 30d</b>: average return of all scored stocks (baseline)</item>
///   <item><b>Avg Excess Return 30d</b>: picks minus universe median (alpha)</item>
///   <item><b>Hit Rate</b>: % of picks that beat the universe median (>50% = better than random)</item>
///   <item><b>Top 10% Rate</b>: % of picks in the top decile of the universe (>10% = significant)</item>
///   <item><b>Avg SPY Return 30d</b>: market benchmark for the same period</item>
/// </list>
/// </summary>
[Collection("Backtest")]
public class RollingBacktestScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    // ── Configuration ────────────────────────────────────────────────────────────
    // EndDate must leave 30+ days for forward returns to be measurable.
    // StartDate is computed per-scenario based on data source dependencies.
    // As data accumulates over time, each scenario's window automatically grows.

    private static readonly DateOnly EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-16);
    private const int TopN = 20;

    /// <summary>Thread-safe collection of all scenario summaries for consolidated output.</summary>
    private static readonly ConcurrentBag<Models.ScenarioSummary> AllSummaries = [];

    // ── Scenarios ────────────────────────────────────────────────────────────────
    // Each scenario declares its DataDependency so the backtest window
    // automatically starts from the earliest date where all required data exists.

    // Shorthand constants for readability
    private const DataDependency Core = DataDependency.CoreData;
    private const DataDependency TR = DataDependency.TipRanks;
    private const DataDependency TRΔ = DataDependency.TipRanksDeltas;
    private const DataDependency ZK = DataDependency.Zacks;
    private const DataDependency FV = DataDependency.Finviz;
    private const DataDependency AllSources = Core | TR | TRΔ | ZK | FV;

    [Fact(DisplayName = "Scenario 1: Top 20 by ConvictionScore")]
    public async Task TopN_ByConvictionScore()
    {
        var summary = await RunScenario(
            s => s.ConvictionScore,
            "ConvictionScore",
            AllSources); // Composite of ring scores — uses everything

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 2: Top 20 by AdjustedConvictionScore")]
    public async Task TopN_ByAdjustedConvictionScore()
    {
        var summary = await RunScenario(
            s => s.AdjustedConvictionScore,
            "AdjustedConvictionScore",
            AllSources);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 3: Top 20 by FoundationScore")]
    public async Task TopN_ByFoundationScore()
    {
        var summary = await RunScenario(
            s => s.FoundationScore,
            "FoundationScore",
            Core); // Foundation uses EDGAR, earnings, prices — no TipRanks/Zacks/Finviz required

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 4: Top 20 by OpportunityScore")]
    public async Task TopN_ByOpportunityScore()
    {
        var summary = await RunScenario(
            s => s.OpportunityScore,
            "OpportunityScore",
            AllSources);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 5: Top 20 by Foundation × Opportunity product")]
    public async Task TopN_ByFoundationTimesOpportunity()
    {
        var summary = await RunScenario(
            s => s.FoundationScore.HasValue && s.OpportunityScore.HasValue
                ? s.FoundationScore.Value * s.OpportunityScore.Value / 100.0
                : null,
            "Foundation × Opportunity",
            AllSources);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 6: Top 20 by Trajectory only (FourPillar)")]
    public async Task TopN_ByTrajectoryOnly()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.TrajectoryScore,
            "FourPillar.TrajectoryScore",
            Core | TR | TRΔ | ZK); // Trajectory: estimate revisions (Zacks), institutional (TipRanks), smart money (TipRanks deltas)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 7: Top 20 by ForwardMomentumScore")]
    public async Task TopN_ByForwardMomentumScore()
    {
        var summary = await RunScenario(
            s => s.ForwardMomentumScore,
            "ForwardMomentumScore",
            AllSources);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 8: Top 20 by OverallRingScore")]
    public async Task TopN_ByOverallRingScore()
    {
        var summary = await RunScenario(
            s => s.OverallRingScore,
            "OverallRingScore",
            AllSources);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 9: Top 20 by FourPillar ConvictionScore")]
    public async Task TopN_ByFourPillarConvictionScore()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.ConvictionScore,
            "FourPillar.ConvictionScore",
            AllSources); // Uses all four pillars

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 10: Top 20 by Foundation + Trajectory avg")]
    public async Task TopN_ByFoundationPlusTrajectory()
    {
        var summary = await RunScenario(
            s => s.FourPillar is { } fp
                ? (fp.FoundationScore + fp.TrajectoryScore) / 2.0
                : null,
            "Foundation + Trajectory avg",
            Core | TR | TRΔ | ZK);

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 11: Top 20 by LOWEST Environment (contrarian)")]
    public async Task TopN_ByLowestEnvironment()
    {
        var summary = await RunScenario(
            s => s.FourPillar is { } fp
                ? 100.0 - fp.EnvironmentScore
                : null,
            "Inverted Environment (contrarian)",
            Core | FV); // Environment uses prices + Finviz

        PrintSummary(summary);
    }

    // ── Pillar Baselines (measure progress over time) ────────────────────────────

    [Fact(DisplayName = "Scenario 12: Top 20 by Environment only")]
    public async Task TopN_ByEnvironmentOnly()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.EnvironmentScore,
            "FourPillar.EnvironmentScore",
            Core | FV); // Environment: TrendHealth (Finviz SMA/RSI), VolumeDynamics (prices+Finviz), RiskLevel (Finviz)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 13: Top 20 by Timing only")]
    public async Task TopN_ByTimingOnly()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.TimingScore,
            "FourPillar.TimingScore",
            Core | TR | TRΔ | ZK); // Timing: FreshCatalysts (analyst ratings + TipRanks deltas), SentimentShift (TipRanks + Zacks deltas)

        PrintSummary(summary);
    }

    // ── Environment Sub-Leaf Drill-Down ──────────────────────────────────────────

    [Fact(DisplayName = "Scenario 14: Environment leaf — TrendHealth")]
    public async Task TopN_ByTrendHealth()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.TrendHealthScore,
            "Environment.TrendHealth",
            Core | FV); // RS Rating (prices), SMA alignment (Finviz), MultiFrameReturn (Finviz)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 15: Environment leaf — VolumeDynamics")]
    public async Task TopN_ByVolumeDynamics()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.VolumeDynamicsScore,
            "Environment.VolumeDynamics",
            Core | FV); // RelativeVolume (Finviz), DistributionDays (prices), ShortVolumeTrend (FINRA), A/D line (prices)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 16: Environment leaf — RiskLevel")]
    public async Task TopN_ByRiskLevel()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.RiskLevelScore,
            "Environment.RiskLevel",
            Core | FV); // RSI (Finviz), Breakdown (Finviz SMA), PostRunExhaustion (Finviz), Drawdown (Finviz)

        PrintSummary(summary);
    }

    // ── Timing Sub-Leaf Drill-Down ───────────────────────────────────────────────

    [Fact(DisplayName = "Scenario 17: Timing leaf — FreshCatalysts")]
    public async Task TopN_ByFreshCatalysts()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.FreshCatalystsScore,
            "Timing.FreshCatalysts",
            Core | TR | TRΔ); // PT burst (analyst ratings), insider recency (core), consensus drift (TipRanks deltas)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 18: Timing leaf — SentimentShift")]
    public async Task TopN_BySentimentShift()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.SentimentShiftScore,
            "Timing.SentimentShift",
            Core | TR | TRΔ | ZK); // SmartScore trajectory (TipRanks deltas), Zacks rank delta, news sentiment (TipRanks)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 19: Timing leaf — PriceLagDetection")]
    public async Task TopN_ByPriceLagDetection()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.PriceLagDetectionScore,
            "Timing.PriceLagDetection",
            Core | TR); // PT gap (analyst ratings), analyst upside (ring leaf), inst buying (TipRanks), higher-low (prices)

        PrintSummary(summary);
    }

    // ── Trajectory Sub-Leaf Drill-Down ───────────────────────────────────────────

    [Fact(DisplayName = "Scenario 20: Trajectory leaf — EstimateRevisions")]
    public async Task TopN_ByEstimateRevisions()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.EstimateRevisionsScore,
            "Trajectory.EstimateRevisions",
            Core | ZK | TR); // Zacks rank, EPS revision, PT velocity (analyst ratings), analyst upside, revision breadth

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 21: Trajectory leaf — EarningsProof")]
    public async Task TopN_ByEarningsProof()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.EarningsProofScore,
            "Trajectory.EarningsProof",
            Core); // EPS/revenue beat streak (earnings history), surprise magnitude — all core data

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 22: Trajectory leaf — InstitutionalRecognition")]
    public async Task TopN_ByInstitutionalRecognition()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.InstitutionalRecognitionScore,
            "Trajectory.InstitutionalRecognition",
            Core | TR); // Hedge fund (13F core), institutional ownership (ring), investor flow (TipRanks), SmartScore (TipRanks)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 23: Trajectory leaf — SmartMoneyPositioning")]
    public async Task TopN_BySmartMoneyPositioning()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.SmartMoneyPositioningScore,
            "Trajectory.SmartMoneyPositioning",
            Core | TR); // Best analyst ratio (ring), insider cluster (core), options flow (TipRanks), short interest (ring)

        PrintSummary(summary);
    }

    // ── Foundation Sub-Leaf Drill-Down ────────────────────────────────────────────

    [Fact(DisplayName = "Scenario 24: Foundation leaf — Profitability")]
    public async Task TopN_ByProfitability()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.ProfitabilityScore,
            "Foundation.Profitability",
            Core | FV); // Gross/net/operating margin (EDGAR/ring), ROE (EDGAR), operating margin (Finviz)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 25: Foundation leaf — FinancialHealth")]
    public async Task TopN_ByFinancialHealth()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.FinancialHealthScore,
            "Foundation.FinancialHealth",
            Core | FV); // Piotroski (EDGAR), debt trend (EDGAR), current ratio (Finviz), earnings quality (EDGAR)

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 26: Foundation leaf — CompetitivePosition")]
    public async Task TopN_ByCompetitivePosition()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.CompetitivePositionScore,
            "Foundation.CompetitivePosition",
            Core); // All EDGAR-based: gross margin trend, R&D intensity, SGA leverage, dilution, SBC-adjusted FCF

        PrintSummary(summary);
    }

    [Fact(DisplayName = "Scenario 27: Foundation leaf — QuarterlyMomentum")]
    public async Task TopN_ByQuarterlyMomentum()
    {
        var summary = await RunScenario(
            s => s.FourPillar?.QuarterlyMomentumScore,
            "Foundation.QuarterlyMomentum",
            Core); // All EDGAR/ring-based: net margin trend, FCF trend, ROE trend, revenue acceleration

        PrintSummary(summary);
    }

    // ── Infrastructure ───────────────────────────────────────────────────────────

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

        // Write to file for persistent analysis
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
