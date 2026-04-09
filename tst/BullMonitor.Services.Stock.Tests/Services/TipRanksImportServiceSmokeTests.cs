using BullMonitor.Common.Enums;
using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Services.Stock.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Services.Stock.Tests.Services;

[Trait("Category", "Integration")]
public sealed class TipRanksImportServiceSmokeTests(ITestOutputHelper output)
{
    private const string SymbolMsft = "MSFT";
    private const string SymbolBmy = "BMY";

    [SkippableFact]
    public async Task TipRanksRatingImportService_Sync_MSFT_ImportsRating()
        => await RunSmokeTest(SymbolMsft);

    [SkippableFact]
    public async Task TipRanksRatingImportService_Sync_BMY_ImportsRating()
        => await RunSmokeTest(SymbolBmy);

    private async Task RunSmokeTest(string symbol)
    {
        var config = ImportServiceTestHelpers.BuildConfiguration();

        var cookie = ImportServiceTestHelpers.ReadTipRanksCookie(config);

        Skip.If(string.IsNullOrWhiteSpace(cookie),
            "No TipRanks cookie configured — set TipRanks:Cookie in appsettings.Local.json");

        const int stockId = 1;

        using var sp = ImportServiceTestHelpers.BuildProviderServices(
            config, svc => svc
                .AddTipRanksProviders(config)
                .AddBullMonitorCommon());

        var provider = sp.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksData>>>();

        var stockService = ImportServiceTestHelpers.CreateStockServiceMock(symbol, stockId);
        var availability = ImportServiceTestHelpers.CreateAvailabilityServiceMock(stockId, ProviderName.TipRanks);
        var ratingQuery = ImportServiceTestHelpers.CreateRatingQueryMock<TipRanksRating>();
        var (ratingRepo, insertedRatings) = ImportServiceTestHelpers.CreateRepositoryMock<TipRanksRating>();
        var priceQuery = ImportServiceTestHelpers.CreateStockPriceServiceMock();
        var (priceRepo, insertedPrices) = ImportServiceTestHelpers.CreateRepositoryMock<StockPrice>();
        var dateTime = ImportServiceTestHelpers.CreateDateTimeProviderMock();

        var service = new TipRanksRatingImportService(
            stockService.Object,
            availability.Object,
            provider,
            ratingQuery.Object,
            ratingRepo.Object,
            priceQuery.Object,
            priceRepo.Object,
            dateTime.Object,
            ImportServiceTestHelpers.CreateLogger<TipRanksRatingImportService>(),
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
            output.WriteLine($"SmartScore : {r.SmartScore}");
            output.WriteLine($"Consensus  : {r.AnalystConsensusLabel}  B:{r.AnalystBuyCount} H:{r.AnalystHoldCount} S:{r.AnalystSellCount}");
            output.WriteLine($"AiScore    : {r.AiScore}  ({r.AiRating})");
        }

        if (insertedPrices.Count > 0)
        {
            var p = insertedPrices[0];
            output.WriteLine($"Price      : close={p.Close}  volume={p.Volume}");
            output.WriteLine($"  Note: TipRanks provides session close + volume only; Open/High/Low == Close");
        }

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.ItemsImported.Should().Be(1);
        insertedRatings.Should().HaveCount(1);
        insertedRatings[0].StockId.Should().Be(stockId);
    }
}
