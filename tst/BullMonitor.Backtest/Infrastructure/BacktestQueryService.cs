using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using BullMonitor.Data.EF;
using BullMonitor.Data.EF.Queries;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Loads <see cref="StockAnalysisData"/> as-of a historical reference date and forward prices
/// for measuring returns. Wraps <see cref="StockAnalysisQuery"/> for historical data loading
/// and adds forward-price lookups for return measurement.
/// </summary>
internal sealed class BacktestQueryService(IFactory<BullMonitorDbContext> DbContextFactory)
{
    private readonly Dictionary<DateOnly, Dictionary<int, ForwardPrices>> _forwardPriceCache = [];
    private readonly Dictionary<DateOnly, ForwardPrices?> _spyPriceCache = [];
    private Dictionary<int, (DateOnly Date, decimal Close)[]>? _allPrices;
    private int _spyStockId;

    /// <summary>
    /// Pre-loads all stock prices for the entire backtest window in a single DB query.
    /// Call once before <see cref="LoadForwardPrices"/> to eliminate per-week DB round-trips.
    /// </summary>
    internal async Task PreloadPrices(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var windowStart = startDate.AddDays(-3);
        var windowEnd = endDate.AddDays(37);

        var allPrices = await db.StockPrices
            .AsNoTracking()
            .Where(p => p.Date >= windowStart && p.Date <= windowEnd)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        _allPrices = allPrices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => (p.Date, p.Close)).ToArray());

        _spyStockId = await db.Stocks
            .AsNoTracking()
            .Where(s => s.Symbol == "SPY")
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
    /// <summary>
    /// Loads all active stocks with their latest data as-of <paramref name="referenceDate"/>,
    /// using a staleness window of <paramref name="stalenessDays"/> days.
    /// </summary>
    internal async Task<List<StockAnalysisData>> LoadUniverseAsOf(
        DateOnly referenceDate,
        int stalenessDays,
        CancellationToken cancellationToken)
    {
        var query = new StockAnalysisQuery(DbContextFactory);
        var cutoff = referenceDate.AddDays(-stalenessDays);
        var universe = await query.GetAllActiveWithLatestData(referenceDate, cutoff, cancellationToken);

        return universe.Select(data => ApplyEdgarFilingLag(data, referenceDate)).ToList();
    }

    /// <summary>Days after period end before a quarterly (10-Q) result is assumed public.</summary>
    internal const int QuarterlyFilingLagDays = 45;

    /// <summary>Days after period end before an annual (10-K) result is assumed public.</summary>
    internal const int AnnualFilingLagDays = 90;

    /// <summary>
    /// EDGAR rows carry the fiscal period end, not the filing date. Without a lag the backtest would
    /// "know" results weeks before they were published. Drops rows not yet public and recomputes metrics.
    /// </summary>
    internal static StockAnalysisData ApplyEdgarFilingLag(StockAnalysisData data, DateOnly referenceDate)
    {
        var rows = data.Stock.EdgarFundamentals;
        if (rows.Count == 0)
            return data;

        var visible = rows
            .Where(row => row.PeriodEnd.AddDays(row.FiscalPeriod == "FY" ? AnnualFilingLagDays : QuarterlyFilingLagDays) <= referenceDate)
            .ToList();

        return data with { EdgarMetrics = EdgarMetricsComputer.Compute(visible) };
    }

    /// <summary>
    /// Computes RS Rating percentile ranks for the universe as-of <paramref name="referenceDate"/>.
    /// Mirrors <c>StockAnalysisService.ComputeRelativeStrengthRatingsAsync</c> but without caching.
    /// </summary>
    internal async Task<Dictionary<int, double>> ComputeRsRatings(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var query = new StockAnalysisQuery(DbContextFactory);
        var anchors = await query.GetPriceAnchors(referenceDate, cancellationToken);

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

        return result;
    }

    /// <summary>
    /// Returns closing prices at reference date and at forward offsets (7d, 14d, 30d) for all stocks.
    /// Uses pre-loaded prices if available (via <see cref="PreloadPrices"/>), otherwise falls back to per-week DB query.
    /// </summary>
    internal async Task<Dictionary<int, ForwardPrices>> LoadForwardPrices(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        if (_forwardPriceCache.TryGetValue(referenceDate, out var cached))
            return cached;

        var result = _allPrices is not null
            ? ComputeForwardPricesFromCache(referenceDate)
            : await LoadForwardPricesFromDb(referenceDate, cancellationToken);

        _forwardPriceCache[referenceDate] = result;
        return result;
    }

    private Dictionary<int, ForwardPrices> ComputeForwardPricesFromCache(DateOnly referenceDate)
    {
        var result = new Dictionary<int, ForwardPrices>(_allPrices!.Count);

        foreach (var (stockId, prices) in _allPrices)
        {
            var refIdx = BinarySearchLastOnOrBefore(prices, referenceDate);
            if (refIdx < 0 || prices[refIdx].Close <= 0) continue;

            var refClose = prices[refIdx].Close;
            var refDate = prices[refIdx].Date;

            var i7 = BinarySearchFirstOnOrAfter(prices, referenceDate.AddDays(7));
            var i14 = BinarySearchFirstOnOrAfter(prices, referenceDate.AddDays(14));
            var i30 = BinarySearchFirstOnOrAfter(prices, referenceDate.AddDays(30));

            result[stockId] = new ForwardPrices(
                ReferencePrice: refClose,
                ReferenceDate: refDate,
                Price7d: i7 >= 0 ? prices[i7].Close : null,
                Date7d: i7 >= 0 ? prices[i7].Date : null,
                Price14d: i14 >= 0 ? prices[i14].Close : null,
                Date14d: i14 >= 0 ? prices[i14].Date : null,
                Price30d: i30 >= 0 ? prices[i30].Close : null,
                Date30d: i30 >= 0 ? prices[i30].Date : null,
                MinPrice30d: i30 >= 0 ? MinCloseBetween(prices, refIdx, i30) : null);
        }

        return result;
    }

    private static decimal MinCloseBetween((DateOnly Date, decimal Close)[] prices, int fromIndex, int toIndex)
    {
        var min = prices[fromIndex].Close;
        for (var i = fromIndex + 1; i <= toIndex; i++)
        {
            if (prices[i].Close > 0 && prices[i].Close < min) min = prices[i].Close;
        }

        return min;
    }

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

    private async Task<Dictionary<int, ForwardPrices>> LoadForwardPricesFromDb(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Load all prices from reference date to reference + 35 days (covers 30 trading days + buffer)
        var windowEnd = referenceDate.AddDays(37);
        var windowStart = referenceDate.AddDays(-3); // small lookback for reference price

        var allPrices = await db.StockPrices
            .Where(p => p.Date >= windowStart && p.Date <= windowEnd)
            .Select(p => new { p.StockId, p.Date, Close = p.AdjustedClose > 0 ? p.AdjustedClose : p.Close })
            .ToListAsync(cancellationToken);

        var byStock = allPrices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).ToList());

        var result = new Dictionary<int, ForwardPrices>(byStock.Count);

        foreach (var (stockId, prices) in byStock)
        {
            // Reference price: latest on or before reference date
            var refPrice = prices.LastOrDefault(p => p.Date <= referenceDate);
            if (refPrice is null) continue;

            // Forward prices: first available on or after target date
            var target7 = referenceDate.AddDays(7);
            var target14 = referenceDate.AddDays(14);
            var target30 = referenceDate.AddDays(30);

            var price7 = prices.FirstOrDefault(p => p.Date >= target7);
            var price14 = prices.FirstOrDefault(p => p.Date >= target14);
            var price30 = prices.FirstOrDefault(p => p.Date >= target30);

            result[stockId] = new ForwardPrices(
                ReferencePrice: refPrice.Close,
                ReferenceDate: refPrice.Date,
                Price7d: price7?.Close,
                Date7d: price7?.Date,
                Price14d: price14?.Close,
                Date14d: price14?.Date,
                Price30d: price30?.Close,
                Date30d: price30?.Date,
                MinPrice30d: price30 is null
                    ? null
                    : prices.Where(p => p.Date >= refPrice.Date && p.Date <= price30.Date && p.Close > 0).Min(p => p.Close));
        }

        return result;
    }

    /// <summary>
    /// Loads SPY (S&amp;P 500 ETF) forward prices for computing market-relative returns.
    /// Uses pre-loaded prices if available.
    /// </summary>
    internal async Task<ForwardPrices?> LoadSpyForwardPrices(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        if (_spyPriceCache.TryGetValue(referenceDate, out var cached))
            return cached;

        ForwardPrices? result;
        if (_allPrices is not null && _spyStockId > 0)
        {
            var allForward = ComputeForwardPricesFromCache(referenceDate);
            result = allForward.GetValueOrDefault(_spyStockId);
        }
        else
        {
            result = await LoadSpyForwardPricesFromDb(referenceDate, cancellationToken);
        }

        _spyPriceCache[referenceDate] = result;
        return result;
    }

    private async Task<ForwardPrices?> LoadSpyForwardPricesFromDb(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var spyStock = await db.Stocks
            .AsNoTracking()
            .Where(s => s.Symbol == "SPY")
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (spyStock == 0) return null;

        var prices = await LoadForwardPrices(referenceDate, cancellationToken);
        return prices.GetValueOrDefault(spyStock);
    }

    /// <summary>
    /// Loads per-pillar velocity slopes from StockScoreHistory for the 30-day window
    /// ending on <paramref name="referenceDate"/>. Returns a dict keyed by StockId.
    /// </summary>
    internal async Task<Dictionary<int, (double? RP, double? SM, double? CS, double? F, double? ScoreDelta30d)>> LoadVelocitiesAsOf(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var windowStart = referenceDate.AddDays(-35); // 5-week buffer for missed Mondays
        await using var db = await DbContextFactory.Create(cancellationToken);

        var rows = await db.StockScoreHistories
            .AsNoTracking()
            .Where(h => h.SnapshotDate >= windowStart && h.SnapshotDate <= referenceDate && h.FinalScore != null)
            .Select(h => new { h.StockId, h.SnapshotDate, h.FinalScore,
                h.RelativePositioningVelocity, h.SignalMomentumVelocity,
                h.CurrentSignalVelocity, h.FoundationVelocity })
            .ToListAsync(cancellationToken);

        // For each stock take the most recent snapshot (as-of referenceDate) for velocity values,
        // and compute ScoreDelta30d as the difference between latest and oldest available score.
        return rows
            .GroupBy(r => r.StockId)
            .Select(g =>
            {
                var ordered = g.OrderBy(r => r.SnapshotDate).ToList();
                var latest = ordered[^1];
                var oldest = ordered[0];
                var scoreDelta = ordered.Count >= 2
                    ? latest.FinalScore!.Value - oldest.FinalScore!.Value
                    : (double?)null;
                return (latest.StockId,
                    RP: latest.RelativePositioningVelocity,
                    SM: latest.SignalMomentumVelocity,
                    CS: latest.CurrentSignalVelocity,
                    F: latest.FoundationVelocity,
                    ScoreDelta30d: scoreDelta);
            })
            .ToDictionary(x => x.StockId, x => (x.RP, x.SM, x.CS, x.F, x.ScoreDelta30d));
    }

    /// <summary>
    /// Loads and scores the universe as-of <paramref name="referenceDate"/>.
    /// Used for signal discovery (enumerating the dimension tree).
    /// </summary>
    internal async Task<List<ScoredStock>> GetScoredUniverse(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var universe = await LoadUniverseAsOf(referenceDate, stalenessDays: 14, cancellationToken);
        var rsRatings = await ComputeRsRatings(referenceDate, cancellationToken);

        foreach (var data in universe)
        {
            if (rsRatings.TryGetValue(data.Stock.Id, out var rs))
                data.RsRating = rs;
        }

        return BacktestScoringService.ScoreUniverse(universe, referenceDate);
    }
}

/// <summary>
/// Closing prices at reference date and forward offsets for return measurement.
/// </summary>
internal sealed record ForwardPrices(
    decimal ReferencePrice,
    DateOnly ReferenceDate,
    decimal? Price7d,
    DateOnly? Date7d,
    decimal? Price14d,
    DateOnly? Date14d,
    decimal? Price30d,
    DateOnly? Date30d,
    decimal? MinPrice30d = null)
{
    /// <summary>Worst close inside the 30d holding period relative to entry (0 or negative).</summary>
    public double? MaxDrawdown30d => MinPrice30d.HasValue && ReferencePrice > 0
        ? Math.Min(0.0, (double)((MinPrice30d.Value - ReferencePrice) / ReferencePrice)) : null;

    public double? Return7d => Price7d.HasValue && ReferencePrice > 0
        ? (double)((Price7d.Value - ReferencePrice) / ReferencePrice) : null;

    public double? Return14d => Price14d.HasValue && ReferencePrice > 0
        ? (double)((Price14d.Value - ReferencePrice) / ReferencePrice) : null;

    public double? Return30d => Price30d.HasValue && ReferencePrice > 0
        ? (double)((Price30d.Value - ReferencePrice) / ReferencePrice) : null;
}
