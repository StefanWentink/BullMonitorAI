using System.Text.Json;
using System.Text.Json.Serialization;

namespace BullMonitor.Mine.ZacksRank.Dtos;

// ──────────────────────────────────────────────────────────────────────────────
// Chart data — https://www.zacks.com/data_handler/charts/?ticker={TICKER}
//              &wrapper=price_and_eps_estimates_consensus
//              &addl_settings=time_period=2024,2025,2026,2027,2028
//
// All date-keyed dictionaries use MM/dd/yy or MM/dd/yyyy string keys.
// "N/A" values indicate no data available for that period.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class ZacksChartDataDto
{
    /// <summary>Daily close price history: date → close price string.</summary>
    [JsonPropertyName("daily_price")]
    public Dictionary<string, string>? DailyPrice { get; set; }

    /// <summary>Weekly close price history: date → close price string.</summary>
    [JsonPropertyName("weekly_price")]
    public Dictionary<string, string>? WeeklyPrice { get; set; }

    /// <summary>Quarterly EPS surprise history: reporting date → surprise value string.</summary>
    [JsonPropertyName("eps_surprise")]
    public Dictionary<string, string>? EpsSurprise { get; set; }

    /// <summary>
    /// Captures dynamic keys such as <c>eps_consensus_2025</c>, <c>eps_consensus_2026</c>, etc.
    /// Each value is a date→EPS-estimate dictionary.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <summary>
    /// Extracts all <c>eps_consensus_{YYYY}</c> series keyed by integer year.
    /// </summary>
    internal IEnumerable<(int Year, Dictionary<string, string> Series)> GetEpsConsensusSeries()
    {
        if (ExtensionData is null) yield break;

        foreach (var (key, element) in ExtensionData)
        {
            const string prefix = "eps_consensus_";
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (!int.TryParse(key[prefix.Length..], out var year)) continue;

            var series = element.Deserialize<Dictionary<string, string>>();
            if (series is null) continue;

            yield return (year, series);
        }
    }
}
