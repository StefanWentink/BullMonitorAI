using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

public sealed class CurrencySeeder(
    IEntityQueryService<Currency> query,
    IEntityRepositoryService<Currency> repository,
    ISeedDataFactory<Currency> seedDataFactory,
    ILogger<CurrencySeeder> logger)
    : EntitySeeder<Currency>(query, repository, seedDataFactory, logger)
{
    protected override string EntityName => "currencies";
    protected override string GetEntityDisplay(Currency entity)
        => $"{entity.Code} - {entity.Name} ({entity.Symbol})";
}
