using BullMonitor.Services.Stock.Configuration;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using Microsoft.Extensions.Configuration;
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
    public static IServiceCollection AddStockServices(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        if (configuration is not null)
            services.Configure<PriceImportOptions>(
                configuration.GetSection(PriceImportOptions.SectionName));
        else
            services.Configure<PriceImportOptions>(_ => { });

        services.AddSingleton<SyncProgressService>();
        services.AddSingleton<IProviderAvailabilityService, ProviderAvailabilityService>();

        services.AddSingleton<IPriceImportService, StockPriceImportService>();
        services.AddSingleton<IZacksSnapshotImportService, ZacksRatingImportService>();
        services.AddSingleton<ITipRanksRatingImportService, TipRanksRatingImportService>();
        services.AddSingleton<ITipRanksTimeSeriesService, TipRanksTimeSeriesService>();
        services.AddSingleton<IFmpSnapshotImportService, FmpRatingImportService>();
        services.AddSingleton<IYahooFinanceSnapshotImportService, YahooRatingImportService>();
        services.AddSingleton<IFinraShortImportService, FinraShortImportService>();
        services.AddSingleton<IFinraThresholdListImportService, FinraThresholdListImportService>();
        services.AddSingleton<IMacroImportService, MacroImportService>();
        services.AddSingleton<IExchangeRateImportService, ExchangeRateImportService>();
        services.AddSingleton<ISectorIndustrySyncService, SectorIndustrySyncService>();
        services.AddSingleton<IEdgarFundamentalsImportService, EdgarFundamentalsImportService>();
        services.AddSingleton<IFinvizSnapshotImportService, FinvizSnapshotImportService>();

        services.AddHttpClient();

        return services;
    }
}
