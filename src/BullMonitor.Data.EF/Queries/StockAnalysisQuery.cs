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

        var stock = await BuildIntervalQuery(query, lower, upper,
                analystCutoffOverride: lower.AddDays(-548), analystRatingsTake: 200,
                ratingHistoryLower: upper.AddDays(-180), zacksTake: 180, tipRanksTake: 180)
            .FirstOrDefaultAsync(cancellationToken);

        return stock is null
            ? throw new KeyNotFoundException($"Stock with symbol {symbol} not found.")
            : stock.ToStockAnalysisData();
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

        var stock = await BuildIntervalQuery(query, lower, upper,
                analystCutoffOverride: lower.AddDays(-548), analystRatingsTake: 200,
                ratingHistoryLower: upper.AddDays(-180), zacksTake: 180, tipRanksTake: 180)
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

        var basicQuery = BuildSinceQuery(query, since);

        var stocks = await basicQuery.ToListAsync(cancellationToken);

        return stocks
            .Select(stock => stock.ToStockAnalysisData())
            .ToList();
    }

    /// <summary>
    /// Returns <see cref="StockAnalysisData"/> for a targeted subset of active stocks by ID.
    /// Uses the same <see cref="BuildIntervalQuery"/> shape as <see cref="GetAllActiveWithLatestData"/>
    /// so scoring results are identical, but only the supplied stock IDs are loaded — reducing
    /// DB round-trips significantly when callers pre-screen candidates from a cached ranked list.
    /// </summary>
    public async Task<List<StockAnalysisData>> GetActiveByIdsWithLatestData(
        IReadOnlyCollection<int> stockIds,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken)
    {
        if (stockIds.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);
        var (upper, lower) = ResolveCutoffs(referenceDate, stalenessCutoff);

        IQueryable<stockEntity> query = db
            .Stocks
            .AsNoTracking()
            .Where(s => stockIds.Contains(s.Id));

        var stocks = await BuildIntervalQuery(query, lower, upper).ToListAsync(cancellationToken);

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
        var anchor252Lower = referenceDate.AddDays(-375);
        var anchor252Upper = referenceDate.AddDays(-355);

        // Most recent price within the last 60 calendar days (covers weekends, holidays, staleness).
        var latestLower = referenceDate.AddDays(-60);

        var prices252 = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= anchor252Lower && p.Date <= anchor252Upper)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var pricesLatest = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= latestLower && p.Date <= referenceDate)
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

    public async Task<List<(DateOnly Date, int Buy, int Hold, int Sell)>> GetConsensusHistory(
        int stockId,
        DateOnly cutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Prefer long-history weekly consensus snapshots (stocks_extra.analysts.consensus.month.all[])
        // which can span years. IsTopAnalysts == false = "all analysts" series.
        var snapshots = await db.TipRanksConsensusSnapshots
            .AsNoTracking()
            .Where(s => s.StockId == stockId && !s.IsTopAnalysts && s.Date >= cutoff)
            .OrderBy(s => s.Date)
            .Select(s => new { s.Date, Buy = s.BuyCount, Hold = s.HoldCount, Sell = s.SellCount })
            .ToListAsync(cancellationToken);

        if (snapshots.Count > 0)
            return snapshots.Select(s => (s.Date, s.Buy, s.Hold, s.Sell)).ToList();

        // Fallback: daily TipRanksRating snapshots (typically ≤ 90-day window)
        var rows = await db.TipRanksRatings
            .AsNoTracking()
            .Where(t => t.StockId == stockId && t.Date >= cutoff)
            .OrderBy(t => t.Date)
            .Select(t => new
            {
                t.Date,
                Buy = t.AnalystBuyCount ?? 0,
                Hold = t.AnalystHoldCount ?? 0,
                Sell = t.AnalystSellCount ?? 0,
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Date, r.Buy, r.Hold, r.Sell)).ToList();
    }

    /// <summary>
    /// Inclusive-upper / inclusive-lower DateOnly boundaries for the staleness window.
    /// </summary>
    private static (DateOnly Upper, DateOnly Lower) ResolveCutoffs(
        DateOnly referenceDate, DateOnly stalenessCutoff) =>
        (referenceDate, stalenessCutoff);

    private static IQueryable<stockEntity> BuildIntervalQuery(
        IQueryable<stockEntity> query,
        DateOnly lower,
        DateOnly upper,
        DateOnly? analystCutoffOverride = null,
        int analystRatingsTake = 50,
        DateOnly? ratingHistoryLower = null,
        int zacksTake = 7,
        int tipRanksTake = 7)
    {
        // Time-series date cutoffs derived from the reference-date upper boundary.
        // EarningsRecords has no date cutoff: EPS beat streak needs the N most recent
        // quarters regardless of age.
        var hfCutoff = upper.AddMonths(-18); // ~18 months, 6 quarterly 13F cycles
        var optionsCutoff = upper.AddMonths(-1);  // 30 calendar days = ~20 trading sessions
        // Detail view overrides to 18-month hard expiry so the PT chart series is populated
        // from the start of the price-history window; bulk list keeps the shorter 90-day window.
        var analystCutoff = analystCutoffOverride ?? upper.AddMonths(-3);
        var insiderCutoff = upper.AddDays(-90);   // 90-day SEC window for size-weighted scoring
        var svrCutoff = upper.AddDays(-45);       // ~30 trading days for SVR5/SVR20 computation
        var siCutoff = upper.AddDays(-60);        // FINRA SI is bi-weekly; 60 days covers 4 settlement cycles
        var consensusCutoff = upper.AddDays(-120); // ~4 months of weekly snapshots for ConsensusDrift
        // EDGAR: 8 quarters + 6 annual filings ≈ 3.5 years. Cap at 4 years to cover 5-year CAGR.
        var edgarCutoff = upper.AddYears(-6);
        // Rating history lower bound: for detail views this is extended to load chart-friendly history
        var ratingLower = ratingHistoryLower ?? lower;

        return query
            .Where(s => s.IsActive)
            .AsSplitQuery()
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.Date >= ratingLower && z.Date <= upper)
                .OrderByDescending(z => z.Date)
                .Take(zacksTake))
            .Include(s => s.TipRanksRatings
                .Where(t => t.Date >= ratingLower && t.Date <= upper)
                .OrderByDescending(t => t.Date)
                .Take(tipRanksTake))
            .Include(s => s.Prices
                .Where(p => p.Date >= lower && p.Date <= upper)
                .OrderByDescending(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.Date >= lower && f.Date <= upper)
                .OrderByDescending(f => f.Date)
                .Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.Date >= lower && y.Date <= upper)
                .OrderByDescending(y => y.Date)
                .Take(1))
            .Include(s => s.EarningsRecords
                .OrderByDescending(e => e.FiscalYear)
                .ThenByDescending(e => e.FiscalQuarter)
                .Take(8))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date >= hfCutoff)
                .OrderByDescending(h => h.Date)
                .Take(20))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= optionsCutoff)
                .OrderByDescending(o => o.Date)
                .Take(10))
            .Include(s => s.AnalystRatings
                .Where(ar => ar.Date >= analystCutoff)
                .OrderByDescending(ar => ar.Date).Take(analystRatingsTake))
            .Include(s => s.ShortInterests
                .Where(f => f.Date >= siCutoff)
                .OrderByDescending(f => f.Date)
                .Take(2))
            .Include(s => s.InsiderTransactions
                .Where(i => i.Date >= insiderCutoff)
                .OrderByDescending(i => i.Date)
                .Take(30))
            .Include(s => s.ShortVolumeDaily
                .Where(v => v.Date >= svrCutoff && v.Date <= upper)
                .OrderByDescending(v => v.Date)
                .Take(30))
            .Include(s => s.ConsensusSnapshots
                .Where(c => !c.IsTopAnalysts && c.Date >= consensusCutoff && c.Date <= upper)
                .OrderByDescending(c => c.Date)
                .Take(8))
            .Include(s => s.DrugPipelineEntries
                .OrderBy(d => d.Stage)
                .ThenBy(d => d.Name))
            .Include(s => s.EdgarFundamentals
                .Where(e => e.Date >= edgarCutoff)
                .OrderByDescending(e => e.PeriodEnd)
                .Take(120))
            .Include(s => s.FinvizSnapshots
                .Where(f => f.Date >= lower)
                .OrderByDescending(f => f.Date)
                .Take(1));
    }

    private static IQueryable<stockEntity> BuildSinceQuery(
        IQueryable<stockEntity> query,
        DateOnly since)
    {
        // Time-series date cutoffs derived from the reference-date upper boundary.
        // EarningsRecords has no date cutoff: EPS beat streak needs the N most recent
        // quarters regardless of age.
        var hfCutoff = since.AddMonths(-18); // ~18 months, 6 quarterly 13F cycles
        var optionsCutoff = since.AddMonths(-1);  // 30 calendar days = ~20 trading sessions
        var analystCutoff = since.AddMonths(-3);  // ~90 days, matches PtRevisionWindowDays default
        var insiderCutoff = since.AddDays(-90);   // 90-day SEC window for size-weighted scoring
        var svrCutoff = since.AddDays(-45);       // ~30 trading days for SVR5/SVR20 computation
        var consensusCutoff = since.AddDays(-120); // ~4 months of weekly snapshots for ConsensusDrift
        var edgarCutoff = since.AddYears(-6);

        return query
            .Where(s => s.IsActive)
            .AsSplitQuery()
            .Include(s => s.Industry).ThenInclude(i => i.Sector)
            .Include(s => s.StockMarket)
            .Include(s => s.Currency)
            .Include(s => s.ZacksRatings
                .Where(z => z.Date >= since)
                .OrderBy(z => z.Date)
                .Take(1))
            .Include(s => s.TipRanksRatings
                .Where(t => t.Date >= since)
                .OrderBy(t => t.Date)
                .Take(1))
            .Include(s => s.Prices
                .Where(p => p.Date >= since)
                .OrderBy(p => p.Date).Take(1))
            .Include(s => s.FmpRatings
                .Where(f => f.Date >= since)
                .OrderBy(f => f.Date)
                .Take(1))
            .Include(s => s.YahooRatings
                .Where(y => y.Date >= since)
                .OrderBy(y => y.Date)
                .Take(1))
            .Include(s => s.EarningsRecords
                .Where(h => h.Date == null || h.Date <= since)
                .OrderByDescending(e => e.FiscalYear)
                .ThenByDescending(e => e.FiscalQuarter)
                .Take(8))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date >= hfCutoff && h.Date <= since)
                .OrderByDescending(h => h.Date)
                .Take(20))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= optionsCutoff && o.Date <= since)
                .OrderByDescending(o => o.Date)
                .Take(10))
            .Include(s => s.AnalystRatings
                .Where(ar => ar.Date >= analystCutoff && ar.Date <= since)
                .OrderByDescending(ar => ar.Date).Take(50))
            .Include(s => s.ShortInterests
                .Where(f => f.Date <= since)
                .OrderByDescending(f => f.Date)
                .Take(2))
            .Include(s => s.InsiderTransactions
                .Where(i => i.Date >= insiderCutoff && i.Date <= since)
                .OrderByDescending(i => i.Date)
                .Take(30))
            .Include(s => s.ShortVolumeDaily
                .Where(v => v.Date >= svrCutoff && v.Date <= since)
                .OrderByDescending(v => v.Date)
                .Take(30))
            .Include(s => s.ConsensusSnapshots
                .Where(c => !c.IsTopAnalysts && c.Date >= consensusCutoff && c.Date <= since)
                .OrderByDescending(c => c.Date)
                .Take(8))
            .Include(s => s.EdgarFundamentals
                .Where(e => e.PeriodEnd >= edgarCutoff && e.PeriodEnd <= since)
                .OrderByDescending(e => e.PeriodEnd)
                .Take(120))
            .Include(s => s.FinvizSnapshots
                .Where(f => f.Date <= since)
                .OrderByDescending(f => f.Date)
                .Take(1));
    }

    public async Task<List<(string AnalystName, string? AnalystFirm, double? SuccessRate, double? AvgReturn, int TotalRatings, int RecentBuyCount, int StocksCount, DateOnly MostRecentDate)>> GetAnalystLeaderboardData(
        DateOnly recentCutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var rows = await db.TipRanksAnalystRatings
            .AsNoTracking()
            .Where(r => r.AnalystName != null)
            .GroupBy(r => new { r.AnalystName, r.AnalystFirm })
            .Select(g => new
            {
                g.Key.AnalystName,
                g.Key.AnalystFirm,
                SuccessRate = g.Max(r => r.AnalystSuccessRate),
                AvgReturn = g.Max(r => r.AnalystAvgReturn),
                TotalRatings = g.Count(),
                RecentBuyCount = g.Count(r =>
                    r.Date >= recentCutoff &&
                    r.NewRating != null &&
                    (r.NewRating.Contains("buy") || r.NewRating.Contains("Buy") ||
                     r.NewRating == "outperform" || r.NewRating == "Outperform" ||
                     r.NewRating == "overweight" || r.NewRating == "Overweight")),
                StocksCount = g.Select(r => r.StockId).Distinct().Count(),
                MostRecentDate = g.Max(r => r.Date),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => (r.AnalystName!, r.AnalystFirm, r.SuccessRate, r.AvgReturn,
                          r.TotalRatings, r.RecentBuyCount, r.StocksCount, r.MostRecentDate))
            .ToList();
    }

    public async Task<List<(string AnalystName, string Symbol, string Name, decimal? PriceTarget, decimal? PreviousPriceTarget, DateOnly RatingDate, string NewRating)>> GetAnalystRecentBuyPicks(
        DateOnly cutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var rows = await db.TipRanksAnalystRatings
            .AsNoTracking()
            .Where(r => r.AnalystName != null
                     && r.Date >= cutoff
                     && r.NewRating != null
                     && (r.NewRating.Contains("buy") || r.NewRating.Contains("Buy") ||
                         r.NewRating == "outperform" || r.NewRating == "Outperform" ||
                         r.NewRating == "overweight" || r.NewRating == "Overweight"))
            .Select(r => new
            {
                AnalystName = r.AnalystName!,
                Symbol = r.Stock.Symbol,
                Name = r.Stock.Name,
                r.PriceTarget,
                r.PreviousPriceTarget,
                RatingDate = r.Date,
                r.NewRating,
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => (r.AnalystName, r.Symbol, r.Name, r.PriceTarget, r.PreviousPriceTarget, r.RatingDate, r.NewRating!))
            .ToList();
    }
}
