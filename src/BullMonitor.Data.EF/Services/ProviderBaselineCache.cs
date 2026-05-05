using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// In-memory cached lookup of the earliest provider snapshot per stock.
/// Each provider cache is loaded lazily on first access and held for 6 hours.
/// This data changes only when a brand-new stock receives its first-ever import.
/// </summary>
internal sealed class ProviderBaselineCache(
    IFactory<BullMonitorDbContext> DbContextFactory,
    IMemoryCache MemoryCache) : IProviderBaselineCache
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);

    public Task<Dictionary<int, TipRanksRating>> GetAllEarliestTipRanksAsync(CancellationToken cancellationToken)
        => GetOrCreateAsync("baseline:tipranks", async (db, token) =>
            await db.TipRanksRatings
                .AsNoTracking()
                .GroupBy(t => t.StockId)
                .Select(g => g.OrderBy(t => t.Date).First())
                .ToDictionaryAsync(t => t.StockId, token),
            cancellationToken);

    public Task<Dictionary<int, ZacksRating>> GetAllEarliestZacksAsync(CancellationToken cancellationToken)
        => GetOrCreateAsync("baseline:zacks", async (db, token) =>
            await db.ZacksSnapshots
                .AsNoTracking()
                .GroupBy(z => z.StockId)
                .Select(g => g.OrderBy(z => z.Date).First())
                .ToDictionaryAsync(z => z.StockId, token),
            cancellationToken);

    public Task<Dictionary<int, StockPrice>> GetAllEarliestPricesAsync(CancellationToken cancellationToken)
        => GetOrCreateAsync("baseline:prices", async (db, token) =>
            await db.StockPrices
                .AsNoTracking()
                .GroupBy(p => p.StockId)
                .Select(g => g.OrderBy(p => p.Date).First())
                .ToDictionaryAsync(p => p.StockId, token),
            cancellationToken);

    public Task<Dictionary<int, FmpRating>> GetAllEarliestFmpAsync(CancellationToken cancellationToken)
        => GetOrCreateAsync("baseline:fmp", async (db, token) =>
            await db.FmpRatings
                .AsNoTracking()
                .GroupBy(f => f.StockId)
                .Select(g => g.OrderBy(f => f.Date).First())
                .ToDictionaryAsync(f => f.StockId, token),
            cancellationToken);

    public Task<Dictionary<int, FinvizSnapshot>> GetAllEarliestFinvizAsync(CancellationToken cancellationToken)
        => GetOrCreateAsync("baseline:finviz", async (db, token) =>
            await db.FinvizSnapshots
                .AsNoTracking()
                .GroupBy(f => f.StockId)
                .Select(g => g.OrderBy(f => f.Date).First())
                .ToDictionaryAsync(f => f.StockId, token),
            cancellationToken);

    public void Invalidate()
    {
        MemoryCache.Remove("baseline:tipranks");
        MemoryCache.Remove("baseline:zacks");
        MemoryCache.Remove("baseline:prices");
        MemoryCache.Remove("baseline:fmp");
        MemoryCache.Remove("baseline:finviz");
    }

    private async Task<Dictionary<int, T>> GetOrCreateAsync<T>(
        string cacheKey,
        Func<BullMonitorDbContext, CancellationToken, Task<Dictionary<int, T>>> factory,
        CancellationToken cancellationToken)
    {
        return await MemoryCache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await DbContextFactory.Create(cancellationToken);
            return await factory(db, cancellationToken);
        }) ?? [];
    }
}
