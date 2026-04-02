using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Providers;

/// <summary>
/// Provides stock lists from locally embedded JSON seed files,
/// avoiding external API calls during database seeding.
/// Maps each exchange code to its corresponding embedded resource.
/// </summary>
internal sealed class LocalStockListProvider(ILogger<LocalStockListProvider> logger) : IStockListProvider
{
    /// <summary>
    /// Maps the exchange code used by <see cref="StockSeeder"/> (after FMP code translation)
    /// to the stem of the embedded JSON resource file.
    /// </summary>
    private static readonly Dictionary<string, string> ExchangeToResource =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["NYSE"]   = "nyse",
            ["NASDAQ"] = "nasdaq",
            ["AMS"]    = "ams",
            ["LSE"]    = "lse"
        };

    private static readonly Assembly Assembly = typeof(LocalStockListProvider).Assembly;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<List<StockListInfo>> GetStocks(
        IReadOnlyCollection<string> exchangeCodes,
        CancellationToken cancellationToken)
    {
        var tasks = exchangeCodes
            .Where(code =>
            {
                if (ExchangeToResource.ContainsKey(code)) return true;
                logger.LogWarning("No local seed file mapped for exchange '{Exchange}' — skipping", code);
                return false;
            })
            .Select(async code =>
            {
                var stocks = await LoadFromEmbeddedResource(ExchangeToResource[code], code, cancellationToken);
                logger.LogInformation(
                    "Loaded {Count} stocks from embedded seed file for exchange '{Exchange}'",
                    stocks.Count, code);
                return stocks;
            });

        var results = await Task.WhenAll(tasks);
        return [.. results.SelectMany(s => s)];
    }

    private static async Task<List<StockListInfo>> LoadFromEmbeddedResource(
        string resourceKey,
        string exchangeCode,
        CancellationToken cancellationToken)
    {
        var resourceName = $"BullMonitor.Data.Seeding.SeedData.Stocks.{resourceKey}.json";
        await using var stream = Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException(
                $"Embedded stock seed resource not found: '{resourceName}'. " +
                $"Ensure the file is marked as EmbeddedResource in the project.");

        var entries = await JsonSerializer.DeserializeAsync<List<StockSeedEntry>>(
            stream, JsonOptions, cancellationToken) ?? [];

        return entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Symbol) && !string.IsNullOrWhiteSpace(e.Name))
            .Select(e => new StockListInfo
            {
                Symbol            = e.Symbol!,
                Name              = e.Name!,
                Exchange          = exchangeCode,
                ExchangeShortName = exchangeCode,
                Type              = "stock",
                Sector            = e.Sector,
                Industry          = e.Industry
            })
            .ToList();
    }

    private sealed class StockSeedEntry
    {
        [JsonPropertyName("symbol")]
        public string? Symbol { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("sector")]
        public string? Sector { get; init; }

        [JsonPropertyName("industry")]
        public string? Industry { get; init; }
    }
}
