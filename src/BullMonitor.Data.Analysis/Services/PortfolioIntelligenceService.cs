using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Enums;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Answers Q2: "I own these positions — which should I sell, and what should I replace it with?"
/// <para>
/// Thesis evaluation rules (configurable thresholds in <see cref="StockAnalysisOptions"/>):
/// <list type="bullet">
///   <item>Exit — any <b>2+</b> exit signals fire.</item>
///   <item>Watch — any <b>1</b> watch signal fires (and fewer than 2 exit signals).</item>
///   <item>Intact — no threshold breaches.</item>
/// </list>
/// </para>
/// </summary>
public sealed class PortfolioIntelligenceService(
    IEntityQueryService<StockTransaction> TransactionQuery,
    IStockAnalysisService AnalysisService,
    IStockScoreHistoryRepository ScoreHistory,
    IEnumerable<IScoreContributor> Contributors,
    IOptions<StockAnalysisOptions> Options)
    : IPortfolioIntelligenceService
{
    public async Task<IReadOnlyList<PortfolioPosition>> GetPositionHealthAsync(CancellationToken cancellationToken)
    {
        var positions = await BuildPositionsAsync(null, cancellationToken);
        return positions
            .OrderBy(p => p.ThesisStatus == ThesisStatus.Exit  ? 0
                        : p.ThesisStatus == ThesisStatus.Watch  ? 1
                        : 2)
            .ThenBy(p => p.ScoreDelta ?? 0)
            .ToList();
    }

    public async Task<PortfolioPosition?> GetPositionAsync(string symbol, CancellationToken cancellationToken)
    {
        var positions = await BuildPositionsAsync(symbol, cancellationToken);
        return positions.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ReplacementCandidate>> GetReplacementCandidatesAsync(
        int stockId, int count, CancellationToken cancellationToken)
    {
        var opts = Options.Value;

        var positionHealth = await BuildPositionsAsync(null, cancellationToken);
        var exiting = positionHealth.FirstOrDefault(p => p.StockId == stockId);
        if (exiting is null) return [];

        var heldStockIds = positionHealth.Select(p => p.StockId).ToHashSet();
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);
        var velocities = await GetVelocitiesAsync(cancellationToken);

        return BuildCandidates(exiting, ranked, heldStockIds, velocities, opts, count);
    }

    public async Task<IReadOnlyList<PortfolioAction>> GetPortfolioActionsAsync(CancellationToken cancellationToken)
    {
        var positions = await BuildPositionsAsync(null, cancellationToken);
        var actionable = positions
            .Where(p => p.ThesisStatus != ThesisStatus.Intact)
            .ToList();

        return actionable
            .Select(p => new PortfolioAction
            {
                Position      = p,
                Replacement   = p.TopReplacement,
                ActionLabel   = p.ThesisStatus == ThesisStatus.Exit ? "Consider selling" : "Watch closely",
                PrimaryReason = p.ExitSignals.FirstOrDefault() ?? p.WatchSignals.FirstOrDefault() ?? "",
                UrgencyScore  = ComputeUrgency(p),
            })
            .OrderByDescending(a => a.UrgencyScore)
            .ToList();
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<PortfolioPosition>> BuildPositionsAsync(
        string? filterSymbol,
        CancellationToken cancellationToken)
    {
        var opts = Options.Value;

        // 1. Load open positions (net shares > 0)
        var allTxns = await TransactionQuery.Get(
            t => t.Stock != null,
            cancellationToken);

        var openPositions = allTxns
            .GroupBy(t => t.StockId)
            .Where(g => g.Sum(t => t.Quantity) > 0)
            .Select(g =>
            {
                var buys = g.Where(t => t.Quantity > 0).OrderBy(t => t.TransactionDate).ToList();
                var firstBuy = buys.First();
                var netQty   = g.Sum(t => t.Quantity);
                var totalBuyQty = buys.Sum(t => t.Quantity);
                var avgPrice = totalBuyQty > 0 ? buys.Sum(t => t.Quantity * t.PricePerShare) / totalBuyQty : 0m;
                return new
                {
                    StockId            = g.Key,
                    Symbol             = firstBuy.Stock.Symbol,
                    Name               = firstBuy.Stock.Name,
                    EntryDate          = DateOnly.FromDateTime(firstBuy.TransactionDate),
                    EntryPrice         = avgPrice,
                    EntryOverallScore  = firstBuy.EntryOverallScore,
                    EntryRank          = firstBuy.EntryRank,
                };
            })
            .Where(p => filterSymbol is null || p.Symbol.Equals(filterSymbol, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (openPositions.Count == 0) return [];

        // 2. Current scores (ranked universe)
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);
        var scoreMap = ranked.ToDictionary(r => r.StockId);

        // 3. Score velocity (OLS from 20-day history)
        var velocities = await GetVelocitiesAsync(cancellationToken);

        // 4. Anomaly scores — run in parallel across all positions
        var anomalyScores = await GetAnomalyScoresAsync(
            openPositions.Select(p => p.StockId).ToList(), cancellationToken);

        var heldIds = openPositions.Select(p => p.StockId).ToHashSet();

        var result = new List<PortfolioPosition>(openPositions.Count);
        foreach (var pos in openPositions)
        {
            scoreMap.TryGetValue(pos.StockId, out var summary);
            velocities.TryGetValue(pos.StockId, out var vel);
            anomalyScores.TryGetValue(pos.StockId, out var anomaly);

            var currentScore = summary?.Scores.OverallScore;
            var scoreDelta   = (currentScore.HasValue && pos.EntryOverallScore.HasValue)
                ? currentScore.Value - pos.EntryOverallScore.Value
                : (double?)null;

            var currentRank = summary?.Rank;  // populated by GetRankedStocks
            var rankDelta   = (currentRank.HasValue && pos.EntryRank.HasValue)
                ? currentRank.Value - pos.EntryRank.Value
                : (int?)null;

            var (exitSignals, watchSignals) = EvaluateThesis(
                summary, scoreDelta, rankDelta, vel, anomaly, opts);

            var status = exitSignals.Count >= 2 ? ThesisStatus.Exit
                       : exitSignals.Count == 1 ? ThesisStatus.Exit   // 1 exit + any watch = Exit
                       : watchSignals.Count >= 1 ? ThesisStatus.Watch
                       : ThesisStatus.Intact;

            // Correct: need 2 exit signals for Exit; 1 exit signal should be Watch
            // Re-evaluate:
            status = exitSignals.Count >= 2 ? ThesisStatus.Exit
                   : watchSignals.Count >= 1 || exitSignals.Count >= 1 ? ThesisStatus.Watch
                   : ThesisStatus.Intact;

            // Override to Exit when 2+ fire (exit signals carry more weight)
            if (exitSignals.Count >= 2) status = ThesisStatus.Exit;

            ReplacementCandidate? top = null;
            if (status == ThesisStatus.Exit && summary is not null)
            {
                var candidates = BuildCandidates(
                    BuildMinimalPosition(pos.StockId, currentScore),
                    ranked, heldIds, velocities, opts, count: 1);
                top = candidates.FirstOrDefault();
            }

            result.Add(new PortfolioPosition
            {
                StockId           = pos.StockId,
                Symbol            = pos.Symbol,
                Name              = pos.Name,
                EntryDate         = pos.EntryDate,
                EntryPrice        = pos.EntryPrice,
                EntryOverallScore = pos.EntryOverallScore,
                EntryRank         = pos.EntryRank,
                CurrentScore      = currentScore,
                CurrentRank       = currentRank,
                DataCoverage      = summary?.TipRanksDataDate is not null ? 1.0 : 0.5,
                ScoreDelta        = scoreDelta.HasValue  ? Math.Round(scoreDelta.Value, 1)  : null,
                RankDelta         = rankDelta,
                ScoreTrend        = vel?.ScoreTrend,
                ScoreMomentum     = vel?.Momentum ?? "Insufficient data",
                MomentumScore     = summary?.Scores.MomentumScore,
                ConvictionScore   = summary?.Scores.AnalystConvictionScore,
                GrowthScore       = summary?.Scores.GrowthScore,
                QualityScore      = summary?.Scores.FundamentalScore,
                ThesisStatus      = status,
                ExitSignals       = exitSignals,
                WatchSignals      = watchSignals,
                AnomalyScore      = anomaly,
                TopReplacement    = top,
            });
        }

        return result;
    }

    private async Task<Dictionary<int, ScoreVelocity>> GetVelocitiesAsync(CancellationToken cancellationToken)
    {
        var window = await ScoreHistory.GetRecentWindowAllAsync(30, cancellationToken);
        return ScoreVelocityCalculator.Compute(window);
    }

    /// <summary>
    /// Runs the ScoreAnomaly contributor (if registered) for each stock in <paramref name="stockIds"/>.
    /// Returns a map of StockId → anomaly score (0–100). Missing entries = contributor absent or
    /// insufficient history.
    /// </summary>
    private async Task<Dictionary<int, double>> GetAnomalyScoresAsync(
        IReadOnlyList<int> stockIds,
        CancellationToken cancellationToken)
    {
        var anomalyContributor = Contributors.FirstOrDefault(c => c.Name == "ScoreAnomaly");
        if (anomalyContributor is null) return [];

        var results = new ConcurrentDictionary<int, double>();

        // Run anomaly detection per position — each call hits the DB for that stock's history.
        // For small portfolios (typical: ≤30 positions) this is acceptable.
        var tasks = stockIds.Select(async stockId =>
        {
            // Build a minimal StockAnalysisData stub — ScoreAnomalyContributor only reads
            // history via IStockScoreHistoryRepository; it does not use other StockAnalysisData fields.
            var stub = new StockAnalysisData { Stock = new() { Id = stockId, Symbol = "", Name = "" } };
            var result = await anomalyContributor.ComputeAsync(stub, cancellationToken);
            if (result is not null)
                results[stockId] = result.Score;
        });

        await Task.WhenAll(tasks);
        return new Dictionary<int, double>(results);
    }

    private static (List<string> ExitSignals, List<string> WatchSignals) EvaluateThesis(
        Models.StockSummaryResult? summary,
        double? scoreDelta,
        int? rankDelta,
        ScoreVelocity? vel,
        double? anomalyScore,
        StockAnalysisOptions opts)
    {
        var exit  = new List<string>();
        var watch = new List<string>();

        // ── Exit signals ─────────────────────────────────────────────────────────
        if (scoreDelta is double sd && sd <= opts.ExitScoreDeltaThreshold)
            exit.Add($"Score fell {-sd:F1} pts since entry");

        if (rankDelta is int rd && rd >= opts.ExitRankDeltaThreshold)
        {
            var prevRank = (summary?.Rank ?? rd) - rd;
            exit.Add($"Rank worsened from #{prevRank} to #{summary?.Rank}");
        }

        if (summary?.ZacksRank is byte zr && zr >= opts.ExitZacksRankThreshold)
            exit.Add($"Zacks estimate revisions turned negative (Rank {zr})");

        if (summary?.Scores.MomentumScore is double ms && ms < opts.ExitMomentumBreakThreshold)
            exit.Add($"Momentum pillar broken: {ms:F0}/100");

        if (summary?.Scores.AnalystConvictionScore is double cs && cs < opts.ExitConvictionBreakThreshold)
            exit.Add($"Conviction pillar broken: {cs:F0}/100");

        // ── Watch signals ────────────────────────────────────────────────────────
        if (scoreDelta is double sdw && sdw <= opts.WatchScoreDeltaThreshold && sdw > opts.ExitScoreDeltaThreshold)
            watch.Add($"Score down {-sdw:F1} pts from entry");

        if (rankDelta is int rdw && rdw >= opts.WatchRankDeltaThreshold && rdw < opts.ExitRankDeltaThreshold)
            watch.Add($"Rank slipped {rdw} positions");

        if (vel?.ScoreTrend is double slope && slope <= opts.WatchScoreTrendThreshold)
            watch.Add($"Score trending down ({slope:F2} pts/day)");

        // Anomaly watch: high anomaly (>70) + falling trend = early-exit caution.
        // High anomaly alone is ambiguous — it could be a breakout.
        if (anomalyScore is double anom && anom >= opts.AnomalyWatchThreshold)
        {
            if (vel?.ScoreTrend is double t && t < 0)
                watch.Add($"Score anomaly with falling trend (anomaly: {anom:F0}/100)");
            else if (anom >= opts.AnomalyExitThreshold)
                exit.Add($"Extreme score anomaly detected ({anom:F0}/100) — thesis may be broken");
        }

        return (exit, watch);
    }

    private static IReadOnlyList<ReplacementCandidate> BuildCandidates(
        PortfolioPosition exiting,
        IReadOnlyList<Models.StockSummaryResult> ranked,
        HashSet<int> heldStockIds,
        Dictionary<int, ScoreVelocity> velocities,
        StockAnalysisOptions opts,
        int count)
    {
        var exitScore = exiting.CurrentScore ?? 0;

        return ranked
            .Where(r => !heldStockIds.Contains(r.StockId))
            .Where(r => r.Scores.OverallScore.HasValue)
            .Where(r => r.Scores.OverallScore!.Value >= exitScore + opts.ReplacementMinScoreImprovement)
            .Where(r => r.TipRanksDataDate is not null)
            .Where(r =>
            {
                velocities.TryGetValue(r.StockId, out var vel);
                return vel is null || vel.Momentum != "Falling";
            })
            .Select(r =>
            {
                velocities.TryGetValue(r.StockId, out var vel);
                var improvement = r.Scores.OverallScore!.Value - exitScore;
                var netBenefit  = improvement - opts.TransactionCostPenalty;
                return new ReplacementCandidate
                {
                    StockId           = r.StockId,
                    Symbol            = r.Symbol,
                    Name              = r.Name,
                    CurrentScore      = Math.Round(r.Scores.OverallScore!.Value, 1),
                    CurrentRank       = r.Rank,
                    ScoreMomentum     = vel?.Momentum ?? "Insufficient data",
                    InvestmentProfile = r.Scores.BuyAdvice,
                    ScoreImprovement  = Math.Round(improvement, 1),
                    NetBenefit        = Math.Round(netBenefit, 1),
                    Reasons           = BuildReplacementReasons(r, improvement),
                };
            })
            .Where(c => c.NetBenefit > 0)
            .OrderByDescending(c => c.NetBenefit)
            .Take(count)
            .ToList();
    }

    private static IReadOnlyList<string> BuildReplacementReasons(
        Models.StockSummaryResult r,
        double improvement)
    {
        var reasons = new List<string>(3);

        if (r.Scores.OverallScore.HasValue)
            reasons.Add($"Score {r.Scores.OverallScore:F0}/100 — {improvement:F1} pts improvement");

        if (r.ZacksRank is byte zr && zr <= 2)
            reasons.Add($"Zacks Rank {zr} — strong estimate revisions");

        if (r.SmartScore is int ss && ss >= 8)
            reasons.Add($"TipRanks SmartScore {ss}/10");

        if (r.Scores.MomentumScore is double ms && ms >= 65)
            reasons.Add($"Momentum pillar {ms:F0}/100");

        if (r.Scores.GrowthScore is double gs && gs >= 65)
            reasons.Add($"Growth pillar {gs:F0}/100");

        return reasons.Take(3).ToList();
    }

    private static PortfolioPosition BuildMinimalPosition(int stockId, double? currentScore) =>
        new()
        {
            StockId = stockId,
            Symbol  = "",
            Name    = "",
            CurrentScore = currentScore,
        };

    private static int ComputeUrgency(PortfolioPosition p)
    {
        var urgency = p.ThesisStatus == ThesisStatus.Exit ? 50 : 0;
        urgency += p.ExitSignals.Count * 15;
        urgency += p.WatchSignals.Count * 5;
        if (p.ScoreDelta.HasValue) urgency += (int)Math.Min(Math.Abs(p.ScoreDelta.Value), 20);
        return Math.Min(urgency, 100);
    }
}
