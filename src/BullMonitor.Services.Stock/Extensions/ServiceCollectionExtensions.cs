using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Services.Stock.Extensions;

/// <summary>
/// Extension methods for registering stock services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers stock import services following Dependency Inversion Principle
    /// </summary>
    public static IServiceCollection AddStockServices(this IServiceCollection services)
    {
        services.AddSingleton<SyncProgressService>();
        services.AddSingleton<IProviderAvailabilityService, ProviderAvailabilityService>();

        services.AddSingleton<IPriceImportService, StockPriceImportService>();
        services.AddSingleton<IStockImportService, StockImportService>();
        services.AddSingleton<IZacksSnapshotImportService, ZacksRatingImportService>();
        services.AddSingleton<ITipRanksRatingImportService, TipRanksRatingImportService>();
        services.AddSingleton<IFmpSnapshotImportService, FmpRatingImportService>();
        services.AddSingleton<IYahooFinanceSnapshotImportService, YahooRatingImportService>();

        return services;
    }
}
