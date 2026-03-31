using BullMonitor.Common.Extensions;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.EF.Factories;
using BullMonitor.Data.EF.Queries;
using BullMonitor.Data.EF.Repositories;
using BullMonitor.Data.EF.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Data.EF.Extensions;

public static class ServiceCollectionExtension
{
    public static IServiceCollection AddBullMonitorDbContext(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddBullMonitorCommon();
        services.AddSingleton<IFactory<BullMonitorDbContext>>(sp =>
            new BullMonitorDbContextFactory(configuration));

        services.AddSingleton(typeof(IEntityRepository<>), typeof(EntityRepository<>));
        services.AddSingleton(typeof(IEntityRepositoryService<>), typeof(EntityRepositoryService<>));
        services.AddSingleton(typeof(IEntityQuery<>), typeof(EntityQuery<>));

        // Default non-cached query service — overridden per type below for reference data
        services.AddSingleton(typeof(IEntityQueryService<>), typeof(EntityQueryService<>));

        // Cached query service for reference data (loaded once, served from memory)
        services.AddSingleton<IEntityQueryService<Currency>, EntityQueryCacheService<Currency>>();
        services.AddSingleton<IEntityQueryService<StockMarket>, EntityQueryCacheService<StockMarket>>();
        services.AddSingleton<IEntityQueryService<Sector>, EntityQueryCacheService<Sector>>();
        services.AddSingleton<IEntityQueryService<Industry>, EntityQueryCacheService<Industry>>();
        services.AddSingleton<IEntityQueryService<Stock>, EntityQueryCacheService<Stock>>();
        services.AddSingleton<IEntityQueryService<RatingSource>, EntityQueryCacheService<RatingSource>>();

        services.AddSingleton<IStockQuery, StockQuery>();
        services.AddSingleton<IStockPriceQuery, StockPriceQuery>();
        services.AddSingleton<IStockRatingQuery, StockRatingQuery>();
        services.AddSingleton<IRatingSourceQuery, RatingSourceQuery>();
        services.AddSingleton<ISnapshotQuery<ZacksSnapshot>, ZacksSnapshotQuery>();
        services.AddSingleton<ISnapshotQuery<TipRanksSnapshot>, TipRanksSnapshotQuery>();

        return services;
    }
}

