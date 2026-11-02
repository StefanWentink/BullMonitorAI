using BullMonitor.Backtest.Models;
using BullMonitor.Data.Analysis.Configuration;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Orchestrates the rolling weekly backtest: for each reference date, loads the universe,
/// scores it, picks the top N by a given criterion, and measures forward returns.
/// </summary>
internal sealed class BacktestEngine(BacktestQueryService QueryService)
{
    /// <summary>
    /// Runs a rolling backtest across weekly reference dates.
    /// </summary>
    /// <param name="startDate">First reference date (typically a Monday).</param>
    /// <param name="endDate">Last reference date (must leave 30+ days for forward returns).</param>
    /// <param name="topN">Number of top stocks to pick each week.</param>
    /// <param name="scoringCriterion">Function that extracts the score to rank by.</param>
    /// <param name="criterionName">Human-readable name for the ranking criterion.</param>
    /// <param name="output">ITestOutputHelper for progress logging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="scoredHook">Optional callback invoked after scoring and velocity injection each week.
    /// Use this to mutate shared state (e.g. <see cref="ScoredStock.TwoStagePoolThreshold"/>) before
    /// the scoring criterion is applied.</param>
    internal async Task<ScenarioSummary> RunWeeklyBacktest(
        DateOnly startDate,
        DateOnly endDate,
        int topN,
        Func<ScoredStock, double?> scoringCriterion,
        string criterionName,
        Action<string> output,
        CancellationToken cancellationToken,
        Action<List<ScoredStock>>? scoredHook = null)
    {
        var weekResults = new List<WeekResult>();

        // Pre-load all prices in a single DB query (eliminates per-week round-trips)
        output("  Pre-loading all prices...");
        await QueryService.PreloadPrices(startDate, endDate, cancellationToken);
        output("  Prices loaded.");

        // Enumerate Mondays from startDate to endDate
        var refDate = startDate;
        while (refDate.DayOfWeek != DayOfWeek.Monday)
            refDate = refDate.AddDays(1);

        var weekIndex = 0;

        while (refDate <= endDate)
        {
            weekIndex++;
            output($"  Week {weekIndex}: {refDate:yyyy-MM-dd} — loading universe...");

            try
            {
                // 1. Load universe as-of reference date
                var universe = await QueryService.LoadUniverseAsOf(refDate, stalenessDays: 14, cancellationToken);
                output($"    Loaded {universe.Count} stocks");

                if (universe.Count < 20)
                {
                    output($"    ⚠ Too few stocks ({universe.Count}), skipping week");
                    refDate = refDate.AddDays(7);
                    continue;
                }

                // 2. Compute RS ratings cross-sectionally
                var rsRatings = await QueryService.ComputeRsRatings(refDate, cancellationToken);
                foreach (var data in universe)
                {
                    if (rsRatings.TryGetValue(data.Stock.Id, out var rs))
                        data.RsRating = rs;
                }

                // 3. Score universe
                var scored = BacktestScoringService.ScoreUniverse(universe, refDate);
                output($"    Scored {scored.Count} stocks");

                // 3b. Inject per-pillar velocity slopes from StockScoreHistory (30-day window as-of refDate).
                // Velocities are pre-computed by StockScoreSnapshotService and stored in the DB.
                // They enable VelocityAdjustedScore without re-running OLS here.
                var velocities = await QueryService.LoadVelocitiesAsOf(refDate, cancellationToken);
                if (velocities.Count > 0)
                {
                    for (var i = 0; i < scored.Count; i++)
                    {
                        if (velocities.TryGetValue(scored[i].StockId, out var v))
                            scored[i] = scored[i] with
                            {
                                RelativePositioningVelocity = v.RP,
                                SignalMomentumVelocity      = v.SM,
                                CurrentSignalVelocity       = v.CS,
                                FoundationVelocity         = v.F,
                                ScoreDelta30d              = v.ScoreDelta30d,
                            };
                    }
                    output($"    Velocities injected ({velocities.Count} stocks with history)");
                }

                // 3c. Invoke the optional per-week hook (e.g. two-stage pool threshold update)
                scoredHook?.Invoke(scored);

                // 4. Load forward prices
                var forwardPrices = await QueryService.LoadForwardPrices(refDate, cancellationToken);
                var spyPrices = await QueryService.LoadSpyForwardPrices(refDate, cancellationToken);

                // 5. Rank by criterion, pick top N from candidates with valid forward prices
                //    Take a wider pool (2× topN) first, then filter to those with 14d or 30d price data.
                var candidatePoolSize = topN * 2;
                var ranked = scored
                    .Where(s => scoringCriterion(s).HasValue)
                    .OrderByDescending(s => scoringCriterion(s)!.Value)
                    .Take(candidatePoolSize)
                    .Where(s => forwardPrices.TryGetValue(s.StockId, out var fp)
                        && (fp.Return14d.HasValue || fp.Return30d.HasValue))
                    .Take(topN)
                    .ToList();

                if (ranked.Count < 5)
                    {
                        output($"    ⚠ Only {ranked.Count} picks with valid forward prices, skipping week");
                        refDate = refDate.AddDays(7);
                        continue;
                    }

                // 6. Compute universe median/avg 30d and 14d returns
                var universeReturns = scored
                    .Where(s => forwardPrices.ContainsKey(s.StockId) && forwardPrices[s.StockId].Return30d.HasValue)
                    .Select(s => forwardPrices[s.StockId].Return30d!.Value)
                    .OrderBy(r => r)
                    .ToList();

                var universeMedian = universeReturns.Count > 0
                    ? universeReturns[universeReturns.Count / 2]
                    : 0.0;
                var universeAvg = universeReturns.Count > 0
                    ? universeReturns.Average()
                    : 0.0;

                var universeReturns14d = scored
                    .Where(s => forwardPrices.ContainsKey(s.StockId) && forwardPrices[s.StockId].Return14d.HasValue)
                    .Select(s => forwardPrices[s.StockId].Return14d!.Value)
                    .OrderBy(r => r)
                    .ToList();

                var universeMedian14d = universeReturns14d.Count > 0
                    ? universeReturns14d[universeReturns14d.Count / 2]
                    : 0.0;
                var universeAvg14d = universeReturns14d.Count > 0
                    ? universeReturns14d.Average()
                    : 0.0;

                // 7. Build pick results
                var picks = new List<PickResult>();
                for (var i = 0; i < Math.Min(topN, ranked.Count); i++)
                {
                    var stock = ranked[i];
                    var fwd = forwardPrices.GetValueOrDefault(stock.StockId);
                    var score = scoringCriterion(stock) ?? 0;

                    picks.Add(new PickResult(
                        StockId: stock.StockId,
                        Symbol: stock.Symbol,
                        Name: stock.Name,
                        Score: score,
                        Rank: i + 1,
                        Return7d: fwd?.Return7d,
                        Return14d: fwd?.Return14d,
                        Return30d: fwd?.Return30d,
                        ExcessReturn14d: fwd?.Return14d.HasValue == true
                            ? fwd.Return14d!.Value - universeMedian14d
                            : null,
                        ExcessReturn30d: fwd?.Return30d.HasValue == true
                            ? fwd.Return30d!.Value - universeMedian
                            : null,
                        RiskLevel: stock.RiskLevel,
                        RiskFlags: stock.RiskFlagKeys,
                        RiskInput: stock.RiskInput,
                        MaxDrawdown30d: fwd?.MaxDrawdown30d));
                }

                // Data coverage diagnostics
                var stocksWithTr = universe.Count(u => u.LatestTipRanks is not null);
                var stocksWithTrDeltas = universe.Count(u => u.PreviousTipRanks is not null);
                var stocksWithZacks = universe.Count(u => u.LatestZacks is not null);

                var weekResult = new WeekResult(
                    ReferenceDate: refDate,
                    UniverseSize: scored.Count,
                    UniverseMedianReturn30d: universeMedian,
                    UniverseAvgReturn30d: universeAvg,
                    UniverseMedianReturn14d: universeMedian14d,
                    UniverseAvgReturn14d: universeAvg14d,
                    SpyReturn30d: spyPrices?.Return30d,
                    SpyReturn14d: spyPrices?.Return14d,
                    Picks: picks,
                    UniverseReturn30dSorted: universeReturns,
                    UniverseReturn14dSorted: universeReturns14d,
                    StocksWithTipRanks: stocksWithTr,
                    StocksWithTipRanksDeltas: stocksWithTrDeltas,
                    StocksWithZacks: stocksWithZacks);

                weekResults.Add(weekResult);

                // 8. Log this week's results
                output($"    Universe: {scored.Count} stocks, median 14d={universeMedian14d:+0.00%;-0.00%} 30d={universeMedian:+0.00%;-0.00%}");
                output($"    Data coverage: TipRanks={stocksWithTr}, TR deltas={stocksWithTrDeltas}, Zacks={stocksWithZacks}");
                output($"    SPY: 14d={FormatReturn(spyPrices?.Return14d)} 30d={FormatReturn(spyPrices?.Return30d)}");
                output($"    Top {picks.Count} picks by {criterionName}:");
                foreach (var pick in picks)
                {
                    var ret14 = FormatReturn(pick.Return14d);
                    var ret30 = FormatReturn(pick.Return30d);
                    var excess14 = FormatReturn(pick.ExcessReturn14d);
                    var excess30 = FormatReturn(pick.ExcessReturn30d);
                    output($"      #{pick.Rank} {pick.Symbol,-8} score={pick.Score:F1}  14d={ret14} 30d={ret30}  excess14={excess14} excess30={excess30}");
                }
            }
            catch (Exception ex)
            {
                output($"    ❌ Error: {ex.Message}");
            }

            refDate = refDate.AddDays(7);
        }

        // 9. Aggregate results — all return-based metrics use winsorized values (capped at ±100%)
        //    to prevent extreme outliers like AGL (+8012%) from dominating the signal.
        //    Raw (uncapped) values are preserved in per-pick detail for visibility.
        const double ReturnCap = 1.0; // ±100%
        static double Winsorize(double value) => Math.Clamp(value, -ReturnCap, ReturnCap);

        var allPicks = weekResults.SelectMany(w => w.Picks).ToList();
        var downside = DownsideMetrics.Compute(allPicks);
        var gated = DownsideMetrics.ComputeGated(allPicks);
        var avoided = DownsideMetrics.ComputeAvoided(allPicks);
        var picksWithReturn30 = allPicks.Where(p => p.Return30d.HasValue).ToList();
        var picksWithExcess30 = allPicks.Where(p => p.ExcessReturn30d.HasValue).ToList();
        var picksWithReturn14 = allPicks.Where(p => p.Return14d.HasValue).ToList();
        var picksWithExcess14 = allPicks.Where(p => p.ExcessReturn14d.HasValue).ToList();

        // 30d aggregates
        var avgPickReturn30 = picksWithReturn30.Count > 0 ? picksWithReturn30.Average(p => Winsorize(p.Return30d!.Value)) : 0;
        var avgUniverseReturn30 = weekResults.Count > 0 ? weekResults.Average(w => w.UniverseAvgReturn30d) : 0;
        var avgExcess30 = picksWithExcess30.Count > 0 ? picksWithExcess30.Average(p => Winsorize(p.ExcessReturn30d!.Value)) : 0;
        var avgSpy30 = weekResults.Where(w => w.SpyReturn30d.HasValue).Select(w => w.SpyReturn30d!.Value).DefaultIfEmpty(0).Average();

        // 14d aggregates
        var avgPickReturn14 = picksWithReturn14.Count > 0 ? picksWithReturn14.Average(p => Winsorize(p.Return14d!.Value)) : 0;
        var avgUniverseReturn14 = weekResults.Count > 0 ? weekResults.Average(w => w.UniverseAvgReturn14d) : 0;
        var avgExcess14 = picksWithExcess14.Count > 0 ? picksWithExcess14.Average(p => Winsorize(p.ExcessReturn14d!.Value)) : 0;
        var avgSpy14 = weekResults.Where(w => w.SpyReturn14d.HasValue).Select(w => w.SpyReturn14d!.Value).DefaultIfEmpty(0).Average();

        // Hit rates: % of picks that beat the universe median
        var hitRate30 = picksWithExcess30.Count > 0
            ? (double)picksWithExcess30.Count(p => p.ExcessReturn30d > 0) / picksWithExcess30.Count
            : 0;
        var hitRate14 = picksWithExcess14.Count > 0
            ? (double)picksWithExcess14.Count(p => p.ExcessReturn14d > 0) / picksWithExcess14.Count
            : 0;

        // Top 10% rate: % of picks in the top 10% of universe returns (30d)
        double top10PctRate = 0;
        {
            int inTop10 = 0, totalEvaluated = 0;
            foreach (var week in weekResults)
            {
                var uReturns = week.UniverseReturn30dSorted;
                if (uReturns.Count < 10) continue;
                var p90 = uReturns[(int)(uReturns.Count * 0.90)];

                foreach (var pick in week.Picks.Where(p => p.Return30d.HasValue))
                {
                    totalEvaluated++;
                    if (pick.Return30d!.Value >= p90) inTop10++;
                }
            }
            top10PctRate = totalEvaluated > 0 ? (double)inTop10 / totalEvaluated : 0;
        }

        // Median excess (winsorized) — robust to outliers
        var excessValues30 = picksWithExcess30.Select(p => Winsorize(p.ExcessReturn30d!.Value)).OrderBy(v => v).ToList();
        var medianExcess30 = excessValues30.Count > 0
            ? excessValues30[excessValues30.Count / 2]
            : 0.0;
        var excessValues14 = picksWithExcess14.Select(p => Winsorize(p.ExcessReturn14d!.Value)).OrderBy(v => v).ToList();
        var medianExcess14 = excessValues14.Count > 0
            ? excessValues14[excessValues14.Count / 2]
            : 0.0;

        // Score tie rate — what fraction of picks share the exact same score WITHIN THE SAME WEEK
        // (lottery detection). Must be computed per-week and averaged: pooling picks across weeks
        // is meaningless here, since the same stocks naturally recur week-to-week with similar
        // scores, which would look like "ties" even though within any single week's Top-N the
        // scores are perfectly distinguishable.
        var scoreTieRate = 0.0;
        {
            var weeklyTieRates = weekResults
                .Where(w => w.Picks.Count > 0)
                .Select(w =>
                {
                    var tiedCount = w.Picks
                        .GroupBy(p => Math.Round(p.Score, 1))
                        .Where(g => g.Count() > 1)
                        .Sum(g => g.Count());
                    return (double)tiedCount / w.Picks.Count;
                })
                .ToList();
            scoreTieRate = weeklyTieRates.Count > 0 ? weeklyTieRates.Average() : 0.0;
        }

        // Best/worst use raw (uncapped) values — you want to see the AGL +8012% in detail
        var worstExcess = picksWithExcess30.Count > 0
            ? picksWithExcess30.Min(p => p.ExcessReturn30d!.Value)
            : (double?)null;
        var bestExcess = picksWithExcess30.Count > 0
            ? picksWithExcess30.Max(p => p.ExcessReturn30d!.Value)
            : (double?)null;

        return new ScenarioSummary(
            ScenarioName: $"Top {topN} by {criterionName}",
            RankingCriterion: criterionName,
            TopN: topN,
            WeeksEvaluated: weekIndex,
            WeeksWithData: weekResults.Count,
            AvgPickReturn30d: avgPickReturn30,
            AvgUniverseReturn30d: avgUniverseReturn30,
            AvgExcessReturn30d: avgExcess30,
            AvgPickReturn14d: avgPickReturn14,
            AvgUniverseReturn14d: avgUniverseReturn14,
            AvgExcessReturn14d: avgExcess14,
            AvgSpyReturn30d: avgSpy30,
            AvgSpyReturn14d: avgSpy14,
            HitRate: hitRate30,
            HitRate14d: hitRate14,
            Top10PctRate: top10PctRate,
            MedianExcessReturn30d: medianExcess30,
            MedianExcessReturn14d: medianExcess14,
            ScoreTieRate: scoreTieRate,
            WorstPickExcess: worstExcess,
            BestPickExcess: bestExcess,
            WeekResults: weekResults,
            Downside: downside,
            Gated: gated,
            Avoided: avoided,
            FlagEffects: DownsideMetrics.ComputeFlagEffects(allPicks),
            RiskSweep: Models.RiskSweep.Run(weekResults));
    }

    private static string FormatReturn(double? value) =>
        value.HasValue ? $"{value:+0.00%;-0.00%}" : "N/A";

    /// <summary>
    /// Two-stage backtest: first filters to a quality pool (top <paramref name="poolSize"/> by
    /// ConvictionScore), then picks the top <paramref name="topN"/> within that pool by
    /// VelocityAdjustedScore. This mirrors the real workflow of "screen for quality, pick by momentum."
    /// </summary>
    internal async Task<ScenarioSummary> RunTwoStageBacktest(
        DateOnly startDate,
        DateOnly endDate,
        int poolSize,
        int topN,
        string criterionName,
        Action<string> output,
        CancellationToken cancellationToken)
    {
        // Use the static threshold mechanism: set it per-week before evaluating TwoStageVelocityScore.
        // Because xUnit tests run sequentially within a collection, this is safe.
        Func<ScoredStock, double?> criterion = s =>
        {
            // TwoStagePoolThreshold is set just before RunWeeklyBacktest iterates each week's scored list.
            // We can't set it inside the lambda without the week context, so we use a wrapper below.
            return s.TwoStageVelocityScore;
        };

        // Wrap RunWeeklyBacktest with a per-week pool-threshold injection via a scoring pre-pass.
        // We do this by subclassing the engine logic inline using a custom criterion that
        // first sets the static threshold from the scored list.
        // The cleanest way: use a mutable closure updated each time the scored universe is ready.
        double currentThreshold = 0;
        ScoredStock.TwoStagePoolThreshold = currentThreshold;

        return await RunWeeklyBacktest(
            startDate, endDate, topN,
            s =>
            {
                // TwoStagePoolThreshold is updated by the hook below before this lambda is called
                return s.TwoStageVelocityScore;
            },
            criterionName,
            output,
            cancellationToken,
            scoredHook: scored =>
            {
                // Compute the ConvictionScore of the Nth stock (pool boundary) each week.
                // Stocks above this threshold get the +1000 pool bonus in TwoStageVelocityScore.
                var ordered = scored
                    .Where(s => s.ConvictionScore.HasValue)
                    .OrderByDescending(s => s.ConvictionScore!.Value)
                    .ToList();

                ScoredStock.TwoStagePoolThreshold = ordered.Count >= poolSize
                    ? ordered[poolSize - 1].ConvictionScore!.Value
                    : 0;

                output($"    TwoStage pool threshold (top {poolSize}): {ScoredStock.TwoStagePoolThreshold:F1}");
            });
    }
}
