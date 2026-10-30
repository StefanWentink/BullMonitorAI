using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Forward returns including skip-period horizons (skip first 2–3 weeks, then measure).
/// If a signal predicts skip-period returns, it cannot be trailing-price autocorrelation.
/// </summary>
internal sealed record SkipPeriodForwardPrices(
    decimal ReferencePrice,
    /// <summary>Standard: price(+4w) / price(0) - 1</summary>
    double? Return4w,
    /// <summary>Standard: price(+8w) / price(0) - 1</summary>
    double? Return8w,
    /// <summary>Standard: price(+12w) / price(0) - 1</summary>
    double? Return12w,
    /// <summary>Skip-2w: price(+8w) / price(+2w) - 1 — removes first 2 weeks of momentum drift</summary>
    double? Return_Skip2w_to_8w,
    /// <summary>Skip-2w: price(+12w) / price(+2w) - 1</summary>
    double? Return_Skip2w_to_12w,
    /// <summary>Skip-3w: price(+12w) / price(+3w) - 1 — most aggressive autocorrelation removal</summary>
    double? Return_Skip3w_to_12w);

/// <summary>
/// Data access for the skip-period leaf backtest. Identical to <see cref="LeafBacktestQueryService"/>
/// but computes additional skip-period return horizons and trailing max drawdown for stability filtering.
/// </summary>
internal sealed class SkipPeriodQueryService(IFactory<BullMonitorDbContext> DbContextFactory)
{
    /// <summary>
    /// Loads all Monday <see cref="StockScoreHistory"/> snapshots in the given date range.
    /// Delegates to the same logic as <see cref="LeafBacktestQueryService.LoadMondaySnapshots"/>.
    /// </summary>
    internal async Task<Dictionary<DateOnly, List<StockScoreHistory>>> LoadMondaySnapshots(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var mondays = new List<DateOnly>();
        var d = startDate;
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        while (d <= endDate)
        {
            mondays.Add(d);
            d = d.AddDays(7);
        }

        if (mondays.Count == 0) return [];

        var firstMonday = mondays[0];
        var lastMonday = mondays[^1];

        var unknownStockIds = db.StockProviderAvailabilities
            .Where(a => !a.IsKnown)
            .Select(a => a.StockId)
            .Distinct();

        var snapshots = await db.StockScoreHistories
            .AsNoTracking()
            .Include(h => h.Stock)
            .Where(h => h.SnapshotDate >= firstMonday.AddDays(-1) && h.SnapshotDate <= lastMonday.AddDays(1))
            .Where(h => h.FoundationBreakdown != null || h.CurrentSignalBreakdown != null
                     || h.SignalMomentumBreakdown != null || h.RelativePositioningBreakdown != null)
            .Where(h => !unknownStockIds.Contains(h.StockId))
            .ToListAsync(cancellationToken);

        var result = new Dictionary<DateOnly, List<StockScoreHistory>>();
        foreach (var monday in mondays)
            result[monday] = [];

        foreach (var snap in snapshots)
        {
            var closest = mondays.MinBy(m => Math.Abs(m.DayNumber - snap.SnapshotDate.DayNumber));
            if (Math.Abs(closest.DayNumber - snap.SnapshotDate.DayNumber) <= 1)
                result[closest].Add(snap);
        }

        return result;
    }

    /// <summary>
    /// Loads all stock prices in one query covering both the 12-month trailing window (for drawdown)
    /// and the 12-week forward window (for returns). Eliminates duplicate DB round-trips.
    /// </summary>
    internal async Task<Dictionary<int, (DateOnly Date, decimal Close)[]>> LoadAllPrices(
        IReadOnlyList<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);

        var earliest = mondays[0].AddDays(-365);
        var latest = mondays[^1].AddDays(12 * 7 + 5);

        var allPrices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= earliest && p.Date <= latest)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        return allPrices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => (p.Date, p.Close)).ToArray());
    }

    /// <summary>
    /// Loads forward prices with both standard and skip-period returns.
    /// Uses pre-loaded price data to avoid duplicate DB queries.
    /// </summary>
    internal static Dictionary<DateOnly, Dictionary<int, SkipPeriodForwardPrices>> ComputeForwardPricesForMondays(
        IReadOnlyList<DateOnly> mondays,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock)
    {
        var result = new Dictionary<DateOnly, Dictionary<int, SkipPeriodForwardPrices>>();

        foreach (var monday in mondays)
        {
            var dict = new Dictionary<int, SkipPeriodForwardPrices>();
            foreach (var (stockId, prices) in byStock)
            {
                var refIdx = BinarySearchLastOnOrBefore(prices, monday);
                if (refIdx < 0 || prices[refIdx].Close <= 0) continue;
                var refClose = prices[refIdx].Close;

                var price2w = BinarySearchFirstOnOrAfter(prices, monday.AddDays(14));
                var price3w = BinarySearchFirstOnOrAfter(prices, monday.AddDays(21));
                var price4w = BinarySearchFirstOnOrAfter(prices, monday.AddDays(28));
                var price8w = BinarySearchFirstOnOrAfter(prices, monday.AddDays(56));
                var price12w = BinarySearchFirstOnOrAfter(prices, monday.AddDays(84));

                double? return4w = price4w >= 0 ? (double)((prices[price4w].Close - refClose) / refClose) : null;
                double? return8w = price8w >= 0 ? (double)((prices[price8w].Close - refClose) / refClose) : null;
                double? return12w = price12w >= 0 ? (double)((prices[price12w].Close - refClose) / refClose) : null;

                double? skip2wTo8w = price2w >= 0 && price8w >= 0 && prices[price2w].Close > 0
                    ? (double)((prices[price8w].Close - prices[price2w].Close) / prices[price2w].Close) : null;
                double? skip2wTo12w = price2w >= 0 && price12w >= 0 && prices[price2w].Close > 0
                    ? (double)((prices[price12w].Close - prices[price2w].Close) / prices[price2w].Close) : null;
                double? skip3wTo12w = price3w >= 0 && price12w >= 0 && prices[price3w].Close > 0
                    ? (double)((prices[price12w].Close - prices[price3w].Close) / prices[price3w].Close) : null;

                dict[stockId] = new SkipPeriodForwardPrices(
                    ReferencePrice: refClose,
                    Return4w: return4w,
                    Return8w: return8w,
                    Return12w: return12w,
                    Return_Skip2w_to_8w: skip2wTo8w,
                    Return_Skip2w_to_12w: skip2wTo12w,
                    Return_Skip3w_to_12w: skip3wTo12w);
            }
            result[monday] = dict;
        }

        return result;
    }

    /// <summary>
    /// Computes the maximum drawdown from 12-month trailing peak for each stock at each Monday.
    /// Uses pre-loaded price data to avoid duplicate DB queries.
    /// </summary>
    internal static Dictionary<DateOnly, HashSet<int>> ComputeExcludedStocksByDrawdown(
        List<DateOnly> mondays,
        double maxDrawdownThreshold,
        Dictionary<int, (DateOnly Date, decimal Close)[]> byStock)
    {
        var result = new Dictionary<DateOnly, HashSet<int>>();

        foreach (var monday in mondays)
        {
            var excluded = new HashSet<int>();
            var lookbackStart = monday.AddDays(-365);

            foreach (var (stockId, prices) in byStock)
            {
                var startIdx = BinarySearchFirstOnOrAfter(prices, lookbackStart);
                var endIdx = BinarySearchLastOnOrBefore(prices, monday);

                if (startIdx < 0 || endIdx < 0 || endIdx - startIdx < 20) continue;

                decimal peak = prices[startIdx].Close;
                double maxDrawdown = 0;

                for (var i = startIdx + 1; i <= endIdx; i++)
                {
                    if (prices[i].Close > peak)
                        peak = prices[i].Close;
                    else if (peak > 0)
                    {
                        var drawdown = (double)((peak - prices[i].Close) / peak);
                        if (drawdown > maxDrawdown)
                            maxDrawdown = drawdown;
                    }
                }

                if (maxDrawdown >= maxDrawdownThreshold)
                    excluded.Add(stockId);
            }

            result[monday] = excluded;
        }

        return result;
    }

    /// <summary>
    /// Loads SPY forward returns with skip-period horizons.
    /// </summary>
    internal async Task<Dictionary<DateOnly, SkipPeriodForwardPrices?>> LoadSpyForwardPricesForMondays(
        IReadOnlyList<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);

        var spyId = await db.Stocks
            .AsNoTracking()
            .Where(s => s.Symbol == "SPY")
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (spyId == 0) return mondays.ToDictionary(m => m, _ => (SkipPeriodForwardPrices?)null);

        var earliest = mondays[0].AddDays(-3);
        var latest = mondays[^1].AddDays(12 * 7 + 5);

        var prices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.StockId == spyId && p.Date >= earliest && p.Date <= latest)
            .OrderBy(p => p.Date)
            .Select(p => new { p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        var priceArray = prices.Select(p => (p.Date, p.Close)).ToArray();
        var result = new Dictionary<DateOnly, SkipPeriodForwardPrices?>();

        foreach (var monday in mondays)
        {
            var refIdx = BinarySearchLastOnOrBefore(priceArray, monday);
            if (refIdx < 0 || priceArray[refIdx].Close <= 0)
            {
                result[monday] = null;
                continue;
            }

            var refClose = priceArray[refIdx].Close;
            var i2w = BinarySearchFirstOnOrAfter(priceArray, monday.AddDays(14));
            var i3w = BinarySearchFirstOnOrAfter(priceArray, monday.AddDays(21));
            var i4w = BinarySearchFirstOnOrAfter(priceArray, monday.AddDays(28));
            var i8w = BinarySearchFirstOnOrAfter(priceArray, monday.AddDays(56));
            var i12w = BinarySearchFirstOnOrAfter(priceArray, monday.AddDays(84));

            double? return4w = i4w >= 0 ? (double)((priceArray[i4w].Close - refClose) / refClose) : null;
            double? return8w = i8w >= 0 ? (double)((priceArray[i8w].Close - refClose) / refClose) : null;
            double? return12w = i12w >= 0 ? (double)((priceArray[i12w].Close - refClose) / refClose) : null;
            double? skip2wTo8w = i2w >= 0 && i8w >= 0 && priceArray[i2w].Close > 0
                ? (double)((priceArray[i8w].Close - priceArray[i2w].Close) / priceArray[i2w].Close) : null;
            double? skip2wTo12w = i2w >= 0 && i12w >= 0 && priceArray[i2w].Close > 0
                ? (double)((priceArray[i12w].Close - priceArray[i2w].Close) / priceArray[i2w].Close) : null;
            double? skip3wTo12w = i3w >= 0 && i12w >= 0 && priceArray[i3w].Close > 0
                ? (double)((priceArray[i12w].Close - priceArray[i3w].Close) / priceArray[i3w].Close) : null;

            result[monday] = new SkipPeriodForwardPrices(
                ReferencePrice: refClose,
                Return4w: return4w,
                Return8w: return8w,
                Return12w: return12w,
                Return_Skip2w_to_8w: skip2wTo8w,
                Return_Skip2w_to_12w: skip2wTo12w,
                Return_Skip3w_to_12w: skip3wTo12w);
        }

        return result;
    }

    /// <summary>Returns index of first element with Date >= target, or -1 if none.</summary>
    private static int BinarySearchFirstOnOrAfter((DateOnly Date, decimal Close)[] prices, DateOnly target)
    {
        int lo = 0, hi = prices.Length - 1, result = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (prices[mid].Date >= target) { result = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        return result;
    }

    /// <summary>Returns index of last element with Date <= target, or -1 if none.</summary>
    private static int BinarySearchLastOnOrBefore((DateOnly Date, decimal Close)[] prices, DateOnly target)
    {
        int lo = 0, hi = prices.Length - 1, result = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (prices[mid].Date <= target) { result = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return result;
    }
}
