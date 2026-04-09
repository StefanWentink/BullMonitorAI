using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.EntityFrameworkCore;
using stockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Loads the single latest rating snapshot and price per provider for active stocks within a staleness window.
/// Each filtered <c>Include</c> uses <c>OrderByDescending + Take(1)</c> so the database returns at most one
/// row per collection per stock, eliminating the cartesian-product concern without needing
/// <c>AsSplitQuery</c>.  EF Core translates <c>Take(1)</c> inside a filtered include to a
/// <c>ROW_NUMBER() OVER (PARTITION BY StockId …)</c> sub-query in single-query mode.
/// The in-memory <c>FirstOrDefault</c> is therefore a trivial O(1) pick.
/// </summary>
internal sealed class StockAnalysisQuery(IFactory<BullMonitorDbContext> DbContextFactory) : IStockAnalysisQuery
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

        var basicQuery = BuildQuery(query, lower, upper);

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

        var stock = await BuildQuery(query, lower, upper)
            .FirstOrDefaultAsync(cancellationToken);

        return stock?.ToStockAnalysisData() ??
            throw new KeyNotFoundException($"Stock with symbol {symbol} not found.");
    }

    /// <summary>
    /// Returns closing prices at two lookback anchors for every active stock:
    /// 252-trading-day (~1yr, ±10 calendar days) and 63-trading-day (~3mo, ±10 calendar days).
    /// Two separate window queries are executed so EF Core generates efficient
    /// GROUP BY / ROW_NUMBER window functions rather than a cross-join.
    /// </summary>
    public async Task<Dictionary<int, (decimal? Price252d, decimal? Price63d)>> GetPriceAnchors(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // 252 trading days ≈ 365 calendar days — use ±10 day window to find the nearest trading session.
        var anchor252Lower = referenceDate.AddDays(-375).ToDateTime(TimeOnly.MinValue);
        var anchor252Upper = referenceDate.AddDays(-355).ToDateTime(TimeOnly.MinValue);

        // 63 trading days ≈ 91 calendar days.
        var anchor63Lower = referenceDate.AddDays(-101).ToDateTime(TimeOnly.MinValue);
        var anchor63Upper = referenceDate.AddDays(-81).ToDateTime(TimeOnly.MinValue);

        var prices252 = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= anchor252Lower && p.Date <= anchor252Upper)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var prices63 = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= anchor63Lower && p.Date <= anchor63Upper)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var allIds = new HashSet<int>(prices252.Count + prices63.Count);
        allIds.UnionWith(prices252.Keys);
        allIds.UnionWith(prices63.Keys);

        var result = new Dictionary<int, (decimal? Price252d, decimal? Price63d)>(allIds.Count);
        foreach (var id in allIds)
        {
            prices252.TryGetValue(id, out var p252);
            prices63.TryGetValue(id, out var p63);
            result[id] = (p252, p63);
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

    private static IQueryable<stockEntity> BuildQuery(
        IQueryable<stockEntity> query,
        DateTime lower,
        DateTime upper)
    {
        return query
            .Where(s => s.IsActive)
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.SyncDate >= lower && z.SyncDate < upper)
                .OrderByDescending(z => z.SyncDate).Take(1))
            .Include(s => s.TipRanksRatings
                .Where(t => t.RatingDate >= lower && t.RatingDate < upper)
                .OrderByDescending(t => t.RatingDate).Take(1))
            .Include(s => s.Prices
                .Where(p => p.Date >= lower && p.Date < upper)
                .OrderByDescending(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.RatingDate >= lower && f.RatingDate < upper)
                .OrderByDescending(f => f.RatingDate).Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.RatingDate >= lower && y.RatingDate < upper)
                .OrderByDescending(y => y.RatingDate).Take(1));
    }
}


/// <summary>
/// Loads the single latest rating snapshot and price per provider for active stocks within a staleness window.
/// Each filtered <c>Include</c> uses <c>OrderByDescending + Take(1)</c> so the database returns at most one
/// row per collection per stock, eliminating the cartesian-product concern without needing
/// <c>AsSplitQuery</c>.  EF Core translates <c>Take(1)</c> inside a filtered include to a
/// <c>ROW_NUMBER() OVER (PARTITION BY StockId …)</c> sub-query in single-query mode.
/// The in-memory <c>FirstOrDefault</c> is therefore a trivial O(1) pick.
/// </summary>
internal sealed class StockAnalysisQuery(IFactory<BullMonitorDbContext> DbContextFactory) : IStockAnalysisQuery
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

        var basicQuery = BuildQuery(query, lower, upper);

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

        var stock = await BuildQuery(query, lower, upper)
            .FirstOrDefaultAsync(cancellationToken);

        return stock?.ToStockAnalysisData() ??
            throw new KeyNotFoundException($"Stock with symbol {symbol} not found.");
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

    private static IQueryable<stockEntity> BuildQuery(
        IQueryable<stockEntity> query,
        DateTime lower,
        DateTime upper)
    {
        return query
            .Where(s => s.IsActive)
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.SyncDate >= lower && z.SyncDate < upper)
                .OrderByDescending(z => z.SyncDate).Take(1))
            .Include(s => s.TipRanksRatings
                .Where(t => t.RatingDate >= lower && t.RatingDate < upper)
                .OrderByDescending(t => t.RatingDate).Take(1))
            .Include(s => s.Prices
                .Where(p => p.Date >= lower && p.Date < upper)
                .OrderByDescending(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.RatingDate >= lower && f.RatingDate < upper)
                .OrderByDescending(f => f.RatingDate).Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.RatingDate >= lower && y.RatingDate < upper)
                .OrderByDescending(y => y.RatingDate).Take(1));
    }
}
