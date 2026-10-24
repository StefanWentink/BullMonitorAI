using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Data access for the leaf-level backtest. Loads <see cref="StockScoreHistory"/> snapshots
/// (with serialized breakdown JSONs) and forward prices from the real database.
/// </summary>
internal sealed class LeafBacktestQueryService(IFactory<BullMonitorDbContext> DbContextFactory)
{
    /// <summary>
    /// Loads all Monday <see cref="StockScoreHistory"/> snapshots in the given date range
    /// that have at least one breakdown JSON populated (i.e., v2 engine snapshots).
    /// Returns grouped by SnapshotDate for efficient iteration.
    /// </summary>
    internal async Task<Dictionary<DateOnly, List<StockScoreHistory>>> LoadMondaySnapshots(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Enumerate Mondays
        var mondays = new List<DateOnly>();
        var d = startDate;
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        while (d <= endDate)
        {
            mondays.Add(d);
            d = d.AddDays(7);
        }

        if (mondays.Count == 0) return [];

        // Load all snapshots for these Mondays (batch query).
        // Allow ±1 day tolerance for snapshots that were taken on Sunday/Tuesday.
        var firstMonday = mondays[0];
        var lastMonday = mondays[^1];

        // Exclude stocks that have any StockProviderAvailability record with IsKnown = false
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

        // Assign each snapshot to the nearest Monday
        var result = new Dictionary<DateOnly, List<StockScoreHistory>>();
        foreach (var monday in mondays)
            result[monday] = [];

        foreach (var snap in snapshots)
        {
            // Find the closest Monday (within ±1 day)
            var closest = mondays.MinBy(m => Math.Abs(m.DayNumber - snap.SnapshotDate.DayNumber));
            if (Math.Abs(closest.DayNumber - snap.SnapshotDate.DayNumber) <= 1)
                result[closest].Add(snap);
        }

        return result;
    }

    /// <summary>
    /// Loads forward prices for all stocks at multiple horizons (4w, 8w, 12w) relative to each Monday.
    /// Returns nested: referenceDate → stockId → <see cref="MultiHorizonForwardPrices"/>.
    /// </summary>
    internal async Task<Dictionary<DateOnly, Dictionary<int, MultiHorizonForwardPrices>>> LoadForwardPricesForMondays(
        IReadOnlyList<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);

        // Determine the full price window needed: earliest Monday to latest Monday + 12 weeks + buffer
        var earliest = mondays[0].AddDays(-3);
        var latest = mondays[^1].AddDays(12 * 7 + 5); // 12 weeks + buffer for weekends

        var allPrices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= earliest && p.Date <= latest)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        var byStock = allPrices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).ToList());

        var result = new Dictionary<DateOnly, Dictionary<int, MultiHorizonForwardPrices>>();

        foreach (var monday in mondays)
        {
            var dict = new Dictionary<int, MultiHorizonForwardPrices>();
            foreach (var (stockId, prices) in byStock)
            {
                var refPrice = prices.LastOrDefault(p => p.Date <= monday);
                if (refPrice is null || refPrice.Close <= 0) continue;

                var target4w = monday.AddDays(28);
                var target8w = monday.AddDays(56);
                var target12w = monday.AddDays(84);

                var price4w = prices.FirstOrDefault(p => p.Date >= target4w);
                var price8w = prices.FirstOrDefault(p => p.Date >= target8w);
                var price12w = prices.FirstOrDefault(p => p.Date >= target12w);

                dict[stockId] = new MultiHorizonForwardPrices(
                    ReferencePrice: refPrice.Close,
                    Return4w: price4w is not null ? (double)((price4w.Close - refPrice.Close) / refPrice.Close) : null,
                    Return8w: price8w is not null ? (double)((price8w.Close - refPrice.Close) / refPrice.Close) : null,
                    Return12w: price12w is not null ? (double)((price12w.Close - refPrice.Close) / refPrice.Close) : null);
            }
            result[monday] = dict;
        }

        return result;
    }

    /// <summary>
    /// Loads SPY forward returns for each Monday at 4w/8w/12w horizons.
    /// </summary>
    internal async Task<Dictionary<DateOnly, MultiHorizonForwardPrices?>> LoadSpyForwardPricesForMondays(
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

        if (spyId == 0) return mondays.ToDictionary(m => m, _ => (MultiHorizonForwardPrices?)null);

        var earliest = mondays[0].AddDays(-3);
        var latest = mondays[^1].AddDays(12 * 7 + 5);

        var prices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.StockId == spyId && p.Date >= earliest && p.Date <= latest)
            .OrderBy(p => p.Date)
            .Select(p => new { p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<DateOnly, MultiHorizonForwardPrices?>();

        foreach (var monday in mondays)
        {
            var refPrice = prices.LastOrDefault(p => p.Date <= monday);
            if (refPrice is null || refPrice.Close <= 0)
            {
                result[monday] = null;
                continue;
            }

            var target4w = monday.AddDays(28);
            var target8w = monday.AddDays(56);
            var target12w = monday.AddDays(84);

            var price4w = prices.FirstOrDefault(p => p.Date >= target4w);
            var price8w = prices.FirstOrDefault(p => p.Date >= target8w);
            var price12w = prices.FirstOrDefault(p => p.Date >= target12w);

            result[monday] = new MultiHorizonForwardPrices(
                ReferencePrice: refPrice.Close,
                Return4w: price4w is not null ? (double)((price4w.Close - refPrice.Close) / refPrice.Close) : null,
                Return8w: price8w is not null ? (double)((price8w.Close - refPrice.Close) / refPrice.Close) : null,
                Return12w: price12w is not null ? (double)((price12w.Close - refPrice.Close) / refPrice.Close) : null);
        }

        return result;
    }
}

/// <summary>
/// Forward returns at multiple horizons from a reference date.
/// </summary>
internal sealed record MultiHorizonForwardPrices(
    decimal ReferencePrice,
    double? Return4w,
    double? Return8w,
    double? Return12w);
