using BullMonitor.Common.Enums;
using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.FinancialModelingPrep;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Services.Stock.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Services.Stock.Tests.Services;

[Trait("Category", "Integration")]
public sealed class FmpImportServiceSmokeTests(ITestOutputHelper output)
{
    private const string SymbolMsft = "MSFT";
    private const string SymbolBmy = "BMY";

    [SkippableFact]
    public async Task FmpRatingImportService_Sync_MSFT_ImportsRating()
        => await RunSmokeTest(SymbolMsft);

    [SkippableFact]
    public async Task FmpRatingImportService_Sync_BMY_ImportsRating()
        => await RunSmokeTest(SymbolBmy);

    private async Task RunSmokeTest(string symbol)
    {
        var config = ImportServiceTestHelpers.BuildConfiguration();
        var apiKey = ImportServiceTestHelpers.ReadApiKey(config);
        Skip.If(string.IsNullOrWhiteSpace(apiKey),
            "No FMP API key configured — set FinancialModelingPrep:ApiKey in appsettings.Local.json");

        const int stockId = 1;

        using var sp = ImportServiceTestHelpers.BuildProviderServices(
            config,
            svc => svc
                .AddFinancialModelingPrepProviders(config)
                .AddBullMonitorCommon());

        var provider = sp.GetRequiredService<IExternalDataProvider<ProviderResult<FmpData>>>();

        var stockService = ImportServiceTestHelpers.CreateStockServiceMock(symbol, stockId);
        var availability = ImportServiceTestHelpers.CreateAvailabilityServiceMock(stockId, ProviderName.Fmp);
        var ratingQuery = ImportServiceTestHelpers.CreateRatingQueryMock<FmpRating>();
        var (ratingRepo, insertedRatings) = ImportServiceTestHelpers.CreateRepositoryMock<FmpRating>();
        var priceQuery = ImportServiceTestHelpers.CreateStockPriceServiceMock();
        var (priceRepo, _) = ImportServiceTestHelpers.CreateRepositoryMock<StockPrice>();
        var dateTime = ImportServiceTestHelpers.CreateDateTimeProviderMock();

        var service = new FmpRatingImportService(
            stockService.Object,
            availability.Object,
            provider,
            ratingQuery.Object,
            ratingRepo.Object,
            priceQuery.Object,
            priceRepo.Object,
            dateTime.Object,
            ImportServiceTestHelpers.CreateLogger<FmpRatingImportService>());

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

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.ItemsImported.Should().Be(1);
        insertedRatings.Should().HaveCount(1);
        insertedRatings[0].StockId.Should().Be(stockId);
    }
}
