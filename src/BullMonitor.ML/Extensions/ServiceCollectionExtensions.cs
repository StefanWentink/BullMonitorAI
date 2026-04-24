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

        // Contributor: weight starts at 0.05 — increase after cross-validation confirms signal
        services.AddSingleton<MlRisePredictionContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<MlRisePredictionContributor>());

        // Trainer: registered as singleton so it can be invoked from a scheduled job
        services.AddSingleton<RisePredictionTrainer>();

        // Registry: discovers all model definitions and their on-disk metrics
        services.AddSingleton<MlModelRegistry>();

        return services;
    }
}
