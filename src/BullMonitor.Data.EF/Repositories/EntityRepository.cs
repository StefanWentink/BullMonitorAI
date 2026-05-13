using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.EF.Repositories;

/// <summary>
/// Generic Entity Framework implementation of IEntityRepository for data modifications.
/// Uses factory pattern to create DbContext instances on demand.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityRepository<T>(
    IFactory<BullMonitorDbContext> DbContextFactory,
    ILogger<EntityRepository<T>> Logger)
    : IEntityRepository<T>
    where T : class
{
    public async Task<T> Insert(T value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        await using var dbContext = await DbContextFactory.Create(cancellationToken);

        await dbContext.Set<T>().AddAsync(value, cancellationToken);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            Logger.LogError(ex, "Insert<{Entity}> failed — {Inner}", typeof(T).Name, ex.InnerException?.Message ?? ex.Message);
            throw;
        }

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
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            Logger.LogError(ex, "Insert<{Entity}> ({Count} rows) failed — {Inner}",
                typeof(T).Name, value.Count, ex.InnerException?.Message ?? ex.Message);
            throw;
        }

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

    public async Task Delete(List<T> value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Count == 0)
            return;

        await using var dbContext = await DbContextFactory.Create(cancellationToken);
        dbContext.Set<T>().RemoveRange(value);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            Logger.LogError(ex, "Delete<{Entity}> ({Count} rows) failed — {Inner}",
                typeof(T).Name, value.Count, ex.InnerException?.Message ?? ex.Message);
            throw;
        }
    }
}
