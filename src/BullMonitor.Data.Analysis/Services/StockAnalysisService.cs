using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Analysis.Services;

internal sealed class StockAnalysisService(
    IStockAnalysisQuery Query,
    IStockScoreHistoryQueryService ScoreHistoryQuery,
    IStockPriceService PriceService,
    IOptions<StockAnalysisOptions> Options,
    IDistributedCache Cache,
    IProviderBaselineCache BaselineCache,
    IEnumerable<ISignalDetector> SignalDetectors,
    IEnumerable<IScoreContributor> Contributors,
    IStockScoringEngine ScoringEngine) : IStockAnalysisService
{
    /// <summary>
    /// Number of top stocks to score on the fast path (history-based pre-ranking).
    /// Kept at 100 so that stats, risers and conviction pick have a usable universe
    /// while the full computation runs in the background.
    /// </summary>
    private const int FastPathTopN = 100;

    /// <summary>
    /// Sentinel object used with <see cref="Interlocked.CompareExchange"/> to ensure
    /// only one background full-universe computation runs at a time.
    /// </summary>
    private object? _backgroundComputeGuard;

    /// <summary>
    /// Coalesces concurrent <see cref="GetRankedStocks"/> calls for the same date.
    /// All callers share a single in-flight computation instead of running 6 redundant
    /// scoring pipelines in parallel (thundering herd on cold cache / cache eviction).
    /// </summary>
    private readonly ConcurrentDictionary<string, Task<List<StockSummaryResult>>> _inflightRanked = new();

    public async Task<List<StockSummaryResult>> GetRankedStocks(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, _) = ResolveDates(referenceDate);
        var coalescenceKey = $"ranked:{date:yyyy-MM-dd}";

        // All concurrent callers for the same date share a single Task.
        // The first caller creates it; subsequent callers await the same result.
        var task = _inflightRanked
            .GetOrAdd(coalescenceKey, _ => ComputeOrCacheRankedStocksAsync(referenceDate, cancellationToken));

        try
        {
            return await task;
        }
        finally
        {
            // Remove only when the task we awaited is the one in the dictionary
            // (prevents removing a replacement entry from a later call).
            _inflightRanked.TryRemove(coalescenceKey, out _);
        }
    }

    private async Task<List<StockSummaryResult>> ComputeOrCacheRankedStocksAsync(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var cacheKey = $"ranked-stocks:{date:yyyy-MM-dd}";

        // ── Tier 1: Full cache hit ───────────────────────────────────────────
        var cached = await Cache.GetAsync(cacheKey, cancellationToken);
        if (cached is not null)
        {
            var deserialized = DecompressFromJson<List<StockSummaryResult>>(cached);
            if (deserialized is not null) return deserialized;
        }

        // ── Tier 2: Fast path from score history ─────────────────────────────
        // Use persisted score history to pre-rank the top N stocks, score only
        // those, and return immediately.  A background task computes the full
        // universe and replaces the cache when done.
        var fastCacheKey = $"ranked-stocks-fast:{date:yyyy-MM-dd}";
        var fastCached = await Cache.GetAsync(fastCacheKey, cancellationToken);
        if (fastCached is not null)
        {
            var fastDeserialized = DecompressFromJson<List<StockSummaryResult>>(fastCached);
            if (fastDeserialized is not null) return fastDeserialized;
        }

        var topStockIds = await ScoreHistoryQuery
            .GetTopStockIdsAsync(
                FastPathTopN,
                maxAgeDays: 7,
                cancellationToken: cancellationToken);

        if (topStockIds.Count > 0)
        {
            // Score only the pre-ranked subset — much faster than the full universe.
            var fastResult = await ComputeRankedStocksAsync(
                date,
                () => Query.GetActiveByIdsWithLatestData(topStockIds, date, stalenessCutoff, cancellationToken),
                cancellationToken,
                stockIds: topStockIds);

            // Cache the fast result with a short TTL — it will be replaced by the full result.
            var fastBytes = CompressToJson(fastResult);
            await Cache.SetAsync(fastCacheKey, fastBytes, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.RankedStocksCacheDurationMinutes)
            }, cancellationToken);

            // Fire background full-universe computation (at most one concurrent).
            TriggerBackgroundFullCompute(date, stalenessCutoff, cacheKey, fastCacheKey);

            return fastResult;
        }

        // ── Tier 3: No score history — full compute (cold start / first snapshot) ─
        var fullResult = await ComputeRankedStocksAsync(
            date,
            () => Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken),
            cancellationToken);

        var bytes = CompressToJson(fullResult);

        await Cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.RankedStocksCacheDurationMinutes)
        }, cancellationToken);

        return fullResult;
    }

    /// <summary>
    /// Shared scoring pipeline used by both the fast path (subset) and full path (all stocks).
    /// The <paramref name="loadData"/> delegate abstracts whether we load the full universe
    /// or a targeted subset — the scoring logic is identical either way.
    /// </summary>
    private async Task<List<StockSummaryResult>> ComputeRankedStocksAsync(
        DateOnly date,
        Func<Task<List<StockAnalysisData>>> loadData,
        CancellationToken cancellationToken,
        IReadOnlyCollection<int>? stockIds = null)
    {
        var rawData = await loadData();

        await ApplyBaselineFallbackAsync(rawData, cancellationToken);

        var rsRatings = await ComputeRelativeStrengthRatingsAsync(date, cancellationToken);

        foreach (var d in rawData)
        {
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
            {
                d.RsRating = rs;
            }
        }

        var historyTask = ScoreHistoryQuery.GetLatestPerStockAsync(stockIds, cancellationToken);
        var history7dTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(date.AddDays(-7), searchWindowDays: 4, stockIds, cancellationToken);
        var history28dTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(date.AddDays(-28), searchWindowDays: 7, stockIds, cancellationToken);
        var velocityWindowTask = ScoreHistoryQuery.GetRecentWindowAllAsync(days: 20, stockIds, cancellationToken);
        await Task.WhenAll(historyTask, history7dTask, history28dTask, velocityWindowTask);

        var velocities = ScoreVelocityCalculator.Compute(velocityWindowTask.Result);
        var stabilities = ScoreVelocityCalculator.ComputeStability(velocityWindowTask.Result);
        foreach (var d in rawData)
            if (velocities.TryGetValue(d.Stock.Id, out var vel))
                d.ScoreVelocity = vel;

        var threshold = Options.Value.AcceleratingVelocityThreshold;

        var result = rawData
            .Select(d => MapToSummary(d, historyTask.Result, threshold, history7dTask.Result, history28dTask.Result, stabilities))
            .OrderByDescending(r => r.Scores.EffectiveScore ?? -1)
            .ThenByDescending(r => r.Scores.AnalystConvictionScore ?? -1)
            .ToList();

        for (var i = 0; i < result.Count; i++)
            result[i].Rank = i + 1;

        ApplySectorPercentiles(result);

        return result;
    }

    /// <summary>
    /// Triggers a background full-universe computation if one isn't already running.
    /// When complete, the result is written to the main cache key and the fast cache
    /// key is removed so subsequent requests hit the full result.
    /// </summary>
    private void TriggerBackgroundFullCompute(
        DateOnly date,
        DateOnly stalenessCutoff,
        string cacheKey,
        string fastCacheKey)
    {
        // Interlocked guard: only one background compute at a time.
        if (Interlocked.CompareExchange(ref _backgroundComputeGuard, new object(), null) is not null)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                var fullResult = await ComputeRankedStocksAsync(
                    date,
                    () => Query.GetAllActiveWithLatestData(date, stalenessCutoff, CancellationToken.None),
                    CancellationToken.None);

                var bytes = CompressToJson(fullResult);
                await Cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.RankedStocksCacheDurationMinutes)
                }, CancellationToken.None);

                // Remove the fast cache so subsequent requests hit the full result.
                await Cache.RemoveAsync(fastCacheKey, CancellationToken.None);
            }
            finally
            {
                Interlocked.Exchange(ref _backgroundComputeGuard, null);
            }
        });
    }
    public async Task<StockDetailResult?> GetStockAnalysis(
        string symbol,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(symbol, date, stalenessCutoff, cancellationToken);
        if (rawData is null) return null;

        return await BuildStockDetailAsync(rawData, date, cancellationToken);
    }

    public async Task<StockDetailResult?> GetStockAnalysis(
        int stockId,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(stockId, date, stalenessCutoff, cancellationToken);
        if (rawData is null) return null;

        return await BuildStockDetailAsync(rawData, date, cancellationToken);
    }

    /// <summary>
    /// Shared detail-building logic for both GetStockAnalysis overloads.
    /// Parallelizes independent queries (RS ratings, score history, consensus, prices, SPY)
    /// to reduce wall-clock time on the detail page.
    /// </summary>
    private async Task<StockDetailResult> BuildStockDetailAsync(
        StockAnalysisData rawData,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var rsRatingsTask = ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        var historyTask = ScoreHistoryQuery.GetLatestPerStockAsync([rawData.Stock.Id], cancellationToken);
        var consensusTask = Query.GetConsensusHistory(rawData.Stock.Id, date.AddYears(-2), cancellationToken);
        var recentPricesTask = PriceService.GetRecentForStock(rawData.Stock.Id, 55, cancellationToken);
        var spyPricesTask = PriceService.GetRecentBySymbol("SPY", 8, cancellationToken);

        await Task.WhenAll(rsRatingsTask, historyTask, consensusTask, recentPricesTask, spyPricesTask);

        var rsRatings = rsRatingsTask.Result;
        if (rsRatings.TryGetValue(rawData.Stock.Id, out var rs))
            rawData.RsRating = rs;

        var recentPrices = recentPricesTask.Result;
        var relativeReturn7d = ComputeRelativeReturn7d(recentPrices, spyPricesTask.Result);
        return MapToDetail(rawData, historyTask.Result, Options.Value.AcceleratingVelocityThreshold,
            consensusTask.Result, recentPrices, relativeReturn7d);
    }

    public async Task<List<StockRiserResult>> GetRisers(
        DateOnly? referenceDate,
        int lookbackDays,
        int topN,
        CancellationToken cancellationToken)
    {
        var (currentDate, _) = ResolveDates(referenceDate);
        var latestAllowedPastDate = currentDate.AddDays(-lookbackDays);

        // Current scores + closest past snapshot run in parallel.
        // Past lookup uses StockScoreHistory: finds the best available snapshot
        // on or before the cutoff, falling back up to 14 extra days if the exact
        // date has no snapshot (weekend, missed run, etc.).
        var currentTask = GetRankedStocks(referenceDate, cancellationToken);
        var pastTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(
            latestAllowedPastDate, searchWindowDays: 14, cancellationToken: cancellationToken);

        await Task.WhenAll(currentTask, pastTask);
        var pastLookup = pastTask.Result;

        return currentTask.Result
            .Where(r => r.TipRanksDataDate != null
                     && r.Scores.EffectiveScore != null
                     && r.Scores.EffectiveScore.Value >= 50)
            .Select(c =>
            {
                if (!pastLookup.TryGetValue(c.StockId, out var p)) return null;
                var pastScore = p.ConvictionScore;
                if (pastScore is null) return null;
                var delta = c.Scores.EffectiveScore!.Value - pastScore.Value;
                if (delta < 3.0) return null;
                return new StockRiserResult
                {
                    StockId = c.StockId,
                    Symbol = c.Symbol,
                    Name = c.Name,
                    Sector = c.Sector,
                    Exchange = c.Exchange,
                    CurrentPrice = c.CurrentPrice,
                    CurrentScore = Math.Round(c.Scores.EffectiveScore!.Value, 1),
                    PastScore = Math.Round(pastScore.Value, 1),
                    ScoreDelta = Math.Round(delta, 1),
                    RankScore = Math.Round(delta * (c.Scores.EffectiveScore!.Value / 50.0), 2),
                    CurrentAdvice = c.Scores.BuyAdvice,
                    // Derive past advice from the persisted score (BuyAdvice not stored in history).
                    PastAdvice = pastScore.Value >= 65 ? "Buy"
                                  : pastScore.Value >= 50 ? "Hold"
                                  : "Sell",
                    PastDate = p.SnapshotDate,   // actual snapshot date — 14d, 15d, 16d, etc.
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
        var options = Options.Value;

        // Pre-screen using the cached ranked stocks to avoid a duplicate full-universe DB load.
        // Stocks with no TipRanks data or OverallScore < 40 cannot produce qualifying momentum
        // signals (inner loop already requires overallScore >= 50 and strongDimensions >= 2).
        var ranked = await GetRankedStocks(null, cancellationToken);
        var candidateIds = ranked
            .Where(r => r.TipRanksDataDate != null && (r.Scores.EffectiveScore ?? 0) >= 40)
            .Select(r => r.StockId)
            .ToList();

        if (candidateIds.Count == 0) return [];

        var rawData = await Query.GetActiveByIdsWithLatestData(candidateIds, date, stalenessCutoff, cancellationToken);

        var rsRatings = await ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        foreach (var d in rawData)
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
                d.RsRating = rs;

        var history = await ScoreHistoryQuery.GetLatestPerStockAsync(cancellationToken: cancellationToken);
        var velocityWindowDays = options.ScoreVelocityWindowDays;

        var result = new List<MomentumWatchEntry>();

        foreach (var data in rawData)
        {
            if (data.LatestTipRanks is null) continue;

            var signals = SignalDetectors
                .Select(d => d.Detect(data, date))
                .OfType<MomentumSignal>()
                .OrderByDescending(s => s.Strength)
                .ToList();
            if (signals.Count == 0 || signals.Max(s => s.Strength) < 25) continue;

            IReadOnlyList<ScoreDimension> dimensions;
            decimal? rawPriceTarget;
            int? daysUntilEarnings;
            InvestmentProfile profile;
            int? epsBeatStreak;
            var ring = ScoringEngine.ComputeRing(data, options);
            var meta = ScoringEngine.ComputeMeta(data, ring, options);
            dimensions = ring.RingDimensions;
            rawPriceTarget = meta.RawPriceTarget;
            daysUntilEarnings = meta.DaysUntilEarnings;
            profile = meta.InvestmentProfile;
            epsBeatStreak = meta.EpsBeatStreak;

            var overallScore = dimensions.FirstOrDefault(d => d.Name is "Overall" or "OverallRingScore")?.Score;
            var analystConvictionScore = dimensions.FirstOrDefault(d => d.Name is "AnalystConviction" or "ConvictionPillar")?.Score;
            var momentumDimensionScore = dimensions.FirstOrDefault(d => d.Name is "Momentum" or "MomentumPillar")?.Score;
            var fundamentalScore = dimensions.FirstOrDefault(d => d.Name is "Fundamental" or "QualityPillar")?.Score;
            var growthScore = dimensions.FirstOrDefault(d => d.Name is "Growth" or "GrowthPillar")?.Score;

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
            var scores = dimensions.ToStockScores(profile, null, null, null,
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
                StockId = stock.Id,
                Symbol = stock.Symbol,
                Name = stock.Name,
                Sector = stock.Industry.Sector.Name,
                Exchange = stock.StockMarket.Code,
                CurrentPrice = currentPrice,
                OverallScore = Math.Round(overallScore.Value, 1),
                AnalystConvictionScore = analystConvictionScore.HasValue ? Math.Round(analystConvictionScore.Value, 1) : null,
                MomentumDimensionScore = momentumDimensionScore.HasValue ? Math.Round(momentumDimensionScore.Value, 1) : null,
                FundamentalScore = fundamentalScore.HasValue ? Math.Round(fundamentalScore.Value, 1) : null,
                GrowthScore = growthScore.HasValue ? Math.Round(growthScore.Value, 1) : null,
                BuyAdvice = scores.BuyAdvice,
                IsTopAnalystPick = ScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, options),
                ScoreVelocity = velocity.HasValue ? Math.Round(velocity.Value, 1) : null,
                MomentumScore = Math.Round(momentumScore, 1),
                Signals = signals,
            });
        }

        return result
            .OrderByDescending(e => e.MomentumScore)
            .ThenByDescending(e => e.OverallScore ?? -1)
            .Take(Math.Clamp(topN, 5, 100))
            .ToList();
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
    private async Task<Dictionary<int, double>> ComputeRelativeStrengthRatingsAsync(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"rs-ratings:{referenceDate:yyyy-MM-dd}";
        var cached = await Cache.GetAsync(cacheKey, cancellationToken);
        if (cached is not null)
        {
            var deserialized = DecompressFromJson<Dictionary<int, double>>(cached);
            if (deserialized is not null) return deserialized;
        }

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

        var bytes = CompressToJson(result);
        await Cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.RsCacheDurationMinutes)
        }, cancellationToken);

        return result;
    }

    private (DateOnly ReferenceDate, DateOnly StalenessCutoff) ResolveDates(DateOnly? referenceDate)
    {
        var date = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return (date, date.AddDays(-Options.Value.StalenessDays));
    }

    /// <summary>
    /// For stocks where the main bounded-window query returned no data for a provider,
    /// fills in the earliest-known baseline from <see cref="IProviderBaselineCache"/>.
    /// This ensures historical backfill and cross-date comparisons always have a stable
    /// reference to score against — even when the actual snapshot is older than the staleness window.
    /// </summary>
    private async Task ApplyBaselineFallbackAsync(
        List<StockAnalysisData> rawData,
        CancellationToken cancellationToken)
    {
        if (rawData.Count == 0) return;

        var needsTipRanks = rawData.Any(d => d.LatestTipRanks is null);
        var needsZacks = rawData.Any(d => d.LatestZacks is null);
        var needsPrices = rawData.Any(d => d.LatestPrice is null);
        var needsFinviz = rawData.Any(d => d.LatestFinviz is null);

        if (!needsTipRanks && !needsZacks && !needsPrices && !needsFinviz)
            return;

        var tipRanksTask = needsTipRanks
            ? BaselineCache.GetAllEarliestTipRanksAsync(cancellationToken)
            : Task.FromResult<Dictionary<int, Abstractions.Entities.TipRanksRating>>(null!);
        var zacksTask = needsZacks
            ? BaselineCache.GetAllEarliestZacksAsync(cancellationToken)
            : Task.FromResult<Dictionary<int, Abstractions.Entities.ZacksRating>>(null!);
        var pricesTask = needsPrices
            ? BaselineCache.GetAllEarliestPricesAsync(cancellationToken)
            : Task.FromResult<Dictionary<int, Abstractions.Entities.StockPrice>>(null!);
        var finvizTask = needsFinviz
            ? BaselineCache.GetAllEarliestFinvizAsync(cancellationToken)
            : Task.FromResult<Dictionary<int, Abstractions.Entities.FinvizSnapshot>>(null!);

        await Task.WhenAll(tipRanksTask, zacksTask, pricesTask, finvizTask);

        var tipRanksBaseline = needsTipRanks ? tipRanksTask.Result : null;
        var zacksBaseline = needsZacks ? zacksTask.Result : null;
        var pricesBaseline = needsPrices ? pricesTask.Result : null;
        var finvizBaseline = needsFinviz ? finvizTask.Result : null;

        for (var i = 0; i < rawData.Count; i++)
        {
            var data = rawData[i];
            var stockId = data.Stock.Id;
            var modified = false;

            if (needsTipRanks
                && data.TipRanksRatingHistory.Count == 0
                && tipRanksBaseline is not null
                && tipRanksBaseline.TryGetValue(stockId, out var tipRanksBase))
            {
                data = data with { TipRanksRatingHistory = [tipRanksBase] };
                modified = true;
            }

            if (needsZacks
                && data.ZacksRatingHistory.Count == 0
                && zacksBaseline is not null
                && zacksBaseline.TryGetValue(stockId, out var zacksBase))
            {
                data = data with { ZacksRatingHistory = [zacksBase] };
                modified = true;
            }

            if (needsPrices
                && data.LatestPrice is null
                && pricesBaseline is not null
                && pricesBaseline.TryGetValue(stockId, out var priceBase))
            {
                data = data with { PriceHistory = [priceBase] };
                modified = true;
            }

            if (needsFinviz
                && data.LatestFinviz is null
                && finvizBaseline is not null
                && finvizBaseline.TryGetValue(stockId, out var finvizBase))
            {
                data = data with { FinvizHistory = [finvizBase] };
                modified = true;
            }

            if (modified) rawData[i] = data;
        }
    }

    public async Task<AnalysisStatsResult> GetStats(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var results = await GetRankedStocks(referenceDate, cancellationToken);
        var scoreable = results.Where(r => r.TipRanksDataDate != null).ToList();
        var scored = scoreable.Where(r => r.Scores.EffectiveScore != null).ToList();
        var avgScore = scored.Count > 0 ? scored.Average(r => r.Scores.EffectiveScore!.Value) : (double?)null;
        var highConviction = scored.Count(r => r.Scores.EffectiveScore!.Value >= 70);
        return new AnalysisStatsResult(scoreable.Count, scored.Count, highConviction, avgScore);
    }

    public async Task<List<AnalystLeaderboardEntry>> GetAnalystLeaderboard(
        int topN,
        CancellationToken cancellationToken)
    {
        var options = Options.Value;
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-options.TopAnalystPickWindowDays);

        var rowsTask = Query.GetAnalystLeaderboardData(cutoff, cancellationToken);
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
                AnalystName = r.AnalystName,
                AnalystFirm = r.AnalystFirm,
                QualityScore = ScoringEngine.ComputeAnalystQualityScore(r.SuccessRate, r.AvgReturn),
                SuccessRate = r.SuccessRate,
                AvgReturn = r.AvgReturn,
                TotalRatings = r.TotalRatings,
                RecentBuyCount = r.RecentBuyCount,
                StocksCount = r.StocksCount,
                MostRecentRatingDate = r.MostRecentDate,
                RecentPicks = picksByAnalyst.TryGetValue(r.AnalystName, out var picks) ? picks : [],
            })
            .Where(e => e.RecentBuyCount >= 1)
            .OrderByDescending(e => e.QualityScore)
            .ThenByDescending(e => e.StocksCount)
            .Take(Math.Clamp(topN, 5, 500))
            .ToList();
    }

    public async Task<List<MlLeaderboardEntry>> GetMlLeaderboard(
        int topN,
        CancellationToken cancellationToken)
    {
        var contributor = Contributors.FirstOrDefault(c => c.Name == "MlForwardMomentum");
        if (contributor is null)
            return [];

        var (date, stalenessCutoff) = ResolveDates(null);
        var minScore = Options.Value.MlLeaderboardMinOverallScore;

        // Use persisted score history as a quality gate — avoids running ScoringEngine.Compute
        // on all stocks just to get OverallScore.  Stocks without any history pass through
        // (they may be new entries) but speculative stocks with low persisted scores are excluded.
        var latestHistory = await ScoreHistoryQuery.GetLatestPerStockAsync(cancellationToken: cancellationToken);

        // Pre-screen using the cached ranked stocks to avoid a duplicate full-universe DB load.
        // Stocks without TipRanks data cannot produce meaningful ML scores.
        var ranked = await GetRankedStocks(null, cancellationToken);
        var candidateIds = ranked
            .Where(r => r.TipRanksDataDate is not null)
            .Select(r => r.StockId)
            .ToList();

        if (candidateIds.Count == 0)
            return [];

        var rawData = await Query.GetActiveByIdsWithLatestData(candidateIds, date, stalenessCutoff, cancellationToken);
        if (rawData.Count == 0)
            return [];

        var rsRatings = await ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        foreach (var d in rawData)
            if (rsRatings.TryGetValue(d.Stock.Id, out var rs))
                d.RsRating = rs;

        // Pre-filter to avoid ML inference on stocks below the quality gate.
        var candidates = rawData
            .Where(data =>
            {
                if (latestHistory.TryGetValue(data.Stock.Id, out var h)
                    && h.ConvictionScore is double histScore
                    && histScore < minScore)
                    return false;
                return true;
            })
            .ToList();

        var entries = new System.Collections.Concurrent.ConcurrentBag<MlLeaderboardEntry>();
        var options = Options.Value;

        await Parallel.ForEachAsync(candidates, new ParallelOptions
        {
            MaxDegreeOfParallelism = 8,
            CancellationToken = cancellationToken,
        }, async (data, token) =>
        {
            var mlResult = await contributor.ComputeAsync(data, token);
            if (mlResult is null) return;

            // Use persisted overall score when available; fall back to live compute only when
            // no history exists (new stock) to avoid the full ScoringEngine.Compute in the hot path.
            latestHistory.TryGetValue(data.Stock.Id, out var hist);
            double? overallScore = hist?.ConvictionScore;
            if (overallScore is null)
            {
                overallScore = ScoringEngine.ComputeRing(data, options).OverallRingScore?.Score;
            }

            var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;

            entries.Add(new MlLeaderboardEntry(
                StockId: data.Stock.Id,
                Symbol: data.Stock.Symbol,
                Name: data.Stock.Name,
                Sector: data.Stock.Industry.Sector.Name,
                Exchange: data.Stock.StockMarket.Code,
                CurrentPrice: currentPrice,
                OverallScore: overallScore,
                MlScore: Math.Round(mlResult.Score, 1),
                BuyAdvice: overallScore is >= 65 ? "Buy" : overallScore is >= 50 ? "Hold" : "Sell"));
        });

        return entries
            .OrderByDescending(e => e.MlScore)
            .DistinctBy(e => e.Symbol)
            .Take(Math.Clamp(topN, 5, 200))
            .ToList();
    }

    public async Task<ConvictionPickResult?> GetConvictionPick(CancellationToken cancellationToken)
    {
        // Pull candidates from the ranked-stocks cache (already sorted by OverallScore)
        var ranked = await GetRankedStocks(null, cancellationToken);

        // Only consider stocks with a strong profile and solid quality floor
        var candidates = ranked
            .Where(r => r.Scores.EffectiveScore >= 60
                     && (r.Scores.InvestmentProfile.IsDiamond
                         || (r.Scores.InvestmentProfile.IsQuickWin && r.Scores.InvestmentProfile.IsMediumTermBuy)
                         || (r.Scores.InvestmentProfile.IsQuickWin && r.Scores.InvestmentProfile.IsLongTermBuy)))
            .Take(25)
            .ToList();

        if (candidates.Count == 0)
            candidates = ranked.Where(r => r.Scores.EffectiveScore >= 55).Take(25).ToList();
        if (candidates.Count == 0)
            return null;

        // Run ML inference on candidates to score forward momentum.
        // Batch-load all candidate stock data in a single query instead of N+1 individual loads.
        var mlContributor = Contributors.FirstOrDefault(c => c.Name == "MlForwardMomentum");
        var (date, stalenessCutoff) = ResolveDates(null);

        var candidateIds = candidates.Select(c => c.StockId).ToList();
        var candidateDataTask = Query.GetActiveByIdsWithLatestData(candidateIds, date, stalenessCutoff, cancellationToken);
        var rsRatingsTask = ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        await Task.WhenAll(candidateDataTask, rsRatingsTask);

        var rsRatings = rsRatingsTask.Result;
        var candidateDataLookup = candidateDataTask.Result.ToDictionary(d => d.Stock.Id);
        foreach (var data in candidateDataTask.Result)
            if (rsRatings.TryGetValue(data.Stock.Id, out var rs))
                data.RsRating = rs;

        // Run ML inference in parallel — contributors are stateless singletons.
        var mlScores = new System.Collections.Concurrent.ConcurrentDictionary<int, double>();
        if (mlContributor is not null)
        {
            await Parallel.ForEachAsync(candidates, new ParallelOptions
            {
                MaxDegreeOfParallelism = 8,
                CancellationToken = cancellationToken,
            }, async (candidate, token) =>
            {
                if (!candidateDataLookup.TryGetValue(candidate.StockId, out var rawData)) return;
                var mlResult = await mlContributor.ComputeAsync(rawData, token);
                if (mlResult is not null)
                    mlScores[candidate.StockId] = mlResult.Score;
            });
        }

        double BestConvictionScore(StockSummaryResult r, double mlScore)
        {
            var overall = r.Scores.EffectiveScore ?? 0;
            var analyst = r.Scores.AnalystConvictionScore ?? overall * 0.7;
            var velocity = r.ScoreVelocity28d ?? r.ScoreVelocity7d ?? r.ScoreVelocity ?? 0;
            var velBonus = Math.Max(0, velocity) * 0.5;
            return overall * 0.45 + mlScore * 0.35 + analyst * 0.15 + velBonus;
        }

        double bestConviction = -1;
        StockSummaryResult? bestCandidate = null;
        double bestMlScore = 0;

        foreach (var candidate in candidates)
        {
            mlScores.TryGetValue(candidate.StockId, out var mlScore);
            var conviction = BestConvictionScore(candidate, mlScore);
            if (conviction > bestConviction)
            {
                bestConviction = conviction;
                bestCandidate = candidate;
                bestMlScore = mlScore;
            }
        }

        if (bestCandidate is null) return null;

        // Compute ring scores for the best candidate from the already-loaded data.
        double? foundationScore = null, opportunityScore = null, adjustedConviction = null;
        IReadOnlyList<ConvictionModifier> modifiers = [];
        if (candidateDataLookup.TryGetValue(bestCandidate.StockId, out var bestRawData))
        {
            var ring = ScoringEngine.ComputeRing(bestRawData, Options.Value);
            foundationScore = ring.FoundationScore;
            opportunityScore = ring.OpportunityScore;
            adjustedConviction = ring.AdjustedConvictionScore;
            modifiers = ring.ConvictionModifiers;
        }

        return new ConvictionPickResult(
            StockId: bestCandidate.StockId,
            Symbol: bestCandidate.Symbol,
            Name: bestCandidate.Name,
            Sector: bestCandidate.Sector,
            Exchange: bestCandidate.Exchange,
            CurrentPrice: bestCandidate.CurrentPrice,
            PriceTarget: bestCandidate.AnalystPriceTarget,
            AnalystUpsidePercent: bestCandidate.AnalystUpsidePercent,
            AnalystCount: bestCandidate.AnalystCount,
            OverallScore: Math.Round(bestCandidate.Scores.EffectiveScore ?? 0, 1),
            MlScore: Math.Round(bestMlScore, 1),
            ConvictionScore: Math.Round(bestConviction, 1),
            BuyAdvice: bestCandidate.Scores.BuyAdvice,
            InvestmentProfile: BuildProfileLabel(bestCandidate.Scores.InvestmentProfile),
            Reasons: BuildConvictionReasons(bestCandidate, bestMlScore, modifiers),
            FoundationScore: foundationScore,
            OpportunityScore: opportunityScore,
            AdjustedConvictionScore: adjustedConviction,
            ConvictionModifiers: modifiers);
    }

    private static string BuildProfileLabel(InvestmentProfile p) =>
        p.IsDiamond ? "Diamond — top-quintile on both short and long-term horizons" :
        p.IsLongTermBuy ? "Long-term Compounder — proven quality, hold for 12+ months" :
        p.IsMediumTermBuy ? "Catalyst — actionable setup in the next 3–6 months" :
        p.IsQuickWin ? "Quick Win — momentum breakout candidate" :
                              "Watchlist";

    private static IReadOnlyList<string> BuildConvictionReasons(
        StockSummaryResult r,
        double mlScore,
        IReadOnlyList<ConvictionModifier>? modifiers = null)
    {
        var reasons = new List<string>();
        var s = r.Scores;

        // 1 — investment profile
        var profile = s.InvestmentProfile;
        if (profile.IsDiamond)
            reasons.Add($"Diamond-rated: qualifies as both a near-term catalyst and long-term compounder — the rarest classification in the universe.");
        else if (profile.IsLongTermBuy && profile.IsQuickWin)
            reasons.Add("Qualifies as both a short-term momentum play and a long-term compounder — dual-horizon conviction.");
        else if (profile.IsMediumTermBuy)
            reasons.Add("Catalyst profile: an actionable setup expected to deliver above-market returns in the next 3–6 months.");

        // 2 — ML forward momentum
        if (mlScore >= 60)
            reasons.Add($"ML model assigns {mlScore:F0}% probability of top-quintile 3-month relative outperformance — in the top decile of the universe.");
        else if (mlScore >= 45)
            reasons.Add($"ML forward-momentum score {mlScore:F0}% — model favours this stock outperforming the market over the next 90 days.");

        // 3 — analyst conviction
        if (r.AnalystCount >= 10 && r.AnalystUpsidePercent is double up && up >= 0.15)
            reasons.Add($"{r.AnalystCount} analysts with a consensus price target of ${r.AnalystPriceTarget:F0}, implying {up * 100:F0}% upside — broad and bullish coverage.");
        else if (r.AnalystCount >= 5 && r.AnalystUpsidePercent is double up2 && up2 >= 0.10)
            reasons.Add($"{r.AnalystCount} analysts see {up2 * 100:F0}% upside to ${r.AnalystPriceTarget:F0}.");

        // 4 — score velocity (momentum is building)
        if (r.ScoreVelocity28d is double v28 && v28 >= 3)
            reasons.Add($"Score accelerating: +{v28:F1} pts over 28 days — systematic improvement on multiple dimensions.");
        else if (r.ScoreVelocity7d is double v7 && v7 >= 2)
            reasons.Add($"Short-term momentum building: +{v7:F1} pts over the last 7 days.");
        else if (r.IsAccelerating)
            reasons.Add("Score is in an accelerating uptrend — historically the strongest near-term buy signal in this system.");

        // 5 — top analyst pick
        if (r.IsTopAnalystPick)
            reasons.Add("Covered by at least one high-quality analyst (quality score ≥ 75) with an active Buy rating — institutional conviction signal.");

        // 6 — short squeeze potential
        if (s.ShortInterestPercent is decimal siDec && (double)siDec >= 0.10)
            reasons.Add($"Short interest at {(double)siDec * 100:F0}% of float — a positive catalyst could trigger a squeeze and amplify gains.");

        // 7 — overall score context
        reasons.Add($"Overall score {r.Scores.EffectiveScore:F0}/100 ({r.Scores.BuyAdvice}), ranking in the top tier of the {r.Sector} sector.");

        // 8 — conviction modifiers (bonuses first, then penalties)
        if (modifiers is { Count: > 0 })
        {
            foreach (var mod in modifiers.OrderByDescending(m => m.Points))
                reasons.Add($"{mod.Icon} {mod.Label}: {mod.Tooltip}");
        }

        return reasons;
    }

    private StockSummaryResult MapToSummary(
        StockAnalysisData data,
        Dictionary<int, Abstractions.Entities.StockScoreHistory> history,
        double velocityThreshold,
        Dictionary<int, Abstractions.Entities.StockScoreHistory>? history7d = null,
        Dictionary<int, Abstractions.Entities.StockScoreHistory>? history28d = null,
        Dictionary<int, double>? stabilities = null)
    {
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;

        IReadOnlyList<ScoreDimension> dimensions;
        decimal? rawPriceTarget;
        int analystCount;
        int? daysUntilEarnings;
        InvestmentProfile profile;
        int? epsBeatStreak;
        double? foundationScore = null, opportunityScore = null;
        IReadOnlyList<ConvictionModifier> convictionModifiers;
        double? supplementInsiderScore = null, supplementShortScore = null;
        FourPillarResult? fourPillar = null;

        var ring = ScoringEngine.ComputeRing(data, Options.Value);

        dimensions = ring.RingDimensions;
        foundationScore = ring.FoundationScore;
        opportunityScore = ring.OpportunityScore;
        convictionModifiers = ring.ConvictionModifiers;
        fourPillar = ring.FourPillar;
        var meta = ScoringEngine.ComputeMeta(data, ring, Options.Value);
        rawPriceTarget = meta.RawPriceTarget;
        analystCount = meta.AnalystCount;
        daysUntilEarnings = meta.DaysUntilEarnings;
        profile = meta.InvestmentProfile;
        epsBeatStreak = meta.EpsBeatStreak;
        supplementInsiderScore = meta.InsiderActivityScore;
        supplementShortScore = meta.ShortPressureScore;

        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;

        // Compute velocity before ToStockScores so the velocity-based exit override
        // inside ToStockScores has access to the current delta.
        var overallScore = dimensions.FirstOrDefault(d => d.Name is "OverallRingScore" or "Overall")?.Score;
        var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays);
        var accelerating = velocity is double v && v >= velocityThreshold;
        var velocity7d = history7d is null ? null : ComputeVelocity(stock.Id, overallScore, history7d, 7 + 4);
        var velocity28d = history28d is null ? null : ComputeVelocity(stock.Id, overallScore, history28d, 28 + 7);

        var scores = dimensions.ToStockScores(profile, foundationScore, opportunityScore, convictionModifiers,
            upsidePercent, daysUntilEarnings, epsBeatStreak, velocity, Options.Value,
            shortInterestPercent: data.LatestTipRanks?.ShortInterestPercent,
            shortRatioDays: data.LatestTipRanks?.ShortRatioDays
                                   ?? (data.LatestFinraShortInterest?.DaysToCoverQuantity is decimal dtc ? (double)dtc : null),
            shortChangePercent: data.LatestFinraShortInterest?.ChangePercent,
            insiderBuyCount3M: data.LatestTipRanks?.InsiderBuyCount3M,
            insiderSellCount3M: data.LatestTipRanks?.InsiderSellCount3M,
            insiderActivityScore: supplementInsiderScore,
            shortPressureScore: supplementShortScore,
            fourPillar: fourPillar);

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
            ZacksDataDate = data.LatestZacks?.Date,
            TipRanksDataDate = data.LatestTipRanks?.Date,
            PriceDataDate = data.LatestPrice?.Date,
            EdgarDataDate = data.Stock.EdgarFundamentals.Count > 0
                ? data.Stock.EdgarFundamentals.Max(e => e.Date)
                : null,
            FinvizDataDate = data.LatestFinviz?.Date,
            Scores = scores,
            ScoreVelocity = velocity,
            ScoreVelocity7d = velocity7d,
            ScoreVelocity28d = velocity28d,
            IsAccelerating = accelerating,
            ScoreStability = stabilities?.TryGetValue(stock.Id, out var stab) is true ? stab : null,
            IsTopAnalystPick = ScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
            DaysUntilEarnings = daysUntilEarnings,
            EpsBeatStreak = epsBeatStreak,
        };
    }



    /// <summary>
    /// Returns stock 7-day return minus SPY 7-day return (percentage points), or null
    /// when either series has fewer than 7 entries or a zero base price.
    /// Both lists are expected most-recent-first.
    /// </summary>
    private static double? ComputeRelativeReturn7d(
        List<Data.Abstractions.Entities.StockPrice> stockPrices,
        List<Data.Abstractions.Entities.StockPrice> spyPrices)
    {
        if (stockPrices.Count < 7 || spyPrices.Count < 7) return null;
        if (stockPrices[6].Close == 0 || spyPrices[6].Close == 0) return null;

        var stockReturn = (double)((stockPrices[0].Close - stockPrices[6].Close) / stockPrices[6].Close) * 100.0;
        var spyReturn = (double)((spyPrices[0].Close - spyPrices[6].Close) / spyPrices[6].Close) * 100.0;
        return Math.Round(stockReturn - spyReturn, 2);
    }

    private StockDetailResult MapToDetail(
        StockAnalysisData data,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        double velocityThreshold,
        List<(DateOnly Date, int Buy, int Hold, int Sell)> rawConsensusHistory,
        List<Data.Abstractions.Entities.StockPrice> recentPrices,
        double? relativeReturn7d)
    {
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;
        IReadOnlyList<ScoreDimension> dimensions;
        decimal? rawPriceTarget;
        decimal? expectedPrice;
        int analystCount;
        int? daysUntilEarnings;
        InvestmentProfile profile;
        int? epsBeatStreak;
        int? revenueBeatStreak;
        double? foundationScore = null, opportunityScore = null, ringConvictionScore = null, adjustedConvictionScore = null;
        IReadOnlyList<ConvictionModifier> convictionModifiers;
        FourPillarResult? fourPillar = null;

        var ring = ScoringEngine.ComputeRing(data, Options.Value);
        var meta = ScoringEngine.ComputeMeta(data, ring, Options.Value);
        dimensions = [.. ring.RingDimensions, .. ring.FoundationDimensions, .. ring.OpportunityDimensions];
        rawPriceTarget = meta.RawPriceTarget;
        var ptSnapshot = PriceTargetEngine.ComputeSnapshot(data.AnalystRatings, DateOnly.FromDateTime(DateTime.UtcNow));
        expectedPrice = ptSnapshot.WeightedPt > 0 ? (decimal)ptSnapshot.WeightedPt : meta.ExpectedPrice;
        analystCount = meta.AnalystCount;
        daysUntilEarnings = meta.DaysUntilEarnings;
        profile = meta.InvestmentProfile;
        epsBeatStreak = meta.EpsBeatStreak;
        revenueBeatStreak = meta.RevenueBeatStreak;
        foundationScore = ring.FoundationScore;
        opportunityScore = ring.OpportunityScore;
        ringConvictionScore = ring.ConvictionScore;
        adjustedConvictionScore = ring.AdjustedConvictionScore;
        convictionModifiers = ring.ConvictionModifiers;
        fourPillar = ring.FourPillar;

        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;
        double? expectedUpsidePercentage = expectedPrice.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((expectedPrice.Value - currentPrice.Value) / currentPrice.Value)
            : null;

        var overallScore = dimensions.FirstOrDefault(d => d.Name is "OverallRingScore" or "Overall")?.Score;
        var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays, s => s.ConvictionScore);
        var foundationVelocity = ComputeVelocity(stock.Id, foundationScore, history, velocityWindowDays, s => s.FoundationScore);
        var opportunityVelocity = ComputeVelocity(stock.Id, opportunityScore, history, velocityWindowDays, s => s.TrajectoryScore);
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

        var momentumScore = dimensions.FirstOrDefault(d => d.Name is "MomentumPillar" or "Momentum")?.Score;
        var convictionScore = dimensions.FirstOrDefault(d => d.Name is "ConvictionPillar" or "AnalystConviction")?.Score;
        var sellAnalysis = ScoringEngine.ComputeSellAnalysis(
            overallScore, momentumScore, convictionScore, velocity,
            relativeReturn7d: relativeReturn7d,
            expectedUpsidePercent: expectedUpsidePercentage,
            recentPrices: recentPrices,
            options: Options.Value,
            data: data);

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
            ZacksDataDate = data.LatestZacks?.Date,
            TipRanksDataDate = data.LatestTipRanks?.Date,
            PriceDataDate = data.LatestPrice?.Date,
            FinraDataDate = data.LatestFinraShortInterest?.Date,
            EdgarDataDate = data.Stock.EdgarFundamentals.Count > 0
                ? data.Stock.EdgarFundamentals.Max(e => e.Date)
                : null,
            FinvizDataDate = data.LatestFinviz?.Date,
            BuyAdvice = dimensions.ToBuyAdvice(),
            IsTopAnalystPick = ScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
            InvestmentProfile = profile,
            Meta = BuildMeta(data, expectedPrice, expectedUpsidePercentage, daysUntilEarnings,
                epsBeatStreak, revenueBeatStreak, foundationScore, opportunityScore, convictionModifiers,
                velocity, accelerating, foundationVelocity, opportunityVelocity,
                ringConvictionScore, adjustedConvictionScore),
            Scores = dimensions,
            FourPillar = fourPillar,
            EarningsHistory = [.. data.EarningsHistory.OrderBy(e => e.FiscalYear).ThenBy(e => e.FiscalQuarter)],
            LatestZacks = data.LatestZacks,
            LatestTipRanks = data.LatestTipRanks,
            LatestPrice = data.LatestPrice,
            ConsensusHistory = BuildConsensusHistory(rawConsensusHistory),
            InsiderTransactions = [.. data.InsiderTransactions.OrderBy(t => t.Date)],
            AnalystRatings = BuildAnalystRatingViewModels(data.AnalystRatings),
            AnalystPtSeries = PriceTargetEngine.BuildTimeSeries(
                data.AnalystRatings,
                DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-90),
                DateOnly.FromDateTime(DateTime.UtcNow)),
            ZacksRankHistory = [.. data.ZacksRatingHistory
                .Where(z => z.ZacksRank.HasValue)
                .OrderBy(z => z.Date)
                .Select(z => new RatingHistoryPoint(z.Date, (double)z.ZacksRank!.Value))],
            SmartScoreHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.SmartScore.HasValue)
                .OrderBy(t => t.Date)
                .Select(t => new RatingHistoryPoint(t.Date, (double)t.SmartScore!.Value))],
            SellAnalysis = sellAnalysis,
            DrugPipeline = data.DrugPipeline,
            StockInsights = ScoringEngine.ComputeInsights(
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
            Narrative = fourPillar is not null
                ? StockNarrativeEngine.Generate(fourPillar, data, sellAnalysis)
                : [],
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
        double? foundationScore,
        double? opportunityScore,
        IReadOnlyList<ConvictionModifier> convictionModifiers,
        double? velocity,
        bool accelerating,
        double? foundationVelocity,
        double? opportunityVelocity,
        double? convictionScore = null,
        double? adjustedConvictionScore = null)
    {
        var siPct = data.LatestTipRanks?.ShortInterestPercent is decimal sip ? (double)sip : (double?)null;
        var dtc = data.LatestTipRanks?.ShortRatioDays
            ?? (data.LatestFinraShortInterest?.DaysToCoverQuantity is decimal d ? (double)d : (double?)null);
        var (siCss, siTip) = StockScoringEngine.ClassifyShortInterest(siPct, dtc);

        return new StockAnalysisMeta
        {
            ExpectedPrice = expectedPrice,
            ExpectedUpsidePercentage = expectedUpsidePercentage,
            RsRating = data.RsRating,
            DaysUntilEarnings = daysUntilEarnings,
            ShortRatioDays = dtc,
            ShortChangePercent = data.LatestFinraShortInterest?.ChangePercent,
            ShortInterestPercent = siPct,
            ShortInterestCssClass = siCss,
            ShortInterestTooltip = siTip,
            EpsBeatStreak = epsBeatStreak,
            RevenueBeatStreak = revenueBeatStreak,
            FoundationScore = foundationScore,
            OpportunityScore = opportunityScore,
            ScoreVelocity = velocity,
            IsAccelerating = accelerating,
            FoundationVelocity = foundationVelocity,
            OpportunityVelocity = opportunityVelocity,
            ConvictionScore = convictionScore,
            AdjustedConvictionScore = adjustedConvictionScore,
            ConvictionModifiers = convictionModifiers,
        };
    }

    /// dot sizes against the dataset maximum without any domain knowledge.
    /// </summary>
    private static IReadOnlyList<AnalystRatingViewModel> BuildAnalystRatingViewModels(
        IReadOnlyList<Data.Abstractions.Entities.TipRanksAnalystRating> ratings)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return [.. ratings
            .Where(r => r.Date != default)
            .OrderByDescending(r => r.Date)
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
        ComputeVelocity(stockId, currentScore, history, maxAgeDays, s => s.ConvictionScore);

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
        var ageDays = today.DayNumber - snapshot.SnapshotDate.DayNumber;
        if (ageDays > maxAgeDays) return null;

        // Minimum age gate: snapshot must be at least 40% of the target window old.
        // This prevents first-score artifacts where a stock's initial snapshot (2-3 days old)
        // produces a large delta that is really just "data became available," not momentum.
        var minAgeDays = (int)(maxAgeDays * 0.4);
        if (ageDays < minAgeDays) return null;

        return Math.Round(currentScore.Value - snap.Value, 1);
    }

    // ── Sector percentile ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Groups stocks by sector and assigns a percentile rank (0–100) within each group.
    /// Uses ConvictionScore when available (ring engine), otherwise OverallScore.
    /// Sectors with fewer than 5 stocks are skipped (too small to be meaningful).
    /// </summary>
    private static void ApplySectorPercentiles(List<StockSummaryResult> results)
    {
        var groups = results
            .Where(r => r.Sector is not null)
            .GroupBy(r => r.Sector!);

        foreach (var group in groups)
        {
            var ordered = group
                .OrderBy(r => r.Scores.EffectiveScore ?? 0)
                .ToList();

            if (ordered.Count < 5) continue;

            for (var i = 0; i < ordered.Count; i++)
            {
                var percentile = (double)i / (ordered.Count - 1) * 100.0;
                ordered[i].SectorPercentile = Math.Round(percentile, 1);
            }
        }
    }

    // ── Cache compression ─────────────────────────────────────────────────────────────────

    private static byte[] CompressToJson<T>(T value)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(value);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest))
            gzip.Write(json);
        return output.ToArray();
    }

    private static T? DecompressFromJson<T>(byte[] compressed)
    {
        // GZip magic bytes: 0x1F 0x8B. If missing, assume legacy uncompressed JSON.
        if (compressed.Length < 2 || compressed[0] != 0x1F || compressed[1] != 0x8B)
            return JsonSerializer.Deserialize<T>(compressed);

        using var input = new MemoryStream(compressed);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return JsonSerializer.Deserialize<T>(output.ToArray());
    }
}
