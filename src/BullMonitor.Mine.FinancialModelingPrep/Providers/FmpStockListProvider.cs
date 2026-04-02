using System.Net.Http.Json;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.FinancialModelingPrep.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal sealed class FmpStockListProvider : FmpProviderBase, IStockListProvider
{
    private const int PageSize = 500;

    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private List<FmpSearchNameDto>? _cache;

    public FmpStockListProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FmpStockListProvider> logger,
        IOptions<FinancialModelingPrepOptions> options)
        : base(httpClientFactory, logger, options) { }

    public async Task<List<StockListInfo>> GetStocks(
        IReadOnlyCollection<string> exchangeCodes,
        CancellationToken cancellationToken)
    {
        Logger.LogInformation("Fetching stocks for {Count} exchanges", exchangeCodes.Count);

        var allStocks = await GetOrPopulateCache(cancellationToken);
        var filter = new HashSet<string>(exchangeCodes, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var stocks = allStocks
            .Where(s => !string.IsNullOrWhiteSpace(s.Symbol)
                     && !string.IsNullOrWhiteSpace(s.Name)
                     && s.Exchange is not null
                     && filter.Contains(s.Exchange)
                     && seen.Add(s.Symbol))
            .Select(s => new StockListInfo
            {
                Symbol = s.Symbol!,
                Name = s.Name!,
                Exchange = s.Exchange,
                ExchangeShortName = s.Exchange,
                Type = "stock"
            })
            .ToList();

        Logger.LogInformation("Found {Count} stocks across {Exchanges} exchanges",
            stocks.Count, exchangeCodes.Count);

        return stocks;
    }

    private async Task<List<FmpSearchNameDto>> GetOrPopulateCache(CancellationToken cancellationToken)
    {
        if (_cache is { Count: > 0 })
            return _cache;

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            if (_cache is { Count: > 0 })
                return _cache;

            Logger.LogInformation("Populating stock search cache via A\u2013Z name search (paginated, {PageSize} per page)...", PageSize);

            var all = new List<FmpSearchNameDto>();
            using var client = CreateClient();

            foreach (var letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ")
            {
                var page = 0;
                int fetched;

                do
                {
                    await EnforceRateLimit(cancellationToken);

                    var url = $"/stable/search-name?query={letter}&limit={PageSize}&page={page}&apikey={Options.ApiKey}";
                    var response = await client.GetAsync(url, cancellationToken);

                    if (!response.IsSuccessStatusCode)
                    {
                        Logger.LogWarning("search-name returned {StatusCode} for '{Letter}' (page {Page})",
                            response.StatusCode, letter, page);
                        break;
                    }

                    var items = await response.Content
                        .ReadFromJsonAsync<List<FmpSearchNameDto>>(cancellationToken);

                    fetched = items?.Count ?? 0;

                    if (items is not null)
                    {
                        all.AddRange(items);
                        Logger.LogDebug("Letter '{Letter}' page {Page}: {Count} results", letter, page, items.Count);
                    }

                    page++;
                } while (fetched == PageSize);
            }

            _cache = all;
            Logger.LogInformation("Stock search cache populated: {Total} total entries", all.Count);
            return _cache;
        }
        finally
        {
            _cacheLock.Release();
        }
    }
}
