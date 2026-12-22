using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.Polygon.Providers;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using BullMonitor.Services.Stock.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Tests;

public sealed class TipRanksContainmentTests
{
    [Fact]
    public async Task RatingSyncAll_ProviderFailure_StopsAndPreservesAvailability()
    {
        var stocks = Enumerable.Range(1, 20)
            .Select(id => new StockEntity { Id = id, Symbol = $"S{id}", Name = $"Stock {id}" }).ToList();
        var stockQuery = new Mock<IStockService>();
        stockQuery.Setup(query => query.GetAllActive(It.IsAny<CancellationToken>())).ReturnsAsync(stocks);
        var availability = CreateAvailability();
        var ratingQuery = new Mock<IRatingQueryService<TipRanksRating>>();
        ratingQuery.Setup(query => query.GetStockIdsWithRatingOnOrAfter(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var provider = new Mock<IExternalDataProvider<ProviderResult<TipRanksData>>>();
        provider.SetupGet(value => value.ProviderName).Returns(ProviderName.TipRanks);
        provider.Setup(value => value.GetSnapshot(It.IsAny<ExternalApiRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExternalApiRequest request, CancellationToken _) => new ProviderResult<TipRanksData>
            {
                Symbol = request.Symbol, ProviderName = ProviderName.TipRanks, IsSuccess = false, ErrorMessage = "HTTP 404"
            });
        var services = CreateServices(stockQuery, availability);
        services.AddSingleton(provider.Object);
        services.AddSingleton(ratingQuery.Object);
        services.AddSingleton(Mock.Of<IEntityRepositoryService<TipRanksRating>>());
        services.AddSingleton(Mock.Of<IStockPriceService>());
        services.AddSingleton(Mock.Of<IEntityRepositoryService<StockPrice>>());
        services.AddSingleton(Mock.Of<ITipRanksTimeSeriesService>());
        using var serviceProvider = services.BuildServiceProvider();

        var result = await serviceProvider.GetRequiredService<ITipRanksRatingImportService>().SyncAll(CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("stopped after a failure");
        serviceProvider.GetRequiredService<SyncProgressService>().GetAll()["tipranks"].Message.Should().Contain("failed");
        provider.Verify(value => value.GetSnapshot(It.IsAny<ExternalApiRequest>(), It.IsAny<CancellationToken>()), Times.Between(1, 4, Moq.Range.Inclusive));
        availability.Verify(value => value.SetAvailability(It.IsAny<ProviderAvailabilityStatus>(), false, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PriceSyncAll_ProviderFailure_StopsAndPreservesAvailability()
    {
        var stocks = Enumerable.Range(1, 5)
            .Select(id => new StockLatestPriceData { Stock = new StockEntity { Id = id, Symbol = $"S{id}", Name = $"Stock {id}" } }).ToList();
        var stockQuery = new Mock<IStockService>();
        stockQuery.Setup(query => query.GetAllActiveIncludingLatestPrice(It.IsAny<CancellationToken>())).ReturnsAsync(stocks);
        var availability = CreateAvailability();
        var provider = new Mock<IExternalDataProvider<ProviderResult<TipRanksPriceData>>>();
        provider.SetupGet(value => value.ProviderName).Returns(ProviderName.TipRanks);
        provider.Setup(value => value.GetSnapshot(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string symbol, CancellationToken _) => new ProviderResult<TipRanksPriceData>
            {
                Symbol = symbol, ProviderName = ProviderName.TipRanks, IsSuccess = false, ErrorMessage = "HTTP 404"
            });
        var services = CreateServices(stockQuery, availability);
        services.AddSingleton(provider.Object);
        services.AddSingleton(Mock.Of<IExternalDataProvider<ProviderResult<YahooFinanceData>>>());
        services.AddSingleton(Mock.Of<IExternalDataProvider<ProviderResult<YahooFinanceBenchmarkData>>>());
        services.AddSingleton(Mock.Of<IPolygonGroupedDailyProvider>());
        services.AddSingleton(Mock.Of<IEntityRepositoryService<StockPrice>>());
        using var serviceProvider = services.BuildServiceProvider();

        var result = await serviceProvider.GetRequiredService<IPriceImportService>().UpdateAllLatestPrices(CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("stopped after a failure");
        serviceProvider.GetRequiredService<SyncProgressService>().GetAll()["prices"].Message.Should().Contain("failed");
        provider.Verify(value => value.GetSnapshot(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        availability.Verify(value => value.SetAvailability(It.IsAny<ProviderAvailabilityStatus>(), false, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SectorSync_ProviderFailure_StopsWithoutUpdatingStocks()
    {
        var candidates = Enumerable.Range(1, 5)
            .Select(id => new StockEntity { Id = id, Symbol = $"S{id}", Name = $"Stock {id}" }).ToList();
        var stockQuery = new Mock<IEntityQueryService<StockEntity>>();
        stockQuery.Setup(query => query.Get(It.IsAny<IQueryCommand<StockEntity, StockEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates);
        var sectorQuery = new Mock<IEntityQueryService<Sector>>();
        sectorQuery.Setup(query => query.Get(It.IsAny<IQueryCommand<Sector, Sector>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var industryQuery = new Mock<IEntityQueryService<Industry>>();
        industryQuery.Setup(query => query.Get(It.IsAny<IQueryCommand<Industry, Industry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var provider = new Mock<IExternalDataProvider<ProviderResult<TipRanksData>>>();
        provider.Setup(value => value.GetSnapshot(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string symbol, CancellationToken _) => new ProviderResult<TipRanksData>
            {
                Symbol = symbol, ProviderName = ProviderName.TipRanks, IsSuccess = false, ErrorMessage = "HTTP 404"
            });
        var stockRepository = new Mock<IEntityRepositoryService<StockEntity>>();
        var services = CreateServices(new Mock<IStockService>(), CreateAvailability());
        services.AddSingleton(stockQuery.Object);
        services.AddSingleton(sectorQuery.Object);
        services.AddSingleton(industryQuery.Object);
        services.AddSingleton(stockRepository.Object);
        services.AddSingleton(Mock.Of<IEntityRepositoryService<Sector>>());
        services.AddSingleton(Mock.Of<IEntityRepositoryService<Industry>>());
        services.AddSingleton(provider.Object);
        using var serviceProvider = services.BuildServiceProvider();

        var result = await serviceProvider.GetRequiredService<ISectorIndustrySyncService>().SyncAsync(CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("HTTP 404");
        provider.Verify(value => value.GetSnapshot(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        stockRepository.Verify(value => value.Update(It.IsAny<StockEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Mock<IProviderAvailabilityService> CreateAvailability()
    {
        var availability = new Mock<IProviderAvailabilityService>();
        availability.Setup(value => value.GetAllAvailabilities(ProviderName.TipRanks, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, ProviderAvailabilityStatus>());
        return availability;
    }

    private static ServiceCollection CreateServices(Mock<IStockService> stockQuery, Mock<IProviderAvailabilityService> availability)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStockServices();
        services.AddSingleton(stockQuery.Object);
        services.AddSingleton(availability.Object);
        services.AddSingleton(Mock.Of<IDateTimeProvider>());
        return services;
    }
}
