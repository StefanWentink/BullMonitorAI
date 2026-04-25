using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Seeding.Factories;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.Mappers;
using BullMonitor.Data.Seeding.Providers;
using BullMonitor.Data.Seeding.Seeders;
using BullMonitor.Data.Seeding.Services;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Seeding.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDatabaseSeeding(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<DatabaseSeedOptions>(
            configuration.GetSection("DatabaseSeed"));

        // Register seed data factories
        services.AddSingleton<ISeedDataFactory<Currency>, CurrencySeedDataFactory>();
        services.AddSingleton<ISeedDataFactory<Sector>, SectorSeedDataFactory>();
        services.AddSingleton<ISeedDataFactory<Industry>, IndustrySeedDataFactory>();
        services.AddSingleton<ISeedDataFactory<StockMarket>, StockMarketSeedDataFactory>();

        // Register entity seeders via interface for proper DIP
        services.AddSingleton<IEntitySeeder<Currency>, CurrencySeeder>();
        services.AddSingleton<IEntitySeeder<Sector>, SectorSeeder>();
        services.AddSingleton<IEntitySeeder<Industry>, IndustrySeeder>();
        services.AddSingleton<IEntitySeeder<StockMarket>, StockMarketSeeder>();

        // Stock seeder is special - uses embedded local seed files, not the FMP API
        services.AddSingleton<IStockIndustryMapper, StockIndustryMapper>();
        services.AddSingleton<IStockListProvider, LocalStockListProvider>();
        services.AddSingleton<StockSeeder>();

        // Benchmark seeder seeds SPY + SPDR sector ETFs so the price-import pipeline
        // can fetch their history — required by ML Groups 1/2/3.
        services.AddSingleton<BenchmarkSeeder>();

        // Register orchestrator and hosted service
        services.AddSingleton<IDatabaseSeederService, DatabaseSeederService>();
        services.AddHostedService<DatabaseSeedHostedService>();

        return services;
    }
}
