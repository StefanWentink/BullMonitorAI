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
    internal async Task<ScenarioSummary> RunWeeklyBacktest(
        DateOnly startDate,
        DateOnly endDate,
        int topN,
        Func<ScoredStock, double?> scoringCriterion,
        string criterionName,
        Action<string> output,
        CancellationToken cancellationToken)
    {
        var options = new StockAnalysisOptions();
        var weekResults = new List<WeekResult>();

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
                var scored = BacktestScoringService.ScoreUniverse(universe, options);
                output($"    Scored {scored.Count} stocks");

                // 4. Load forward prices
                var forwardPrices = await QueryService.LoadForwardPrices(refDate, cancellationToken);
                var spyPrices = await QueryService.LoadSpyForwardPrices(refDate, cancellationToken);

                // 5. Rank by criterion, pick top N from candidates with valid forward prices
                //    Take a wider pool (2× topN) first, then filter to those with 30d price data.
                var candidatePoolSize = topN * 2;
                var ranked = scored
                    .Where(s => scoringCriterion(s).HasValue)
                    .OrderByDescending(s => scoringCriterion(s)!.Value)
                    .Take(candidatePoolSize)
                    .Where(s => forwardPrices.TryGetValue(s.StockId, out var fp) && fp.Return30d.HasValue)
                    .Take(topN)
                    .ToList();

                if (ranked.Count < 5)
                {
                    output($"    ⚠ Only {ranked.Count} picks with valid 30d prices, skipping week");
                    refDate = refDate.AddDays(7);
                    continue;
                }

                // 6. Compute universe median/avg 30d return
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
                        ExcessReturn30d: fwd?.Return30d.HasValue == true
                            ? fwd.Return30d!.Value - universeMedian
                            : null));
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
                    SpyReturn30d: spyPrices?.Return30d,
                    Picks: picks,
                    UniverseReturn30dSorted: universeReturns,
                    StocksWithTipRanks: stocksWithTr,
                    StocksWithTipRanksDeltas: stocksWithTrDeltas,
                    StocksWithZacks: stocksWithZacks);

                weekResults.Add(weekResult);

                // 8. Log this week's results
                output($"    Universe: {scored.Count} stocks, median 30d return: {universeMedian:+0.00%;-0.00%}");
                output($"    Data coverage: TipRanks={stocksWithTr}, TR deltas={stocksWithTrDeltas}, Zacks={stocksWithZacks}");
                output($"    SPY 30d return: {(spyPrices?.Return30d.HasValue == true ? $"{spyPrices.Return30d:+0.00%;-0.00%}" : "N/A")}");
                output($"    Top {picks.Count} picks by {criterionName}:");
                foreach (var pick in picks)
                {
                    var ret30 = pick.Return30d.HasValue ? $"{pick.Return30d:+0.00%;-0.00%}" : "N/A";
                    var excess = pick.ExcessReturn30d.HasValue ? $"{pick.ExcessReturn30d:+0.00%;-0.00%}" : "N/A";
                    output($"      #{pick.Rank} {pick.Symbol,-8} score={pick.Score:F1}  30d={ret30}  excess={excess}");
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
        var picksWithReturn = allPicks.Where(p => p.Return30d.HasValue).ToList();
        var picksWithExcess = allPicks.Where(p => p.ExcessReturn30d.HasValue).ToList();

        var avgPickReturn = picksWithReturn.Count > 0 ? picksWithReturn.Average(p => Winsorize(p.Return30d!.Value)) : 0;
        var avgUniverseReturn = weekResults.Count > 0 ? weekResults.Average(w => w.UniverseAvgReturn30d) : 0;
        var avgExcess = picksWithExcess.Count > 0 ? picksWithExcess.Average(p => Winsorize(p.ExcessReturn30d!.Value)) : 0;
        var avgSpy = weekResults.Where(w => w.SpyReturn30d.HasValue).Select(w => w.SpyReturn30d!.Value).DefaultIfEmpty(0).Average();

        // Hit rate: % of picks that beat the universe median (unaffected by winsorization)
        var hitRate = picksWithExcess.Count > 0
            ? (double)picksWithExcess.Count(p => p.ExcessReturn30d > 0) / picksWithExcess.Count
            : 0;

        // Top 10% rate: % of picks in the top 10% of universe returns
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

        // Median excess (winsorized) — robust to outliers, compare with mean to detect power-law distributions
        var excessValues = picksWithExcess.Select(p => Winsorize(p.ExcessReturn30d!.Value)).OrderBy(v => v).ToList();
        var medianExcess = excessValues.Count > 0
            ? excessValues[excessValues.Count / 2]
            : 0.0;

        // Score tie rate — what fraction of picks share the exact same score (lottery detection)
        var scoreTieRate = 0.0;
        if (allPicks.Count > 0)
        {
            var tiedCount = allPicks
                .GroupBy(p => Math.Round(p.Score, 1))
                .Where(g => g.Count() > 1)
                .Sum(g => g.Count());
            scoreTieRate = (double)tiedCount / allPicks.Count;
        }

        // Best/worst use raw (uncapped) values — you want to see the AGL +8012% in detail
        var worstExcess = picksWithExcess.Count > 0
            ? picksWithExcess.Min(p => p.ExcessReturn30d!.Value)
            : (double?)null;
        var bestExcess = picksWithExcess.Count > 0
            ? picksWithExcess.Max(p => p.ExcessReturn30d!.Value)
            : (double?)null;

        return new ScenarioSummary(
            ScenarioName: $"Top {topN} by {criterionName}",
            RankingCriterion: criterionName,
            TopN: topN,
            WeeksEvaluated: weekIndex,
            WeeksWithData: weekResults.Count,
            AvgPickReturn30d: avgPickReturn,
            AvgUniverseReturn30d: avgUniverseReturn,
            AvgExcessReturn30d: avgExcess,
            AvgSpyReturn30d: avgSpy,
            HitRate: hitRate,
            Top10PctRate: top10PctRate,
            MedianExcessReturn30d: medianExcess,
            ScoreTieRate: scoreTieRate,
            WorstPickExcess: worstExcess,
            BestPickExcess: bestExcess,
            WeekResults: weekResults);
    }
}
