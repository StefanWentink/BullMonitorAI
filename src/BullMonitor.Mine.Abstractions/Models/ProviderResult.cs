using BullMonitor.Common.Enums;

namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Common base for all provider result wrappers.
/// Contains the metadata fields shared by every query result.
/// </summary>
public abstract class ProviderResult
{
    public required string Symbol { get; init; }
    public required ProviderName ProviderName { get; init; }
    public DateTimeOffset RetrievedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Raw JSON response from the provider, for diagnostics.</summary>
    public string? RawDataJson { get; init; }

    public bool IsSuccess { get; init; }
    public bool IsNotFound { get; init; }
    public string? ErrorMessage { get; init; }
}
