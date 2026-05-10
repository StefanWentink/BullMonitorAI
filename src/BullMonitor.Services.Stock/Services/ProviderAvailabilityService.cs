using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Services.Stock.Services;

internal sealed class ProviderAvailabilityService(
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
        var command = new QueryCommand<StockProviderAvailability>();
        command.AddCondition(a => a.StockId == stockId && a.ProviderName == provider);
        var record = await availabilityQuery.Single(command, cancellationToken);

        return new ProviderAvailabilityStatus
        {
            Id = record?.Id,
            StockId = stockId,
            Provider = provider,
            IsKnown = record?.IsKnown ?? true,
            LastUnavailableAt = record?.LastUnavailableAt,
            LastSyncedAt = record?.LastSyncedAt
        };
    }

    public async Task<IReadOnlyDictionary<int, ProviderAvailabilityStatus>> GetAllAvailabilities(
        ProviderName provider,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockProviderAvailability>();
        command.AddCondition(a => a.ProviderName == provider);
        var records = await availabilityQuery.Get(command, cancellationToken);

        return records.ToDictionary(
            r => r.StockId,
            r => new ProviderAvailabilityStatus
            {
                Id = r.Id,
                StockId = r.StockId,
                Provider = provider,
                IsKnown = r.IsKnown,
                LastUnavailableAt = r.LastUnavailableAt,
                LastSyncedAt = r.LastSyncedAt
            });
    }

    public Task SetAvailability(
        ProviderAvailabilityStatus status,
        bool isAvailable,
        CancellationToken cancellationToken)
    {
        if (isAvailable)
        {
            // Always persist a successful sync so LastSyncedAt is updated even when
            // no new data rows were written (delta = 0 but the check was made).
            return status.Id is null
                ? InsertAvailability(status, available: true, cancellationToken)
                : UpdateAvailability(status, isAvailable: true, cancellationToken);
        }

        // Unavailable path: only write when the state actually changes.
        if (status.IsKnown is false) return Task.CompletedTask;

        return status.Id is null
            ? InsertAvailability(status, available: false, cancellationToken)
            : UpdateAvailability(status, isAvailable: false, cancellationToken);
    }

    private async Task InsertAvailability(
        ProviderAvailabilityStatus status,
        bool available,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow.UtcDateTime;
        try
        {
            await availabilityRepository
                .Insert(new StockProviderAvailability
                {
                    StockId          = status.StockId,
                    ProviderName     = status.Provider,
                    IsKnown          = available,
                    LastUnavailableAt = available ? null : now,
                    LastSyncedAt     = available ? now : null,
                }, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
                                        || ex.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true)
        {
            // Concurrent sync already inserted the row — fetch the real record and update it.
            var existing = await GetAvailability(status.StockId, status.Provider, cancellationToken);
            if (existing.Id is not null)
                await UpdateAvailability(existing, available, cancellationToken);
        }
    }

    public async Task UpdateAvailability(
        ProviderAvailabilityStatus status,
        bool isAvailable,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow.UtcDateTime;
        await availabilityRepository
            .Update(new StockProviderAvailability
            {
                Id               = status.Id!.Value,
                StockId          = status.StockId,
                ProviderName     = status.Provider,
                IsKnown          = isAvailable,
                LastUnavailableAt = isAvailable ? status.LastUnavailableAt : now,
                LastSyncedAt     = isAvailable ? now : status.LastSyncedAt,
            }, cancellationToken);
    }
}

