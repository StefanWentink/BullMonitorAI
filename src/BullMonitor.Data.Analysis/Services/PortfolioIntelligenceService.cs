using System.Collections.Concurrent;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Enums;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using Microsoft.Extensions.Options;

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
internal sealed class PortfolioIntelligenceService(
    IEntityQueryService<StockTransaction> TransactionQuery,
    IEntityQueryService<Stock> StockQuery,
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
            .OrderBy(p => p.ThesisStatus == ThesisStatus.Exit ? 0
                        : p.ThesisStatus == ThesisStatus.Watch ? 1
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
                Position = p,
                Replacement = p.TopReplacement,
                ActionLabel = p.ThesisStatus == ThesisStatus.Exit ? "Consider selling" : "Watch closely",
                PrimaryReason = p.ExitSignals.FirstOrDefault() ?? p.WatchSignals.FirstOrDefault() ?? "",
                UrgencyScore = ComputeUrgency(p),
            })
            .OrderByDescending(a => a.UrgencyScore)
            .ToList();
    }

    public async Task<SwitchAnalysisResult?> GetSwitchAnalysisAsync(
        int fromStockId, int toStockId, CancellationToken cancellationToken)
    {
        var opts = Options.Value;
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);
        var from = ranked.FirstOrDefault(r => r.StockId == fromStockId);
        var to = ranked.FirstOrDefault(r => r.StockId == toStockId);
        if (from is null || to is null) return null;

        var fromScore = from.Scores.EffectiveScore ?? 0;
        var toScore = to.Scores.EffectiveScore ?? 0;
        var fromVel = from.ScoreVelocity28d ?? 0;
        var toVel = to.ScoreVelocity28d ?? 0;

        var momentumDelta = Math.Max(0, toVel - fromVel) * 2.0;
        var rawBenefit = toScore - fromScore + momentumDelta;
        var netBenefit = rawBenefit - opts.TransactionCostPenalty;

        var recommendation = netBenefit >= opts.SwitchMinNetBenefit ? "Upgrade"
                           : netBenefit >= 0 ? "Marginal — not worth the friction"
                           : "Hold current position";

        var reasons = BuildSwitchReasons(from, to, fromScore, toScore, fromVel, toVel, momentumDelta, netBenefit, opts);

        return new SwitchAnalysisResult
        {
            FromStockId = from.StockId,
            FromSymbol = from.Symbol,
            FromName = from.Name,
            FromOverallScore = Math.Round(fromScore, 1),
            FromScoreVelocity28d = from.ScoreVelocity28d,
            FromBuyAdvice = from.Scores.BuyAdvice,
            ToStockId = to.StockId,
            ToSymbol = to.Symbol,
            ToName = to.Name,
            ToOverallScore = Math.Round(toScore, 1),
            ToScoreVelocity28d = to.ScoreVelocity28d,
            ToBuyAdvice = to.Scores.BuyAdvice,
            SwitchScore = Math.Round(netBenefit, 1),
            Recommendation = recommendation,
            Reasons = reasons,
        };
    }

    public async Task<IReadOnlyList<ProactiveSwitchResult>> GetProactiveSwitchOpportunitiesAsync(
        CancellationToken cancellationToken)
    {
        var opts = Options.Value;
        var positions = await BuildPositionsAsync(null, cancellationToken);
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);

        var heldIds = positions.Select(p => p.StockId).ToHashSet();

        // Pool: exclude held stocks and stocks without TipRanks data.
        // No absolute score floor here — the quality floor is applied *per position* relative
        // to the held score, so we do not want to pre-filter with a fixed number.
        var pool = ranked
            .Where(r => !heldIds.Contains(r.StockId))
            .Where(r => r.Scores.EffectiveScore.HasValue && r.TipRanksDataDate is not null)
            .Take(opts.ProactiveSwitchCandidatePoolSize)
            .ToList();

        var results = new List<ProactiveSwitchResult>(positions.Count);

        foreach (var position in positions)
        {
            var heldScore = position.CurrentScore ?? 0;
            var heldVel = position.ScoreVelocity28d ?? 0;

            var allQualifying = pool
                .Select(r =>
                {
                    var toScore = r.Scores.EffectiveScore!.Value;
                    var toVel = r.ScoreVelocity28d ?? 0;

                    // ── Gate 1: trajectory must be meaningfully better ───────────
                    // This is the primary criterion. A candidate whose momentum is not
                    // clearly superior to the held position is not worth the friction.
                    var momentumAdvantage = toVel - heldVel;
                    if (momentumAdvantage < opts.ProactiveMinMomentumAdvantage) return null;

                    // ── Gate 2: quality floor ────────────────────────────────────
                    // Allow momentum replacements even when the candidate scores
                    // slightly below the held position — you are buying the trajectory,
                    // not the snapshot — but don't swap into something materially weaker.
                    var scoreDiff = toScore - heldScore;
                    if (scoreDiff < -opts.ProactiveMaxScoreDiscount) return null;

                    // ── net benefit: momentum-led ────────────────────────────────
                    // Momentum advantage is the primary driver.
                    // Score improvement (upside only) contributes a smaller secondary bonus.
                    // IsAccelerating adds a conviction kicker.
                    var momentumContribution = momentumAdvantage * opts.ProactiveMomentumWeight;
                    var scoreContribution = Math.Max(0, scoreDiff) * 0.3;
                    var accelerationBonus = r.IsAccelerating ? opts.AccelerationBonus : 0.0;
                    var netBenefit = momentumContribution + scoreContribution + accelerationBonus
                                     - opts.TransactionCostPenalty;
                    if (netBenefit < opts.SwitchMinNetBenefit) return null;

                    return new ProactiveSwitchOpportunity
                    {
                        StockId = r.StockId,
                        Symbol = r.Symbol,
                        Name = r.Name,
                        Sector = r.Sector,
                        CurrentPrice = r.CurrentPrice,
                        OverallScore = Math.Round(toScore, 1),
                        ScoreVelocity28d = r.ScoreVelocity28d,
                        CurrentRank = r.Rank,
                        BuyAdvice = r.Scores.BuyAdvice,
                        ScoreImprovement = Math.Round(scoreDiff, 1),
                        ConvictionScore = r.Scores.FourPillar?.ConvictionScore,
                        FoundationScore = r.Scores.FourPillar?.FoundationScore,
                        TrajectoryScore = r.Scores.FourPillar?.TrajectoryScore,
                        TimingScore = r.Scores.FourPillar?.TimingScore,
                        EnvironmentScore = r.Scores.FourPillar?.EnvironmentScore,
                        NetBenefit = Math.Round(netBenefit, 1),
                        Reasons = BuildProactiveReasons(r, heldScore, scoreDiff, momentumAdvantage, toVel, heldVel, opts),
                    };
                })
                .OfType<ProactiveSwitchOpportunity>()
                .OrderByDescending(c => c.NetBenefit)
                .ToList();

            var qualifyingCount = allQualifying.Count;
            var sellConviction = qualifyingCount >= 5 ? SellConviction.High
                                : qualifyingCount >= 3 ? SellConviction.Moderate
                                : SellConviction.Low;

            var candidates = allQualifying
                .Take(opts.ProactiveSwitchTopNPerPosition)
                .ToList();

            results.Add(new ProactiveSwitchResult
            {
                HeldStockId = position.StockId,
                HeldSymbol = position.Symbol,
                HeldScore = position.CurrentScore,
                HeldVelocity28d = position.ScoreVelocity28d,
                HeldPriceReturnSinceEntry = position.PriceReturnSinceEntry,
                Candidates = candidates,
                QualifyingAlternativeCount = qualifyingCount,
                SellConviction = sellConviction,
            });
        }

        return results
            .Where(r => r.Candidates.Count > 0)
            .OrderByDescending(r => r.Candidates[0].NetBenefit)
            .ToList();
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<PortfolioPosition>> BuildPositionsAsync(
        string? filterSymbol,
        CancellationToken cancellationToken)
    {
        var opts = Options.Value;

        // 1. Load open positions (net shares > 0)
        var allTransactions = await TransactionQuery
            .Get(
                t => t.Stock != null,
                cancellationToken);

        var stockDictionary = (await StockQuery
            .Get(
                s => allTransactions.Select(t => t.StockId).Contains(s.Id),
                cancellationToken)
            ).ToDictionary(s => s.Id, s => s);

        var openPositions = allTransactions
            .GroupBy(t => t.StockId)
            .Where(g => g.Sum(t => t.Quantity) > 0)
            .Select(g =>
            {
                var buys = g.Where(t => t.Quantity > 0).OrderBy(t => t.TransactionDate).ToList();
                var firstBuy = buys[0];
                var netQty = g.Sum(t => t.Quantity);
                var totalBuyQty = buys.Sum(t => t.Quantity);
                var avgPrice = totalBuyQty > 0
                    ? buys.Sum(t => t.Quantity * t.PricePerShare) / totalBuyQty
                    : 0m;
                var stock = stockDictionary[g.Key];

                return new
                {
                    StockId = g.Key,
                    stock.Symbol,
                    stock.Name,
                    EntryDate = DateOnly.FromDateTime(firstBuy.TransactionDate),
                    EntryPrice = avgPrice,
                    firstBuy.EntryOverallScore,
                    firstBuy.EntryRank,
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

            var currentScore = summary?.Scores.EffectiveScore;
            var scoreDelta = (currentScore.HasValue && pos.EntryOverallScore.HasValue)
                ? currentScore.Value - pos.EntryOverallScore.Value
                : (double?)null;

            var currentRank = summary?.Rank;  // populated by GetRankedStocks
            var rankDelta = (currentRank.HasValue && pos.EntryRank.HasValue)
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
                StockId = pos.StockId,
                Symbol = pos.Symbol,
                Name = pos.Name,
                EntryDate = pos.EntryDate,
                EntryPrice = pos.EntryPrice,
                EntryOverallScore = pos.EntryOverallScore,
                EntryRank = pos.EntryRank,
                CurrentScore = currentScore,
                CurrentRank = currentRank,
                DataCoverage = summary?.TipRanksDataDate is not null ? 1.0 : 0.5,
                ScoreDelta = scoreDelta.HasValue ? Math.Round(scoreDelta.Value, 1) : null,
                RankDelta = rankDelta,
                ScoreTrend = vel?.ScoreTrend,
                ScoreMomentum = vel?.Momentum ?? "Insufficient data",
                ScoreVelocity7d = summary?.ScoreVelocity7d,
                ScoreVelocity28d = summary?.ScoreVelocity28d,
                PriceReturnSinceEntry = summary?.CurrentPrice is decimal cp && pos.EntryPrice > 0
                    ? Math.Round((double)((cp - pos.EntryPrice) / pos.EntryPrice), 4)
                    : null,
                MomentumScore = summary?.Scores.MomentumScore,
                ConvictionScore = summary?.Scores.AnalystConvictionScore,
                GrowthScore = summary?.Scores.GrowthScore,
                QualityScore = summary?.Scores.FundamentalScore,
                ThesisStatus = status,
                ExitSignals = exitSignals,
                WatchSignals = watchSignals,
                AnomalyScore = anomaly,
                TopReplacement = top,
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
        var exit = new List<string>();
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
            .Where(r => r.Scores.EffectiveScore.HasValue)
            // For the exit/replacement path the candidate must score at least as well.
            // (Unlike the proactive scan we are not buying trajectory — we are evacuating
            // a deteriorating position and need at minimum equal quality.)
            .Where(r => r.Scores.EffectiveScore!.Value >= exitScore + opts.ReplacementMinScoreImprovement)
            .Where(r => r.TipRanksDataDate is not null)
            // Exclude candidates whose score is actively declining.
            .Where(r =>
            {
                velocities.TryGetValue(r.StockId, out var vel);
                return vel is null || vel.Momentum != "Falling";
            })
            .Select(r =>
            {
                velocities.TryGetValue(r.StockId, out var vel);
                var improvement = r.Scores.EffectiveScore!.Value - exitScore;
                // Momentum bonus: prefer candidates that are accelerating, not just scoring higher.
                var velBonus = (r.ScoreVelocity28d ?? 0) > 0 ? (r.ScoreVelocity28d ?? 0) * 0.3 : 0;
                var accelerationBonus = r.IsAccelerating ? opts.AccelerationBonus : 0.0;
                var netBenefit = improvement + velBonus + accelerationBonus - opts.TransactionCostPenalty;
                return new ReplacementCandidate
                {
                    StockId = r.StockId,
                    Symbol = r.Symbol,
                    Name = r.Name,
                    CurrentScore = Math.Round(r.Scores.EffectiveScore!.Value, 1),
                    CurrentRank = r.Rank,
                    ScoreMomentum = vel?.Momentum ?? "Insufficient data",
                    ScoreVelocity7d = r.ScoreVelocity7d,
                    ScoreVelocity28d = r.ScoreVelocity28d,
                    InvestmentProfile = r.Scores.BuyAdvice,
                    ScoreImprovement = Math.Round(improvement, 1),
                    NetBenefit = Math.Round(netBenefit, 1),
                    Reasons = BuildReplacementReasons(r, improvement),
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

        if (r.Scores.EffectiveScore.HasValue)
            reasons.Add($"Score {r.Scores.EffectiveScore:F0}/100 — {improvement:F1} pts quality improvement over the exited position.");

        if (r.ScoreVelocity28d is double vel28 && vel28 > 0)
            reasons.Add($"28d score velocity +{vel28:F1} pts — building momentum, not a dead-cat bounce.");

        if (r.IsAccelerating)
            reasons.Add("Accelerating (🔥) — score momentum is building across multiple dimensions.");

        if (r.ZacksRank is byte zr && zr <= 2)
            reasons.Add($"Zacks Rank {zr} — strong estimate revisions.");

        if (r.SmartScore is int ss && ss >= 8)
            reasons.Add($"TipRanks SmartScore {ss}/10.");

        if (r.Scores.MomentumScore is double ms && ms >= 65)
            reasons.Add($"Momentum pillar {ms:F0}/100.");

        return reasons.Take(3).ToList();
    }

    private static IReadOnlyList<string> BuildSwitchReasons(
        Models.StockSummaryResult from,
        Models.StockSummaryResult to,
        double fromScore,
        double toScore,
        double fromVel,
        double toVel,
        double momentumDelta,
        double netBenefit,
        StockAnalysisOptions opts)
    {
        var reasons = new List<string>();

        var scoreDiff = toScore - fromScore;
        if (scoreDiff > 0)
            reasons.Add($"{to.Symbol} scores {toScore:F0} vs {from.Symbol}'s {fromScore:F0} — a {scoreDiff:F1}-point quality improvement.");
        else if (scoreDiff < 0)
            reasons.Add($"{to.Symbol} scores {toScore:F0} vs {from.Symbol}'s {fromScore:F0} — {from.Symbol} has a {-scoreDiff:F1}-point quality advantage.");
        else
            reasons.Add($"Both stocks score {toScore:F0} — quality is equivalent.");

        if (momentumDelta > 0)
            reasons.Add($"{to.Symbol} has stronger score velocity (+{toVel:F1} pts/28d) vs {from.Symbol} ({fromVel:F1} pts/28d) — the {momentumDelta:F1}-point momentum bonus tips the scale.");
        else if (toVel < fromVel && fromVel > 0)
            reasons.Add($"{from.Symbol}'s 28-day score velocity ({fromVel:F1} pts) is higher than {to.Symbol}'s ({toVel:F1} pts) — {from.Symbol} is currently the stronger trend.");

        reasons.Add($"Transaction friction: −{opts.TransactionCostPenalty:F1} pts. Net switch benefit: {netBenefit:F1} pts (threshold: {opts.SwitchMinNetBenefit:F1}).");

        if (netBenefit >= opts.SwitchMinNetBenefit)
        {
            if (to.IsAccelerating) reasons.Add($"{to.Symbol} is accelerating — the 🔥 signal is active, meaning score momentum is building across multiple dimensions.");
            if (to.Scores.AnalystConvictionScore > from.Scores.AnalystConvictionScore)
                reasons.Add($"Analysts are more bullish on {to.Symbol} (conviction {to.Scores.AnalystConvictionScore:F0} vs {from.Scores.AnalystConvictionScore:F0}).");
        }
        else
        {
            reasons.Add($"The quality and momentum advantage does not clear the minimum switch benefit of {opts.SwitchMinNetBenefit:F1} pts. Selling {from.Symbol} and buying {to.Symbol} is not justified at current levels.");
        }

        return reasons;
    }

    private static IReadOnlyList<string> BuildProactiveReasons(
        Models.StockSummaryResult candidate,
        double heldScore,
        double scoreDiff,
        double momentumAdvantage,
        double candidateVel,
        double heldVel,
        StockAnalysisOptions opts)
    {
        var reasons = new List<string>(4);

        // Lead with the momentum story — this is WHY the candidate was selected.
        var heldVelLabel = heldVel >= 0 ? $"+{heldVel:F1}" : $"{heldVel:F1}";
        var candVelLabel = candidateVel >= 0 ? $"+{candidateVel:F1}" : $"{candidateVel:F1}";
        reasons.Add($"28d momentum: {candVelLabel} pts vs your position's {heldVelLabel} pts — {momentumAdvantage:F1}-pt trajectory advantage.");

        // Score comparison: be honest whether it is up, down, or flat.
        if (scoreDiff > 1.0)
            reasons.Add($"Also scores higher: {candidate.Scores.EffectiveScore:F0}/100 vs held {heldScore:F0}/100 (+{scoreDiff:F1} pts quality improvement).");
        else if (scoreDiff >= -opts.ProactiveMaxScoreDiscount)
            reasons.Add($"Comparable quality: {candidate.Scores.EffectiveScore:F0}/100 vs held {heldScore:F0}/100 — the momentum advantage is the edge here.");

        // Acceleration kicker.
        if (candidate.IsAccelerating)
            reasons.Add("Accelerating (🔥) — score momentum is building across multiple dimensions simultaneously.");

        // Analyst conviction when strong.
        if (candidate.Scores.AnalystConvictionScore >= 65)
            reasons.Add($"Analyst conviction {candidate.Scores.AnalystConvictionScore:F0}/100 with {candidate.AnalystCount} analysts covering.");

        return reasons.Take(3).ToList();
    }

    private static PortfolioPosition BuildMinimalPosition(int stockId, double? currentScore) =>
        new()
        {
            StockId = stockId,
            Symbol = "",
            Name = "",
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
