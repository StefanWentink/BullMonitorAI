using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

public sealed class IndustrySeeder(
    IEntityQueryService<Industry> query,
    IEntityRepositoryService<Industry> repository,
    ISeedDataFactory<Industry> seedDataFactory,
    ILogger<IndustrySeeder> logger)
    : EntitySeeder<Industry>(query, repository, seedDataFactory, logger)
{
    protected override string EntityName => "industries";
    protected override string GetEntityDisplay(Industry entity)
        => $"{entity.Code} - {entity.Name}";
}
