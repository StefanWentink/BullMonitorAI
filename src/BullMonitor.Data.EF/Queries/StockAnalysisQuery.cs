using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.EF.Extensions;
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
            .ConvertAll(stock => stock.ToStockAnalysisData());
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

        var stock = await BuildIntervalQuery(
            query,
            lower,
            upper,
                analystCutoffOverride: lower.AddDays(-548), analystRatingsTake: 200,
                ratingHistoryLower: upper.AddDays(-180), zacksTake: 180, tipRanksTake: 180)
            .FirstOrDefaultAsync(cancellationToken);

        return stock?.ToStockAnalysisData();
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
            .Where(stockIds.ConstantContains<stockEntity, int>(s => s.Id));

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
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).Select(p => p.AdjustedClose > 0 ? p.AdjustedClose : p.Close).First() })
            .ToDictionaryAsync(x => x.StockId, x => (decimal?)x.Close, cancellationToken);

        var pricesLatest = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= latestLower && p.Date <= referenceDate)
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Close = g.OrderByDescending(p => p.Date).Select(p => p.AdjustedClose > 0 ? p.AdjustedClose : p.Close).First() })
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

    public async Task<List<(DateOnly Date, int StrongBuy, int Buy, int Hold, int Sell, int StrongSell)>> GetConsensusHistory(
        int stockId,
        DateOnly cutoff,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Long-history monthly consensus snapshots (stocks_extra.analysts.consensus.month.all[])
        var rawMonthly = await db.TipRanksConsensusSnapshots
            .AsNoTracking()
            .Where(s => s.StockId == stockId && !s.IsTopAnalysts && s.Date >= cutoff)
            .OrderBy(s => s.Date)
            .Select(s => new { s.Id, s.Date, s.StrongBuyCount, Buy = s.BuyCount, Hold = s.HoldCount, Sell = s.SellCount, s.StrongSellCount })
            .ToListAsync(cancellationToken);

        // Deduplicate by Date (keep highest Id per date) in memory
        var monthlySnapshots = rawMonthly
            .GroupBy(s => s.Date)
            .Select(g => g.OrderByDescending(s => s.Id).First())
            .OrderBy(s => s.Date)
            .ToList();

        // Weekly TipRanksRating snapshots — more frequent but no strong buy/sell split
        var weeklyRows = await db.TipRanksRatings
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

        // Merge: use monthly snapshots as base, fill gaps with weekly rating data
        var result = new List<(DateOnly Date, int StrongBuy, int Buy, int Hold, int Sell, int StrongSell)>();

        // Add monthly snapshots (have strong buy/sell breakdown)
        var monthlyDates = new HashSet<DateOnly>();
        foreach (var s in monthlySnapshots)
        {
            result.Add((s.Date, s.StrongBuyCount, s.Buy, s.Hold, s.Sell, s.StrongSellCount));
            monthlyDates.Add(s.Date);
        }

        // Add weekly rows that don't overlap with monthly dates (within 3 days tolerance)
        foreach (var r in weeklyRows)
        {
            if (!monthlyDates.Any(m => Math.Abs(m.DayNumber - r.Date.DayNumber) <= 3))
                result.Add((r.Date, 0, r.Buy, r.Hold, r.Sell, 0));
        }

        return result.Count > 0
            ? [.. result.OrderBy(r => r.Date)]
            : [];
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
        // EDGAR: 8 quarters + 6 annual filings ≈ 3.5 years. Cap at 6 years to cover 5-year CAGR.
        var edgarCutoff = upper.AddYears(-6);
        // Rating history lower bound: for detail views this is extended to load chart-friendly history.
        // For the bulk path (ratingHistoryLower == null), we use NO lower bound — load the most
        // recent N snapshots on or before the reference date. This prevents score instability
        // during backfill when no snapshot exists in the narrow staleness window.
        var ratingLower = ratingHistoryLower ?? DateOnly.MinValue;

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
                .Where(p => p.Date <= upper)
                .OrderByDescending(p => p.Date).Take(30))
            .Include(s => s.EarningsRecords
                .Where(e => e.FiscalYear >= 2022 && (e.Date == null || e.Date <= upper))
                .OrderByDescending(e => e.FiscalYear)
                .ThenByDescending(e => e.FiscalQuarter)
                .Take(16))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date >= hfCutoff && h.Date <= upper)
                .OrderByDescending(h => h.Date)
                .Take(20))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= optionsCutoff && o.Date <= upper)
                .OrderByDescending(o => o.Date)
                .Take(10))
            .Include(s => s.AnalystRatings
                .Where(ar => ar.Date >= analystCutoff && ar.Date <= upper)
                .OrderByDescending(ar => ar.Date).Take(analystRatingsTake))
            .Include(s => s.ShortInterests
                .Where(f => f.Date >= siCutoff && f.Date <= upper)
                .OrderByDescending(f => f.Date)
                .Take(2))
            .Include(s => s.InsiderTransactions
                .Where(i => i.Date >= insiderCutoff && i.Date <= upper)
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
                .Where(e => e.PeriodEnd >= edgarCutoff && e.PeriodEnd <= upper)
                .Where(e => e.PeriodStart <= upper)
                .Where(e => e.FiscalPeriod != null)
                .OrderByDescending(e => e.PeriodEnd)
                .Take(120)
                )
            .Include(s => s.FinvizSnapshots
                .Where(f => f.Date <= upper)
                .OrderByDescending(f => f.Date)
                .Take(5))
            .Include(s => s.InsiderMonthlySummaries
                .Where(m => m.Date >= lower && m.Date <= upper)
                .OrderByDescending(m => m.Date)
                .Take(6))
            .Include(s => s.QuarterlyRatios
                .OrderByDescending(q => q.FiscalYear)
                .ThenByDescending(q => q.FiscalPeriod)
                .Take(8))
            .Include(s => s.Kpis
                .Where(k => k.Date <= upper)
                .OrderByDescending(k => k.Date)
                .Take(50))
            .Include(s => s.Dividends
                .Where(d => d.Date <= upper)
                .OrderByDescending(d => d.Date)
                .Take(12))
            .Include(s => s.Buybacks
                .Where(b => b.Date <= upper)
                .OrderByDescending(b => b.Date)
                .Take(8))
            .Include(s => s.MediaCoverages
                .Where(m => m.Date >= lower && m.Date <= upper)
                .OrderByDescending(m => m.Date)
                .Take(10))
            .Include(s => s.BloggerPosts
                .Where(b => b.Date >= lower && b.Date <= upper)
                .OrderByDescending(b => b.Date)
                .Take(20));
    }

    public async Task<List<(
            string AnalystName,
            string? AnalystFirm,
            double? SuccessRate,
            double? AvgReturn,
            int TotalRatings,
            int RecentBuyCount,
            int StocksCount,
            DateOnly MostRecentDate)>> GetAnalystLeaderboardData(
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
                r.Stock.Symbol,
                r.Stock.Name,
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

    public async Task<List<(int StockId, string Symbol, string Name, string AnalystName, string? AnalystFirm,
        DateOnly RatingDate, string NewRating, string? Action,
        decimal? PriceTarget, decimal? PreviousPriceTarget,
        double? SuccessRate, double? AvgReturn)>> GetQualifyingAnalystRatings(
        DateOnly cutoff,
        double minSuccessRate,
        double minAvgReturn,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var rows = await db.TipRanksAnalystRatings
            .AsNoTracking()
            .Where(r => r.AnalystName != null
                     && r.Date >= cutoff
                     && r.NewRating != null
                     && r.AnalystSuccessRate != null
                     && r.AnalystAvgReturn != null
                     && r.AnalystSuccessRate >= minSuccessRate
                     && r.AnalystAvgReturn >= minAvgReturn)
            .Select(r => new
            {
                r.StockId,
                r.Stock.Symbol,
                r.Stock.Name,
                AnalystName = r.AnalystName!,
                r.AnalystFirm,
                RatingDate = r.Date,
                NewRating = r.NewRating!,
                r.Action,
                r.PriceTarget,
                r.PreviousPriceTarget,
                r.AnalystSuccessRate,
                r.AnalystAvgReturn,
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => (r.StockId, r.Symbol, r.Name, r.AnalystName, r.AnalystFirm,
                r.RatingDate, r.NewRating, r.Action,
                r.PriceTarget, r.PreviousPriceTarget,
                r.AnalystSuccessRate, r.AnalystAvgReturn))
            .ToList();
    }

    public async Task<Dictionary<(int StockId, DateOnly Date), decimal>> GetPricesNearDates(
        IReadOnlyCollection<(int StockId, DateOnly Date)> requests,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
            return [];

        await using var db = await DbContextFactory.Create(cancellationToken);

        // Build a window of ±3 days for each request
        var stockIds = requests.Select(r => r.StockId).Distinct().ToList();
        var minDate = requests.Min(r => r.Date).AddDays(-3);
        var maxDate = requests.Max(r => r.Date).AddDays(3);

        var prices = await db.StockPrices
            .AsNoTracking()
            .Where(stockIds.ConstantContains<BullMonitor.Data.Abstractions.Entities.StockPrice, int>(p => p.StockId))
            .Where(p => p.Date >= minDate && p.Date <= maxDate)
            .Select(p => new { p.StockId, p.Date, p.Close })
            .ToListAsync(cancellationToken);

        var pricesByStock = prices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).ToList());

        var result = new Dictionary<(int StockId, DateOnly Date), decimal>();

        foreach (var (stockId, date) in requests)
        {
            if (!pricesByStock.TryGetValue(stockId, out var stockPrices))
                continue;

            // Find closest price within ±3 days
            var closest = stockPrices
                .MinBy(p => Math.Abs(p.Date.DayNumber - date.DayNumber));

            if (closest is not null && Math.Abs(closest.Date.DayNumber - date.DayNumber) <= 3)
                result[(stockId, date)] = closest.Close;
        }

        return result;
    }

    public async Task<List<(int StockId, string Symbol, string Name, string? Sector,
        DateOnly WeekDate, int? SmartScore, byte? ZacksRank, decimal? Price)>> GetWeeklyRankingSnapshots(
        IReadOnlyList<DateOnly> mondays,
        CancellationToken cancellationToken)
    {
        if (mondays.Count == 0) return [];

        await using var db = await DbContextFactory.Create(cancellationToken);
        var earliest = mondays.Min().AddDays(-5);
        var latest = mondays.Max().AddDays(5);

        // Load all TipRanks snapshots in the date range
        var tipRanksRows = await db.TipRanksRatings
            .AsNoTracking()
            .Where(t => t.Date >= earliest && t.Date <= latest && t.SmartScore != null)
            .Select(t => new { t.StockId, t.Date, t.SmartScore })
            .ToListAsync(cancellationToken);

        // Load all Zacks snapshots in the date range
        var zacksRows = await db.ZacksSnapshots
            .AsNoTracking()
            .Where(z => z.Date >= earliest && z.Date <= latest && z.ZacksRank != null)
            .Select(z => new { z.StockId, z.Date, z.ZacksRank })
            .ToListAsync(cancellationToken);

        // Load closing prices near each Monday
        var priceRows = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= earliest && p.Date <= latest)
            .Select(p => new { p.StockId, p.Date, p.Close })
            .ToListAsync(cancellationToken);

        // Load active stocks with sector info
        var stocks = await db.Stocks
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new { s.Id, s.Symbol, s.Name, Sector = s.Industry.Sector.Name })
            .ToListAsync(cancellationToken);

        // For each Monday, find closest data point within ±3 days per stock
        var result = new List<(int, string, string, string?, DateOnly, int?, byte?, decimal?)>();

        var tipByStock = tipRanksRows.GroupBy(t => t.StockId).ToDictionary(g => g.Key, g => g.ToList());
        var zacksByStock = zacksRows.GroupBy(z => z.StockId).ToDictionary(g => g.Key, g => g.ToList());
        var pricesByStock = priceRows.GroupBy(p => p.StockId).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var stock in stocks)
        {
            var tipList = tipByStock.GetValueOrDefault(stock.Id);
            var zacksList = zacksByStock.GetValueOrDefault(stock.Id);
            var priceList = pricesByStock.GetValueOrDefault(stock.Id);

            foreach (var monday in mondays)
            {
                var smartScore = tipList?
                    .Where(t => Math.Abs(t.Date.DayNumber - monday.DayNumber) <= 3)
                    .MinBy(t => Math.Abs(t.Date.DayNumber - monday.DayNumber))
                    ?.SmartScore;

                var zacksRank = zacksList?
                    .Where(z => Math.Abs(z.Date.DayNumber - monday.DayNumber) <= 3)
                    .MinBy(z => Math.Abs(z.Date.DayNumber - monday.DayNumber))
                    ?.ZacksRank;

                var price = priceList?
                    .Where(p => Math.Abs(p.Date.DayNumber - monday.DayNumber) <= 3)
                    .MinBy(p => Math.Abs(p.Date.DayNumber - monday.DayNumber))
                    ?.Close;

                if (smartScore is not null || zacksRank is not null)
                    result.Add((stock.Id, stock.Symbol, stock.Name, (string?)stock.Sector, monday, smartScore, zacksRank, price));
            }
        }

        return result;
    }
}
