using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Edgar.Dtos;

/// <summary>
/// Top-level envelope for the EDGAR <c>companyfacts</c> endpoint response.
/// The <c>facts</c> property is kept as a raw <see cref="JsonNode"/> because
/// the concept names inside are dynamic — any of the 625+ us-gaap taxonomy
/// concepts may or may not be present for a given company.
/// </summary>
internal sealed class EdgarCompanyFactsDto
{
    [JsonPropertyName("cik")]
    public int Cik { get; init; }

    [JsonPropertyName("entityName")]
    public string? EntityName { get; init; }

    /// <summary>
    /// Contains sub-objects keyed by taxonomy ("us-gaap", "dei", "srt").
    /// Each taxonomy is an object keyed by concept name.
    /// </summary>
    [JsonPropertyName("facts")]
    public JsonNode? Facts { get; init; }
}
