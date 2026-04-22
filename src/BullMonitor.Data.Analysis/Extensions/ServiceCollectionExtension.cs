using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Detectors;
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
        services.TryAddSingleton<IStockScoringEngine, StockScoringEngineAdapter>();
        services.TryAddSingleton<IStockAnalysisService, StockAnalysisService>();
        services.TryAddSingleton<IStockScoreSnapshotService, StockScoreSnapshotService>();

        // Signal detectors — executed in registration order by GetMomentumWatch
        services.AddTransient<ISignalDetector, SmartScoreLiftDetector>();
        services.AddTransient<ISignalDetector, ZacksRankDetector>();
        services.AddTransient<ISignalDetector, PtVelocityDetector>();
        services.AddTransient<ISignalDetector, ConsensusShiftDetector>();
        services.AddTransient<ISignalDetector, EpsSetupDetector>();
        services.AddTransient<ISignalDetector, ShortSqueezeDetector>();

        return services;
    }
}
