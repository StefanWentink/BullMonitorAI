using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Finra;

/// <summary>
/// A single FINRA Query API <c>compareFilter</c> entry.
/// Serialises to <c>{ "fieldName": "...", "compareType": "...", "fieldValue": "..." }</c>
/// exactly as required by the FINRA Query API.
/// </summary>
internal sealed record FinraCompareFilter(
    [property: JsonPropertyName("fieldName")]   string FieldName,
    [property: JsonPropertyName("compareType")] string CompareType,
    [property: JsonPropertyName("fieldValue")]  string FieldValue)
{
    internal static FinraCompareFilter Equal(string field, string value)       => new(field, "equal",   value);
    internal static FinraCompareFilter GreaterThan(string field, string value) => new(field, "greater", value);
}
