using BullMonitor.Common.Interfaces;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Detects breakout events from historical stock prices.
/// A breakout is a significant price move that stands out from normal market behavior.
/// Supports pre-loaded data to avoid redundant DB queries when running multiple detection passes.
/// </summary>
internal sealed class BreakoutDetectionService(IFactory<BullMonitorDbContext> DbContextFactory)
{
    /// <summary>
    /// A single breakout event detected in price history.
    /// </summary>
    internal sealed record BreakoutEvent(
        int StockId,
        string Symbol,
        DateOnly EventDate,
        BreakoutType Type,
        double Magnitude,
        double? SpyReturnSameDay);

    internal enum BreakoutType
    {
        /// <summary>Single-day close-to-close return exceeding threshold.</summary>
        DailyReturn,
        /// <summary>Best 5-day return from Monday close exceeding threshold.</summary>
        WeeklyReturn,
        /// <summary>Consecutive up-days streak meeting minimum length.</summary>
        WinStreak,
    }

    /// <summary>Pre-loaded price data that can be shared across multiple detection passes.</summary>
    internal sealed record PriceDataCache(
        Dictionary<int, (DateOnly Date, decimal Close)[]> ByStock,
        Dictionary<DateOnly, double> SpyDailyReturns,
        Dictionary<int, string> SymbolMap);

    private PriceDataCache? _cache;

    /// <summary>
    /// Loads and caches price data for the given date range. Call once, then reuse for all detection methods.
    /// </summary>
    internal async Task<PriceDataCache> LoadAndCachePriceData(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        if (_cache is not null) return _cache;
        _cache = await LoadPriceData(startDate, endDate, cancellationToken);
        return _cache;
    }

    /// <summary>
    /// Finds all daily breakout events where a stock gained >= threshold in a single day,
    /// while SPY did not (excess over SPY must be >= threshold * 0.6).
    /// </summary>
    internal async Task<List<BreakoutEvent>> FindDailyBreakouts(
        double threshold,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var (byStock, spyReturns, symbolMap) = await LoadAndCachePriceData(startDate, endDate, cancellationToken);
        return FindDailyBreakouts(threshold, byStock, spyReturns, symbolMap);
    }

    /// <summary>Runs daily detection on pre-loaded data (no DB call).
    /// Uses price-scaled threshold: cheaper stocks need a higher % move to qualify.
    /// Also requires minimum $5 absolute move to filter noise.</summary>
    internal static List<BreakoutEvent> FindDailyBreakouts(
        double threshold,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock,
        Dictionary<DateOnly, double> spyReturns,
        Dictionary<int, string> symbolMap)
    {
        var events = new List<BreakoutEvent>();

        foreach (var (stockId, prices) in byStock)
        {
            if (symbolMap.GetValueOrDefault(stockId) == "SPY") continue;

            for (var i = 1; i < prices.Length; i++)
            {
                if (prices[i - 1].Close <= 0) continue;
                // Skip if gap > 5 calendar days (non-consecutive due to price filter or holidays)
                if (prices[i].Date.DayNumber - prices[i - 1].Date.DayNumber > 5) continue;

                var dollarMove = prices[i].Close - prices[i - 1].Close;
                if (dollarMove < MinDollarMove) continue;

                var dayReturn = (double)(dollarMove / prices[i - 1].Close);

                // Price-scaled threshold: $20-30 stock needs full threshold, $50+ gets 75%, $100+ gets 60%
                var priceAdjustedThreshold = threshold * PriceScaleFactor(prices[i - 1].Close);
                if (dayReturn < priceAdjustedThreshold) continue;

                var spyReturn = spyReturns.GetValueOrDefault(prices[i].Date);
                var excessReturn = dayReturn - spyReturn;
                if (excessReturn < priceAdjustedThreshold * 0.6) continue;

                events.Add(new BreakoutEvent(
                    stockId,
                    symbolMap.GetValueOrDefault(stockId, "?"),
                    prices[i].Date,
                    BreakoutType.DailyReturn,
                    dayReturn,
                    spyReturn));
            }
        }

        return events;
    }

    /// <summary>
    /// Price-scale factor: cheaper stocks need proportionally larger % moves.
    /// $20-30: 1.0x threshold, $30-50: 0.85x, $50-100: 0.75x, $100+: 0.60x
    /// </summary>
    private static double PriceScaleFactor(decimal price) => price switch
    {
        < 30 => 1.0,
        < 50 => 0.85,
        < 100 => 0.75,
        _ => 0.60,
    };

    /// <summary>
    /// Finds weekly breakout events: Monday-to-Friday max return >= threshold.
    /// </summary>
    internal async Task<List<BreakoutEvent>> FindWeeklyBreakouts(
        double threshold,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var (byStock, spyReturns, symbolMap) = await LoadAndCachePriceData(startDate, endDate, cancellationToken);
        return FindWeeklyBreakouts(threshold, byStock, spyReturns, symbolMap);
    }

    /// <summary>Runs weekly detection on pre-loaded data (no DB call).</summary>
    internal static List<BreakoutEvent> FindWeeklyBreakouts(
        double threshold,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock,
        Dictionary<DateOnly, double> spyReturns,
        Dictionary<int, string> symbolMap)
    {
        var events = new List<BreakoutEvent>();

        foreach (var (stockId, prices) in byStock)
        {
            if (symbolMap.GetValueOrDefault(stockId) == "SPY") continue;

            for (var i = 0; i < prices.Length; i++)
            {
                if (prices[i].Date.DayOfWeek != DayOfWeek.Monday) continue;
                if (prices[i].Close <= 0) continue;

                var mondayClose = prices[i].Close;
                var fridayDate = prices[i].Date.AddDays(4);

                decimal bestClose = mondayClose;
                var bestDate = prices[i].Date;
                for (var j = i + 1; j < prices.Length && prices[j].Date <= fridayDate; j++)
                {
                    if (prices[j].Close > bestClose)
                    {
                        bestClose = prices[j].Close;
                        bestDate = prices[j].Date;
                    }
                }

                var weekReturn = (double)((bestClose - mondayClose) / mondayClose);
                if (weekReturn < threshold) continue;

                var spyWeekReturn = ComputeSpyReturn(spyReturns, prices[i].Date, bestDate);
                var excess = weekReturn - spyWeekReturn;
                if (excess < threshold * 0.6) continue;

                events.Add(new BreakoutEvent(
                    stockId,
                    symbolMap.GetValueOrDefault(stockId, "?"),
                    prices[i].Date,
                    BreakoutType.WeeklyReturn,
                    weekReturn,
                    spyWeekReturn));
            }
        }

        return events;
    }

    /// <summary>
    /// Finds win-streak breakouts: consecutive days with positive close-to-close return.
    /// </summary>
    internal async Task<List<BreakoutEvent>> FindWinStreaks(
        int minDays,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var (byStock, _, symbolMap) = await LoadAndCachePriceData(startDate, endDate, cancellationToken);
        return FindWinStreaks(minDays, byStock, symbolMap);
    }

    /// <summary>Runs win-streak detection on pre-loaded data (no DB call).</summary>
    internal static List<BreakoutEvent> FindWinStreaks(
        int minDays,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock,
        Dictionary<int, string> symbolMap)
    {
        var events = new List<BreakoutEvent>();

        foreach (var (stockId, prices) in byStock)
        {
            if (symbolMap.GetValueOrDefault(stockId) == "SPY") continue;

            int streak = 0;
            int streakStart = 0;

            for (var i = 1; i < prices.Length; i++)
            {
                var isConsecutive = prices[i].Date.DayNumber - prices[i - 1].Date.DayNumber <= 5;
                if (isConsecutive && prices[i].Close > prices[i - 1].Close && prices[i - 1].Close > 0)
                {
                    if (streak == 0) streakStart = i - 1;
                    streak++;
                }
                else
                {
                    if (streak >= minDays)
                    {
                        var totalReturn = (double)((prices[i - 1].Close - prices[streakStart].Close) / prices[streakStart].Close);
                        events.Add(new BreakoutEvent(
                            stockId,
                            symbolMap.GetValueOrDefault(stockId, "?"),
                            prices[streakStart].Date,
                            BreakoutType.WinStreak,
                            totalReturn,
                            null));
                    }
                    streak = 0;
                }
            }

            if (streak >= minDays)
            {
                var totalReturn = (double)((prices[^1].Close - prices[streakStart].Close) / prices[streakStart].Close);
                events.Add(new BreakoutEvent(
                    stockId,
                    symbolMap.GetValueOrDefault(stockId, "?"),
                    prices[streakStart].Date,
                    BreakoutType.WinStreak,
                    totalReturn,
                    null));
            }
        }

        return events;
    }

    // ── Shared data loading ──────────────────────────────────────────────────

    /// <summary>Minimum closing price to consider — filters penny stocks and low-quality names.</summary>
    private const decimal MinPrice = 20.0m;

    /// <summary>Minimum absolute dollar move for daily breakout — prevents small-dollar noise on cheap stocks.</summary>
    private const decimal MinDollarMove = 5.0m;

    private async Task<PriceDataCache> LoadPriceData(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var stocks = await db.Stocks
            .AsNoTracking()
            .Select(s => new { s.Id, s.Symbol })
            .ToListAsync(cancellationToken);

        var symbolMap = stocks.ToDictionary(s => s.Id, s => s.Symbol);

        // Load prices with $7 minimum filter to exclude penny stocks / data artifacts.
        // SPY is always included regardless of price (it's the benchmark).
        var spyId = stocks.FirstOrDefault(s => s.Symbol == "SPY")?.Id ?? 0;

        var allPrices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= startDate && p.Date <= endDate)
            .Where(p => p.Close >= MinPrice || p.StockId == spyId)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        var byStock = allPrices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => (p.Date, p.Close)).ToArray());

        // Compute SPY daily returns
        var spyDailyReturns = new Dictionary<DateOnly, double>();
        if (spyId != 0 && byStock.TryGetValue(spyId, out var spyPrices))
        {
            for (var i = 1; i < spyPrices.Length; i++)
            {
                if (spyPrices[i - 1].Close > 0)
                    spyDailyReturns[spyPrices[i].Date] = (double)((spyPrices[i].Close - spyPrices[i - 1].Close) / spyPrices[i - 1].Close);
            }
        }

        return new PriceDataCache(byStock, spyDailyReturns, symbolMap);
    }

    private static double ComputeSpyReturn(Dictionary<DateOnly, double> spyDailyReturns, DateOnly from, DateOnly to)
    {
        double cumulative = 1.0;
        for (var d = from.AddDays(1); d <= to; d = d.AddDays(1))
        {
            if (spyDailyReturns.TryGetValue(d, out var r))
                cumulative *= (1 + r);
        }
        return cumulative - 1.0;
    }

    /// <summary>
    /// Filters out "lottery stocks" — stocks where upside breakouts are accompanied by
    /// similarly frequent downside crashes. If a stock's negative breakout count is ≥ 25%
    /// of its positive breakout count, it's just volatile garbage, not a real signal.
    /// </summary>
    internal static List<BreakoutEvent> FilterLotteryStocks(
        List<BreakoutEvent> positiveEvents,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock,
        Action<string> output)
    {
        // Count negative breakouts per stock (same threshold logic but downward)
        var negativeCountByStock = new Dictionary<int, int>();

        foreach (var (stockId, prices) in byStock)
        {
            int negCount = 0;
            for (var i = 1; i < prices.Length; i++)
            {
                if (prices[i - 1].Close <= 0) continue;
                if (prices[i].Date.DayNumber - prices[i - 1].Date.DayNumber > 5) continue;
                var dayReturn = (double)((prices[i].Close - prices[i - 1].Close) / prices[i - 1].Close);
                // Mirror: if it drops > 10% in a day, count as negative breakout
                if (dayReturn <= -0.10)
                    negCount++;
            }
            if (negCount > 0)
                negativeCountByStock[stockId] = negCount;
        }

        // For each stock with positive events, check ratio
        var positiveCountByStock = positiveEvents
            .GroupBy(e => e.StockId)
            .ToDictionary(g => g.Key, g => g.Count());

        var lotteryStocks = new HashSet<int>();
        foreach (var (stockId, posCount) in positiveCountByStock)
        {
            // Only evaluate stocks with more than 4 positive breakouts — a few breakouts is normal
            if (posCount <= 4) continue;

            var negCount = negativeCountByStock.GetValueOrDefault(stockId, 0);
            // If negative crashes are >= 25% of positive breakouts, it's a lottery stock
            if (negCount >= posCount * 0.25)
                lotteryStocks.Add(stockId);
        }

        var before = positiveEvents.Count;
        var filtered = positiveEvents.Where(e => !lotteryStocks.Contains(e.StockId)).ToList();
        output($"  Lottery filter: removed {lotteryStocks.Count} stocks ({before - filtered.Count} events). " +
               $"Remaining: {filtered.Count} events across {filtered.Select(e => e.StockId).Distinct().Count()} stocks.");

        return filtered;
    }
}
