using BullMonitor.Data.Analysis.Extensions;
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

        // Scoring engine — needed by RingOutcomeScoreContributor.
        // TryAdd so hosts that already register it via AddStockAnalysis() are unaffected.
        services.AddStockScoringEngineAdapter();

        // ── ML contributors DISABLED (May 2026) ──────────────────────────────────
        // All IScoreContributor registrations removed: F1 ≈ 0 across all models.
        // Models predict "negative" for virtually every stock (class imbalance exploitation).
        // Infrastructure (registry, trainers, session) is preserved for future retraining
        // once class imbalance, PR-AUC gating, and live validation are addressed.
        // See BACKLOG.md E-07 for unblock conditions.

        // Legacy single-model contributor kept for diagnostic endpoint only (not wired as IScoreContributor).
        services.AddSingleton<MlRisePredictionContributor>();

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
