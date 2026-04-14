using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.EntityFrameworkCore;
using stockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Loads the single latest rating snapshot and price per provider for active stocks within a staleness window.
/// Uses <c>AsSplitQuery()</c> so EF Core issues one focused SQL statement per <c>Include</c> collection
/// rather than a single JOIN that expands into a cartesian product of all collection rows.
/// With nine filtered includes (five snapshot + four time-series), the single-query path generated
/// result sets of thousands of rows per stock (Take(50) × Take(20) × Take(8) × …) which caused
/// SQL Server execution timeouts even for single-symbol requests.
/// Split-query mode keeps each round-trip simple, allows SQL Server to apply index seeks on each
/// table independently, and eliminates the ROW_NUMBER window-function overhead in the join tree.
/// </summary>
internal sealed class StockAnalysisQuery(
    IFactory<BullMonitorDbContext> DbContextFactory)
    : IStockAnalysisQuery
{
    public async Task<List<StockAnalysisData>> GetAllActiveWithLatestData(
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var (upper, lower) = ResolveCutoffs(referenceDate, stalenessCutoff);

        IQueryable<stockEntity> query = db
            .Stocks
            .AsNoTracking();

        var basicQuery = BuildIntervalQuery(query, lower, upper);

        var stocks = await basicQuery.ToListAsync(cancellationToken);

        return stocks
            .Select(stock => stock.ToStockAnalysisData())
            .ToList();
    }

    public async Task<StockAnalysisData?> GetWithLatestData(
        string symbol,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var (upper, lower) = ResolveCutoffs(referenceDate, stalenessCutoff);

        IQueryable<stockEntity> query = db
            .Stocks
            .AsNoTracking()
            .Where(stock => stock.Symbol == symbol);

        var stock = await BuildIntervalQuery(query, lower, upper)
            .FirstOrDefaultAsync(cancellationToken);

        return stock?.ToStockAnalysisData() ??
            throw new KeyNotFoundException($"Stock with symbol {symbol} not found.");
    }

    public async Task<StockAnalysisData?> GetWithLatestData(
        int stockId,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var (upper, lower) = ResolveCutoffs(referenceDate, stalenessCutoff);

        IQueryable<stockEntity> query = db
            .Stocks
            .AsNoTracking()
            .Where(stock => stock.Id == stockId);

        var stock = await BuildIntervalQuery(query, lower, upper)
            .FirstOrDefaultAsync(cancellationToken);

        return stock?.ToStockAnalysisData();
    }

    public async Task<List<StockAnalysisData>> GetAllActiveWithLatestData(
        DateOnly since,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        IQueryable<stockEntity> query = db
            .Stocks
            .AsNoTracking();

        var basicQuery = BuildSinceQuery(query, since.ToDateTime(TimeOnly.MinValue));

        var stocks = await basicQuery.ToListAsync(cancellationToken);

        return stocks
            .Select(stock => stock.ToStockAnalysisData())
            .ToList();
    }

    /// <summary>
    /// Returns two lookback price anchors for every active stock.
    /// <c>Price252d</c>: closing price in a ±10-day window around 252 trading days ago.
    /// <c>PriceLatest</c>: most recent closing price within the last 60 calendar days.
    /// Two separate window queries avoid a cross-join and let SQL Server use index seeks.
    /// </summary>
    public async Task<Dictionary<int, (decimal? Price252d, decimal? PriceLatest)>> GetPriceAnchors(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // 252 trading days ≈ 365 calendar days — use ±10 day window to find nearest trading session.
        var anchor252Lower = referenceDate.AddDays(-375).ToDateTime(TimeOnly.MinValue);
        var anchor252Upper = referenceDate.AddDays(-355).ToDateTime(TimeOnly.MinValue);

        // Most recent price within the last 60 calendar days (covers weekends, holidays, staleness).
        var latestLower = referenceDate.AddDays(-60).ToDateTime(TimeOnly.MinValue);
        var latestUpper = referenceDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var prices252 = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= anchor252Lower && p.Date <= anchor252Upper)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var pricesLatest = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= latestLower && p.Date < latestUpper)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var allIds = new HashSet<int>(prices252.Count + pricesLatest.Count);
        allIds.UnionWith(prices252.Keys);
        allIds.UnionWith(pricesLatest.Keys);

        var result = new Dictionary<int, (decimal? Price252d, decimal? PriceLatest)>(allIds.Count);
        foreach (var id in allIds)
        {
            prices252.TryGetValue(id, out var p252);
            pricesLatest.TryGetValue(id, out var pLatest);
            result[id] = (p252, pLatest);
        }

        return result;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Exclusive-upper / inclusive-lower DateTime boundaries for the staleness window.
    /// The exclusive upper bound is midnight the following day so records inserted with any
    /// time component on <paramref name="referenceDate"/> are included.
    /// </summary>
    private static (DateTime Upper, DateTime Lower) ResolveCutoffs(
        DateOnly referenceDate, DateOnly stalenessCutoff) =>
        (referenceDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
         stalenessCutoff.ToDateTime(TimeOnly.MinValue));

    private static IQueryable<stockEntity> BuildIntervalQuery(
        IQueryable<stockEntity> query,
        DateTime lower,
        DateTime upper)
    {
        // Time-series date cutoffs derived from the reference-date upper boundary.
        // EarningsRecords has no date cutoff: EPS beat streak needs the N most recent
        // quarters regardless of age.
        var hfCutoff = DateOnly.FromDateTime(upper).AddMonths(-18); // ~18 months, 6 quarterly 13F cycles
        var optionsCutoff = DateOnly.FromDateTime(upper).AddMonths(-1);  // 30 calendar days = ~20 trading sessions
        var analystCutoff = upper.AddMonths(-3);                          // ~90 days, matches PtRevisionWindowDays default

        return query
            .Where(s => s.IsActive)
            .AsSplitQuery()
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.SyncDate >= lower && z.SyncDate < upper)
                .OrderByDescending(z => z.SyncDate)
                .Take(1))
            .Include(s => s.TipRanksRatings
                .Where(t => t.RatingDate >= lower && t.RatingDate < upper)
                .OrderByDescending(t => t.RatingDate)
                .Take(1))
            .Include(s => s.Prices
                .Where(p => p.Date >= lower && p.Date < upper)
                .OrderByDescending(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.RatingDate >= lower && f.RatingDate < upper)
                .OrderByDescending(f => f.RatingDate)
                .Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.RatingDate >= lower && y.RatingDate < upper)
                .OrderByDescending(y => y.RatingDate)
                .Take(1))
            .Include(s => s.EarningsRecords
                .OrderByDescending(e => e.FiscalYear)
                .ThenByDescending(e => e.FiscalQuarter)
                .Take(8))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date >= hfCutoff)
                .OrderByDescending(h => h.Date))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= optionsCutoff)
                .OrderByDescending(o => o.Date))
            .Include(s => s.AnalystRatings
                .Where(ar => ar.RatingDate >= analystCutoff)
                .OrderByDescending(ar => ar.RatingDate).Take(50));
    }

    private static IQueryable<stockEntity> BuildSinceQuery(
        IQueryable<stockEntity> query,
        DateTime since)
    {
        // Time-series date cutoffs derived from the reference-date upper boundary.
        // EarningsRecords has no date cutoff: EPS beat streak needs the N most recent
        // quarters regardless of age.
        var hfCutoff = DateOnly.FromDateTime(since).AddMonths(-18); // ~18 months, 6 quarterly 13F cycles
        var optionsCutoff = DateOnly.FromDateTime(since).AddMonths(-1);  // 30 calendar days = ~20 trading sessions
        var analystCutoff = since.AddMonths(-3);                         // ~90 days, matches PtRevisionWindowDays default
        var from = DateOnly.FromDateTime(since);
        var quarter = (int)Math.Floor(((decimal)since.Month + 2) / 3);

        return query
            .Where(s => s.IsActive)
            .AsSplitQuery()
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.SyncDate >= since)
                .OrderBy(z => z.SyncDate)
                .Take(1))
            .Include(s => s.TipRanksRatings
                .Where(t => t.RatingDate >= since)
                .OrderBy(t => t.RatingDate)
                .Take(1))
            .Include(s => s.Prices
                .Where(p => p.Date >= since)
                .OrderBy(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.RatingDate >= since)
                .OrderBy(f => f.RatingDate)
                .Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.RatingDate >= since)
                .OrderBy(y => y.RatingDate)
                .Take(1))
            .Include(s => s.EarningsRecords
                .Where(h => h.FiscalYear <= since.Year && h.FiscalQuarter < quarter)
                .OrderBy(e => e.FiscalYear)
                .ThenByDescending(e => e.FiscalQuarter)
                .Take(8))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date >= hfCutoff && h.Date <= from)
                .OrderByDescending(h => h.Date))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= optionsCutoff && o.Date <= from)
                .OrderByDescending(o => o.Date))
            .Include(s => s.AnalystRatings
                .Where(ar => ar.RatingDate >= analystCutoff && ar.RatingDate <= since)
                .OrderByDescending(ar => ar.RatingDate).Take(50));
    }
}
