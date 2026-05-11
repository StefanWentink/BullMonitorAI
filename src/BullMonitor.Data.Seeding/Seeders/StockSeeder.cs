using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Mappers;
using BullMonitor.Data.Seeding.SeedData;
using BullMonitor.Data.Seeding.Services;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Seeding.Seeders;

/// <summary>
/// Seeder for Stock entities.
/// Fetches all exchanges in a single A-Z provider pass, then seeds each configured exchange.
/// Requires StockMarket, Currency, and Industry to be seeded first.
/// </summary>
public sealed class StockSeeder(
    IEntityQueryService<Stock> stockQuery,
    IEntityRepositoryService<Stock> stockRepository,
    IEntityQueryService<StockMarket> stockMarketQuery,
    IEntityQueryService<Currency> currencyQuery,
    IStockIndustryMapper industryMapper,
    IStockListProvider stockListProvider,
    IOptions<DatabaseSeedOptions> options,
    ILogger<StockSeeder> logger)
{
    private readonly DatabaseSeedOptions _options = options.Value;

    public async Task Seed(CancellationToken cancellationToken)
    {
        var existingCount = await stockQuery.Count(null, cancellationToken);

        if (existingCount > 0)
        {
            return;
        }

        var exchangeMap = ExchangeSeedData.GetFmpExchangeCodes();
        var reverseMap = exchangeMap
            .ToDictionary(
                kv => kv.Value, kv => kv.Key,
                StringComparer.OrdinalIgnoreCase);

        var allStocks = await stockListProvider
            .GetStocks(
                exchangeMap.Values.ToList(),
                cancellationToken);

        var stocksByExchange = allStocks
            .Where(s => s.Exchange is not null && reverseMap.ContainsKey(s.Exchange))
            .GroupBy(s => reverseMap[s.Exchange!])
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var exchangeCode in _options.ExchangesToSeed)
        {
            var stocks = stocksByExchange.GetValueOrDefault(exchangeCode, []);
            await SeedForExchange(exchangeCode, stocks, cancellationToken);
        }
    }

    private async Task SeedForExchange(
        string exchangeCode,
        List<StockListInfo> stocks,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Seeding stocks for exchange: {ExchangeCode}", exchangeCode);

        var marketCommand = new QueryCommand<StockMarket>();
        marketCommand.AddCondition(sm => sm.Code == exchangeCode);
        var stockMarket = await stockMarketQuery.Single(marketCommand, cancellationToken);
        if (stockMarket is null)
        {
            logger.LogError("Exchange not found: {ExchangeCode}", exchangeCode);
            return;
        }

        var existingStockCount = await stockQuery.Count(s => s.StockMarketId == stockMarket.Id, cancellationToken);
        if (existingStockCount > 0)
        {
            logger.LogInformation(
                "Skipping stock seeding for {ExchangeCode}: {Count} stocks already exist in database",
                exchangeCode, existingStockCount);
            return;
        }

        var currencyCommand = new QueryCommand<Currency>();
        currencyCommand.AddCondition(c => c.Id == stockMarket.DefaultCurrencyId);
        var currency = await currencyQuery.Single(currencyCommand, cancellationToken)
            ?? throw new InvalidOperationException($"Currency not found for exchange {exchangeCode}");

        logger.LogInformation("Seeding {Count} stocks for {Exchange}", stocks.Count, exchangeCode);

        var unknownCount = 0;
        var entities = new List<Stock>(stocks.Count);
        foreach (var stock in stocks)
        {
            var industry = await industryMapper.Map((stock.Sector, stock.Industry), cancellationToken);
            if (industry.Code == "UNKNOWN") unknownCount++;
            entities.Add(new Stock
            {
                Symbol = stock.Symbol!,
                Name = stock.Name!,
                CurrencyId = currency.Id,
                StockMarketId = stockMarket.Id,
                IndustryId = industry.Id,
                IsActive = true
            });
        }

        if (unknownCount > 0)
            logger.LogWarning("{Count}/{Total} stocks in {Exchange} could not be mapped to a sector/industry and will use the UNKNOWN fallback",
                unknownCount, entities.Count, exchangeCode);

        const int chunkSize = 500;
        var addedCount = 0;
        foreach (var chunk in entities.Chunk(chunkSize))
        {
            await stockRepository.Insert(chunk.ToList(), cancellationToken);
            addedCount += chunk.Length;
            logger.LogInformation("Progress: {Added}/{Total} stocks added", addedCount, entities.Count);
        }

        logger.LogInformation("Completed seeding stocks for {Exchange}: {Added} stocks added", exchangeCode, addedCount);
    }
}
