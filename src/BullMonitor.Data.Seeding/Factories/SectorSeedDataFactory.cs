using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.SeedData;

namespace BullMonitor.Data.Seeding.Factories;

/// <summary>
/// Factory for creating Sector seed data
/// </summary>
public sealed class SectorSeedDataFactory
    : ISeedDataFactory<Sector>
{
    public Task<List<Sector>> Create(CancellationToken cancellationToken)
    {
        var seedData = SectorSeedData.GetSectors();

        var sectors = seedData
            .Select(data => new Sector
            {
                Code = data.Code,
                Name = data.Name,
                Description = data.Description,
                DisplayOrder = data.DisplayOrder,
                IsActive = true
            })
            .ToList();

        return Task.FromResult(sectors);
    }
}

