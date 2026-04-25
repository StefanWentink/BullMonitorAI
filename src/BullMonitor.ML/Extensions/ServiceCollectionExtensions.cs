using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Contributors;
using BullMonitor.ML.Registry;
using BullMonitor.ML.Training;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.ML.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMlScoring(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<MlOptions>(configuration.GetSection(MlOptions.SectionName));

        // Outperformer ensemble: 28d/14d/7d models weighted 50/30/20.
        // Returns null gracefully when untrained — engine re-normalises remaining dimensions.
        services.AddSingleton<OutperformerMlContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<OutperformerMlContributor>());

        // Market-relative regime overlay: market_relative_28d_16pct at low weight (0.05).
        services.AddSingleton<MarketRelativeMlContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<MarketRelativeMlContributor>());

        // Legacy single-model contributor kept for backwards-compat until
        // the outperformer ensemble proves out in production.
        services.AddSingleton<MlRisePredictionContributor>();

        // Trainer: registered as singleton so it can be invoked from a scheduled job
        services.AddSingleton<RisePredictionTrainer>();

        // Training session: tracks live train-all progress — polled by GET /api/ml/models/train-status
        services.AddSingleton<MlTrainingSession>();

        // Registry: discovers all model definitions and their on-disk metrics
        services.AddSingleton<MlModelRegistry>();

        return services;
    }
}
