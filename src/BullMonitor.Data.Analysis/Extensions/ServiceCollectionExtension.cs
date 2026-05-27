using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Detectors;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Services;
using BullMonitor.Data.Analysis.Services.V2;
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
    public static IServiceCollection AddStockScoringEngineAdapter(
        this IServiceCollection services)
    {
        services.TryAddSingleton<ScoringEngineV2>();
        services.TryAddSingleton<IStockScoringEngine, StockScoringEngineAdapter>();
        return services;
    }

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

        services.AddStockScoringEngineAdapter();
        services.TryAddSingleton<IStockAnalysisService, StockAnalysisService>();
        services.TryAddSingleton<IStockScoreSnapshotService, StockScoreSnapshotService>();
        services.TryAddSingleton<IPortfolioIntelligenceService, PortfolioIntelligenceService>();
        services.TryAddSingleton<IThesisTrackerService, ThesisTrackerService>();

        // Signal detectors — executed in registration order by GetMomentumWatch
        // All detectors are stateless; registered as Singleton consistent with project convention.
        services.AddSingleton<ISignalDetector, SmartScoreLiftDetector>();
        services.AddSingleton<ISignalDetector, ZacksRankDetector>();
        services.AddSingleton<ISignalDetector, PtVelocityDetector>();
        services.AddSingleton<ISignalDetector, ConsensusShiftDetector>();
        services.AddSingleton<ISignalDetector, EpsSetupDetector>();
        services.AddSingleton<ISignalDetector, ShortSqueezeDetector>();

        return services;
    }
}
