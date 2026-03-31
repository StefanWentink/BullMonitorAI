using System.Text.Json.Serialization;

namespace BullMonitor.Mine.FinancialModelingPrep.Dtos;

/// <summary>
/// DTO for the FMP /stable/search-name endpoint response.
/// </summary>
internal sealed class FmpSearchNameDto
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("exchangeFullName")]
    public string? ExchangeFullName { get; set; }

    [JsonPropertyName("exchange")]
    public string? Exchange { get; set; }
}
