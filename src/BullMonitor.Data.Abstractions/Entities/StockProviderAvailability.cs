using BullMonitor.Common.Enums;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Tracks whether a stock is known (and therefore requestable) by a specific mining provider.
/// Defaults to known; set <see cref="IsKnown"/> to <see langword="false"/> when the provider
/// returns a 404 or equivalent "not found" response.
/// </summary>
public class StockProviderAvailability
{
    public int Id { get; set; }

    public int StockId { get; set; }

    /// <summary>
    /// Which provider this record applies to.
    /// Stored as a string in the database; matches <c>IExternalDataProvider.GetProviderName()</c>.
    /// </summary>
    public ProviderName ProviderName { get; set; }

    /// <summary>
    /// Whether this stock is known by the provider and can be requested.
    /// Defaults to <see langword="true"/>; set to <see langword="false"/> on 404 / not-found responses.
    /// </summary>
    public bool IsKnown { get; set; } = true;

    /// <summary>
    /// The UTC timestamp of the last time the provider indicated the stock was unavailable.
    /// </summary>
    public DateTime? LastUnavailableAt { get; set; }

    /// <summary>
    /// The UTC timestamp of the last time a sync was successfully attempted for this stock,
    /// regardless of whether any new rows were actually inserted.
    /// Used to avoid re-fetching when the provider returned data that was already stored.
    /// </summary>
    public DateTime? LastSyncedAt { get; set; }

    public Stock Stock { get; set; } = null!;
}
