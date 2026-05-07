namespace BullMonitor.Mine.Polygon;

/// <summary>
/// Configuration for the Polygon.io market data API.
/// Bind from the <c>"Polygon"</c> configuration section.
/// Free tier: 5 requests/minute, end-of-day data available after market close.
/// </summary>
public sealed class PolygonOptions
{
    public const string SectionName = "Polygon";

    /// <summary>Polygon.io API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Base URL for the Polygon REST API.</summary>
    public string BaseUrl { get; set; } = "https://api.polygon.io/";
}
