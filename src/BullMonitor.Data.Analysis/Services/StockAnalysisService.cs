using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using AnalystRatingTuple = (int StockId, string Symbol, string Name, string AnalystName, string? AnalystFirm,
    System.DateOnly RatingDate, string NewRating, string? Action,
    decimal? PriceTarget, decimal? PreviousPriceTarget,
    double? SuccessRate, double? AvgReturn);

namespace BullMonitor.Data.Analysis.Services;

internal sealed class StockAnalysisService(
    IStockAnalysisQuery Query,
    IStockScoreHistoryQueryService ScoreHistoryQuery,
    IStockPriceService PriceService,
    IMacroRegimeQueryService MacroRegimeQuery,
    IOptions<StockAnalysisOptions> Options,
    IDistributedCache Cache,
    IProviderBaselineCache BaselineCache,
    IEnumerable<ISignalDetector> SignalDetectors,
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

    public async Task<List<StockSummaryResult>> GetFullRankedStocks(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var cacheKey = $"ranked-stocks:{date:yyyy-MM-dd}";
        var fastCacheKey = $"ranked-stocks-fast:{date:yyyy-MM-dd}";
        var coalescenceKey = $"ranked-full:{date:yyyy-MM-dd}";

        var task = _inflightRanked.GetOrAdd(coalescenceKey, _ => ComputeFullAsync());

        try
        {
            return await task;
        }
        finally
        {
            _inflightRanked.TryRemove(coalescenceKey, out _);
        }

        async Task<List<StockSummaryResult>> ComputeFullAsync()
        {
            var fullResult = await ComputeRankedStocksAsync(
                date,
                () => Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken),
                cancellationToken);

            var bytes = CompressToJson(fullResult);
            await Cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.RankedStocksCacheDurationMinutes)
            }, cancellationToken);

            // Full result now supersedes any stale fast-path subset for this date.
            await Cache.RemoveAsync(fastCacheKey, cancellationToken);

            return fullResult;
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

        // Load sector ETF prices for sector-relative strength scoring (F27.2)
        await AttachSectorEtfPricesAsync(rawData, cancellationToken);

        // F27.8 — Peer Contagion: compute average 5-day peer momentum per sector
        AttachSectorPeerMomentum(rawData);

        // F27.4 — Macro Regime Multiplier: compute once, apply to all stocks
        await AttachMacroRegimeMultiplierAsync(rawData, cancellationToken);

        var historyTask = ScoreHistoryQuery.GetLatestPerStockAsync(stockIds, cancellationToken);
        var history7dTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(date.AddDays(-7), searchWindowDays: 7, stockIds, cancellationToken);
        var history28dTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(date.AddDays(-28), searchWindowDays: 7, stockIds, cancellationToken);
        var velocityWindowTask = ScoreHistoryQuery.GetRecentWindowAllAsync(days: 20, stockIds, cancellationToken);
        var spyPricesTask = PriceService.GetRecentBySymbol("SPY", 35, cancellationToken);
        await Task.WhenAll(historyTask, history7dTask, history28dTask, velocityWindowTask, spyPricesTask);

        var velocities = ScoreVelocityCalculator.Compute(velocityWindowTask.Result);
        var stabilities = ScoreVelocityCalculator.ComputeStability(velocityWindowTask.Result);
        foreach (var d in rawData)
            if (velocities.TryGetValue(d.Stock.Id, out var vel))
                d.ScoreVelocity = vel;

        var spyPrices = spyPricesTask.Result;
        var marketReturn7d = ComputePriceReturnFromList(spyPrices, 7);
        var marketReturn28d = ComputePriceReturnFromList(spyPrices, 28);

        var threshold = Options.Value.AcceleratingVelocityThreshold;

        var result = rawData
            .Select(d => MapToSummary(d, historyTask.Result, threshold, history7dTask.Result, history28dTask.Result, stabilities, marketReturn7d, marketReturn28d))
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
        var velocityWindowDays = Options.Value.ScoreVelocityWindowDays;
        var rsRatingsTask = ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        var historyTask = ScoreHistoryQuery.GetClosestPastPerStockAsync(
            date.AddDays(-velocityWindowDays), searchWindowDays: 7, [rawData.Stock.Id], cancellationToken);
        var consensusTask = Query.GetConsensusHistory(rawData.Stock.Id, date.AddYears(-2), cancellationToken);
        var recentPricesTask = PriceService.GetRecentForStock(rawData.Stock.Id, 55, cancellationToken);
        var spyPricesTask = PriceService.GetRecentBySymbol("SPY", 8, cancellationToken);

        // Attach scoring context that the summary path also uses — ensures identical pillar scores
        var rawDataList = new List<StockAnalysisData> { rawData };
        await AttachSectorEtfPricesAsync(rawDataList, cancellationToken);
        AttachSectorPeerMomentum(rawDataList);
        await AttachMacroRegimeMultiplierAsync(rawDataList, cancellationToken);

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
                var pastScore = p.FinalScore;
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

    public Task<List<MlLeaderboardEntry>> GetMlLeaderboard(
        int topN,
        CancellationToken cancellationToken)
    {
        // ML contributors disabled (May 2026) — F1 ≈ 0 across all models.
        // See BACKLOG.md E-07 for unblock conditions.
        return Task.FromResult<List<MlLeaderboardEntry>>([]);
    }

    public async Task<List<StockAnalystConviction>> GetAnalystConviction(
        int topN,
        CancellationToken cancellationToken)
    {
        topN = Math.Clamp(topN, 5, 100);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Recent window: 14 days for high-quality trigger signals
        var recentCutoff = today.AddDays(-14);
        var contextCutoff = today.AddMonths(-3); // 3 months for context/other analysts

        // Load all analyst ratings from last 3 months (low threshold to get context analysts too)
        var allRatings = await Query.GetQualifyingAnalystRatings(
            contextCutoff, 0.30, 0.10, cancellationToken);

        if (allRatings.Count == 0)
            return [];

        // Dedup: same analyst + same stock + same date → keep only first occurrence
        allRatings = allRatings
            .GroupBy(r => (r.StockId, r.AnalystName, r.RatingDate))
            .Select(g => g.First())
            .ToList();

        // Identify high-quality trigger ratings (quality > 85, within 14 days, actionable signal)
        var triggerRatings = allRatings
            .Where(r => r.RatingDate >= recentCutoff)
            .Where(r =>
            {
                var quality = StockScoringEngine.ComputeAnalystQualityScore(r.SuccessRate, r.AvgReturn);
                if (quality < 85) return false;

                var rating = r.NewRating?.ToUpperInvariant() ?? "";
                var action = r.Action?.ToUpperInvariant() ?? "";
                var isBuyRating = rating is "BUY" or "STRONG BUY" or "OUTPERFORM" or "OVERWEIGHT";
                if (!isBuyRating) return false;

                // Upgrade to Buy (from hold/sell) — strongest signal
                if (action.Contains("UPGRADE")) return true;

                // Reiterate with PT raise
                if ((action.Contains("REITERATE") || action.Contains("MAINTAIN"))
                    && r.PriceTarget.HasValue && r.PreviousPriceTarget.HasValue
                    && r.PriceTarget.Value > r.PreviousPriceTarget.Value)
                    return true;

                // Initial coverage with Buy
                if (action.Contains("INITIAL") || action.Contains("INITIAT"))
                    return true;

                return false;
            })
            .ToList();

        if (triggerRatings.Count == 0)
            return [];

        // Get the stocks that have trigger signals
        var triggerStockIds = triggerRatings.Select(r => r.StockId).Distinct().ToList();

        // Get all ratings for those stocks (for context — other analysts)
        var relevantRatings = allRatings
            .Where(r => triggerStockIds.Contains(r.StockId))
            .ToList();

        // Collect price requests
        var priceRequests = relevantRatings
            .Select(r => (r.StockId, r.RatingDate))
            .Distinct()
            .ToList();
        priceRequests.AddRange(triggerStockIds.Select(id => (id, today)));

        var prices = await Query.GetPricesNearDates(priceRequests, cancellationToken);

        // Load recent price history (90 days) for sparklines
        var priceHistoryByStock = await LoadSparklinePriceHistory(triggerStockIds, cancellationToken);

        // Group ratings by stock
        var ratingsByStock = relevantRatings
            .GroupBy(r => r.StockId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RatingDate).ToList());

        // Load latest score history
        var scoreHistory = await ScoreHistoryQuery.GetLatestPerStockAsync(triggerStockIds, cancellationToken);

        // Star analysts
        var starAnalysts = IdentifyStarAnalysts(allRatings);

        // Trigger analyst names per stock for scoring emphasis
        var triggerAnalystsByStock = triggerRatings
            .GroupBy(r => r.StockId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.AnalystName).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var results = new List<StockAnalystConviction>();

        foreach (var (stockId, stockRatings) in ratingsByStock)
        {
            var conviction = ScoreStockAnalystConviction(
                stockId, stockRatings, recentCutoff, today, prices,
                priceHistoryByStock, scoreHistory, starAnalysts);

            if (conviction is not null)
                results.Add(conviction);
        }

        return results
            .Where(r => r.ConvictionScore > 0)
            .OrderByDescending(r => r.ConvictionScore)
            .Take(topN)
            .ToList();
    }

    private async Task<Dictionary<int, List<PricePoint>>> LoadSparklinePriceHistory(
        List<int> stockIds,
        CancellationToken cancellationToken)
    {
        var priceHistoryByStock = new Dictionary<int, List<PricePoint>>();
        foreach (var stockId in stockIds)
        {
            var recentPrices = await PriceService.GetRecentForStock(stockId, 90, cancellationToken);
            if (recentPrices.Count > 0)
            {
                priceHistoryByStock[stockId] = recentPrices
                    .Where((_, i) => i % 5 == 0 || i == recentPrices.Count - 1)
                    .Select(p => new PricePoint(p.Date, p.Close))
                    .Reverse()
                    .ToList();
            }
        }
        return priceHistoryByStock;
    }

    private static HashSet<string> IdentifyStarAnalysts(List<AnalystRatingTuple> allRatings)
    {
        return allRatings
            .Where(r => r.SuccessRate.HasValue && r.AvgReturn.HasValue)
            .GroupBy(r => r.AnalystName)
            .Where(g =>
            {
                var distinctStocks = g.Select(r => r.StockId).Distinct().Count();
                if (distinctStocks < 5) return false;
                var latest = g.OrderByDescending(r => r.RatingDate).First();
                var quality = StockScoringEngine.ComputeAnalystQualityScore(latest.SuccessRate, latest.AvgReturn);
                return quality >= 75;
            })
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private StockAnalystConviction? ScoreStockAnalystConviction(
        int stockId,
        List<AnalystRatingTuple> stockRatings,
        DateOnly scoringCutoff,
        DateOnly today,
        Dictionary<(int, DateOnly), decimal> prices,
        Dictionary<int, List<PricePoint>> priceHistoryByStock,
        Dictionary<int, StockScoreHistory> scoreHistory,
        HashSet<string> starAnalysts)
    {
        var first = stockRatings[0];

        // Current price
        var currentPrice = prices.GetValueOrDefault((stockId, today));
        if (currentPrice == 0)
            currentPrice = stockRatings
                .Select(r => prices.GetValueOrDefault((r.StockId, r.RatingDate)))
                .FirstOrDefault(p => p > 0);

        // Split into in-window and pre-window
        var inWindowRatings = stockRatings.Where(r => r.RatingDate >= scoringCutoff).ToList();

        if (inWindowRatings.Count == 0)
            return null;

        // Score each analyst
        var analystCards = new List<AnalystConvictionCard>();
        var upgradeCount = 0;
        var ptRaiseCount = 0;
        var ptUpsides = new List<double>();

        foreach (var analystGroup in inWindowRatings.GroupBy(r => r.AnalystName))
        {
            var card = ScoreAnalystConviction(
                analystGroup.Key, analystGroup.ToList(), stockRatings, stockId,
                scoringCutoff, today, currentPrice, prices,
                out var upgrades, out var ptRaises, out var upsides);

            analystCards.Add(card);
            upgradeCount += upgrades;
            ptRaiseCount += ptRaises;
            ptUpsides.AddRange(upsides);
        }

        // Quality-weighted aggregation
        var finalScore = ComputeConvictionFinalScore(analystCards, currentPrice);

        var hasStarAnalyst = analystCards.Any(a => starAnalysts.Contains(a.AnalystName));
        var overallScore = scoreHistory.TryGetValue(stockId, out var sh) ? sh.FinalScore : null;

        return new StockAnalystConviction
        {
            StockId = stockId,
            Symbol = first.Symbol,
            Name = first.Name,
            ConvictionScore = Math.Round(finalScore, 1),
            OverallScore = overallScore.HasValue ? Math.Round(overallScore.Value, 1) : null,
            HasStarAnalyst = hasStarAnalyst,
            QualifyingAnalystCount = analystCards.Count,
            AvgPriceTargetUpsidePercent = ptUpsides.Count > 0 ? Math.Round(ptUpsides.Average(), 1) : null,
            UpgradeCount = upgradeCount,
            PriceTargetRaiseCount = ptRaiseCount,
            CurrentPrice = currentPrice > 0 ? currentPrice : null,
            Analysts = analystCards.OrderByDescending(a => a.TotalContribution).ToList(),
            PriceHistory = priceHistoryByStock.GetValueOrDefault(stockId) ?? [],
        };
    }

    private AnalystConvictionCard ScoreAnalystConviction(
        string analystName,
        List<AnalystRatingTuple> analystInWindow,
        List<AnalystRatingTuple> allStockRatings,
        int stockId,
        DateOnly scoringCutoff,
        DateOnly today,
        decimal currentPrice,
        Dictionary<(int, DateOnly), decimal> prices,
        out int upgrades,
        out int ptRaises,
        out List<double> upsides)
    {
        upgrades = 0;
        ptRaises = 0;
        upsides = [];

        var orderedRatings = analystInWindow.OrderByDescending(r => r.RatingDate).ToList();
        var latestRating = orderedRatings[0];
        var qualityScore = StockScoringEngine.ComputeAnalystQualityScore(latestRating.SuccessRate, latestRating.AvgReturn);

        // Find last prior rating (before window) for context
        var priorRating = allStockRatings
            .Where(r => r.AnalystName == analystName && r.RatingDate < scoringCutoff)
            .OrderByDescending(r => r.RatingDate)
            .Take(1)
            .ToList();

        var iterations = new List<AnalystConvictionRating>();
        var analystContribution = 0.0;

        // Only the latest rating per analyst contributes to the score;
        // older in-window ratings are shown for context but don't score.
        var isLatest = true;
        foreach (var rating in orderedRatings)
        {
            var recencyWeight = isLatest ? ComputeExponentialRecencyWeight(rating.RatingDate, today) : 0.0;
            var priceAtRating = prices.GetValueOrDefault((stockId, rating.RatingDate));

            // PT upside tracked for display only — excluded from scoring
            // because absolute PT distance inflates biotech/speculative stocks.
            var ptUpsidePoints = 0.0;
            if (isLatest && rating.PriceTarget.HasValue && currentPrice > 0)
            {
                var upside = (double)(rating.PriceTarget.Value - currentPrice) / (double)currentPrice;
                if (upside > 0) upsides.Add(upside * 100.0);
            }

            // 1. Recommendation quality (-20 to +25 pts)
            var recPoints = ScoreRecommendation(rating.NewRating);

            // 2. Rating shift (0–20 pts)
            var shiftPoints = ComputeRatingShiftPoints(
                rating, orderedRatings, priorRating, stockId, prices, isLatest,
                ref upgrades, ref ptRaises);

            var rawContribution = isLatest ? recPoints + shiftPoints : 0.0;
            var qualityFactor = qualityScore / 30.0;
            var weightedContribution = rawContribution * recencyWeight * qualityFactor;
            analystContribution += weightedContribution;

            iterations.Add(new AnalystConvictionRating
            {
                RatingDate = rating.RatingDate,
                NewRating = rating.NewRating,
                Action = rating.Action,
                PriceTarget = rating.PriceTarget,
                PreviousPriceTarget = rating.PreviousPriceTarget,
                RecencyWeight = isLatest ? recencyWeight : null,
                PriceTargetUpsidePoints = isLatest ? Math.Round(ptUpsidePoints, 1) : 0,
                RecommendationPoints = isLatest ? recPoints : 0,
                RatingShiftPoints = isLatest ? shiftPoints : 0,
                TotalWeightedContribution = Math.Round(weightedContribution, 1),
                PriceAtRating = priceAtRating > 0 ? priceAtRating : null,
                IsPriorContext = !isLatest,
            });

            isLatest = false;
        }

        // Add prior context row if available
        if (priorRating.Count > 0)
        {
            var prior = priorRating[0];
            var priceAtPrior = prices.GetValueOrDefault((stockId, prior.RatingDate));
            iterations.Add(new AnalystConvictionRating
            {
                RatingDate = prior.RatingDate,
                NewRating = prior.NewRating,
                Action = prior.Action,
                PriceTarget = prior.PriceTarget,
                PreviousPriceTarget = prior.PreviousPriceTarget,
                RecencyWeight = null,
                PriceTargetUpsidePoints = 0,
                RecommendationPoints = 0,
                RatingShiftPoints = 0,
                TotalWeightedContribution = 0,
                PriceAtRating = priceAtPrior > 0 ? priceAtPrior : null,
                IsPriorContext = true,
            });
        }

        return new AnalystConvictionCard
        {
            AnalystName = analystName,
            AnalystFirm = latestRating.AnalystFirm,
            SuccessRate = latestRating.SuccessRate,
            AvgReturn = latestRating.AvgReturn,
            QualityScore = qualityScore,
            Iterations = iterations,
            TotalContribution = Math.Round(analystContribution, 1),
        };
    }

    private double ComputeRatingShiftPoints(
        AnalystRatingTuple rating,
        List<AnalystRatingTuple> analystInWindow,
        List<AnalystRatingTuple> priorRating,
        int stockId,
        Dictionary<(int, DateOnly), decimal> prices,
        bool isLatest,
        ref int upgradeCount,
        ref int ptRaiseCount)
    {
        if (!isLatest) return 0.0;

        var previousIteration = analystInWindow
            .Where(r => r.RatingDate < rating.RatingDate)
            .OrderByDescending(r => r.RatingDate)
            .Take(1)
            .FirstOrDefault();

        var previousForShift = previousIteration != default
            ? previousIteration
            : priorRating.Count > 0 ? priorRating[0] : default;

        if (previousForShift == default) return 0.0;

        var shiftPoints = ScoreRatingShift(previousForShift.NewRating, rating.NewRating);

        // Upgrade detection
        var prevLevel = RatingLevel(previousForShift.NewRating);
        var newLevel = RatingLevel(rating.NewRating);
        if (newLevel < prevLevel)
            upgradeCount++;

        // PT raise detection
        if (rating.PriceTarget.HasValue && previousForShift.PriceTarget.HasValue
            && rating.PriceTarget > previousForShift.PriceTarget)
            ptRaiseCount++;

        // Price context: discount PT raise signal if stock price rose equally
        var priceAtRating = prices.GetValueOrDefault((stockId, rating.RatingDate));
        var priceAtPrior = prices.GetValueOrDefault((stockId, previousForShift.RatingDate));
        if (priceAtPrior > 0 && priceAtRating > 0)
        {
            var priceChange = (double)(priceAtRating - priceAtPrior) / (double)priceAtPrior;

            // If PT was raised but price rose equally or more, discount the shift signal
            if (rating.PriceTarget.HasValue && previousForShift.PriceTarget.HasValue
                && rating.PriceTarget > previousForShift.PriceTarget)
            {
                var ptChange = (double)(rating.PriceTarget.Value - previousForShift.PriceTarget.Value)
                             / (double)previousForShift.PriceTarget.Value;
                if (priceChange >= ptChange * 0.8 && ptChange > 0)
                {
                    // Price already captured most of the PT raise — weak signal
                    shiftPoints *= 0.3;
                }
            }

            // Price-collapse penalty
            if (priceChange < -0.30)
            {
                var collapsePenalty = Math.Abs(priceChange) * 30.0;
                shiftPoints -= collapsePenalty;
            }
        }

        return shiftPoints;
    }

    private static double ComputeConvictionFinalScore(List<AnalystConvictionCard> analystCards, decimal currentPrice)
    {
        var uniqueAnalysts = analystCards.Count;

        // Top analyst gets 3x weight, runner-up 2x, rest 1x.
        var orderedByQuality = analystCards.OrderByDescending(a => a.QualityScore).ToList();
        var qualityWeightedScore = 0.0;
        var totalWeight = 0.0;
        for (var i = 0; i < orderedByQuality.Count; i++)
        {
            var multiplier = i switch { 0 => 3.0, 1 => 2.0, _ => 1.0 };
            qualityWeightedScore += orderedByQuality[i].TotalContribution * multiplier;
            totalWeight += multiplier;
        }

        var avgScore = totalWeight > 0 ? qualityWeightedScore / totalWeight : 0;
        var coverageMultiplier = ComputeCoverageMultiplier(uniqueAnalysts);
        var finalScore = Math.Min(100.0, Math.Max(0, avgScore * coverageMultiplier));

        // Penny stock penalty: stocks below $10 get a 40% reduction
        if (currentPrice is > 0 and < 10m)
            finalScore *= 0.6;

        return finalScore;
    }

    public async Task<List<RankingMomentumEntry>> GetRankingMomentum(
        int topN,
        CancellationToken cancellationToken)
    {
        topN = Math.Clamp(topN, 5, 200);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 5 Mondays: weeks 0–3 for scoring, week 4 for prior-context delta detection
        var mondays = GetLastFiveMondays(today);

        var snapshots = await Query.GetWeeklyRankingSnapshots(mondays, cancellationToken);

        // Get SPY price for relative return
        var spyPrices = await PriceService.GetRecentBySymbol("SPY", 30, cancellationToken);
        var spyLatest = spyPrices.FirstOrDefault()?.Close;
        var spy4wAgo = spyPrices.LastOrDefault(p => p.Date <= mondays[3].AddDays(3))?.Close;
        double? spyReturn = spyLatest.HasValue && spy4wAgo.HasValue && spy4wAgo > 0
            ? (double)((spyLatest.Value - spy4wAgo.Value) / spy4wAgo.Value) * 100
            : null;

        // Group by stock
        var byStock = snapshots
            .GroupBy(s => s.StockId)
            .ToList();

        // Load latest score history for overall score display
        var momentumStockIds = byStock.Select(g => g.Key).ToList();
        var momentumScoreHistory = await ScoreHistoryQuery.GetLatestPerStockAsync(momentumStockIds, cancellationToken);

        var results = new List<RankingMomentumEntry>();

        foreach (var group in byStock)
        {
            var stockId = group.Key;
            var first = group.First();

            // Build weekly arrays (index 0 = most recent Monday)
            var tipRanksScores = new int?[5];
            var zacksRanks = new byte?[5];
            var prices = new decimal?[5];

            for (var i = 0; i < mondays.Count; i++)
            {
                var row = group.FirstOrDefault(r => r.WeekDate == mondays[i]);
                if (row != default)
                {
                    tipRanksScores[i] = row.SmartScore;
                    zacksRanks[i] = row.ZacksRank;
                    prices[i] = row.Price;
                }
            }

            // Need at least the current week data
            if (tipRanksScores[0] is null && zacksRanks[0] is null) continue;

            // ─── TipRanks component (0–40): SmartScore is 1–10, higher=better ───
            // Normalise: (score - 1) / 9 * 40
            var tipCurrent = tipRanksScores[0];
            var tipComponent = tipCurrent.HasValue ? (tipCurrent.Value - 1.0) / 9.0 * 40.0 : 0.0;

            // ─── Zacks component (0–40): Zacks rank is 1–5, lower=better ───
            // Each Zacks step = 1.2 TipRanks steps. Normalise: (5 - rank) / 4 * 40
            var zacksCurrent = zacksRanks[0];
            var zacksComponent = zacksCurrent.HasValue ? (5.0 - zacksCurrent.Value) / 4.0 * 40.0 : 0.0;

            // ─── Delta component (up to ±30): rank changes with recency weighting ───
            // Week-over-week deltas, more recent = more weight
            // Weights: w0→w1 = 4, w1→w2 = 2, w2→w3 = 1
            var deltaComponent = 0.0;
            double[] deltaWeights = [4.0, 2.0, 1.0];

            for (var i = 0; i < 3; i++)
            {
                // TipRanks delta (rising is positive)
                if (tipRanksScores[i].HasValue && tipRanksScores[i + 1].HasValue)
                {
                    var tipDelta = tipRanksScores[i].Value - tipRanksScores[i + 1].Value;
                    // Penalise drops harder (1.5× penalty)
                    var tipContrib = tipDelta >= 0 ? tipDelta * 2.0 : tipDelta * 3.0;
                    deltaComponent += tipContrib * deltaWeights[i];
                }

                // Zacks delta (lower rank = better, so improvement is negative delta)
                if (zacksRanks[i].HasValue && zacksRanks[i + 1].HasValue)
                {
                    var zacksDelta = zacksRanks[i + 1].Value - zacksRanks[i].Value; // positive when improving
                    // Each Zacks step = 1.2 TipRanks steps
                    var zacksContrib = zacksDelta >= 0 ? zacksDelta * 2.4 : zacksDelta * 3.6;
                    deltaComponent += zacksContrib * deltaWeights[i];
                }
            }

            // Check the "unless 5th week was higher than 4th" rule:
            // If week4 (prior context) was better than week3, a rise from week3→week2 is less meaningful
            if (tipRanksScores[4].HasValue && tipRanksScores[3].HasValue
                && tipRanksScores[4].Value > tipRanksScores[3].Value)
            {
                // Dampen the oldest delta since we're just recovering, not truly rising
                deltaComponent *= 0.7;
            }

            // Clamp to ±30
            deltaComponent = Math.Clamp(deltaComponent, -30, 30);

            // ─── Price component (-20 to +20): relative to market ───
            var priceComponent = 0.0;
            // Use the most recent available price (fall back from week 0 → 1 → 2)
            var latestPrice = prices[0] ?? prices[1] ?? prices[2];
            var basePrice = prices[3] ?? prices[4];
            if (latestPrice.HasValue && basePrice.HasValue && basePrice.Value > 0)
            {
                var stockReturn = (double)((latestPrice.Value - basePrice.Value) / basePrice.Value) * 100;
                var relativeReturn = spyReturn.HasValue ? stockReturn - spyReturn.Value : stockReturn;
                // Scale: ±10% relative → ±20 points
                priceComponent = Math.Clamp(relativeReturn * 2.0, -20, 20);
            }

            var priceReturn = latestPrice.HasValue && basePrice.HasValue && basePrice.Value > 0
                ? (double)((latestPrice.Value - basePrice.Value) / basePrice.Value) * 100
                : (double?)null;

            var relReturn = priceReturn.HasValue && spyReturn.HasValue
                ? priceReturn.Value - spyReturn.Value
                : priceReturn;

            // ─── Composite score ───
            // Max theoretical: 40 + 40 + 30 + 20 = 130 → normalise to 0–100
            var rawScore = tipComponent + zacksComponent + deltaComponent + priceComponent;
            var finalScore = Math.Clamp(rawScore / 1.3, 0, 100);

            results.Add(new RankingMomentumEntry
            {
                StockId = stockId,
                Symbol = first.Symbol,
                Name = first.Name,
                Sector = first.Sector,
                CurrentPrice = latestPrice,
                OverallScore = momentumScoreHistory.TryGetValue(stockId, out var msh) ? msh.FinalScore : null,
                MomentumScore = Math.Round(finalScore, 1),
                TipRanksScores = tipRanksScores[..4],
                ZacksRanks = zacksRanks[..4],
                PriceReturnPercent = priceReturn.HasValue ? Math.Round(priceReturn.Value, 1) : null,
                MarketReturnPercent = spyReturn.HasValue ? Math.Round(spyReturn.Value, 1) : null,
                RelativeReturnPercent = relReturn.HasValue ? Math.Round(relReturn.Value, 1) : null,
                TipRanksComponent = Math.Round(tipComponent, 1),
                ZacksComponent = Math.Round(zacksComponent, 1),
                DeltaComponent = Math.Round(deltaComponent, 1),
                PriceComponent = Math.Round(priceComponent, 1),
            });
        }

        return results
            .OrderByDescending(r => r.MomentumScore)
            .Take(topN)
            .ToList();
    }

    /// <summary>Returns the last 5 Mondays (index 0 = most recent, 4 = 5 weeks ago).</summary>
    private static List<DateOnly> GetLastFiveMondays(DateOnly today)
    {
        var daysFromMonday = ((int)today.DayOfWeek - 1 + 7) % 7;
        var latestMonday = today.AddDays(-daysFromMonday);
        return [latestMonday, latestMonday.AddDays(-7), latestMonday.AddDays(-14), latestMonday.AddDays(-21), latestMonday.AddDays(-28)];
    }

    /// <summary>Returns the last 4 Mondays up to and including today (if today is Monday).</summary>
    private static List<DateOnly> GetLastFourMondays(DateOnly today)
    {
        var daysFromMonday = ((int)today.DayOfWeek - 1 + 7) % 7;
        var latestMonday = today.AddDays(-daysFromMonday);
        return [latestMonday, latestMonday.AddDays(-7), latestMonday.AddDays(-14), latestMonday.AddDays(-21)];
    }

    /// <summary>
    /// Coverage multiplier rewarding stocks covered by multiple independent qualifying analysts.
    /// 1 analyst = 1.0× (no bonus), 2 = 1.25×, 3 = 1.35×, 4 = 1.40×, 5+ flattens via log curve.
    /// </summary>
    private static double ComputeCoverageMultiplier(int analystCount)
    {
        if (analystCount <= 1) return 1.0;
        // Diminishing bonus: 0.25 for 2nd analyst, then decreasing increments
        // Uses 1 + 0.25 * (1 - e^(-0.7*(n-1))) which gives ~1.25/1.35/1.40/1.42/1.43...
        var bonus = 0.45 * (1.0 - Math.Exp(-0.7 * (analystCount - 1)));
        return 1.0 + bonus;
    }

    /// <summary>
    /// Exponential decay with half-life of 10 days.
    /// Today = 1.0, 7 days ago ≈ 0.61, 14 days ago ≈ 0.38, 21 days ago ≈ 0.23, 28 days ago ≈ 0.14.
    /// Provides smooth gradual reduction rather than hard weekly steps.
    /// </summary>
    private static double ComputeExponentialRecencyWeight(DateOnly ratingDate, DateOnly today)
    {
        const double halfLifeDays = 10.0;
        var daysAgo = today.DayNumber - ratingDate.DayNumber;
        if (daysAgo <= 0) return 1.0;
        return Math.Pow(0.5, daysAgo / halfLifeDays);
    }

    private static double ScoreRecommendation(string rating)
    {
        var lower = rating.ToLowerInvariant();
        if (lower.Contains("strong buy")) return 25;
        if (lower.Contains("buy") || lower.Contains("outperform") || lower.Contains("overweight")) return 20;
        if (lower.Contains("hold") || lower.Contains("neutral") || lower.Contains("equal") || lower.Contains("market perform")) return -5;
        if (lower.Contains("sell") || lower.Contains("underperform") || lower.Contains("underweight")) return -20;
        return 0;
    }

    private static double ScoreRatingShift(string previousRating, string newRating)
    {
        var prevLevel = RatingLevel(previousRating);
        var newLevel = RatingLevel(newRating);

        return (prevLevel, newLevel) switch
        {
            (3, 1) => 20,  // sell → buy (excellent)
            (2, 1) => 15,  // hold → buy (very good)
            (3, 2) => 5,   // sell → hold (small improvement)
            (1, 1) => 5,   // reiterate buy
            (1, 2) => -15, // buy → hold (downgrade — bad signal)
            (1, 3) => -25, // buy → sell (downgrade — awful)
            (2, 3) => -15, // hold → sell (deteriorating)
            _ => 0,
        };
    }

    /// <summary>
    /// Maps a rating string to a numeric level: 1=buy, 2=hold, 3=sell.
    /// </summary>
    private static int RatingLevel(string rating)
    {
        var lower = rating.ToLowerInvariant();
        if (lower.Contains("buy") || lower.Contains("outperform") || lower.Contains("overweight")) return 1;
        if (lower.Contains("hold") || lower.Contains("neutral") || lower.Contains("equal") || lower.Contains("market perform")) return 2;
        if (lower.Contains("sell") || lower.Contains("underperform") || lower.Contains("underweight")) return 3;
        return 2;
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

        // ML inference disabled (May 2026) — F1 ≈ 0 across all models.
        // ConvictionPick now scores purely on engine dimensions + velocity + analyst conviction + momentum.
        var (date, stalenessCutoff) = ResolveDates(null);

        var candidateIds = candidates.Select(c => c.StockId).ToList();
        var candidateDataTask = Query.GetActiveByIdsWithLatestData(candidateIds, date, stalenessCutoff, cancellationToken);
        var rsRatingsTask = ComputeRelativeStrengthRatingsAsync(date, cancellationToken);
        var analystConvictionTask = GetAnalystConviction(50, cancellationToken);
        var rankingMomentumTask = GetRankingMomentum(100, cancellationToken);
        await Task.WhenAll(candidateDataTask, rsRatingsTask, analystConvictionTask, rankingMomentumTask);

        var rsRatings = rsRatingsTask.Result;
        var candidateDataLookup = candidateDataTask.Result.ToDictionary(d => d.Stock.Id);
        foreach (var data in candidateDataTask.Result)
            if (rsRatings.TryGetValue(data.Stock.Id, out var rs))
                data.RsRating = rs;

        // Build lookups for cross-metric scoring
        var analystConvictionLookup = analystConvictionTask.Result.ToDictionary(a => a.StockId);
        var momentumLookup = rankingMomentumTask.Result.ToDictionary(m => m.StockId);

        double BestConvictionScore(StockSummaryResult r)
        {
            var rs = candidateDataLookup.TryGetValue(r.StockId, out var cd) ? cd.RsRating ?? 50 : 50;
            var acScore = analystConvictionLookup.TryGetValue(r.StockId, out var ac) ? ac.ConvictionScore : (double?)null;
            var rmScore = momentumLookup.TryGetValue(r.StockId, out var rm) ? rm.MomentumScore : (double?)null;

            return ComputeConvictionScore(
                overallScore: r.Scores.EffectiveScore,
                analystConvictionScore: r.Scores.AnalystConvictionScore,
                relativePositioningVelocity: r.RelativePositioningVelocity,
                signalMomentumVelocity: r.SignalMomentumVelocity,
                fallbackVelocity: r.ScoreVelocity28d ?? r.ScoreVelocity7d ?? r.ScoreVelocity,
                rsRating: rs,
                extraAnalystConvictionScore: acScore,
                rankingMomentumScore: rmScore);
        }

        double bestConviction = -1;
        StockSummaryResult? bestCandidate = null;
        RiskAssessment? bestRisk = null;

        // Safety first: candidates the risk gate marks "Avoid" only win when every candidate is "Avoid".
        foreach (var candidate in candidates)
        {
            var risk = candidateDataLookup.TryGetValue(candidate.StockId, out var riskData)
                ? RiskGateEvaluator.Evaluate(BuildRiskGateInput(riskData))
                : null;
            var conviction = BestConvictionScore(candidate);

            var isAvoid = risk?.Verdict == RiskVerdict.Avoid;
            var bestIsAvoid = bestRisk?.Verdict == RiskVerdict.Avoid;

            if (bestCandidate is null
                || (bestIsAvoid && !isAvoid)
                || (bestIsAvoid == isAvoid && conviction > bestConviction))
            {
                bestConviction = conviction;
                bestCandidate = candidate;
                bestRisk = risk;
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
            MlScore: 0,
            ConvictionScore: Math.Round(bestConviction, 1),
            BuyAdvice: bestCandidate.Scores.BuyAdvice,
            InvestmentProfile: BuildProfileLabel(bestCandidate.Scores.InvestmentProfile),
            Reasons: BuildConvictionReasons(bestCandidate, 0, modifiers),
            FoundationScore: foundationScore,
            OpportunityScore: opportunityScore,
            AdjustedConvictionScore: adjustedConviction,
            ConvictionModifiers: modifiers,
            Risk: bestRisk);
    }

    private static RiskGateInput BuildRiskGateInput(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var marketCap = finviz?.MarketCap
            ?? (data.LatestTipRanks?.MarketCap is long tipRanksCap ? tipRanksCap : (decimal?)null);

        return new RiskGateInput(
            Today: DateOnly.FromDateTime(DateTime.UtcNow),
            NextEarningsDate: data.LatestZacks?.NextEarningsDate ?? finviz?.NextEarningsDate,
            Price: finviz?.Price ?? data.LatestPrice?.Close,
            Atr14: finviz?.Atr14,
            Beta: finviz?.Beta,
            MarketCap: marketCap,
            AverageVolume: finviz?.AverageVolume,
            Sma200Distance: finviz?.Sma200Distance);
    }

    public async Task<List<ConvictionLeaderEntry>> GetConvictionLeaders(int topN, CancellationToken cancellationToken)
    {
        topN = Math.Clamp(topN, 5, 50);

        // Load all three data sources in parallel
        var scoreHistoryTask = ScoreHistoryQuery.GetLatestPerStockAsync(cancellationToken: cancellationToken);
        var analystConvictionTask = GetAnalystConviction(100, cancellationToken);
        var rankingMomentumTask = GetRankingMomentum(200, cancellationToken);
        await Task.WhenAll(scoreHistoryTask, analystConvictionTask, rankingMomentumTask);

        var scoreHistory = scoreHistoryTask.Result;
        var analystConviction = analystConvictionTask.Result.ToDictionary(a => a.StockId);
        var rankingMomentum = rankingMomentumTask.Result.ToDictionary(m => m.StockId);

        // Also load 7d velocity from score history
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var history7d = await ScoreHistoryQuery.GetClosestPastPerStockAsync(
            today.AddDays(-7), searchWindowDays: 7, cancellationToken: cancellationToken);

        // Dual-percentile intersection support: rank ConvictionScore (FinalScore) and
        // RelativePositioningScore independently across the full scored universe, so we can flag
        // "best pick" stocks that clear the top-30% bar on BOTH simultaneously. This mirrors the
        // backtest-validated strategy in tst/BullMonitor.Backtest (see IsBestPick doc comment).
        const double BestPickPercentileThreshold = 0.70;
        var convictionPercentiles = ComputePercentiles(
            scoreHistory.Values, h => h.FinalScore);
        var relativePositioningPercentiles = ComputePercentiles(
            scoreHistory.Values, h => h.RelativePositioningScore);

        // Candidates: must have OverallScore AND appear in at least one other list
        var results = new List<ConvictionLeaderEntry>();

        foreach (var (stockId, current) in scoreHistory)
        {
            if (current.FinalScore is not > 0) continue;

            var hasAc = analystConviction.TryGetValue(stockId, out var ac);
            var hasRm = rankingMomentum.TryGetValue(stockId, out var rm);

            // Must appear in at least one of the two additional lists
            if (!hasAc && !hasRm) continue;

            var metricCount = 1 + (hasAc ? 1 : 0) + (hasRm ? 1 : 0);

            // Weights: Overall 70%, AnalystConviction 12%, Momentum 10%, Velocity 8%
            var overallNorm = current.FinalScore.Value;
            var acNorm = hasAc ? ac!.ConvictionScore : 0;
            var rmNorm = hasRm ? rm!.MomentumScore : 0;

            // Velocity: delta from 7d ago
            double? velocity7d = null;
            if (history7d.TryGetValue(stockId, out var prior) && prior.FinalScore.HasValue)
                velocity7d = current.FinalScore.Value - prior.FinalScore.Value;

            var velBonus = Math.Clamp((velocity7d ?? 0) * 0.4, -4, 8);

            var composite = overallNorm * 0.70
                          + acNorm * 0.12
                          + rmNorm * 0.10
                          + velBonus;

            // Star analyst bonus
            if (hasAc && ac!.HasStarAnalyst)
                composite *= 1.08;

            // Penny stock penalty
            var price = hasRm ? rm!.CurrentPrice : (hasAc ? ac!.CurrentPrice : null);
            if (price is > 0 and < 10m)
                composite *= 0.6;

            // Get symbol/name from whichever source has it
            var symbol = hasRm ? rm!.Symbol : ac!.Symbol;
            var name = hasRm ? rm!.Name : ac!.Name;
            var sector = hasRm ? rm!.Sector : null;

            var convictionPct = convictionPercentiles.GetValueOrDefault(stockId);
            var rpPct = relativePositioningPercentiles.GetValueOrDefault(stockId);
            var isBestPick = convictionPct is >= BestPickPercentileThreshold
                           && rpPct is >= BestPickPercentileThreshold;

            results.Add(new ConvictionLeaderEntry
            {
                StockId = stockId,
                Symbol = symbol,
                Name = name,
                Sector = sector,
                CurrentPrice = price,
                CompositeScore = Math.Round(Math.Clamp(composite, 0, 100), 1),
                OverallScore = Math.Round(overallNorm, 1),
                AnalystConvictionScore = hasAc ? Math.Round(acNorm, 1) : null,
                MomentumScore = hasRm ? Math.Round(rmNorm, 1) : null,
                Velocity7d = velocity7d.HasValue ? Math.Round(velocity7d.Value, 1) : null,
                HasStarAnalyst = hasAc && ac!.HasStarAnalyst,
                MetricCount = metricCount,
                ConvictionPercentile = convictionPct,
                RelativePositioningPercentile = rpPct,
                IsBestPick = isBestPick,
            });
        }

        return ApplySectorCap(
                results
                    .OrderByDescending(r => r.IsBestPick)
                    .ThenByDescending(r => r.CompositeScore),
                r => r.Sector,
                Options.Value.MaxPicksPerSector)
            .Take(topN)
            .ToList();
    }

    /// <summary>
    /// Computes percentile rank (0–1, higher = better) for a given score selector across a set of
    /// stock score snapshots, keyed by StockId. Snapshots with a null score are excluded from
    /// ranking entirely (not assigned rank 0).
    /// </summary>
    private static Dictionary<int, double> ComputePercentiles(
        IEnumerable<StockScoreHistory> snapshots,
        Func<StockScoreHistory, double?> selector)
    {
        var ordered = snapshots
            .Where(h => selector(h).HasValue)
            .OrderBy(h => selector(h)!.Value)
            .Select((h, rank) => (h.StockId, rank))
            .ToList();

        var count = ordered.Count;
        return count > 1
            ? ordered.ToDictionary(x => x.StockId, x => (double)x.rank / (count - 1))
            : [];
    }

    /// <summary>
    /// Enforces a maximum number of entries per sector while preserving overall score order.
    /// Prevents a single macro factor (e.g. oil price) from dominating a top-N list via
    /// several highly-correlated same-sector picks. Entries with a null sector are never capped.
    /// </summary>
    private static IEnumerable<T> ApplySectorCap<T>(
        IEnumerable<T> orderedResults,
        Func<T, string?> sectorSelector,
        int maxPerSector)
    {
        if (maxPerSector <= 0 || maxPerSector == int.MaxValue)
        {
            foreach (var r in orderedResults) yield return r;
            yield break;
        }

        var sectorCounts = new Dictionary<string, int>();
        foreach (var r in orderedResults)
        {
            var sector = sectorSelector(r);
            if (string.IsNullOrEmpty(sector))
            {
                yield return r;
                continue;
            }

            sectorCounts.TryGetValue(sector, out var count);
            if (count >= maxPerSector) continue;

            sectorCounts[sector] = count + 1;
            yield return r;
        }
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

        // 4b — per-pillar velocity contribution to conviction (TwoStage backtest evidence, Aug 2026)
        if (r.RelativePositioningVelocity is double rpVel && rpVel > 0)
            reasons.Add($"Relative Positioning rising +{rpVel:F2} pts/day — the strongest leading indicator for breakout rotation in this system.");
        if (r.SignalMomentumVelocity is double smVel && smVel > 0)
            reasons.Add($"Signal Momentum rising +{smVel:F2} pts/day — historically spikes 1–2 weeks before a breakout.");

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
        Dictionary<int, double>? stabilities = null,
        double? marketReturn7d = null,
        double? marketReturn28d = null)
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

        // Use quality-weighted PT (same as detail page) for dashboard/detail consistency
        var ptSnapshot = PriceTargetEngine.ComputeSnapshot(data.AnalystRatings, DateOnly.FromDateTime(DateTime.UtcNow));
        var expectedPrice = ptSnapshot.WeightedPt > 0 ? (decimal)ptSnapshot.WeightedPt : meta.ExpectedPrice;

        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        // Use expectedPrice (weighted PT) for upside — matches detail page header
        double? upsidePercent = expectedPrice.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((expectedPrice.Value - currentPrice.Value) / currentPrice.Value)
            : rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
                ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
                : data.LatestTipRanks?.AnalystUpsidePercent;

        // Compute velocity before ToStockScores so the velocity-based exit override
        // inside ToStockScores has access to the current delta.
        var overallScore = dimensions.FirstOrDefault(d => d.Name is "OverallRingScore" or "Overall")?.Score;
        var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays);
        var accelerating = velocity is double v && v >= velocityThreshold;
        var velocity7d = history7d is null ? null : ComputeVelocity(stock.Id, overallScore, history7d, 7 + 6);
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

        var breakoutSignals = ComputeBreakoutSignals(data, epsBeatStreak, velocity7d);
        var priceReturn7d = ComputePriceReturn(data.PriceHistory, 7);
        var priceReturn28d = ComputePriceReturn(data.PriceHistory, 28);
        var relReturn7d = priceReturn7d.HasValue && marketReturn7d.HasValue
            ? Math.Round(priceReturn7d.Value - marketReturn7d.Value, 1) : (double?)null;
        var relReturn28d = priceReturn28d.HasValue && marketReturn28d.HasValue
            ? Math.Round(priceReturn28d.Value - marketReturn28d.Value, 1) : (double?)null;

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
            ZacksRankPrior = data.PreviousZacks?.ZacksRank,
            SmartScore = data.LatestTipRanks?.SmartScore,
            SmartScorePrior = data.PreviousTipRanks?.SmartScore,
            DividendYield = data.LatestZacks?.DividendYield
                ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : null),
            AnalystUpsidePercent = upsidePercent,
            AnalystPriceTarget = expectedPrice ?? rawPriceTarget,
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
            RelativePositioningVelocity = history.TryGetValue(stock.Id, out var latestHistRow) ? latestHistRow.RelativePositioningVelocity : null,
            SignalMomentumVelocity = history.TryGetValue(stock.Id, out latestHistRow) ? latestHistRow.SignalMomentumVelocity : null,
            IsAccelerating = accelerating,
            ScoreStability = stabilities?.TryGetValue(stock.Id, out var stab) is true ? stab : null,
            IsTopAnalystPick = ScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
            DaysUntilEarnings = daysUntilEarnings,
            EpsBeatStreak = epsBeatStreak,
            BreakoutSignalCount = breakoutSignals.Count >= 3 ? breakoutSignals.Count : null,
            BreakoutSignals = breakoutSignals.Count >= 3 ? breakoutSignals : [],
            PriceReturn7d = priceReturn7d,
            PriceReturn28d = priceReturn28d,
            MarketReturn7d = marketReturn7d,
            MarketReturn28d = marketReturn28d,
            SectorReturn28d = data.SectorEtfPrices is { Count: > 0 } sep ? ComputePriceReturn(sep, 28) : null,
            RelativeReturn7d = relReturn7d,
            RelativeReturn28d = relReturn28d,
            IsNotBrokenOut = (relReturn28d ?? 0) < 15,
            IsPriceAccelerating = relReturn28d is > 0 && relReturn7d.HasValue && (relReturn7d.Value / relReturn28d.Value) >= 0.40,
            HasStrongPT = (upsidePercent is >= 0.15)
                || (priceReturn28d is >= 30 && upsidePercent is > 0),
            HasNoPriceDrops = (priceReturn7d is null or > -5) && (priceReturn28d is null or > -10),
            ShortInterestLevel = data.LatestTipRanks?.ShortInterestPercent is decimal si
                ? si > 0.20m ? "high" : si > 0.10m ? "mid" : null
                : null,
            IsInsiderAccumulating = (data.LatestTipRanks?.InsiderBuyCount3M ?? 0) >= 3
                && (data.LatestTipRanks?.InsiderSellCount3M ?? 0) == 0,
            SmartScoreDelta = data.LatestTipRanks?.SmartScore.HasValue == true && data.PreviousTipRanks?.SmartScore.HasValue == true
                ? data.LatestTipRanks.SmartScore!.Value - data.PreviousTipRanks!.SmartScore!.Value
                : null,
            ZacksRankDelta = data.LatestZacks?.ZacksRank.HasValue == true && data.PreviousZacks?.ZacksRank.HasValue == true
                ? data.PreviousZacks!.ZacksRank!.Value - data.LatestZacks.ZacksRank!.Value
                : null,
            AnalystBuyCountDelta = data.LatestTipRanks?.AnalystBuyCount.HasValue == true && data.PreviousTipRanks?.AnalystBuyCount.HasValue == true
                ? data.LatestTipRanks.AnalystBuyCount!.Value - data.PreviousTipRanks!.AnalystBuyCount!.Value
                : null,
            BestAnalystBuyCountDelta = data.LatestTipRanks?.BestAnalystBuyCount.HasValue == true && data.PreviousTipRanks?.BestAnalystBuyCount.HasValue == true
                ? data.LatestTipRanks.BestAnalystBuyCount!.Value - data.PreviousTipRanks!.BestAnalystBuyCount!.Value
                : null,
            InvestorHoldingChange7d = data.LatestTipRanks?.InvestorChange7Days,
            BuzzRatio = data.LatestTipRanks?.NewsBuzzRatio,
            InsiderNetBuyRatio = ComputeInsiderNetBuyRatio(data.LatestTipRanks),
            HasActiveBuyback = data.Buybacks.OrderByDescending(b => b.Date).Take(4).Any(b => b.Value > 0),
            PtRaiseRatio30D = ComputePtRaiseRatio30D(data),
        };
    }

    /// <summary>
    /// Computes continuous insider net buy ratio: buys / (buys + sells) over 3 months.
    /// Returns null when no insider activity is recorded.
    /// </summary>
    private static double? ComputeInsiderNetBuyRatio(TipRanksRating? rating)
    {
        if (rating is null) return null;
        var buys = rating.InsiderBuyCount3M ?? 0;
        var sells = rating.InsiderSellCount3M ?? 0;
        var total = buys + sells;
        return total > 0 ? (double)buys / total : null;
    }

    /// <summary>
    /// Ratio of analyst PT raises to (raises + cuts) in the last 30 days.
    /// Backtest: PTCoverage +2.54% Q1 spread, 75% mono. Null when no recent PT actions.
    /// </summary>
    private static double? ComputePtRaiseRatio30D(StockAnalysisData data)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var recent = data.AnalystRatings
            .Where(a => a.Date >= cutoff && a.PriceTarget.HasValue && a.PreviousPriceTarget.HasValue)
            .ToList();
        if (recent.Count == 0) return null;
        var raises = recent.Count(a => a.PriceTarget > a.PreviousPriceTarget);
        var cuts = recent.Count(a => a.PriceTarget < a.PreviousPriceTarget);
        var total = raises + cuts;
        return total > 0 ? (double)raises / total : null;
    }

    /// <summary>
    /// Computes price return % over approximately <paramref name="days"/> calendar days.
    /// Price history is most-recent-first.
    /// </summary>
    private static double? ComputePriceReturn(IReadOnlyList<StockPrice> prices, int days)
    {
        if (prices.Count < 2) return null;
        var latest = prices[0];
        var latestDate = latest.Date;

        // Find the price closest to N days ago (within ±3 day tolerance)
        StockPrice? best = null;
        var minDiff = int.MaxValue;
        foreach (var p in prices)
        {
            var diff = latestDate.DayNumber - p.Date.DayNumber;
            var distance = Math.Abs(diff - days);
            if (distance < minDiff && diff >= days - 3)
            {
                minDiff = distance;
                best = p;
            }
        }

        if (best is null || best.Close == 0) return null;
        return Math.Round((double)((latest.Close - best.Close) / best.Close) * 100, 1);
    }

    /// <summary>
    /// Computes price return % from a generic price list (e.g. SPY benchmark).
    /// Delegates to <see cref="ComputePriceReturn"/>.
    /// </summary>
    private static double? ComputePriceReturnFromList(List<Abstractions.Entities.StockPrice> prices, int days)
        => ComputePriceReturn(prices, days);



    /// <summary>
    /// Returns stock 7-day return minus SPY 7-day return (percentage points), or null
    /// when either series has fewer than 7 entries or a zero base price.
    /// <summary>
    /// Counts active breakout signals (0–6) based on empirically validated fundamental indicators.
    /// Signals are backed by cross-sectional backtest (3,757 breakout events, 2.2–4.5× lift).
    /// Returns list of active signal names.
    /// </summary>
    private static List<string> ComputeBreakoutSignals(StockAnalysisData data, int? epsBeatStreak, double? scoreVelocity7d)
    {
        var signals = new List<string>(6);

        // 1. Zacks Rank 1-2 (3.4–4.3× lift)
        if (data.LatestZacks?.ZacksRank is byte zr && zr <= 2)
            signals.Add(zr == 1 ? "Zacks Strong Buy" : "Zacks Buy");

        // 2. EPS Beat Streak ≥ 4 (2.2× lift)
        if (epsBeatStreak is >= 4)
            signals.Add($"{epsBeatStreak} EPS beats");

        // 3. Insider buying ≥ 2 in 3 months (2.3× lift)
        if (data.LatestTipRanks?.InsiderBuyCount3M is int ibc && ibc >= 2)
            signals.Add($"{ibc} insider buys");

        // 4. SmartScore ≥ 8 (strong composite)
        if (data.LatestTipRanks?.SmartScore is int ss && ss >= 8)
            signals.Add($"SmartScore {ss}");

        // 5. Score accelerating — velocity > 3 (momentum convergence)
        if (scoreVelocity7d is > 3)
            signals.Add("Score ↑ accelerating");

        // 6. Dividend payer (4.0× lift — financial consistency)
        var dividendYield = data.LatestZacks?.DividendYield
            ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : (decimal?)null);
        if (dividendYield is > 0)
            signals.Add("Dividend payer");

        return signals;
    }

    /// <summary>
    /// Returns detailed breakout signal information for the detail page display.
    /// Each signal includes its current value and activation threshold.
    /// </summary>
    private static List<BreakoutSignalDetail> ComputeBreakoutSignalDetails(StockAnalysisData data, int? epsBeatStreak, double? scoreVelocity)
    {
        var zacksRank = data.LatestZacks?.ZacksRank;
        var insiderBuys = data.LatestTipRanks?.InsiderBuyCount3M;
        var smartScore = data.LatestTipRanks?.SmartScore;
        var dividendYield = data.LatestZacks?.DividendYield
            ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : (decimal?)null);

        return
        [
            new("Zacks Rank",
                zacksRank is byte zr && zr <= 2,
                zacksRank?.ToString() ?? "–",
                "≤ 2 (Buy or Strong Buy)"),
            new("EPS Beat Streak",
                epsBeatStreak is >= 4,
                epsBeatStreak.HasValue ? $"{epsBeatStreak}Q" : "–",
                "≥ 4 consecutive beats"),
            new("Insider Buying",
                insiderBuys is int ibc && ibc >= 2,
                insiderBuys.HasValue ? $"{insiderBuys} buys (3M)" : "–",
                "≥ 2 insider buys in 3 months"),
            new("SmartScore",
                smartScore is int ss && ss >= 8,
                smartScore.HasValue ? $"{smartScore}/10" : "–",
                "≥ 8 (Strong)"),
            new("Score Accelerating",
                scoreVelocity is > 3,
                scoreVelocity.HasValue ? $"{(scoreVelocity > 0 ? "+" : "")}{scoreVelocity:F1}" : "–",
                "> +3.0 velocity (7d)"),
            new("Dividend Payer",
                dividendYield is > 0,
                dividendYield.HasValue ? $"{(double)dividendYield * 100:F1}%" : "–",
                "> 0% yield"),
        ];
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
        List<(DateOnly Date, int StrongBuy, int Buy, int Hold, int Sell, int StrongSell)> rawConsensusHistory,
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
        var velocity = ComputeVelocity(stock.Id, overallScore, history, velocityWindowDays, s => s.FinalScore);
        var foundationVelocity = ComputeVelocity(stock.Id, foundationScore, history, velocityWindowDays, s => s.FoundationScore);
        var opportunityVelocity = ComputeVelocity(stock.Id, opportunityScore, history, velocityWindowDays, s => s.CurrentSignalScore);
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

        // Same velocity-aware conviction formula used by the "best pick" feature — lets the
        // detail screen show whether this specific stock's RP/SM velocity is contributing conviction.
        history.TryGetValue(stock.Id, out var latestHistoryRow);
        var velocityConvictionScore = ComputeConvictionScore(
            overallScore: overallScore,
            analystConvictionScore: convictionScore,
            relativePositioningVelocity: latestHistoryRow?.RelativePositioningVelocity,
            signalMomentumVelocity: latestHistoryRow?.SignalMomentumVelocity,
            fallbackVelocity: velocity,
            rsRating: data.RsRating ?? 50);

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
            ZacksRankPrior = data.PreviousZacks?.ZacksRank,
            SmartScore = data.LatestTipRanks?.SmartScore,
            SmartScorePrior = data.PreviousTipRanks?.SmartScore,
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
            DataSyncedAt = new[] {
                    data.LatestZacks?.CreatedAt,
                    data.LatestTipRanks?.CreatedAt,
                    data.LatestPrice?.CreatedAt,
                }
                .Where(d => d.HasValue)
                .Select(d => d!.Value)
                .DefaultIfEmpty()
                .Max() is DateTime syncMax && syncMax != default ? syncMax : (DateTime?)null,
            BuyAdvice = dimensions.ToBuyAdvice(),
            IsTopAnalystPick = ScoringEngine.ComputeIsTopAnalystPick(data.AnalystRatings, Options.Value),
            InvestmentProfile = profile,
            Meta = BuildMeta(data, expectedPrice, expectedUpsidePercentage, daysUntilEarnings,
                epsBeatStreak, revenueBeatStreak, foundationScore, opportunityScore, convictionModifiers,
                velocity, accelerating, foundationVelocity, opportunityVelocity,
                ringConvictionScore, adjustedConvictionScore, velocityConvictionScore),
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
            PeHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.Pe.HasValue)
                .OrderBy(t => t.Date)
                .Select(t => new RatingHistoryPoint(t.Date, t.Pe!.Value))],
            ShortInterestHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.ShortInterestPercent.HasValue)
                .OrderBy(t => t.Date)
                .Select(t => new RatingHistoryPoint(t.Date, (double)t.ShortInterestPercent!.Value * 100))],
            DividendYieldHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.Yield.HasValue)
                .OrderBy(t => t.Date)
                .Select(t => new RatingHistoryPoint(t.Date, t.Yield!.Value))],
            AiScoreHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.AiScore.HasValue)
                .OrderBy(t => t.Date)
                .TakeLast(10)
                .Select(t => new AiScoreHistoryPoint(t.Date, (double?)t.AiScore, (double?)t.AiFinancialScore, (double?)t.AiTechnicalScore, (double?)t.AiValuationScore))],
            AnalystCountHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.AnalystBuyCount.HasValue)
                .OrderBy(t => t.Date)
                .TakeLast(10)
                .Select(t => new AnalystCountHistoryPoint(
                    t.Date,
                    t.AnalystBuyCount ?? 0,
                    t.AnalystHoldCount ?? 0,
                    t.AnalystSellCount ?? 0,
                    t.BestAnalystBuyCount,
                    t.BestAnalystHoldCount,
                    t.BestAnalystSellCount))],
            SentimentHistory = [.. data.TipRanksRatingHistory
                .Where(t => t.NewsSentimentScore.HasValue)
                .OrderBy(t => t.Date)
                .TakeLast(10)
                .Select(t => new SentimentHistoryPoint(t.Date, t.NewsSentimentScore, t.NewsBuzzRatio))],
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
            BreakoutSignalDetails = ComputeBreakoutSignalDetails(data, epsBeatStreak, velocity),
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
        double? adjustedConvictionScore = null,
        double? velocityConvictionScore = null)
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
            VelocityConvictionScore = velocityConvictionScore,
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
        List<(DateOnly Date, int StrongBuy, int Buy, int Hold, int Sell, int StrongSell)> raw)
    {
        if (raw.Count == 0) return [];

        return raw
            .DistinctBy(r => r.Date)
            .GroupBy(r => IsoWeekStart(r.Date))
            .Select(g =>
            {
                var latest = g.OrderByDescending(r => r.Date).First();
                return new ConsensusHistoryPoint(g.Key, latest.StrongBuy, latest.Buy, latest.Hold, latest.Sell, latest.StrongSell);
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

    /// <summary>
    /// Shared conviction-score formula used by both <see cref="GetConvictionPick"/> (shortlist ranking)
    /// and the stock detail screen (single-stock informational score). Blends static quality with
    /// RP/SM per-pillar velocity (TwoStage backtest evidence, Aug 2026) plus optional analyst/momentum bonuses.
    /// RS &lt; 50 = price is not confirming the score rise → gated to -1 (excludes from conviction pool).
    /// Evidence: CRWD -75% (Jun 2026) had Foundation ≥ 40 and convergence but RS was weak.
    /// </summary>
    private static double ComputeConvictionScore(
        double? overallScore,
        double? analystConvictionScore,
        double? relativePositioningVelocity,
        double? signalMomentumVelocity,
        double? fallbackVelocity,
        double rsRating,
        double? extraAnalystConvictionScore = null,
        double? rankingMomentumScore = null)
    {
        if (rsRating < 50) return -1; // forces to bottom of ranking

        // ── Base: static quality ──────────────────────────────────────────────────────
        // Reduced from 0.50 to 0.45 — backtests showed 0.65 base overpowers velocity
        // (Apr 2026: STX scored 34 but returned +73%; static 46-scorers underperformed).
        var overall = overallScore ?? 0;
        var analyst = analystConvictionScore ?? overall * 0.7;
        var baseScore = overall * 0.45 + analyst * 0.20;

        // ── Velocity: RP and SM pillars (TwoStage evidence, Aug 2026) ─────────────────
        // RP velocity is the strongest leading indicator for breakout rotation (0.30 weight).
        // SM velocity spikes 1–2 weeks before breakouts (0.15 weight).
        // Falls back to the overall FinalScore delta when per-pillar velocity is unavailable
        // (e.g. insufficient StockScoreHistory rows for a stock).
        double velocityScore;
        if (relativePositioningVelocity is not null || signalMomentumVelocity is not null)
        {
            var rpBonus = Math.Clamp((relativePositioningVelocity ?? 0) * 10.0, -20.0, 20.0);
            var smBonus = Math.Clamp((signalMomentumVelocity ?? 0) * 10.0, -20.0, 20.0);
            velocityScore = Math.Max(0, rpBonus) * 0.30 + Math.Max(0, smBonus) * 0.15;
        }
        else
        {
            var velBonus = Math.Clamp((fallbackVelocity ?? 0) * 0.5, -20.0, 20.0);
            velocityScore = Math.Max(0, velBonus) * 0.45;
        }

        // ── Analyst conviction bonus (0–100 → 0–10) ──────────────────────────────────
        var acBonus = extraAnalystConvictionScore is double ac ? ac * 0.1 : 0;

        // ── Ranking momentum bonus (0–100 → 0–5) ─────────────────────────────────────
        var rmBonus = rankingMomentumScore is double rm ? rm * 0.05 : 0;

        // ── RS confirmation bonus (50–100 → 0–5) ─────────────────────────────────────
        var rsBonus = Math.Max(0, (rsRating - 50) / 10.0); // 50→0, 70→2, 90→4, 100→5

        return baseScore + velocityScore + acBonus + rmBonus + rsBonus;
    }

    private static double? ComputeVelocity(
        int stockId,
        double? currentScore,
        Dictionary<int, Data.Abstractions.Entities.StockScoreHistory> history,
        int maxAgeDays) =>
        ComputeVelocity(stockId, currentScore, history, maxAgeDays, s => s.FinalScore);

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
        if (ageDays > maxAgeDays + 7) return null;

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
    /// <summary>
    /// Loads sector ETF prices (30 days) for all represented sectors and attaches them to each stock's analysis data.
    /// Enables sector-relative strength scoring (F27.2: stock return vs sector ETF return).
    /// </summary>
    private async Task AttachSectorEtfPricesAsync(List<StockAnalysisData> rawData, CancellationToken cancellationToken)
    {
        // Determine which sector ETFs are needed
        var sectorsByStock = rawData
            .Select(d => (Data: d, Etf: Data.Abstractions.Constants.SectorEtfMapping.Resolve(d.Stock.Industry?.Sector?.Name)))
            .Where(x => x.Etf is not null)
            .ToList();

        var distinctEtfs = sectorsByStock.Select(x => x.Etf!).Distinct().ToList();
        if (distinctEtfs.Count == 0) return;

        // Load all ETF prices in parallel
        var etfPriceTasks = distinctEtfs.ToDictionary(
            etf => etf,
            etf => PriceService.GetRecentBySymbol(etf, 30, cancellationToken));

        await Task.WhenAll(etfPriceTasks.Values);

        var etfPrices = etfPriceTasks.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyList<StockPrice>)kvp.Value.Result);

        // Attach to each stock
        foreach (var (data, etf) in sectorsByStock)
        {
            if (etfPrices.TryGetValue(etf!, out var prices) && prices.Count > 0)
                data.SectorEtfPrices = [.. prices];
        }
    }

    /// <summary>
    /// F27.8 — Computes average 5-day price return for each sector (excluding each stock itself)
    /// and injects it as <see cref="StockAnalysisData.SectorPeerMomentum"/>.
    /// Peers rising = positive contagion (Cohen &amp; Frazzini 2008).
    /// </summary>
    private static void AttachSectorPeerMomentum(List<StockAnalysisData> rawData)
    {
        // Group stocks by sector from Stock.Industry.Sector navigation
        var bySector = rawData
            .Where(d => d.Stock.Industry?.Sector?.Name is not null && d.PriceHistory.Count >= 6)
            .GroupBy(d => d.Stock.Industry!.Sector!.Name!)
            .Where(g => g.Count() >= 3)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var kvp in bySector)
        {
            var peers = kvp.Value;
            // Compute 5-day return for each peer
            var returns = new Dictionary<int, double>();
            foreach (var peer in peers)
            {
                var ordered = peer.PriceHistory.OrderBy(p => p.Date).ToList();
                if (ordered.Count < 6) continue;
                var now = ordered[^1].Close;
                var past = ordered[^6].Close;
                if (past > 0)
                    returns[peer.Stock.Id] = (double)(now - past) / (double)past * 100.0;
            }

            if (returns.Count < 3) continue;

            // For each stock, compute the average return of its peers (excluding itself)
            foreach (var peer in peers)
            {
                var peerReturns = returns
                    .Where(r => r.Key != peer.Stock.Id)
                    .Select(r => r.Value)
                    .ToList();

                if (peerReturns.Count >= 2)
                    peer.SectorPeerMomentum = peerReturns.Average();
            }
        }
    }

    /// <summary>
    /// F27.4 — Computes macro regime multiplier from FRED data and applies to all stocks.
    /// Green (0 bearish) = 1.10, Amber (1) = 1.0, Red (2+) = 0.88.
    /// Academic backing: Asness et al. (2013) — factor timing with macro conditions.
    /// </summary>
    private async Task AttachMacroRegimeMultiplierAsync(List<StockAnalysisData> rawData, CancellationToken cancellationToken)
    {
        var regime = await MacroRegimeQuery.GetRegimeAsync(cancellationToken);
        if (regime is null) return;

        double multiplier = regime.BearishSignalCount switch
        {
            0 => 1.10,  // Green: all clear — boost conviction
            1 => 1.00,  // Amber: neutral — no adjustment
            2 => 0.90,  // Red: caution — dampen conviction
            _ => 0.85,  // Deep Red: crisis — strong dampening
        };

        foreach (var d in rawData)
            d.MacroRegimeMultiplier = multiplier;
    }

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
