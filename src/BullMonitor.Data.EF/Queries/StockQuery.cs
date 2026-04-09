using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Loads the single latest rating snapshot and price per provider for active stocks within a staleness window.
/// Each filtered <c>Include</c> uses <c>OrderByDescending + Take(1)</c> so the database returns at most one
/// row per collection per stock, eliminating the cartesian-product concern without needing
/// <c>AsSplitQuery</c>.  EF Core translates <c>Take(1)</c> inside a filtered include to a
/// <c>ROW_NUMBER() OVER (PARTITION BY StockId …)</c> sub-query in single-query mode.
/// The in-memory <c>FirstOrDefault</c> is therefore a trivial O(1) pick.
/// </summary>
internal sealed class StockQuery(IFactory<BullMonitorDbContext> DbContextFactory)
    : IStockQuery
{
    public async Task<List<StockLatestPriceData>> GetAllActiveIncludingLatestPrice(
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        return await db
            .Stocks
            .Where(s => s.IsActive)
            .Select(x => new StockLatestPriceData()
            {
                Stock = x,
                LatestPrice = x.Prices.Max(x => x.Date)
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<StockLatestPriceData?> GetIncludingLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        return await db
            .Stocks
            .Where(s => s.Symbol == symbol)
            .Select(x => new StockLatestPriceData()
            {
                Stock = x,
                LatestPrice = x.Prices.Max(x => x.Date)
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
