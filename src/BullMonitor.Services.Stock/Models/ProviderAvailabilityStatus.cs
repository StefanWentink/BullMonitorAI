using BullMonitor.Common.Enums;

namespace BullMonitor.Services.Stock.Models;

/// <summary>
/// Snapshot of a stock's availability state at a specific provider as read from the database.
/// Pass back to <see cref="Interfaces.IProviderAvailabilityService.SetAvailability"/> to persist changes.
/// A <see langword="null"/> <see cref="Id"/> means no record exists yet; the service will insert on change.
/// </summary>
public record ProviderAvailabilityStatus
{
    public int? Id { get; init; }
    public required int StockId { get; init; }
    public required ProviderName Provider { get; init; }
    public bool IsKnown { get; init; } = true;
    public DateTime? LastUnavailableAt { get; init; }
    public DateTime? LastSyncedAt { get; init; }
}
