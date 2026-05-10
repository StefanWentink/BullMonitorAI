using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.SeedData;

namespace BullMonitor.Data.Seeding.Factories;

/// <summary>
/// Factory for creating Industry seed data
/// Requires sectors to be seeded first to resolve SectorId foreign keys
/// </summary>
public sealed class IndustrySeedDataFactory(IEntityQueryService<Sector> sectorQuery)
    : ISeedDataFactory<Industry>
{
    public async Task<List<Industry>> Create(CancellationToken cancellationToken)
    {
        var seedData = IndustrySeedData.GetIndustries();
        var sectors = await sectorQuery.Get(new QueryCommand<Sector>(), cancellationToken);
        var sectorMap = sectors.ToDictionary(s => s.Code, s => s.Id);

        var industries = new List<Industry>();

        foreach (var data in seedData)
        {
            if (!sectorMap.TryGetValue(data.SectorCode, out var sectorId))
                continue; // Skip if sector not found

            industries.Add(new Industry
            {
                Code = data.Code,
                Name = data.Name,
                Description = data.Description,
                DisplayOrder = data.DisplayOrder,
                SectorId = sectorId,
                IsActive = true
            });
        }

        return industries;
    }
}

