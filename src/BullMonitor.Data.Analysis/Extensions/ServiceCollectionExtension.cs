using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace BullMonitor.Data.Analysis.Extensions;

public static class ServiceCollectionExtension
{
    /// <summary>
    /// Registers the stock analysis service.
    /// Requires <c>AddBullMonitorDbContext()</c> to already be registered (provides <c>IStockAnalysisQuery</c>).
    /// </summary>
    public static IServiceCollection AddStockAnalysis(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<StockAnalysisOptions>(
            configuration.GetSection(StockAnalysisOptions.SectionName));

        services.AddMemoryCache();
        services.TryAddSingleton<IStockAnalysisService, StockAnalysisService>();
        services.TryAddSingleton<IStockScoreSnapshotService, StockScoreSnapshotService>();

        return services;
    }
}
