using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Tests.Helpers;

/// <summary>
/// Shared helpers for smoke-testing all import services with mocked DB dependencies
/// and real mine-provider HTTP calls.
/// </summary>
internal static class ImportServiceTestHelpers
{
    internal static IConfiguration BuildConfiguration() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

    internal static string ReadApiKey(IConfiguration config) =>
        config["FinancialModelingPrep:ApiKey"] ?? string.Empty;

    internal static string ReadTipRanksCookie(IConfiguration config) =>
        config["TipRanks:Cookie"] ?? string.Empty;

    /// <summary>
    /// Builds a service provider with only the specified mine providers registered.
    /// Use <see cref="ServiceProvider.GetRequiredService{T}"/> to resolve the provider.
    /// </summary>
    internal static ServiceProvider BuildProviderServices(
        IConfiguration configuration,
        Action<IServiceCollection> registerProviders)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddConsole());
        registerProviders(services);
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Creates a mock <see cref="IStockService"/> that returns a minimal stock entity for the given symbol.
    /// </summary>
    internal static Mock<IStockService> CreateStockServiceMock(string symbol, int stockId = 1)
    {
        var stock = new StockEntity
        {
            Id = stockId,
            Symbol = symbol,
            Name = $"{symbol} (Test)",
            IsActive = true,
        };

        var mock = new Mock<IStockService>();
        mock.Setup(s => s.GetBySymbol(symbol, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stock);
        mock.Setup(s => s.GetAllActive(It.IsAny<CancellationToken>()))
            .ReturnsAsync([stock]);

        return mock;
    }

    /// <summary>
    /// Creates a mock <see cref="IProviderAvailabilityService"/> that reports all stocks as available
    /// and silently accepts availability updates.
    /// </summary>
    internal static Mock<IProviderAvailabilityService> CreateAvailabilityServiceMock(
        int stockId,
        ProviderName providerName)
    {
        var status = new ProviderAvailabilityStatus
        {
            StockId = stockId,
            Provider = providerName,
            IsKnown = true,
        };

        var mock = new Mock<IProviderAvailabilityService>();
        mock.Setup(s => s.GetAvailability(stockId, providerName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(status);
        mock.Setup(s => s.GetAllAvailabilities(providerName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, ProviderAvailabilityStatus> { [stockId] = status });
        mock.Setup(s => s.SetAvailability(It.IsAny<ProviderAvailabilityStatus>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return mock;
    }

    /// <summary>
    /// Creates a mock <see cref="IRatingQueryService{T}"/> that reports no rating exists yet for today.
    /// </summary>
    internal static Mock<IRatingQueryService<T>> CreateRatingQueryMock<T>()
    {
        var mock = new Mock<IRatingQueryService<T>>();
        mock.Setup(q => q.HasRatingOnOrAfter(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        return mock;
    }

    /// <summary>
    /// Creates a mock <see cref="IEntityRepositoryService{T}"/> that captures inserted entities.
    /// </summary>
    internal static (Mock<IEntityRepositoryService<T>> Mock, List<T> Inserted) CreateRepositoryMock<T>()
        where T : class
    {
        var inserted = new List<T>();
        var mock = new Mock<IEntityRepositoryService<T>>();
        mock.Setup(r => r.Insert(It.IsAny<T>(), It.IsAny<CancellationToken>()))
            .Callback<T, CancellationToken>((entity, _) => inserted.Add(entity))
            .ReturnsAsync((T entity, CancellationToken _) => entity);
        mock.Setup(r => r.Insert(It.IsAny<List<T>>(), It.IsAny<CancellationToken>()))
            .Callback<List<T>, CancellationToken>((entities, _) => inserted.AddRange(entities))
            .ReturnsAsync((List<T> entities, CancellationToken _) => entities);
        return (mock, inserted);
    }

    /// <summary>
    /// Creates a mock <see cref="IStockPriceService"/> that reports no price exists for any date.
    /// </summary>
    internal static Mock<IStockPriceService> CreateStockPriceServiceMock()
    {
        var mock = new Mock<IStockPriceService>();
        mock.Setup(s => s.GetForStockOnDate(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StockPrice?)null);
        mock.Setup(s => s.GetLatestForStock(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StockPrice?)null);
        return mock;
    }

    /// <summary>
    /// Creates a mock <see cref="IDateTimeProvider"/> for the current UTC date.
    /// </summary>
    internal static Mock<IDateTimeProvider> CreateDateTimeProviderMock()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var yesterday = today.AddDays(-1);

        var mock = new Mock<IDateTimeProvider>();
        mock.Setup(d => d.Today).Returns(today);
        mock.Setup(d => d.UtcNow).Returns(DateTimeOffset.UtcNow);
        mock.Setup(d => d.MostRecentWorkingDay).Returns(yesterday);
        return mock;
    }

    internal static ILogger<T> CreateLogger<T>() =>
        LoggerFactory.Create(b => b.AddConsole()).CreateLogger<T>();
}
