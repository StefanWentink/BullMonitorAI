using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.Seeders;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Services;

/// <summary>
/// Orchestrates database seeding by delegating to individual entity seeders.
/// </summary>
public sealed class DatabaseSeederService(
    IEntitySeeder<Currency> currencySeeder,
    IEntitySeeder<StockMarket> stockMarketSeeder,
    IEntitySeeder<Sector> sectorSeeder,
    IEntitySeeder<Industry> industrySeeder,
    StockSeeder stockSeeder,
    BenchmarkSeeder benchmarkSeeder,
    ILogger<DatabaseSeederService> logger) : IDatabaseSeederService
{

    public Task SeedCurrencies(CancellationToken cancellationToken)
        => currencySeeder.Seed(cancellationToken);

    public Task SeedExchanges(CancellationToken cancellationToken)
        => stockMarketSeeder.Seed(cancellationToken);

    public async Task SeedSectorsAndIndustries(CancellationToken cancellationToken)
    {
        await sectorSeeder.Seed(cancellationToken);
        await industrySeeder.Seed(cancellationToken);
    }

    public Task SeedStocks(CancellationToken cancellationToken)
        => stockSeeder.Seed(cancellationToken);

    public Task SeedBenchmarks(CancellationToken cancellationToken)
        => benchmarkSeeder.Seed(cancellationToken);

    public async Task SeedAll(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting full database seed...");

        await SeedCurrencies(cancellationToken);
        await SeedExchanges(cancellationToken);
        await SeedSectorsAndIndustries(cancellationToken);
        await SeedStocks(cancellationToken);
        await SeedBenchmarks(cancellationToken);

        logger.LogInformation("Full database seed completed successfully!");
    }
}
