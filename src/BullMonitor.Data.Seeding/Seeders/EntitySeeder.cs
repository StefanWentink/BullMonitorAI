using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

/// <summary>
/// Abstract base class for entity seeders.
/// Provides common seeding logic: check count, create entities, insert, log progress.
/// </summary>
/// <typeparam name="T">Entity type to seed</typeparam>
public abstract class EntitySeeder<T>(
    IEntityQueryService<T> query,
    IEntityRepositoryService<T> repository,
    ISeedDataFactory<T> seedDataFactory,
    ILogger<EntitySeeder<T>> logger) : IEntitySeeder<T>
    where T : class
{
    protected IEntityQueryService<T> Query => query;
    protected IEntityRepositoryService<T> Repository => repository;
    protected ISeedDataFactory<T> SeedDataFactory => seedDataFactory;
    protected ILogger<EntitySeeder<T>> Logger => logger;

    protected abstract string EntityName { get; }
    protected abstract string GetEntityDisplay(T entity);

    protected virtual Task OnBeforeSeed(CancellationToken cancellationToken) => Task.CompletedTask;
    protected virtual Task OnAfterSeed(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task Seed(CancellationToken cancellationToken)
    {
        Logger.LogInformation("Seeding {EntityName}...", EntityName);

        var existingCount = await Query.Count(null, cancellationToken);
        if (existingCount > 0)
        {
            Logger.LogInformation(
                "Skipping seeding: {Count} {EntityName} already exist in database",
                existingCount, EntityName);
            return;
        }

        await OnBeforeSeed(cancellationToken);

        var entities = await SeedDataFactory.Create(cancellationToken);

        await Repository.Insert(entities, cancellationToken);

        foreach (var entity in entities)
            Logger.LogInformation("Added {EntityName}: {Display}", EntityName, GetEntityDisplay(entity));

        var addedCount = entities.Count;

        await OnAfterSeed(cancellationToken);

        Logger.LogInformation("{EntityName} seeded successfully: {Count} added",
            EntityName, addedCount);
    }
}
