using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.SeedData;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Seeding.Seeders;

/// <summary>
/// Seeds SPY and the 11 SPDR sector ETFs as Stock rows.
/// Once present, the existing StockPriceImportService.SyncAll() picks them up
/// and fetches their price history — no custom price logic is required.
///
/// Design notes:
///   • Idempotent: checks per-symbol, safe to run on a populated database.
///   • Uses the NYSE market, USD currency, and the "Capital Markets" industry
///     (code = "CAP_MARKETS") — all seeded before stocks in DatabaseSeederService.SeedAll().
///   • Does NOT use EntitySeeder&lt;T&gt; base class because that bails when count &gt; 0.
/// </summary>
public sealed class BenchmarkSeeder(
    IEntityQueryService<Stock> stockQuery,
    IEntityRepositoryService<Stock> stockRepository,
    IEntityQueryService<StockMarket> stockMarketQuery,
    IEntityQueryService<Currency> currencyQuery,
    IEntityQueryService<Industry> industryQuery,
    ILogger<BenchmarkSeeder> logger)
{
    private const string MarketCode = "NYSE";
    private const string CurrencyCode = "USD";
    private const string IndustryCode = "CAP_MARKETS";

    public async Task Seed(CancellationToken cancellationToken)
    {
        var marketCommand = new QueryCommand<StockMarket>();
        marketCommand.AddCondition(m => m.Code == MarketCode);
        var market = await stockMarketQuery.Single(marketCommand, cancellationToken);
        if (market is null)
        {
            logger.LogWarning("BenchmarkSeeder: StockMarket '{Code}' not found — skipping.", MarketCode);
            return;
        }

        var currencyCommand = new QueryCommand<Currency>();
        currencyCommand.AddCondition(c => c.Code == CurrencyCode);
        var currency = await currencyQuery.Single(currencyCommand, cancellationToken);
        if (currency is null)
        {
            logger.LogWarning("BenchmarkSeeder: Currency '{Code}' not found — skipping.", CurrencyCode);
            return;
        }

        var industryCommand = new QueryCommand<Industry>();
        industryCommand.AddCondition(i => i.Code == IndustryCode);
        var industry = await industryQuery.Single(industryCommand, cancellationToken);
        if (industry is null)
        {
            logger.LogWarning("BenchmarkSeeder: Industry '{Code}' not found — skipping.", IndustryCode);
            return;
        }

        var benchmarks = BenchmarkSeedData.GetBenchmarks();
        var toInsert = new List<Stock>(benchmarks.Count);

        foreach (var (symbol, name) in benchmarks)
        {
            var count = await stockQuery.Count(s => s.Symbol == symbol, cancellationToken);
            if (count > 0)
            {
                logger.LogDebug("BenchmarkSeeder: {Symbol} already exists — skipping.", symbol);
                continue;
            }

            toInsert.Add(new Stock
            {
                Symbol = symbol,
                Name = name,
                CurrencyId = currency.Id,
                StockMarketId = market.Id,
                IndustryId = industry.Id,
                IsActive = true,
            });
        }

        if (toInsert.Count == 0)
        {
            logger.LogInformation("BenchmarkSeeder: all benchmark stocks already present.");
            return;
        }

        await stockRepository.Insert(toInsert, cancellationToken);
        logger.LogInformation("BenchmarkSeeder: seeded {Count} benchmark stock(s): {Symbols}",
            toInsert.Count,
            string.Join(", ", toInsert.Select(s => s.Symbol)));
    }
}
