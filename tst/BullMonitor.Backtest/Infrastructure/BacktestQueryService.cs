using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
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
        return await query.GetAllActiveWithLatestData(referenceDate, cutoff, cancellationToken);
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
    /// Uses the closest trading day on or after the target date (handles weekends/holidays).
    /// </summary>
    internal async Task<Dictionary<int, ForwardPrices>> LoadForwardPrices(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        if (_forwardPriceCache.TryGetValue(referenceDate, out var cached))
            return cached;

        var result = await LoadForwardPricesFromDb(referenceDate, cancellationToken);
        _forwardPriceCache[referenceDate] = result;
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
            .Select(p => new { p.StockId, p.Date, p.Close })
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
                Date30d: price30?.Date);
        }

        return result;
    }

    /// <summary>
    /// Loads SPY (S&amp;P 500 ETF) forward prices for computing market-relative returns.
    /// </summary>
    internal async Task<ForwardPrices?> LoadSpyForwardPrices(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        if (_spyPriceCache.TryGetValue(referenceDate, out var cached))
            return cached;

        var result = await LoadSpyForwardPricesFromDb(referenceDate, cancellationToken);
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

        return BacktestScoringService.ScoreUniverse(universe, new StockAnalysisOptions());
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
    DateOnly? Date30d)
{
    public double? Return7d => Price7d.HasValue && ReferencePrice > 0
        ? (double)((Price7d.Value - ReferencePrice) / ReferencePrice) : null;

    public double? Return14d => Price14d.HasValue && ReferencePrice > 0
        ? (double)((Price14d.Value - ReferencePrice) / ReferencePrice) : null;

    public double? Return30d => Price30d.HasValue && ReferencePrice > 0
        ? (double)((Price30d.Value - ReferencePrice) / ReferencePrice) : null;
}
