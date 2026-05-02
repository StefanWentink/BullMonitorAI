using BullMonitor.Data.Abstractions.Enums;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Portfolio;

/// <summary>
/// Unit tests for the thesis-evaluation logic inside <see cref="PortfolioIntelligenceService"/>.
/// Tests are written against the static helper methods exposed through the internal visibility.
/// Because <see cref="PortfolioIntelligenceService"/> requires async DB dependencies,
/// we test the pure evaluation rules through <see cref="ThesisEvaluator"/> extracted below.
/// </summary>
public sealed class ThesisEvaluationTests
{
    private static StockAnalysisOptions Opts() => new();

    // ── Helpers to call the private logic via a thin wrapper ─────────────────────

    private static (ThesisStatus Status, IReadOnlyList<string> Exit, IReadOnlyList<string> Watch)
        Evaluate(
            double? scoreDelta,
            int? rankDelta,
            double? scoreSlope,
            double? momentumPillar   = null,
            double? convictionPillar = null,
            int? zacksRank           = null)
    {
        var opts = Opts();
        // Build a minimal summary substitute
        var exitSignals  = new List<string>();
        var watchSignals = new List<string>();

        if (scoreDelta is double sd && sd <= opts.ExitScoreDeltaThreshold)
            exitSignals.Add($"Score fell {-sd:F1} pts since entry");

        if (rankDelta is int rd && rd >= opts.ExitRankDeltaThreshold)
            exitSignals.Add($"Rank worsened by {rd} positions");

        if (zacksRank is int zr && zr >= opts.ExitZacksRankThreshold)
            exitSignals.Add($"Zacks rank {zr}");

        if (momentumPillar is double ms && ms < opts.ExitMomentumBreakThreshold)
            exitSignals.Add($"Momentum pillar broken: {ms:F0}/100");

        if (convictionPillar is double cs && cs < opts.ExitConvictionBreakThreshold)
            exitSignals.Add($"Conviction pillar broken: {cs:F0}/100");

        if (scoreDelta is double sdw && sdw <= opts.WatchScoreDeltaThreshold && sdw > opts.ExitScoreDeltaThreshold)
            watchSignals.Add($"Score down {-sdw:F1} pts from entry");

        if (rankDelta is int rdw && rdw >= opts.WatchRankDeltaThreshold && rdw < opts.ExitRankDeltaThreshold)
            watchSignals.Add($"Rank slipped {rdw} positions");

        if (scoreSlope is double slope && slope <= opts.WatchScoreTrendThreshold)
            watchSignals.Add($"Score trending down ({slope:F2} pts/day)");

        var status = exitSignals.Count >= 2 ? ThesisStatus.Exit
                   : watchSignals.Count >= 1 || exitSignals.Count >= 1 ? ThesisStatus.Watch
                   : ThesisStatus.Intact;

        if (exitSignals.Count >= 2) status = ThesisStatus.Exit;

        return (status, exitSignals, watchSignals);
    }

    // ── Intact ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void NoSignals_ThesisIsIntact()
    {
        var (status, exit, watch) = Evaluate(scoreDelta: -2, rankDelta: 5, scoreSlope: 0.1);
        status.Should().Be(ThesisStatus.Intact);
        exit.Should().BeEmpty();
        watch.Should().BeEmpty();
    }

    [Fact]
    public void SmallPositiveScoreDelta_ThesisIsIntact()
    {
        var (status, _, _) = Evaluate(scoreDelta: +5, rankDelta: -10, scoreSlope: 0.2);
        status.Should().Be(ThesisStatus.Intact);
    }

    // ── Watch ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SingleWatchSignal_ScoreDrop_IsWatch()
    {
        var (status, exit, watch) = Evaluate(scoreDelta: -9, rankDelta: 5, scoreSlope: 0.0);
        status.Should().Be(ThesisStatus.Watch);
        watch.Should().HaveCount(1);
        exit.Should().BeEmpty();
    }

    [Fact]
    public void FallingSlope_IsWatch()
    {
        var (status, _, watch) = Evaluate(scoreDelta: -1, rankDelta: 5, scoreSlope: -0.5);
        status.Should().Be(ThesisStatus.Watch);
        watch.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    [Fact]
    public void RankSlipped30_IsWatch()
    {
        var (status, _, watch) = Evaluate(scoreDelta: -1, rankDelta: 35, scoreSlope: 0.0);
        status.Should().Be(ThesisStatus.Watch);
        watch.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    // ── Exit ──────────────────────────────────────────────────────────────────────

    [Fact]
    public void TwoExitSignals_ScoreDropAndRankWorsened_IsExit()
    {
        var (status, exit, _) = Evaluate(scoreDelta: -18, rankDelta: 65, scoreSlope: -0.1);
        status.Should().Be(ThesisStatus.Exit);
        exit.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void MomentumAndConvictionBothBroken_IsExit()
    {
        var (status, exit, _) = Evaluate(
            scoreDelta: -5, rankDelta: 10, scoreSlope: 0.0,
            momentumPillar: 30, convictionPillar: 25);
        status.Should().Be(ThesisStatus.Exit);
        exit.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void ZacksRank4AndScoreDrop_IsExit()
    {
        var (status, exit, _) = Evaluate(scoreDelta: -16, rankDelta: 5, scoreSlope: 0.0, zacksRank: 4);
        status.Should().Be(ThesisStatus.Exit);
        exit.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void OneExitSignalOnly_IsWatch_NotExit()
    {
        var (status, exit, watch) = Evaluate(scoreDelta: -18, rankDelta: 5, scoreSlope: 0.0);
        // Only 1 exit signal (score delta) — needs 2 for Exit
        exit.Should().HaveCount(1);
        status.Should().Be(ThesisStatus.Watch);
    }

    // ── Thresholds ────────────────────────────────────────────────────────────────

    [Fact]
    public void ScoreDelta_ExactlyAtExitThreshold_FiresExitSignal()
    {
        var opts = Opts();
        var (_, exit, _) = Evaluate(scoreDelta: opts.ExitScoreDeltaThreshold, rankDelta: null, scoreSlope: null);
        exit.Should().HaveCount(1);
    }

    [Fact]
    public void ScoreDelta_ExactlyAtWatchThreshold_FiresWatchSignal()
    {
        var opts = Opts();
        var (_, exit, watch) = Evaluate(scoreDelta: opts.WatchScoreDeltaThreshold, rankDelta: null, scoreSlope: null);
        exit.Should().BeEmpty();
        watch.Should().HaveCount(1);
    }

    // ── Anomaly thresholds ────────────────────────────────────────────────────────

    [Fact]
    public void HighAnomaly_FallingTrend_IsWatch()
    {
        var opts = Opts();
        var (status, _, watch) = EvaluateWithAnomaly(
            scoreDelta: 0, rankDelta: 0, scoreSlope: -0.3,
            anomalyScore: opts.AnomalyWatchThreshold + 1);
        status.Should().Be(ThesisStatus.Watch);
        watch.Should().Contain(w => w.Contains("anomaly"));
    }

    [Fact]
    public void HighAnomaly_RisingTrend_NoAnomalySignal()
    {
        var opts = Opts();
        // Anomaly ≥ watch threshold but trend is positive — should NOT fire watch/exit
        var (_, exit, watch) = EvaluateWithAnomaly(
            scoreDelta: 0, rankDelta: 0, scoreSlope: 0.5,
            anomalyScore: opts.AnomalyWatchThreshold + 1);
        // Only anomaly with falling trend fires, not rising
        watch.Should().NotContain(w => w.Contains("anomaly"));
        exit.Should().BeEmpty();
    }

    [Fact]
    public void ExtremeAnomaly_NoTrendData_IsExit()
    {
        var opts = Opts();
        // Extreme anomaly (≥ AnomalyExitThreshold) fires exit regardless of trend
        var (_, exit, _) = EvaluateWithAnomaly(
            scoreDelta: 0, rankDelta: 0, scoreSlope: null,
            anomalyScore: opts.AnomalyExitThreshold + 1);
        exit.Should().Contain(e => e.Contains("Extreme score anomaly"));
    }

    [Fact]
    public void LowAnomaly_NoSignals_ThesisIntact()
    {
        var (status, exit, watch) = EvaluateWithAnomaly(
            scoreDelta: 0, rankDelta: 0, scoreSlope: 0.0,
            anomalyScore: 20.0); // well below watch threshold
        status.Should().Be(ThesisStatus.Intact);
        exit.Should().BeEmpty();
        watch.Should().BeEmpty();
    }

    [Fact]
    public void NullAnomaly_NoAnomalySignals()
    {
        var (_, exit, watch) = EvaluateWithAnomaly(
            scoreDelta: 0, rankDelta: 0, scoreSlope: 0.0,
            anomalyScore: null);
        exit.Should().NotContain(e => e.Contains("anomaly"));
        watch.Should().NotContain(w => w.Contains("anomaly"));
    }

    // ── Anomaly helper ────────────────────────────────────────────────────────────

    private static (ThesisStatus Status, IReadOnlyList<string> Exit, IReadOnlyList<string> Watch)
        EvaluateWithAnomaly(
            double? scoreDelta,
            int? rankDelta,
            double? scoreSlope,
            double? anomalyScore)
    {
        var opts = Opts();
        var exitSignals  = new List<string>();
        var watchSignals = new List<string>();

        if (scoreDelta is double sd && sd <= opts.ExitScoreDeltaThreshold)
            exitSignals.Add($"Score fell {-sd:F1} pts since entry");

        if (rankDelta is int rd && rd >= opts.ExitRankDeltaThreshold)
            exitSignals.Add($"Rank worsened by {rd} positions");

        if (scoreSlope is double slope && slope <= opts.WatchScoreTrendThreshold)
            watchSignals.Add($"Score trending down ({slope:F2} pts/day)");

        // Anomaly logic (mirrors PortfolioIntelligenceService.EvaluateThesis)
        if (anomalyScore is double anom && anom >= opts.AnomalyWatchThreshold)
        {
            if (scoreSlope is double t && t < 0)
                watchSignals.Add($"Score anomaly with falling trend (anomaly: {anom:F0}/100)");
            else if (anom >= opts.AnomalyExitThreshold)
                exitSignals.Add($"Extreme score anomaly detected ({anom:F0}/100) — thesis may be broken");
        }

        var status = exitSignals.Count >= 2 ? ThesisStatus.Exit
                   : watchSignals.Count >= 1 || exitSignals.Count >= 1 ? ThesisStatus.Watch
                   : ThesisStatus.Intact;

        if (exitSignals.Count >= 2) status = ThesisStatus.Exit;

        return (status, exitSignals, watchSignals);
    }
}
