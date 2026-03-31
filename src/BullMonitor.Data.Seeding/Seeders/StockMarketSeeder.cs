using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

public sealed class StockMarketSeeder(
    IEntityQueryService<StockMarket> query,
    IEntityRepositoryService<StockMarket> repository,
    ISeedDataFactory<StockMarket> seedDataFactory,
    ILogger<StockMarketSeeder> logger)
    : EntitySeeder<StockMarket>(query, repository, seedDataFactory, logger)
{
    protected override string EntityName => "stock exchanges";
    protected override string GetEntityDisplay(StockMarket entity)
        => $"{entity.Code} - {entity.Name}";
}
