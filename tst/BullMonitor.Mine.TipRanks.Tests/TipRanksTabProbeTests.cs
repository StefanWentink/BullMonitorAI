using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Mine.TipRanks.Tests;

/// <summary>
/// Integration probe that fetches ALL TipRanks tabs for multiple symbols and saves
/// the raw JSON to <c>docs/tipranks-api-v2/probes/{SYMBOL}/</c>.
///
/// Run manually via Test Explorer (not in CI) — these hit the live TipRanks API.
/// After running, inspect the output files to discover field structures for tabs
/// we haven't yet integrated.
/// </summary>
public sealed class TipRanksTabProbeTests(ITestOutputHelper Output)
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    /// <summary>All 27 tabs from the TipRanks payload.json API.</summary>
    private static readonly string[] AllTabs =
    [
        "stock-options-activity",
        "stock-options",
        "stock-chart-advanced",
        "stock-analysis",
        "stock-forecast",
        "stock-investors",
        "stock-bloggers",
        "stock-insider-trading",
        "stock-news",
        "stock-hedge-funds",
        "stock-charts",
        "stock-earnings-calendar",
        "stock-dividends",
        "stock-similar",
        "stock-risk-factors",
        "stock-financials",
        "stock-technical-analysis",
        "stock-exposure",
        "stock-ownership",
        "stock-buybacks",
        "stock-aianalyst",
        "stock-historical-prices",
        "stock-statistics",
        "stock-marketcap",
        "stock-revenue",
        "stock-drug-pipeline",
        "stock-ratios",
    ];

    private static readonly string[] Symbols = ["MSFT", "GME", "BMY"];

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri("https://www.tipranks.com/"),
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    [Theory]
    [MemberData(nameof(GetAllSymbolTabCombinations))]
    public async Task Probe_Tab(string symbol, string tab)
    {
        var probeDir = GetProbeDirectory(symbol);
        var filePath = Path.Combine(probeDir, $"{tab}.json");

        // Skip if already captured in this run (avoids re-fetching on retry)
        if (File.Exists(filePath) && new FileInfo(filePath).Length > 100)
        {
            Output.WriteLine($"SKIP — already exists: {filePath}");
            return;
        }

        using var client = CreateClient();
        var url = $"stocks/{symbol}/{tab}/payload.json";
        Output.WriteLine($"GET {url}");

        // Small delay to be polite to TipRanks
        await Task.Delay(1500);

        var response = await client.GetAsync(url);
        Output.WriteLine($"  → {(int)response.StatusCode} {response.StatusCode}");

        if (!response.IsSuccessStatusCode)
        {
            Output.WriteLine($"  FAILED for {symbol}/{tab}");
            // Write a small error marker file so we know it was attempted
            Directory.CreateDirectory(probeDir);
            await File.WriteAllTextAsync(filePath, $$"""{"_error": "HTTP {{(int)response.StatusCode}}", "_tab": "{{tab}}", "_symbol": "{{symbol}}"}""");
            return;
        }

        var body = await response.Content.ReadAsStringAsync();

        // Parse and re-serialize indented for readability
        using var doc = JsonDocument.Parse(body);
        var indented = JsonSerializer.Serialize(doc.RootElement, IndentedJson);

        Directory.CreateDirectory(probeDir);
        await File.WriteAllTextAsync(filePath, indented);
        Output.WriteLine($"  Saved: {filePath} ({indented.Length:N0} chars)");

        // Print top-level structure summary
        if (doc.RootElement.TryGetProperty("models", out var models))
        {
            Output.WriteLine($"  models keys:");
            foreach (var prop in models.EnumerateObject())
            {
                var desc = DescribeValue(prop.Value);
                Output.WriteLine($"    {prop.Name}: {desc}");
            }
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Test data
    // ──────────────────────────────────────────────────────────────────────────

    public static TheoryData<string, string> GetAllSymbolTabCombinations()
    {
        var data = new TheoryData<string, string>();
        foreach (var symbol in Symbols)
        foreach (var tab in AllTabs)
            data.Add(symbol, tab);
        return data;
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────────────────

    private static string DescribeValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => $"array[{value.GetArrayLength()}]",
        JsonValueKind.Object => $"object({string.Join(", ", EnumerateKeys(value))})",
        JsonValueKind.String => $"string: \"{Truncate(value.GetString() ?? "", 60)}\"",
        JsonValueKind.Number => $"number: {value}",
        JsonValueKind.True or JsonValueKind.False => $"bool: {value}",
        JsonValueKind.Null => "null",
        _ => value.ValueKind.ToString(),
    };

    private static IEnumerable<string> EnumerateKeys(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object) yield break;
        foreach (var prop in obj.EnumerateObject())
            yield return prop.Name;
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..max] + "…";

    private static string GetProbeDirectory(string symbol)
    {
        // Walk up from test output dir to find repo root (contains docs/)
        var dir = Directory.GetCurrentDirectory();
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir, "docs", "tipranks-api-v2")))
                return Path.Combine(dir, "docs", "tipranks-api-v2", "probes", symbol);
            dir = Directory.GetParent(dir)?.FullName;
        }
        // Fallback: next to test binary
        return Path.Combine(Directory.GetCurrentDirectory(), "probes", symbol);
    }
}
