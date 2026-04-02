using BullMonitor.Common.Enums;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Zacks;
using BullMonitor.Mine.Zacks;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Services.Stock.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Services.Stock.Tests.Services;

[Trait("Category", "Integration")]
public sealed class ZacksImportServiceSmokeTests(ITestOutputHelper output)
{
    private const string SymbolMsft = "MSFT";
    private const string SymbolBmy  = "BMY";

    [Fact]
    public async Task ZacksRatingImportService_Sync_MSFT_ImportsRating()
        => await RunSmokeTest(SymbolMsft);

    [Fact]
    public async Task ZacksRatingImportService_Sync_BMY_ImportsRating()
        => await RunSmokeTest(SymbolBmy);

    private async Task RunSmokeTest(string symbol)
    {
        var config = ImportServiceTestHelpers.BuildConfiguration();

        const int stockId = 1;

        using var sp = ImportServiceTestHelpers.BuildProviderServices(
            config, svc => svc.AddZacksProviders(config));

        var provider = sp.GetRequiredService<IExternalDataProvider<ProviderResult<ZacksData>>>();

        var stockService     = ImportServiceTestHelpers.CreateStockServiceMock(symbol, stockId);
        var availability     = ImportServiceTestHelpers.CreateAvailabilityServiceMock(stockId, ProviderName.ZacksRank);
        var ratingQuery      = ImportServiceTestHelpers.CreateRatingQueryMock<ZacksRating>();
        var (ratingRepo, insertedRatings) = ImportServiceTestHelpers.CreateRepositoryMock<ZacksRating>();
        var priceQuery       = ImportServiceTestHelpers.CreateStockPriceServiceMock();
        var (priceRepo, insertedPrices)   = ImportServiceTestHelpers.CreateRepositoryMock<StockPrice>();
        var dateTime         = ImportServiceTestHelpers.CreateDateTimeProviderMock();

        var service = new ZacksRatingImportService(
            stockService.Object,
            availability.Object,
            provider,
            ratingQuery.Object,
            ratingRepo.Object,
            priceQuery.Object,
            priceRepo.Object,
            dateTime.Object,
            ImportServiceTestHelpers.CreateLogger<ZacksRatingImportService>());

        var result = await service.Sync(symbol, CancellationToken.None);

        output.WriteLine($"Symbol   : {symbol}");
        output.WriteLine($"Success  : {result.IsSuccess}");
        output.WriteLine($"Imported : {result.ItemsImported}");
        output.WriteLine($"Skipped  : {result.ItemsSkipped}");
        output.WriteLine($"Error    : {result.ErrorMessage}");

        if (insertedRatings.Count > 0)
        {
            var r = insertedRatings[0];
            output.WriteLine($"ZacksRank: {r.ZacksRank}  ({r.ZacksRankText})");
        }

        output.WriteLine($"Prices   : {insertedPrices.Count} price records inserted");

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.ItemsImported.Should().Be(1);
        insertedRatings.Should().HaveCount(1);
        insertedRatings[0].StockId.Should().Be(stockId);
    }
}
