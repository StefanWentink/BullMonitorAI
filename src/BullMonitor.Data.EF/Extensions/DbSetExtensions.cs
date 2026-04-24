using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Extensions;

public static class DbSetExtensions
{
    public static async Task<Dictionary<int, List<T>>> GetDictionary<T>(
        this DbSet<T> dbSet,
        DateOnly from,
        DateOnly until,
        CancellationToken cancellationToken)
    where T : class, IStockDateEntity
        => await dbSet
                    .AsNoTracking()
                    .Where(t => t.Date >= from && t.Date <= until)
                    .GroupBy(r => r.StockId)
                    .ToDictionaryAsync(g => g.Key, g => g.ToList(), cancellationToken);

    public static async Task<Dictionary<int, List<T>>> GetDictionaryUntil<T>(
        this DbSet<T> dbSet,
        DateOnly until,
        CancellationToken cancellationToken)
    where T : class, IStockDateEntity
        => await dbSet
                    .AsNoTracking()
                    .Where(t => t.Date <= until)
                    .GroupBy(r => r.StockId)
                    .ToDictionaryAsync(g => g.Key, g => g.ToList(), cancellationToken);
}
