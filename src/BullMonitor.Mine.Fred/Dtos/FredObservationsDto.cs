using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Fred.Dtos;

internal sealed class FredObservationsDto
{
    [JsonPropertyName("observations")]
    public List<FredObservationDto>? Observations { get; init; }
}

internal sealed class FredObservationDto
{
    [JsonPropertyName("date")]
    public string? Date { get; init; }

    /// <summary>String value from FRED. "." means data is not available for this date.</summary>
    [JsonPropertyName("value")]
    public string? Value { get; init; }
}
