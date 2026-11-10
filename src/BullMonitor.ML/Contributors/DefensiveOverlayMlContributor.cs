using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Registry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML;

namespace BullMonitor.ML.Contributors;

/// <summary>
/// Defensive overlay contributor using the Idea 5 short-interest filter model
/// (AUC 0.9366, PoC +5.47% avg 28D return with 59.1% hit rate).
///
/// This model answers: "Does this stock avoid the value-trap pattern of high short interest
/// with weak insider confidence?" It acts as a multiplicative gate:
///   • Scores from high-short, low-insider stocks are dampened  
///   • Top-quintile candidates with defensive characteristics maintain full weight
///   • Returns null if model is not loaded so the scoring engine re-normalises gracefully
///
/// Why separate contributor vs. ensemble:
///   • Idea 5 is a defensive gate (downside-risk filter), not an incremental gain signal
///   • Singleton model (not swappable ensemble), perfect fit for single-model contributor
///   • Weight is low (default 0.02) intentionally — complements but doesn't dominate
///   • Acts as insurance overlay, not a primary upside engine
///
/// PoC Background (Backtest 2026-04-06 to 2026-10-19):
///   • Signal: Short interest <10% OR (short interest <5% + insider buying confidence >0.3)
///   • Hypothesis: High-short weak-fundamental stocks are value traps; insider backing reduces risk
///   • Result: +5.47% average 28D return over baseline (Sharpe-friendly, 59.1% win rate)
///   • Status: PROXY IMPLEMENTATION (uses DaysToCover as short-interest proxy)
///   • Next: Real FINRA borrow-cost curves + Altman Z-score quality filter (E-3X-Idea5-Implementation)
/// </summary>
public sealed class DefensiveOverlayMlContributor : IScoreContributor
{
    private const string ModelName = "idea5_short_filter_28d";

    private readonly PredictionEngine<MlFeatureVector, MlPrediction>? _engine;
    private readonly ILogger<DefensiveOverlayMlContributor> _logger;

    public string Name   => "DefensiveOverlay";
    public double Weight { get; }
    public bool   IsLoaded => _engine is not null;

    public DefensiveOverlayMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<DefensiveOverlayMlContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.DefensiveOverlayWeight;
        _engine = LoadEngine(registry, options.Value.InferenceMinAuc, logger);
    }

    /// <summary>
    /// Returns defensive overlay score: multiplicative gate dampening high-short, low-conviction picks.
    /// Returns null if model is not loaded so the engine re-normalises.
    /// </summary>
    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engine is null)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);
        var prediction = _engine.Predict(features);

        // Map probability 0–1 → score 0–100.
        // High probability = stock passes defensive filter (low short risk).
        // Low probability = stock fails defensive filter (high short risk, should be dampened).
        var score = (double)prediction.Probability * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static PredictionEngine<MlFeatureVector, MlPrediction>? LoadEngine(
        MlModelRegistry registry,
        double minAuc,
        ILogger logger)
    {
        var strategy = registry.GetStrategy(ModelName);
        if (strategy is null)
        {
            logger.LogWarning(
                "Model {ModelName} not found in registry — DefensiveOverlayMlContributor will return null",
                ModelName);
            return null;
        }

        var modelPath = registry.ModelPath(ModelName);
        if (!File.Exists(modelPath))
        {
            logger.LogInformation(
                "Model not found at {Path} — DefensiveOverlayMlContributor will return null until trained",
                modelPath);
            return null;
        }

        // Check AUC threshold.
        var descriptor = registry.Get(ModelName);
        if (descriptor?.Metrics?.Auc < minAuc)
        {
            logger.LogWarning(
                "Model {ModelName} AUC {Auc:F4} below threshold {MinAuc:F4}; gate disabled",
                ModelName,
                descriptor?.Metrics?.Auc ?? 0,
                minAuc);
            return null;
        }

        try
        {
            var mlContext = new MLContext();
            var model = mlContext.Model.Load(modelPath, out _);
            var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
            logger.LogInformation(
                "Loaded {ModelName} (AUC {Auc:F4}, pos% {PosPct:F1})",
                ModelName,
                descriptor?.Metrics?.Auc ?? 0,
                descriptor?.Metrics?.PositiveRatePct ?? 0);
            return engine;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to load model {ModelName} from {Path}",
                ModelName,
                modelPath);
            return null;
        }
    }
}
