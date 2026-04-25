namespace BullMonitor.Data.Seeding.Interfaces;

/// <summary>
/// Service to seed database with exchanges, sectors, industries, and stocks
/// </summary>
public interface IDatabaseSeederService
{
    Task SeedCurrencies(CancellationToken cancellationToken);
    Task SeedExchanges(CancellationToken cancellationToken);
    Task SeedSectorsAndIndustries(CancellationToken cancellationToken);
    Task SeedStocks(CancellationToken cancellationToken);
    Task SeedBenchmarks(CancellationToken cancellationToken);
    Task SeedAll(CancellationToken cancellationToken);
}
