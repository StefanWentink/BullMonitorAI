using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Finra.Dtos;

/// <summary>
/// Represents one row from the FINRA <c>consolidatedShortInterest</c> dataset.
/// Field names match the API response exactly (camelCase).
/// </summary>
internal sealed class FinraShortInterestRecordDto
{
    [JsonPropertyName("symbolCode")]
    public string? SymbolCode { get; set; }

    /// <summary>ISO date string, e.g. "2025-06-15".</summary>
    [JsonPropertyName("settlementDate")]
    public string? SettlementDate { get; set; }

    /// <summary>YYYYMMDD integer stored as a string, e.g. "20250615". Used for range filtering.</summary>
    [JsonPropertyName("accountingYearMonthNumber")]
    public string? AccountingYearMonthNumber { get; set; }

    [JsonPropertyName("currentShortPositionQuantity")]
    public long? CurrentShortPositionQuantity { get; set; }

    [JsonPropertyName("previousShortPositionQuantity")]
    public long? PreviousShortPositionQuantity { get; set; }

    [JsonPropertyName("averageDailyVolumeQuantity")]
    public long? AverageDailyVolumeQuantity { get; set; }

    /// <summary>Days to cover = currentShortPosition ÷ averageDailyVolume.</summary>
    [JsonPropertyName("daysToCoverQuantity")]
    public decimal? DaysToCoverQuantity { get; set; }

    [JsonPropertyName("changePercent")]
    public decimal? ChangePercent { get; set; }

    /// <summary>"N" = NYSE, "Q" = Nasdaq, etc.</summary>
    [JsonPropertyName("marketClassCode")]
    public string? MarketClassCode { get; set; }

    [JsonPropertyName("issueName")]
    public string? IssueName { get; set; }
}
