using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Finra.Dtos;

/// <summary>
/// Represents one row from the FINRA <c>thresholdList</c> dataset.
/// Field names match the API response exactly (camelCase).
/// </summary>
internal sealed class FinraThresholdListRecordDto
{
    /// <summary>Ticker symbol identifier (maps to <c>symbolCode</c> in <c>consolidatedShortInterest</c>).</summary>
    [JsonPropertyName("issueSymbolIdentifier")]
    public string? IssueSymbolIdentifier { get; set; }

    /// <summary>ISO date string, e.g. "2025-06-15".</summary>
    [JsonPropertyName("tradeDate")]
    public string? TradeDate { get; set; }

    [JsonPropertyName("issueName")]
    public string? IssueName { get; set; }

    /// <summary>"U" = OTC Bulletin Board, "u" = non-Bulletin Board.</summary>
    [JsonPropertyName("marketClassCode")]
    public string? MarketClassCode { get; set; }

    /// <summary>"R" = Reg SHO threshold security, "NR" = FINRA Rule 4320.</summary>
    [JsonPropertyName("thresholdListFlag")]
    public string? ThresholdListFlag { get; set; }

    [JsonPropertyName("marketCategoryDescription")]
    public string? MarketCategoryDescription { get; set; }

    /// <summary>"R" when subject to mandatory close-out under Reg SHO Rule 203(b)(3). Null otherwise.</summary>
    [JsonPropertyName("regShoThresholdFlag")]
    public string? RegShoThresholdFlag { get; set; }

    /// <summary>"NR" when subject to mandatory close-out under FINRA Rule 4320. Null otherwise.</summary>
    [JsonPropertyName("rule4320Flag")]
    public string? Rule4320Flag { get; set; }
}
