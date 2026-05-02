using BullMonitor.Data.Abstractions.Interfaces;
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

        // Combined forward-momentum leaf: Outperformer (50%) + MarketRelative (20%) + ConsensusMomentum (30%).
        // 10 underlying models, AUC 0.76–0.84. Replaces three separate contributors.
        // Requires ≥2 models loaded; returns null gracefully otherwise.
        services.AddSingleton<MlForwardMomentumContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<MlForwardMomentumContributor>());

        // Explosive-gains ensemble: 2 models (AUC 0.782–0.798). Price-gated at $50 — returns null
        // for large-cap stocks; engine re-normalises automatically. Weight 0.08.
        services.AddSingleton<ExplosiveGainsMlContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<ExplosiveGainsMlContributor>());

        // Penny-cohort ensemble: 3 price-tier models (AUC 0.783–0.826). Each engine fires only
        // for stocks in its trained price range ($1–$10, $3–$8, $8–$20). Weight 0.08.
        services.AddSingleton<PennyCohortMlContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<PennyCohortMlContributor>());

        // Legacy single-model contributor kept for backwards-compat until
        // the outperformer ensemble proves out in production.
        services.AddSingleton<MlRisePredictionContributor>();

        // Ring-outcome contributor: trained on Factor Ring pillar/bridge scores + EDGAR/Finviz.
        // Answers: "does the current ring profile predict a higher score in 60 days?"
        // Inactive until models/ring-outcome.zip is produced by RingOutcomeTrainer.
        services.AddSingleton<RingOutcomeScoreContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<RingOutcomeScoreContributor>());

        // Score-anomaly contributor: SrCnn on StockScoreHistory time series.
        // Returns null when fewer than 30 history snapshots exist.
        // High anomaly + falling trend → watch signal in PortfolioIntelligenceService.
        services.AddSingleton<ScoreAnomalyContributor>();
        services.AddSingleton<IScoreContributor>(sp => sp.GetRequiredService<ScoreAnomalyContributor>());

        // Trainer: registered as singleton so it can be invoked from a scheduled job
        services.AddSingleton<RisePredictionTrainer>();
        services.AddSingleton<RingOutcomeTrainer>();

        // Training session: tracks live train-all progress — polled by GET /api/ml/models/train-status
        services.AddSingleton<MlTrainingSession>();

        // Registry: discovers all model definitions and their on-disk metrics
        services.AddSingleton<MlModelRegistry>();

        return services;
    }
}
