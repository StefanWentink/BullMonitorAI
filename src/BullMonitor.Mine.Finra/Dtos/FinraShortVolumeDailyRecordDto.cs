using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Finra.Dtos;

/// <summary>
/// Maps one row from the FINRA <c>regShoDaily</c> API response.
/// Each row represents a single market-venue (B / Q / N) for one symbol on one trade date.
/// Multiple rows per date are aggregated in the provider layer before storage.
/// </summary>
internal sealed class FinraShortVolumeDailyRecordDto
{
    /// <summary>Trade date in <c>yyyyMMdd</c> format (e.g. "20250512").</summary>
    [JsonPropertyName("tradeReportDate")]
    public string? TradeReportDate { get; init; }

    /// <summary>Ticker symbol (SIP identifier).</summary>
    [JsonPropertyName("securitiesInformationProcessorSymbolIdentifier")]
    public string? Symbol { get; init; }

    /// <summary>Number of shares reported as short sales for this venue/date.</summary>
    [JsonPropertyName("shortParQuantity")]
    public decimal? ShortParQuantity { get; init; }

    /// <summary>Short exempt (e.g. market-maker) shares — informational only.</summary>
    [JsonPropertyName("shortExemptParQuantity")]
    public decimal? ShortExemptParQuantity { get; init; }

    /// <summary>Total shares traded (long + short) for this venue/date.</summary>
    [JsonPropertyName("totalParQuantity")]
    public decimal? TotalParQuantity { get; init; }

    /// <summary>Market centre code: "B" = NYSE, "Q" = Nasdaq, "N" = ORF.</summary>
    [JsonPropertyName("marketCode")]
    public string? MarketCode { get; init; }
}
