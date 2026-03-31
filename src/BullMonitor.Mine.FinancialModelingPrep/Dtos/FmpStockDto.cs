using System.Text.Json.Serialization;

namespace BullMonitor.Mine.FinancialModelingPrep.Dtos;

/// <summary>
/// Internal DTO for FMP stock list API response
/// </summary>
internal sealed class FmpStockDto
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("exchange")]
    public string? Exchange { get; set; }

    [JsonPropertyName("exchangeShortName")]
    public string? ExchangeShortName { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

/// <summary>
/// Extension methods for FmpStockDto
/// </summary>
internal static class FmpStockDtoExtensions
{
    private static readonly string[] ValidStockTypes = 
        ["stock", "common stock", "cs", "equity"];

    /// <summary>
    /// Validates if the stock type is a valid common stock type
    /// </summary>
    public static bool IsValidStockType(this FmpStockDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Type))
            return true; // Assume valid if type not specified

        return ValidStockTypes.Contains(dto.Type, StringComparer.OrdinalIgnoreCase);
    }
}
