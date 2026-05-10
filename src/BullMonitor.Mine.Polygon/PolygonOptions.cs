using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Polygon;

/// <summary>
/// Configuration for the Polygon.io market data API.
/// Bind from the <c>"Polygon"</c> configuration section.
/// Free tier: 5 requests/minute — default <see cref="MaxRequestsPerMinute"/> is 4 (safety margin).
/// </summary>
public sealed class PolygonOptions : IExternalDataProviderOptions
{
    public const string SectionName = "Polygon";

    /// <summary>Polygon.io API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Base URL for the Polygon REST API.</summary>
    public string BaseUrl { get; set; } = "https://api.polygon.io/";

    /// <inheritdoc />
    public int MaxRequestsPerMinute { get; set; } = 4;

    /// <inheritdoc />
    public int TimeoutSeconds { get; set; } = 30;

    /// <inheritdoc />
    public bool EnableRetry { get; set; } = true;

    /// <inheritdoc />
    public int MaxRetryAttempts { get; set; } = 2;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("Polygon BaseUrl must be configured.");
    }
}
