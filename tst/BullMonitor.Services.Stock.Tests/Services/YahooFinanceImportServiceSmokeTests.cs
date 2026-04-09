using BullMonitor.Common.Enums;
using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.YahooFinance;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Services.Stock.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Services.Stock.Tests.Services;

[Trait("Category", "Integration")]
public sealed class YahooFinanceImportServiceSmokeTests(ITestOutputHelper output)
{
    private const string SymbolMsft = "MSFT";
    private const string SymbolBmy = "BMY";

    [Fact]
    public async Task YahooRatingImportService_Sync_MSFT_ImportsRating()
        => await RunSmokeTest(SymbolMsft);

    [Fact]
    public async Task YahooRatingImportService_Sync_BMY_ImportsRating()
        => await RunSmokeTest(SymbolBmy);

    private async Task RunSmokeTest(string symbol)
    {
        var config = ImportServiceTestHelpers.BuildConfiguration();

        const int stockId = 1;

        using var sp = ImportServiceTestHelpers.BuildProviderServices(
            config,
            svc => svc
                .AddYahooFinanceProviders(config)
                .AddBullMonitorCommon());

        var provider = sp.GetRequiredService<IExternalDataProvider<ProviderResult<YahooFinanceData>>>();

        var stockService = ImportServiceTestHelpers.CreateStockServiceMock(symbol, stockId);
        var availability = ImportServiceTestHelpers.CreateAvailabilityServiceMock(stockId, ProviderName.YahooFinance);
        var ratingQuery = ImportServiceTestHelpers.CreateRatingQueryMock<YahooRating>();
        var (ratingRepo, insertedRatings) = ImportServiceTestHelpers.CreateRepositoryMock<YahooRating>();
        var priceQuery = ImportServiceTestHelpers.CreateStockPriceServiceMock();
        var (priceRepo, insertedPrices) = ImportServiceTestHelpers.CreateRepositoryMock<StockPrice>();
        var dateTime = ImportServiceTestHelpers.CreateDateTimeProviderMock();

        var service = new YahooRatingImportService(
            stockService.Object,
            availability.Object,
            provider,
            ratingQuery.Object,
            ratingRepo.Object,
            priceQuery.Object,
            priceRepo.Object,
            dateTime.Object,
            ImportServiceTestHelpers.CreateLogger<YahooRatingImportService>(),
            new SyncProgressService());

        var result = await service.Sync(symbol, CancellationToken.None);

        output.WriteLine($"Symbol   : {symbol}");
        output.WriteLine($"Success  : {result.IsSuccess}");
        output.WriteLine($"Imported : {result.ItemsImported}");
        output.WriteLine($"Skipped  : {result.ItemsSkipped}");
        output.WriteLine($"Error    : {result.ErrorMessage}");

        if (insertedRatings.Count > 0)
        {
            var r = insertedRatings[0];
            output.WriteLine($"Rating   : {r.ConsensusRating}  B:{r.BuyCount} H:{r.HoldCount} S:{r.SellCount}");
            output.WriteLine($"Events   : {r.RatingEventCount}");
        }

        output.WriteLine($"Prices   : {insertedPrices.Count} price records inserted");

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.ItemsImported.Should().Be(1);
        insertedRatings.Should().HaveCount(1);
        insertedRatings[0].StockId.Should().Be(stockId);
    }
}
