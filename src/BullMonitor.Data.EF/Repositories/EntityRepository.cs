using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Repositories;

/// <summary>
/// Generic Entity Framework implementation of IEntityRepository for data modifications.
/// Uses factory pattern to create DbContext instances on demand.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityRepository<T>(IFactory<BullMonitorDbContext> DbContextFactory)
    : IEntityRepository<T>
    where T : class
{
    public async Task<T> Insert(T value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        await using var dbContext = await DbContextFactory.Create(cancellationToken);

        await dbContext.Set<T>().AddAsync(value, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return value;
    }

    public async Task<List<T>> Insert(List<T> value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Count == 0)
        {
            return value;
        }

        await using var dbContext = await DbContextFactory.Create(cancellationToken);

        await dbContext.Set<T>().AddRangeAsync(value, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return value;
    }

    public async Task<T> Update(T value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        await using var dbContext = await DbContextFactory.Create(cancellationToken);

        dbContext.Set<T>().Update(value);
        await dbContext.SaveChangesAsync(cancellationToken);

        return value;
    }

    public async Task<List<T>> Update(List<T> value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Count == 0)
        {
            return value;
        }

        await using var dbContext = await DbContextFactory.Create(cancellationToken);

        dbContext.Set<T>().UpdateRange(value);
        await dbContext.SaveChangesAsync(cancellationToken);

        return value;
    }

    public async Task Delete(T value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);
        await using var dbContext = await DbContextFactory.Create(cancellationToken);
        dbContext.Set<T>().Remove(value);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
