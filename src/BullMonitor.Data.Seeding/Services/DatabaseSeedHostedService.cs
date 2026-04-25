using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Seeding.Services;

public sealed class DatabaseSeedHostedService(
    IDatabaseSeederService seeder,
    ILogger<DatabaseSeedHostedService> logger,
    IOptions<DatabaseSeedOptions> options) : BackgroundService
{
    private readonly DatabaseSeedOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.SeedOnStartup)
        {
            logger.LogInformation("Database seeding disabled. Set SeedOnStartup=true to enable.");
            return;
        }

        logger.LogInformation("Database seed service starting...");

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            var independentTasks = new List<Task>
            {
                seeder.SeedCurrencies(stoppingToken)
            };

            if (_options.SeedExchanges)
                independentTasks.Add(seeder.SeedExchanges(stoppingToken));

            if (_options.SeedSectorsAndIndustries)
                independentTasks.Add(seeder.SeedSectorsAndIndustries(stoppingToken));

            await Task.WhenAll(independentTasks);

            if (_options.SeedStocks)
                await seeder.SeedStocks(stoppingToken);

            if (_options.SeedBenchmarks)
                await seeder.SeedBenchmarks(stoppingToken);

            logger.LogInformation("Database seed service completed successfully");
        }
        catch (OperationCanceledException operationCanceledException)
        {
            logger.LogWarning(operationCanceledException, "Database seed service was canceled");
        }
    }
}

public sealed class DatabaseSeedOptions
{
    public bool SeedOnStartup { get; set; }
    public bool SeedExchanges { get; set; } = true;
    public bool SeedSectorsAndIndustries { get; set; } = true;
    public bool SeedStocks { get; set; } = true;
    public bool SeedBenchmarks { get; set; } = true;
    public HashSet<string> ExchangesToSeed { get; set; } = [];
}
