using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Services;

public sealed class ProviderAvailabilityService(
        IEntityQuery<StockProviderAvailability> availabilityQuery,
        IEntityRepositoryService<StockProviderAvailability> availabilityRepository,
        IDateTimeProvider dateTimeProvider)
    : IProviderAvailabilityService
{
    public async Task<ProviderAvailabilityStatus> GetAvailability(
        int stockId,
        ProviderName provider,
        CancellationToken cancellationToken)
    {
        var record = await availabilityQuery
            .Single(
                a => a.StockId == stockId && a.ProviderName == provider,
                cancellationToken);

        return new ProviderAvailabilityStatus
        {
            Id = record?.Id,
            StockId = stockId,
            Provider = provider,
            IsKnown = record?.IsKnown ?? true,
            LastUnavailableAt = record?.LastUnavailableAt
        };
    }

    public async Task<IReadOnlyDictionary<int, ProviderAvailabilityStatus>> GetAllAvailabilities(
        ProviderName provider,
        CancellationToken cancellationToken)
    {
        var records = await availabilityQuery.Get(
            a => a.ProviderName == provider,
            cancellationToken);

        return records.ToDictionary(
            r => r.StockId,
            r => new ProviderAvailabilityStatus
            {
                Id = r.Id,
                StockId = r.StockId,
                Provider = provider,
                IsKnown = r.IsKnown,
                LastUnavailableAt = r.LastUnavailableAt
            });
    }

    public Task SetAvailability(
        ProviderAvailabilityStatus status,
        bool isAvailable,
        CancellationToken cancellationToken)
    {
        if (status.IsKnown == isAvailable) return Task.CompletedTask;

        if (status.Id is null)
        {
            return InsertAvailability(status, cancellationToken);
        }

        return UpdateAvailability(status, isAvailable, cancellationToken);
    }

    private async Task InsertAvailability(
        ProviderAvailabilityStatus status,
        CancellationToken cancellationToken) =>
        await availabilityRepository
            .Insert(new StockProviderAvailability
            {
                StockId = status.StockId,
                ProviderName = status.Provider,
                IsKnown = false, // When new it will always be => unavailable
                LastUnavailableAt = dateTimeProvider.UtcNow.UtcDateTime
            }, cancellationToken);

    public async Task UpdateAvailability(
        ProviderAvailabilityStatus status,
        bool isAvailable,
        CancellationToken cancellationToken) =>
            await availabilityRepository
                .Update(new StockProviderAvailability
                {
                    Id = status.Id.Value,
                    StockId = status.StockId,
                    ProviderName = status.Provider,
                    IsKnown = isAvailable,
                    LastUnavailableAt = isAvailable ? status.LastUnavailableAt : dateTimeProvider.UtcNow.UtcDateTime
                }, cancellationToken);
}

