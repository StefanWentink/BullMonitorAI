using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.SeedData;

namespace BullMonitor.Data.Seeding.Factories;

/// <summary>
/// Factory for creating StockMarket seed data
/// Requires currencies to be seeded first to resolve DefaultCurrencyId foreign keys
/// </summary>
public sealed class StockMarketSeedDataFactory(IEntityQueryService<Currency> currencyQuery)
    : ISeedDataFactory<StockMarket>
{
    public async Task<List<StockMarket>> Create(CancellationToken cancellationToken)
    {
        var seedData = ExchangeSeedData.GetExchanges();
        var currencies = await currencyQuery.Get(new QueryCommand<Currency>(), cancellationToken);
        var currencyMap = currencies.ToDictionary(c => c.Code, c => c.Id);

        var stockMarkets = new List<StockMarket>();

        foreach (var data in seedData)
        {
            if (!currencyMap.TryGetValue(data.Currency, out var currencyId))
                continue; // Skip if currency not found

            stockMarkets.Add(new StockMarket
            {
                Code = data.Code,
                Name = data.Name,
                Country = data.Country,
                DefaultCurrencyId = currencyId,
                TimeZone = data.TimeZone,
                Description = data.Description,
                IsActive = true
            });
        }

        return stockMarkets;
    }
}

