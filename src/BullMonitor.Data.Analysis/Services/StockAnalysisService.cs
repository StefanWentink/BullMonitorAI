using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Analysis.Services;

public sealed class StockAnalysisService(
    IStockAnalysisQuery Query,
    IStockScoreHistoryRepository ScoreHistory,
    IStockPriceService PriceService,
    IOptions<StockAnalysisOptions> Options,
    IMemoryCache Cache) : IStockAnalysisService
{
    public async Task<List<StockSummaryResult>> GetRankedStocks(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken);

        var rsRatings = await ComputeRsRatingsAsync(date, cancellationToken);
        foreach (var d in rawData)
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
                d.RsRating = rs;

        var history = await ScoreHistory.GetLatestPerStockAsync(cancellationToken);
        var threshold = Options.Value.AcceleratingVelocityThreshold;

        return rawData
            .Select(d => MapToSummary(d, history, threshold))
            .OrderByDescending(r => r.Scores.OverallScore ?? -1)
            .ThenByDescending(r => r.Scores.AnalystConvictionScore ?? -1)
            .ToList();
    }
    public async Task<List<StockSummaryResult>> GetRankedStocksSince(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var rawData = await Query.GetAllActiveWithLatestData(referenceDate, cancellationToken);

        var rsRatings = await ComputeRsRatingsAsync(referenceDate, cancellationToken);
        foreach (var d in rawData)
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
                d.RsRating = rs;

        var history = await ScoreHistory.GetLatestPerStockAsync(cancellationToken);
        var threshold = Options.Value.AcceleratingVelocityThreshold;

        return rawData
            .Select(d => MapToSummary(d, history, threshold))
            .OrderByDescending(r => r.Scores.OverallScore ?? -1)
            .ThenByDescending(r => r.Scores.AnalystConvictionScore ?? -1)
            .ToList();
    }

    public async Task<StockDetailResult?> GetStockAnalysis(
        string symbol,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(symbol, date, stalenessCutoff, cancellationToken);
        if (rawData is null) return null;

        var rsRatings = await ComputeRsRatingsAsync(date, cancellationToken);
        if (rsRatings.TryGetValue(rawData.Stock.Id, out var rs))
            rawData.RsRating = rs;

        var history = await ScoreHistory.GetLatestPerStockAsync(cancellationToken);
        var threshold = Options.Value.AcceleratingVelocityThreshold;
        var consensusHistory = await Query.GetConsensusHistory(rawData.Stock.Id, date.AddYears(-2), cancellationToken);
        var recentPrices = await PriceService.GetRecentForStock(rawData.Stock.Id, 35, cancellationToken);
        return MapToDetail(rawData, history, threshold, consensusHistory, recentPrices);
    }

    public async Task<StockDetailResult?> GetStockAnalysis(
        int stockId,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(stockId, date, stalenessCutoff, cancellationToken);
        if (rawData is null) return null;

        var rsRatings = await ComputeRsRatingsAsync(date, cancellationToken);
        if (rsRatings.TryGetValue(rawData.Stock.Id, out var rs))
            rawData.RsRating = rs;

        var history = await ScoreHistory.GetLatestPerStockAsync(cancellationToken);
        var threshold = Options.Value.AcceleratingVelocityThreshold;
        var consensusHistory = await Query.GetConsensusHistory(rawData.Stock.Id, date.AddYears(-2), cancellationToken);
        var recentPrices = await PriceService.GetRecentForStock(rawData.Stock.Id, 35, cancellationToken);
        return MapToDetail(rawData, history, threshold, consensusHistory, recentPrices);
    }

    public async Task<List<StockRiserResult>> GetRisers(
        DateOnly? referenceDate,
        int lookbackDays,
        int topN,
        CancellationToken cancellationToken)
    {
        var (currentDate, _) = ResolveDates(referenceDate);
        var pastDate = currentDate.AddDays(-lookbackDays);

        // Run both scoring passes in parallel — each creates its own DbContext.
        var currentTask = GetRankedStocks(referenceDate, cancellationToken);
        var pastTask = GetRankedStocks(pastDate, cancellationToken);
        await Task.WhenAll(currentTask, pastTask);

        var pastLookup = pastTask.Result
            .Where(r => r.TipRanksDataDate != null && r.Scores.OverallScore != null)
            .ToDictionary(r => r.StockId);

        return currentTask.Result
            .Where(r => r.TipRanksDataDate != null
                     && r.Scores.OverallScore != null
                     && r.Scores.OverallScore.Value >= 50)
            .Select(c =>
            {
                if (!pastLookup.TryGetValue(c.StockId, out var p)) return null;
                var delta = c.Scores.OverallScore!.Value - p.Scores.OverallScore!.Value;
                if (delta <= 0) return null;
                return new StockRiserResult
                {
                    StockId = c.StockId,
                    Symbol = c.Symbol,
                    Name = c.Name,
                    Sector = c.Sector,
                    Exchange = c.Exchange,
                    CurrentPrice = c.CurrentPrice,
                    CurrentScore = Math.Round(c.Scores.OverallScore!.Value, 1),
                    PastScore = Math.Round(p.Scores.OverallScore!.Value, 1),
                    ScoreDelta = Math.Round(delta, 1),
                    RankScore = Math.Round(delta * (c.Scores.OverallScore!.Value / 50.0), 2),
                    CurrentAdvice = c.Scores.BuyAdvice,
                    PastAdvice = p.Scores.BuyAdvice,
                    PastDate = pastDate,
                };
            })
            .OfType<StockRiserResult>()
            .OrderByDescending(r => r.RankScore)
            .Take(topN)
            .ToList();
    }

    public async Task<List<MomentumWatchEntry>> GetMomentumWatch(
        int topN,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(null);
        var rawData = await Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken);

        var rsRatings = await ComputeRsRatingsAsync(date, cancellationToken);
        foreach (var d in rawData)
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
                d.RsRating = rs;

        var history = await ScoreHistory.GetLatestPerStockAsync(cancellationToken);
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;
        var options = Options.Value;

        var result = new List<MomentumWatchEntry>();

        foreach (var data in rawData)
        {
            if (data.LatestTipRanks is null) continue;

            var signals = DetectMomentumSignals(data, date);
            if (signals.Count == 0 || signals.Max(s => s.Strength) < 25) continue;

            var (dimensions, rawPriceTarget, _, analystCount, daysUntilEarnings, profile, epsBeatStreak, _, compounderScore, catalystScore, momentumProfileScore)
                = StockScoringEngine.Compute(data, options);

            var overallScore             = dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
            var analystConvictionScore   = dimensions.FirstOrDefault(d => d.Name == "AnalystConviction")?.Score;
            var momentumDimensionScore   = dimensions.FirstOrDefault(d => d.Name == "Momentum")?.Score;
            var fundamentalScore         = dimensions.FirstOrDefault(d => d.Name == "Fundamental")?.Score;
            var growthScore              = dimensions.FirstOrDefault(d => d.Name == "Growth")?.Score;

            if (overallScore is null || overallScore < 50) continue;

            // Must be genuinely good on at least 2 of the 4 key dimensions — momentum signals
            // alone on a weak stock are noise.
            var strongDimensions = new[] { analystConvictionScore, momentumDimensionScore, fundamentalScore, growthScore }
                .Count(s => s.HasValue && s.Value >= 50);
            if (strongDimensions < 2) continue;

            var stock = data.Stock;
            var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
            double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
                ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
                : data.LatestTipRanks?.AnalystUpsidePercent;

            var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays);
            var scores = dimensions.ToStockScores(profile, compounderScore, catalystScore, momentumProfileScore,
                upsidePercent, daysUntilEarnings, epsBeatStreak, velocity, options,
                shortInterestPercent: data.LatestTipRanks?.ShortInterestPercent,
                shortRatioDays: data.LatestTipRanks?.ShortRatioDays
                                ?? (data.LatestFinraShortInterest?.DaysToCoverQuantity is decimal dtc ? (double)dtc : null),
                shortChangePercent: data.LatestFinraShortInterest?.ChangePercent,
                insiderBuyCount3M: data.LatestTipRanks?.InsiderBuyCount3M,
                insiderSellCount3M: data.LatestTipRanks?.InsiderSellCount3M);

            var momentumScore = ComputeMomentumScore(signals);

            result.Add(new MomentumWatchEntry
            {
                StockId                = stock.Id,
                Symbol                 = stock.Symbol,
                Name                   = stock.Name,
                Sector                 = stock.Industry.Sector.Name,
                Exchange               = stock.StockMarket.Code,
                CurrentPrice           = currentPrice,
                OverallScore           = Math.Round(overallScore.Value, 1),
                AnalystConvictionScore = analystConvictionScore.HasValue ? Math.Round(analystConvictionScore.Value, 1) : null,
                MomentumDimensionScore = momentumDimensionScore.HasValue ? Math.Round(momentumDimensionScore.Value, 1) : null,
                FundamentalScore       = fundamentalScore.HasValue ? Math.Round(fundamentalScore.Value, 1) : null,
                GrowthScore            = growthScore.HasValue ? Math.Round(growthScore.Value, 1) : null,
                BuyAdvice              = scores.BuyAdvice,
                IsTopAnalystPick       = StockScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, options),
                ScoreVelocity          = velocity.HasValue ? Math.Round(velocity.Value, 1) : null,
                MomentumScore          = Math.Round(momentumScore, 1),
                Signals                = signals,
            });
        }

        return result
            .OrderByDescending(e => e.MomentumScore)
            .ThenByDescending(e => e.OverallScore ?? -1)
            .Take(Math.Clamp(topN, 5, 100))
            .ToList();
    }

    // ── Momentum signal detectors ─────────────────────────────────────────────────

    private static IReadOnlyList<MomentumSignal> DetectMomentumSignals(
        StockAnalysisData data,
        DateOnly referenceDate)
    {
        var signals = new List<MomentumSignal>(6);

        AddIfNotNull(signals, DetectSmartScoreLift(data));
        AddIfNotNull(signals, DetectZacksRankImprovement(data));
        AddIfNotNull(signals, DetectPtVelocity(data, referenceDate));
        AddIfNotNull(signals, DetectConsensusShift(data));
        AddIfNotNull(signals, DetectEpsSetup(data));
        AddIfNotNull(signals, DetectShortSqueeze(data));

        return signals.OrderByDescending(s => s.Strength).ToList();

        static void AddIfNotNull(List<MomentumSignal> list, MomentumSignal? signal)
        {
            if (signal is not null) list.Add(signal);
        }
    }

    private static MomentumSignal? DetectSmartScoreLift(StockAnalysisData data)
    {
        var current = data.LatestTipRanks?.SmartScore;
        var baseline = data.OldestTipRanks?.SmartScore;
        if (current is null || baseline is null || current <= baseline) return null;

        var delta = current.Value - baseline.Value;
        var snapshots = data.TipRanksRatingHistory.Count;
        var windowLabel = snapshots > 1 ? $" over {snapshots}d" : string.Empty;

        return new MomentumSignal(
            Type:     "SmartScoreLift",
            Label:    $"SmartScore \u2191 {baseline}\u2192{current}",
            Detail:   $"TipRanks Smart Score improved {delta} point{(delta == 1 ? "" : "s")}{windowLabel} \u2014 algorithmic conviction rising.",
            Strength: Math.Min(delta * 20.0, 80.0),
            CssClass: "signal--smart-score");
    }

    private static MomentumSignal? DetectZacksRankImprovement(StockAnalysisData data)
    {
        var current = data.LatestZacks?.ZacksRank;
        var baseline = data.OldestZacks?.ZacksRank;
        if (current is null || baseline is null || current >= baseline) return null;

        var delta = baseline.Value - current.Value;
        var snapshots = data.ZacksRatingHistory.Count;
        var windowLabel = snapshots > 1 ? $" over {snapshots}d" : string.Empty;

        return new MomentumSignal(
            Type:     "ZacksRankImproved",
            Label:    $"Zacks {baseline}\u2192{current} \u2191",
            Detail:   $"Zacks rank improved {delta} step{(delta == 1 ? "" : "s")}{windowLabel} from {baseline} to {current} (1\u00a0=\u00a0Strong Buy).",
            Strength: Math.Min(delta * 25.0, 100.0),
            CssClass: "signal--zacks");
    }

    private static MomentumSignal? DetectPtVelocity(StockAnalysisData data, DateOnly referenceDate)
    {
        const double qualityThreshold = 60.0;
        const double velocityThreshold = 0.04; // 4% PT lift
        const int minRecentRatings = 2;

        var cutoff30d = referenceDate.AddDays(-30);
        var cutoff90d = referenceDate.AddDays(-90);

        var recentPts = data.AnalystRatings
            .Where(r => r.RatingDate >= cutoff30d
                     && r.PriceTarget.HasValue
                     && StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= qualityThreshold)
            .Select(r => (double)r.PriceTarget!.Value)
            .ToList();

        var previousPts = data.AnalystRatings
            .Where(r => r.RatingDate < cutoff30d && r.RatingDate >= cutoff90d
                     && r.PriceTarget.HasValue
                     && StockScoringEngine.ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= qualityThreshold)
            .Select(r => (double)r.PriceTarget!.Value)
            .ToList();

        if (recentPts.Count < minRecentRatings || previousPts.Count == 0) return null;

        var avgRecent = recentPts.Average();
        var avgPrev = previousPts.Average();
        if (avgPrev <= 0) return null;

        var velocity = (avgRecent - avgPrev) / avgPrev;
        if (velocity < velocityThreshold) return null;

        return new MomentumSignal(
            Type:     "PtVelocity",
            Label:    $"PT Velocity +{velocity:P0}",
            Detail:   $"Quality analysts raised price targets by {velocity:P1} in the last 30 days vs. prior period.",
            Strength: Math.Min(velocity * 500.0, 90.0),
            CssClass: "signal--pt-velocity");
    }

    private static MomentumSignal? DetectConsensusShift(StockAnalysisData data)
    {
        // ConsensusHistory is ascending by date; we need ≥ 4 snapshots
        var history = data.ConsensusHistory;
        if (history.Count < 4) return null;

        static double BuyRate(int buy, int hold, int sell)
        {
            var total = buy + hold + sell;
            return total == 0 ? 0.0 : (double)buy / total;
        }

        var n = history.Count;
        var half = n / 2;
        // Older half vs. newer half
        var prevAvg = history.Take(half).Average(s => BuyRate(s.BuyCount, s.HoldCount, s.SellCount));
        var recentAvg = history.Skip(n - half).Average(s => BuyRate(s.BuyCount, s.HoldCount, s.SellCount));

        var delta = recentAvg - prevAvg;
        if (delta < 0.05) return null;

        return new MomentumSignal(
            Type:     "ConsensusShift",
            Label:    $"Consensus ↑ +{delta:P0}",
            Detail:   $"Analyst buy consensus rose {delta:P1} in the latest {half} vs. prior {half} snapshots.",
            Strength: Math.Min(delta * 600.0, 90.0),
            CssClass: "signal--consensus");
    }

    private static MomentumSignal? DetectEpsSetup(StockAnalysisData data)
    {
        // EarningsHistory is most-recent-first.
        // Signal: the most recent reported quarter was a beat.
        // No minimum streak required — a single beat is meaningful momentum.
        // Strength scales with: surprise magnitude, beat consistency across last 4 quarters,
        // and whether the surprise is improving vs. the prior quarter (accelerating surprise).

        var history = data.EarningsHistory;

        // Find the most recent quarter with both actual and estimate values
        var latest = history.FirstOrDefault(
            e => e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsEstimate != 0);

        if (latest is null || latest.EpsActual <= latest.EpsEstimate) return null;

        var surprise = latest.EpsSurprisePercent
            ?? (latest.EpsActual!.Value - latest.EpsEstimate!.Value) / Math.Abs(latest.EpsEstimate!.Value);

        // Beat count across the last 4 quarters for context
        var recent4 = history.Take(4).ToList();
        var beatCount = recent4.Count(e =>
            e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsActual > e.EpsEstimate);

        // Improving surprise: latest beat was larger than the prior reported beat
        var prior = history.Skip(1).FirstOrDefault(
            e => e.EpsActual.HasValue && e.EpsEstimate.HasValue && e.EpsEstimate != 0);
        var improving = prior?.EpsSurprisePercent.HasValue == true
            && surprise > prior.EpsSurprisePercent!.Value;

        // Strength: magnitude (0–60) + consistency bonus (up to 20) + acceleration bonus (10)
        var strengthFromSurprise = Math.Min(Math.Abs(surprise) * 150.0, 60.0);
        var strengthFromBeats    = beatCount * 5.0;
        var strengthFromTrend    = improving ? 10.0 : 0.0;
        var strength             = Math.Min(strengthFromSurprise + strengthFromBeats + strengthFromTrend, 90.0);

        if (strength < 20) return null;

        var beatLabel    = beatCount > 1 ? $" ×{beatCount}/4" : string.Empty;
        var trendLabel   = improving ? " ↑" : string.Empty;

        return new MomentumSignal(
            Type:     "EpsSetup",
            Label:    $"EPS +{surprise:P0}{beatLabel}{trendLabel}",
            Detail:   $"Latest quarter beat consensus by {surprise:P1}{(improving ? ", improving vs. prior quarter" : "")}. {beatCount}/4 recent quarters beat estimates.",
            Strength: strength,
            CssClass: "signal--eps");
    }

    private static MomentumSignal? DetectShortSqueeze(StockAnalysisData data)
    {
        var changePercent = data.LatestFinraShortInterest?.ChangePercent;
        if (changePercent is null || changePercent >= -5.0m) return null;

        // Require meaningful short float to ensure there is actual squeeze fuel
        var shortPercent = data.LatestTipRanks?.ShortInterestPercent;
        var daysToCover = data.LatestFinraShortInterest?.DaysToCoverQuantity
                          ?? (data.LatestTipRanks?.ShortRatioDays is double d ? (decimal)d : null);

        if ((shortPercent is null || shortPercent < 0.08m)
            && (daysToCover is null || daysToCover < 4))
            return null;

        var absChange = Math.Abs((double)changePercent.Value);

        return new MomentumSignal(
            Type:     "ShortSqueeze",
            Label:    $"Squeeze ↑ -{absChange:F0}% SI",
            Detail:   $"Short interest falling {absChange:F1}% with elevated float short — squeeze dynamics building.",
            Strength: Math.Min(absChange * 4.0, 90.0),
            CssClass: "signal--squeeze");
    }

    private static double ComputeMomentumScore(IReadOnlyList<MomentumSignal> signals)
    {
        if (signals.Count == 0) return 0;
        var avgStrength = signals.Average(s => s.Strength);
        var comboMultiplier = 1.0 + Math.Max(0, signals.Count - 1) * 0.10;
        return Math.Min(avgStrength * comboMultiplier, 100.0);
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Fetches price anchors for the full active universe
    /// percentile rank (0–100) for every stock that has both a 12-month-ago price and a
    /// recent price.  The 12-month return <c>(PriceLatest − Price252d) / Price252d</c>
    /// is ranked in ascending order; the resulting percentile is O(N log N) in-process.
    /// Results are cached by reference date for <see cref="StockAnalysisOptions.RsCacheDurationMinutes"/>
    /// minutes so that repeated detail-page loads do not re-query the full price table.
    /// </summary>
    private async Task<Dictionary<int, double>> ComputeRsRatingsAsync(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"rs-ratings:{referenceDate:yyyy-MM-dd}";
        if (Cache.TryGetValue(cacheKey, out Dictionary<int, double>? cached) && cached is not null)
            return cached;

        var anchors = await Query.GetPriceAnchors(referenceDate, cancellationToken);

        var returns = new List<(int StockId, double Return12M)>(anchors.Count);
        foreach (var (stockId, (price252d, priceLatest)) in anchors)
        {
            if (price252d is > 0 && priceLatest.HasValue)
                returns.Add((stockId, (double)((priceLatest.Value - price252d.Value) / price252d.Value)));
        }

        if (returns.Count <= 1) return [];

        returns.Sort((a, b) => a.Return12M.CompareTo(b.Return12M));
        var n = returns.Count;
        var result = new Dictionary<int, double>(n);
        for (var i = 0; i < n; i++)
            result[returns[i].StockId] = Math.Round((double)i / (n - 1) * 100.0, 1);

        Cache.Set(cacheKey, result,
            TimeSpan.FromMinutes(Options.Value.RsCacheDurationMinutes));

        return result;
    }

    private (DateOnly ReferenceDate, DateOnly StalenessCutoff) ResolveDates(DateOnly? referenceDate)
    {
        var date = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return (date, date.AddDays(-Options.Value.StalenessDays));
    }

    public async Task<AnalysisStatsResult> GetStats(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var results = await GetRankedStocks(referenceDate, cancellationToken);
        var scoreable = results.Where(r => r.TipRanksDataDate != null).ToList();
        var scored = scoreable.Where(r => r.Scores.OverallScore != null).ToList();
        var avgScore = scored.Count > 0 ? scored.Average(r => r.Scores.OverallScore!.Value) : (double?)null;
        var highConviction = scored.Count(r => r.Scores.OverallScore!.Value >= 70);
        return new AnalysisStatsResult(scoreable.Count, scored.Count, highConviction, avgScore);
    }

    public async Task<List<AnalystLeaderboardEntry>> GetAnalystLeaderboard(
        int topN,
        CancellationToken cancellationToken)
    {
        var options = Options.Value;
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-options.TopAnalystPickWindowDays);

        var rowsTask  = Query.GetAnalystLeaderboardData(cutoff, cancellationToken);
        var picksTask = Query.GetAnalystRecentBuyPicks(cutoff, cancellationToken);
        await Task.WhenAll(rowsTask, picksTask);

        var picksByAnalyst = picksTask.Result
            .GroupBy(p => p.AnalystName)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<AnalystPickedStock>)g
                    .OrderByDescending(p => p.RatingDate)
                    .Select(p => new AnalystPickedStock(p.Symbol, p.Name, p.PriceTarget, p.PreviousPriceTarget, p.RatingDate, p.NewRating))
                    .ToList());

        return rowsTask.Result
            .Select(r => new AnalystLeaderboardEntry
            {
                AnalystName          = r.AnalystName,
                AnalystFirm          = r.AnalystFirm,
                QualityScore         = StockScoringEngine.ComputeAnalystQualityScore(r.SuccessRate, r.AvgReturn),
                SuccessRate          = r.SuccessRate,
                AvgReturn            = r.AvgReturn,
                TotalRatings         = r.TotalRatings,
                RecentBuyCount       = r.RecentBuyCount,
                StocksCount          = r.StocksCount,
                MostRecentRatingDate = r.MostRecentDate,
                RecentPicks          = picksByAnalyst.TryGetValue(r.AnalystName, out var picks) ? picks : [],
            })
            .Where(e => e.RecentBuyCount >= 1)
            .OrderByDescending(e => e.QualityScore)
            .ThenByDescending(e => e.StocksCount)
            .Take(Math.Clamp(topN, 5, 500))
            .ToList();
    }

    private StockSummaryResult MapToSummary(
        StockAnalysisData data,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        double velocityThreshold)
    {
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;
        var (dimensions, rawPriceTarget, _, analystCount, daysUntilEarnings, profile, epsBeatStreak, _, compounderScore, catalystScore, momentumProfileScore) = StockScoringEngine.Compute(data, Options.Value);
        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;

        // Compute velocity before ToStockScores so the velocity-based exit override
        // inside ToStockScores has access to the current delta.
        var overallScore = dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays);
        var accelerating = velocity is double v && v >= velocityThreshold;

        var scores = dimensions.ToStockScores(profile, compounderScore, catalystScore, momentumProfileScore,
            upsidePercent, daysUntilEarnings, epsBeatStreak, velocity, Options.Value,
            shortInterestPercent: data.LatestTipRanks?.ShortInterestPercent,
            shortRatioDays:       data.LatestTipRanks?.ShortRatioDays
                                  ?? (data.LatestFinraShortInterest?.DaysToCoverQuantity is decimal dtc ? (double)dtc : null),
            shortChangePercent:   data.LatestFinraShortInterest?.ChangePercent,
            insiderBuyCount3M:    data.LatestTipRanks?.InsiderBuyCount3M,
            insiderSellCount3M:   data.LatestTipRanks?.InsiderSellCount3M);

        return new StockSummaryResult
        {
            StockId = stock.Id,
            Symbol = stock.Symbol,
            Name = stock.Name,
            IndustryId = stock.IndustryId,
            Sector = stock.Industry.Sector.Name,
            Industry = stock.Industry.Name,
            Exchange = stock.StockMarket.Code,
            CurrentPrice = currentPrice,
            ZacksRank = data.LatestZacks?.ZacksRank,
            SmartScore = data.LatestTipRanks?.SmartScore,
            DividendYield = data.LatestZacks?.DividendYield
                ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : null),
            AnalystUpsidePercent = upsidePercent,
            AnalystPriceTarget = rawPriceTarget,
            AnalystCount = analystCount,
            ZacksDataDate = data.LatestZacks?.SyncDate,
            TipRanksDataDate = data.LatestTipRanks?.RatingDate,
            PriceDataDate = data.LatestPrice?.Date,
            Scores = scores,
            ScoreVelocity = velocity,
            IsAccelerating = accelerating,
            IsTopAnalystPick = StockScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
        };
    }

    private StockDetailResult MapToDetail(
        StockAnalysisData data,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        double velocityThreshold,
        List<(DateOnly Date, int Buy, int Hold, int Sell)> rawConsensusHistory,
        List<Data.Abstractions.Entities.StockPrice> recentPrices)
    {
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;
        var (dimensions, rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings, profile, epsBeatStreak, revenueBeatStreak, compounderScore, catalystScore, momentumProfileScore) = StockScoringEngine.Compute(data, Options.Value);
        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;
        double? expectedUpsidePercentage = expectedPrice.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((expectedPrice.Value - currentPrice.Value) / currentPrice.Value)
            : null;

        var overallScore = dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        var velocity            = ComputeVelocity(stock.Id, overallScore,     history, velocityWindowDays, s => s.OverallScore);
        var compounderVelocity  = ComputeVelocity(stock.Id, compounderScore,  history, velocityWindowDays, s => s.CompounderScore);
        var catalystVelocity    = ComputeVelocity(stock.Id, catalystScore,    history, velocityWindowDays, s => s.CatalystScore);
        var momentumProfVelocity = ComputeVelocity(stock.Id, momentumProfileScore, history, velocityWindowDays, s => s.MomentumProfileScore);
        var accelerating = velocity is double v && v >= velocityThreshold;

        // Apply velocity-based early exit — mirrors the override in ToStockScores.
        var exitThreshold = Options.Value.ExitSignalVelocityThreshold;
        if (velocity is double vel
            && vel <= -exitThreshold
            && !profile.IsLongTermBuy
            && !profile.IsMediumTermBuy
            && !profile.IsQuickWin)
        {
            profile = profile with
            {
                IsExitSignal = true,
                ExitReason = $"Score dropped {-vel:F1} points in the last {velocityWindowDays} days — deterioration is accelerating. Consider reducing exposure.",
            };
        }

        var momentumScore = dimensions.FirstOrDefault(d => d.Name == "Momentum")?.Score;
        var convictionScore = dimensions.FirstOrDefault(d => d.Name == "Analyst Conviction")?.Score;
        var sellAnalysis = StockScoringEngine.ComputeSellAnalysis(
            overallScore, momentumScore, convictionScore, velocity, recentPrices, Options.Value);

        return new StockDetailResult
        {
            StockId = stock.Id,
            Symbol = stock.Symbol,
            Name = stock.Name,
            IndustryId = stock.IndustryId,
            Sector = stock.Industry.Sector.Name,
            Industry = stock.Industry.Name,
            Exchange = stock.StockMarket.Code,
            CurrentPrice = currentPrice,
            ZacksRank = data.LatestZacks?.ZacksRank,
            SmartScore = data.LatestTipRanks?.SmartScore,
            DividendYield = data.LatestZacks?.DividendYield
                ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : null),
            AnalystUpsidePercent = upsidePercent,
            AnalystPriceTarget = rawPriceTarget,
            AnalystCount = analystCount,
            ZacksDataDate = data.LatestZacks?.SyncDate,
            TipRanksDataDate = data.LatestTipRanks?.RatingDate,
            PriceDataDate = data.LatestPrice?.Date,
            FinraDataDate = data.LatestFinraShortInterest?.SettlementDate,
            BuyAdvice = dimensions.ToBuyAdvice(),
            IsTopAnalystPick = StockScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
            InvestmentProfile = profile,
            Meta = BuildMeta(data, expectedPrice, expectedUpsidePercentage, daysUntilEarnings,
                epsBeatStreak, revenueBeatStreak, compounderScore, catalystScore, momentumProfileScore,
                velocity, accelerating, compounderVelocity, catalystVelocity, momentumProfVelocity),
            Scores = dimensions,
            EarningsHistory = [.. data.EarningsHistory.OrderBy(e => e.FiscalYear).ThenBy(e => e.FiscalQuarter)],
            LatestZacks = data.LatestZacks,
            LatestTipRanks = data.LatestTipRanks,
            LatestPrice = data.LatestPrice,
            LatestFmp = data.LatestFmp,
            LatestYahoo = data.LatestYahoo,
            ConsensusHistory = BuildConsensusHistory(rawConsensusHistory),
            InsiderTransactions = [.. data.InsiderTransactions.OrderBy(t => t.TransactionDate)],
            AnalystRatings = BuildAnalystRatingViewModels(data.AnalystRatings),
            AnalystPtSeries = AnalystRatingViewModelBuilder.BuildPtSeries(
                data.AnalystRatings,
                DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-90)),
            SellAnalysis = sellAnalysis,
            StockInsights = StockScoringEngine.ComputeInsights(
                dimensions,
                meta: new StockAnalysisMeta   // lightweight projection — only what ComputeInsights needs
                {
                    ExpectedUpsidePercentage = expectedUpsidePercentage,
                    RsRating = data.RsRating,
                    EpsBeatStreak = epsBeatStreak,
                    RevenueBeatStreak = revenueBeatStreak,
                },
                shortInterestPercent: data.LatestTipRanks?.ShortInterestPercent is decimal siPct ? (double)siPct : null,
                sellAnalysis: sellAnalysis),
        };
    }

    /// <summary>
    /// Maps raw analyst rating entities to pre-computed viewmodels ordered newest-first.
    /// Quality weight is computed relative to today so the frontend can normalise
    private static StockAnalysisMeta BuildMeta(
        StockAnalysisData data,
        decimal? expectedPrice,
        double? expectedUpsidePercentage,
        int? daysUntilEarnings,
        int? epsBeatStreak,
        int? revenueBeatStreak,
        double? compounderScore,
        double? catalystScore,
        double? momentumProfileScore,
        double? velocity,
        bool accelerating,
        double? compounderVelocity,
        double? catalystVelocity,
        double? momentumProfVelocity)
    {
        var siPct = data.LatestTipRanks?.ShortInterestPercent is decimal sip ? (double)sip : (double?)null;
        var dtc   = data.LatestTipRanks?.ShortRatioDays
            ?? (data.LatestFinraShortInterest?.DaysToCoverQuantity is decimal d ? (double)d : (double?)null);
        var (siCss, siTip) = StockScoringEngine.ClassifyShortInterest(siPct, dtc);

        return new StockAnalysisMeta
        {
            ExpectedPrice              = expectedPrice,
            ExpectedUpsidePercentage   = expectedUpsidePercentage,
            RsRating                   = data.RsRating,
            DaysUntilEarnings          = daysUntilEarnings,
            ShortRatioDays             = dtc,
            ShortChangePercent         = data.LatestFinraShortInterest?.ChangePercent,
            ShortInterestPercent       = siPct,
            ShortInterestCssClass      = siCss,
            ShortInterestTooltip       = siTip,
            EpsBeatStreak              = epsBeatStreak,
            RevenueBeatStreak          = revenueBeatStreak,
            CompounderScore            = compounderScore,
            CatalystScore              = catalystScore,
            MomentumProfileScore       = momentumProfileScore,
            ScoreVelocity              = velocity,
            IsAccelerating             = accelerating,
            CompounderVelocity         = compounderVelocity,
            CatalystVelocity           = catalystVelocity,
            MomentumProfileVelocity    = momentumProfVelocity,
        };
    }

    /// dot sizes against the dataset maximum without any domain knowledge.
    /// </summary>
    private static IReadOnlyList<AnalystRatingViewModel> BuildAnalystRatingViewModels(
        IReadOnlyList<Data.Abstractions.Entities.TipRanksAnalystRating> ratings)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return [.. ratings
            .Where(r => r.RatingDate != default)
            .OrderByDescending(r => r.RatingDate)
            .Select(r => AnalystRatingViewModelBuilder.ToViewModel(r, today))];
    }

    /// <summary>
    /// Groups raw TipRanks snapshots by ISO week and keeps the most-recent record per week.
    /// Returns at most 13 weekly points (≈ 90 days).
    /// </summary>
    private static IReadOnlyList<ConsensusHistoryPoint> BuildConsensusHistory(
        List<(DateOnly Date, int Buy, int Hold, int Sell)> raw)
    {
        if (raw.Count == 0) return [];

        return raw
            .GroupBy(r => IsoWeekStart(r.Date))
            .Select(g =>
            {
                var latest = g.OrderByDescending(r => r.Date).First();
                return new ConsensusHistoryPoint(g.Key, latest.Buy, latest.Hold, latest.Sell);
            })
            .OrderBy(p => p.WeekStart)
            .ToList();
    }

    private static DateOnly IsoWeekStart(DateOnly d)
    {
        // Monday of the ISO week
        var dow = (int)d.DayOfWeek;
        var offset = dow == 0 ? 6 : dow - 1;
        return d.AddDays(-offset);
    }

    private static double? ComputeVelocity(
        int stockId,
        double? currentScore,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        int maxAgeDays) =>
        ComputeVelocity(stockId, currentScore, history, maxAgeDays, s => s.OverallScore);

    private static double? ComputeVelocity(
        int stockId,
        double? currentScore,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        int maxAgeDays,
        Func<Data.Abstractions.Entities.StockScoreHistory, double?> snapshotScore)
    {
        if (currentScore is null) return null;
        if (!history.TryGetValue(stockId, out var snapshot)) return null;
        var snap = snapshotScore(snapshot);
        if (snap is null) return null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (today.DayNumber - snapshot.SnapshotDate.DayNumber > maxAgeDays) return null;
        return Math.Round(currentScore.Value - snap.Value, 1);
    }
}
