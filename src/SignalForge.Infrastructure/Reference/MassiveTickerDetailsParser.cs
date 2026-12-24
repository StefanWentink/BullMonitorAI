using System.Text.Json;
using System.Text.Json.Serialization;

namespace SignalForge.Infrastructure.Reference;

internal sealed record MassiveTickerDetails(
    string Ticker,
    string SecurityName,
    string Exchange,
    string SecurityType,
    string? IssuerCik,
    string? ShareClassFigi,
    string? SicCode,
    string? SicDescription);

internal static class MassiveTickerDetailsParser
{
    internal static MassiveTickerDetails Parse(string json, string requestedTicker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedTicker);
        var response = JsonSerializer.Deserialize<DetailsResponse>(json) ?? throw new FormatException("Reference response is empty.");
        var item = response.Results;
        if (response.Status != "OK" || item is null || item.Active is not true ||
            !string.Equals(item.Ticker, requestedTicker, StringComparison.Ordinal) || item.Type != "CS")
        {
            throw new FormatException("Reference response is not a matching active common-share record.");
        }

        var ticker = Required(item.Ticker, 100, "ticker");
        var name = Required(item.Name, 300, "security name");
        var exchange = Required(item.PrimaryExchange, 32, "exchange");
        return new MassiveTickerDetails(ticker, name, exchange, item.Type,
            Optional(item.Cik, 200, "CIK"), Optional(item.ShareClassFigi, 200, "share-class FIGI"),
            Optional(item.SicCode, 100, "SIC code"), Optional(item.SicDescription, 300, "SIC description"));
    }

    private static string Required(string? value, int maximumLength, string field)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength)
        {
            throw new FormatException($"Reference {field} is missing or exceeds its storage limit.");
        }
        return value;
    }

    private static string? Optional(string? value, int maximumLength, string field) =>
        value is null ? null : Required(value, maximumLength, field);

    private sealed record DetailsResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("results")] DetailsItem? Results);

    private sealed record DetailsItem(
        [property: JsonPropertyName("ticker")] string? Ticker,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("primary_exchange")] string? PrimaryExchange,
        [property: JsonPropertyName("type")] string? Type,
        [property: JsonPropertyName("active")] bool? Active,
        [property: JsonPropertyName("cik")] string? Cik,
        [property: JsonPropertyName("share_class_figi")] string? ShareClassFigi,
        [property: JsonPropertyName("sic_code")] string? SicCode,
        [property: JsonPropertyName("sic_description")] string? SicDescription);
}
