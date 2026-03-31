using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

public sealed class SectorSeeder(
    IEntityQueryService<Sector> query,
    IEntityRepositoryService<Sector> repository,
    ISeedDataFactory<Sector> seedDataFactory,
    ILogger<SectorSeeder> logger)
    : EntitySeeder<Sector>(query, repository, seedDataFactory, logger)
{
    protected override string EntityName => "sectors";
    protected override string GetEntityDisplay(Sector entity)
        => $"{entity.Code} - {entity.Name}";
}
