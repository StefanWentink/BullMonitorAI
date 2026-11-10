using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Contributors;
using BullMonitor.ML.Registry;
using BullMonitor.ML.Training;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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

        // ── ML contributors: SELECTIVE RE-ENABLE (Nov 2026) ─────────────────────────────
        // Previous disable (May 2026): F1 ≈ 0 across all models (class imbalance exploitation).
        // NEW: Two high-AUC proxy models trained using improved feature engineering (Phase 1):
        //   1. DefensiveOverlayMlContributor (Idea 5: short-interest filter, AUC 0.9366)
        //   2. ConsensusMomentumMlContributor enhanced with insider-trend model (Idea 3: AUC 0.8995)
        // These models both beat all existing trained strategies and warrant production integration.
        // Rationale: AUC threshold gating (≥0.72 per InferenceMinAuc) ensures only high-confidence models load.
        // Fallback: null return triggers graceful engine re-normalisation when models unavailable.
        // Status: PROXY IMPLEMENTATIONS — Idea 5 uses DaysToCover, Idea 3 uses 30D/14D sentiment.
        // Next: Faithful implementations (real borrow costs for Idea 5, 56-week acceleration for Idea 3).

        // ── Defensive overlay (Idea 5 short-interest filter) ──
        services.AddSingleton<IScoreContributor>(sp =>
            new DefensiveOverlayMlContributor(
                sp.GetRequiredService<MlModelRegistry>(),
                sp.GetRequiredService<IOptions<MlOptions>>(),
                sp.GetRequiredService<ILogger<DefensiveOverlayMlContributor>>()));

        // ── Consensus momentum + insider trend (Group A analyst sentiment + Group B Idea 3) ──
        services.AddSingleton<IScoreContributor>(sp =>
            new ConsensusMomentumMlContributor(
                sp.GetRequiredService<MlModelRegistry>(),
                sp.GetRequiredService<IOptions<MlOptions>>(),
                sp.GetRequiredService<ILogger<ConsensusMomentumMlContributor>>()));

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
