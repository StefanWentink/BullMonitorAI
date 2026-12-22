using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.Polygon.Providers;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;
using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Tests;

public sealed class PolygonGapRecoveryTests
{
    private static readonly DateOnly LastTradingDay = new(2026, 12, 21);

    [Fact]
    public async Task BulkFill_OldLatestPrice_RequestsTheFirstMissingTradingDay()
    {
        var stock = StockWithPrice("MSFT", 1, new DateOnly(2026, 11, 30));
        var provider = ProviderReturningBars("MSFT");
        using var services = CreateServices([stock], provider, out _);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        provider.Verify(value => value.GetGroupedDaily(new DateOnly(2026, 12, 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BulkFill_StockWithoutPrices_InsertsRecentHistory()
    {
        var provider = ProviderReturningBars("MSFT");
        using var services = CreateServices([StockWithPrice("MSFT", 1, null)], provider, out var repository);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.ItemsImported.Should().BeGreaterThan(0);
        repository.Verify(value => value.Insert(It.Is<List<StockPrice>>(prices => prices.Any(price => price.StockId == 1)), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task BulkFill_OldHistoryAndNoHistory_LimitsNewStockToInitialWindow()
    {
        var provider = new Mock<IPolygonGroupedDailyProvider>();
        provider.Setup(value => value.GetGroupedDaily(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DateOnly date, CancellationToken _) => new PolygonGroupedDailyResult
            {
                Date = date,
                Bars = new Dictionary<string, StockPriceData>
                {
                    ["OLD"] = new() { Symbol = "OLD", Date = date, Close = 100 },
                    ["NEW"] = new() { Symbol = "NEW", Date = date, Close = 100 }
                }
            });
        using var services = CreateServices([StockWithPrice("OLD", 1, new DateOnly(2026, 11, 30)), StockWithPrice("NEW", 2, null)], provider, out var repository);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.Verify(value => value.Insert(It.Is<List<StockPrice>>(prices => prices.Any(price => price.StockId == 1 && price.Date == new DateOnly(2026, 12, 1))), It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(value => value.Insert(It.Is<List<StockPrice>>(prices => prices.Any(price => price.StockId == 2 && price.Date <= new DateOnly(2026, 12, 14))), It.IsAny<CancellationToken>()), Times.Never);
        repository.Verify(value => value.Insert(It.Is<List<StockPrice>>(prices => prices.Any(price => price.StockId == 2 && price.Date == new DateOnly(2026, 12, 15))), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BulkFill_UnavailableDay_StopsBeforeAdvancingPastGap()
    {
        var provider = ProviderReturningBars("MSFT");
        provider.Setup(value => value.GetGroupedDaily(new DateOnly(2026, 12, 16), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PolygonGroupedDailyResult?)null);
        using var services = CreateServices([StockWithPrice("MSFT", 1, new DateOnly(2026, 12, 14))], provider, out _);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ItemsImported.Should().Be(1);
        provider.Verify(value => value.GetGroupedDaily(new DateOnly(2026, 12, 17), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BulkFill_HolidayWithNoBars_ContinuesToNextDay()
    {
        var provider = ProviderReturningBars("MSFT");
        provider.Setup(value => value.GetGroupedDaily(new DateOnly(2026, 12, 16), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PolygonGroupedDailyResult { Date = new DateOnly(2026, 12, 16) });
        using var services = CreateServices([StockWithPrice("MSFT", 1, new DateOnly(2026, 12, 14))], provider, out _);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.ItemsImported.Should().Be(4);
        provider.Verify(value => value.GetGroupedDaily(new DateOnly(2026, 12, 17), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BulkFill_AccessForbidden_StopsAndReportsFailure()
    {
        var provider = ProviderReturningBars("MSFT");
        provider.Setup(value => value.GetGroupedDaily(new DateOnly(2026, 12, 16), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PolygonGroupedDailyResult { Date = new DateOnly(2026, 12, 16), IsForbidden = true });
        using var services = CreateServices([StockWithPrice("MSFT", 1, new DateOnly(2026, 12, 14))], provider, out _);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ItemsImported.Should().Be(1);
        provider.Verify(value => value.GetGroupedDaily(new DateOnly(2026, 12, 17), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BulkFill_UpToDateStocks_MakesNoRequests()
    {
        var provider = ProviderReturningBars("MSFT");
        using var services = CreateServices([StockWithPrice("MSFT", 1, LastTradingDay)], provider, out _);

        var result = await services.GetRequiredService<IPriceImportService>().BulkFillFromPolygon(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.ItemsImported.Should().Be(0);
        provider.Verify(value => value.GetGroupedDaily(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static StockLatestPriceData StockWithPrice(string symbol, int id, DateOnly? latestPrice) => new()
    {
        Stock = new StockEntity { Id = id, Symbol = symbol, Name = symbol }, LatestPrice = latestPrice
    };

    private static Mock<IPolygonGroupedDailyProvider> ProviderReturningBars(string symbol)
    {
        var provider = new Mock<IPolygonGroupedDailyProvider>();
        provider.Setup(value => value.GetGroupedDaily(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DateOnly date, CancellationToken _) => new PolygonGroupedDailyResult
            {
                Date = date,
                Bars = new Dictionary<string, StockPriceData> { [symbol] = new() { Symbol = symbol, Date = date, Close = 100 } }
            });
        return provider;
    }

    private static ServiceProvider CreateServices(List<StockLatestPriceData> stocks, Mock<IPolygonGroupedDailyProvider> provider, out Mock<IEntityRepositoryService<StockPrice>> repository)
    {
        var stockQuery = new Mock<IStockService>();
        stockQuery.Setup(value => value.GetAllActiveIncludingLatestPrice(It.IsAny<CancellationToken>())).ReturnsAsync(stocks);
        var dateTime = new Mock<IDateTimeProvider>();
        dateTime.SetupGet(value => value.MostRecentTradingDay).Returns(LastTradingDay);
        dateTime.SetupGet(value => value.Today).Returns(new DateOnly(2026, 12, 22));
        dateTime.SetupGet(value => value.UtcNow).Returns(new DateTimeOffset(2026, 12, 22, 14, 0, 0, TimeSpan.Zero));
        repository = new Mock<IEntityRepositoryService<StockPrice>>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStockServices();
        services.AddSingleton(stockQuery.Object);
        services.AddSingleton(dateTime.Object);
        services.AddSingleton(provider.Object);
        services.AddSingleton(repository.Object);
        services.AddSingleton(Mock.Of<IExternalDataProvider<ProviderResult<TipRanksPriceData>>>());
        services.AddSingleton(Mock.Of<IExternalDataProvider<ProviderResult<YahooFinanceData>>>());
        services.AddSingleton(Mock.Of<IExternalDataProvider<ProviderResult<YahooFinanceBenchmarkData>>>());
        services.AddSingleton(Mock.Of<IProviderAvailabilityService>());
        return services.BuildServiceProvider();
    }
}
