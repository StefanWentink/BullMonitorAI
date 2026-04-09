using System.Text.Json.Serialization;

namespace BullMonitor.Api.Contracts;

internal record OpenErApiResponse(
    [property: JsonPropertyName("base_code")] string BaseCode,
    [property: JsonPropertyName("rates")] Dictionary<string, decimal> Rates,
    [property: JsonPropertyName("time_last_update_utc")] string TimeLastUpdateUtc);
