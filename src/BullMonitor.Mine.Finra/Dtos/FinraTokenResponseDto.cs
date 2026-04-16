using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Finra.Dtos;

internal sealed class FinraTokenResponseDto
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("scope")]
    public string? Scope { get; set; }

    [JsonPropertyName("token_type")]
    public string? TokenType { get; set; }

    /// <summary>Lifetime in seconds (typically 3600).</summary>
    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }
}
