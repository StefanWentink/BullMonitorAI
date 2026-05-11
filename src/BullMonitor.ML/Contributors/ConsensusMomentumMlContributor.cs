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
/// Ensemble contributor using the six best consensus-momentum models
/// (18/20/22% threshold × 14d/28d lookback, AUC 0.76–0.77).
///
/// Answers: "does the observed analyst sentiment shift predict a meaningful price gain?"
/// Higher-threshold models (22%) are weighted more — they fire less frequently but with
/// higher precision. 14d and 28d lookbacks are kept as complementary signals.
///
/// <list type="bullet">
///   <item><term>consensus_momentum_14d_22pct</term><description>25 % — strongest short-window signal (AUC 0.77)</description></item>
///   <item><term>consensus_momentum_28d_22pct</term><description>25 % — strongest medium-window signal (AUC 0.77)</description></item>
///   <item><term>consensus_momentum_14d_20pct</term><description>20 % — 14d confirmation (AUC 0.76)</description></item>
///   <item><term>consensus_momentum_28d_20pct</term><description>20 % — 28d confirmation (AUC 0.76)</description></item>
///   <item><term>consensus_momentum_14d_18pct</term><description>15 % — 14d baseline (AUC 0.76)</description></item>
///   <item><term>consensus_momentum_28d_18pct</term><description>15 % — 28d baseline (AUC 0.76)</description></item>
/// </list>
///
/// Weight is intentionally low (configurable, default 0.05): this supplements the
/// AnalystConviction dimension rather than replacing it. When fewer than 2 models are
/// loaded the contributor returns <see langword="null"/> so the engine re-normalises.
/// </summary>
public sealed class ConsensusMomentumMlContributor : IScoreContributor
{
    // (ModelName, EnsembleWeight) — weights must sum to 1.0.
    private static readonly (string Name, double Weight)[] ModelSlots =
    [
        ("consensus_momentum_14d_22pct", 0.25),
        ("consensus_momentum_28d_22pct", 0.25),
        ("consensus_momentum_14d_20pct", 0.20),
        ("consensus_momentum_28d_20pct", 0.20),
        ("consensus_momentum_14d_18pct", 0.15),
        ("consensus_momentum_28d_18pct", 0.15),
    ];

    private readonly IReadOnlyList<(string Name, double Weight, PredictionEngine<MlFeatureVector, MlPrediction> Engine)> _engines;
    private readonly ILogger<ConsensusMomentumMlContributor> _logger;

    public string Name    => "ConsensusMomentum";
    public double Weight  { get; }
    public bool   IsLoaded => _engines.Count >= 2;

    public ConsensusMomentumMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<ConsensusMomentumMlContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.ConsensusMomentumWeight;
        _engines = LoadEngines(registry, options.Value.InferenceMinAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        // Require at least two models to form a meaningful ensemble.
        if (_engines.Count < 2)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);

        // Weighted average probability across loaded models — re-normalise if partial ensemble.
        double weightSum = 0, scoreSum = 0;
        foreach (var (_, weight, engine) in _engines)
        {
            var prediction = engine.Predict(features);
            scoreSum  += (double)prediction.Probability * weight;
            weightSum += weight;
        }

        if (weightSum < double.Epsilon)
            return Task.FromResult<ScoreResult?>(null);

        var score = (scoreSum / weightSum) * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static IReadOnlyList<(string, double, PredictionEngine<MlFeatureVector, MlPrediction>)> LoadEngines(
        MlModelRegistry registry,
        double minAuc,
        ILogger logger)
    {
        var mlContext = new MLContext();
        var result = new List<(string, double, PredictionEngine<MlFeatureVector, MlPrediction>)>(ModelSlots.Length);

        foreach (var (name, weight) in ModelSlots)
        {
            var descriptor = registry.Get(name);
            if (descriptor is null)
            {
                logger.LogWarning("Consensus-momentum model '{Name}' not found in registry — skipping", name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                logger.LogInformation(
                    "Consensus-momentum model '{Name}' not yet trained at {Path} — skipping until trained",
                    name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                logger.LogWarning(
                    "Consensus-momentum model '{Name}' AUC {Auc:F3} below inference threshold {Min:F2} — skipping",
                    name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model  = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((name, weight, engine));
                logger.LogInformation(
                    "Consensus-momentum model '{Name}' loaded (AUC {Auc:F3}, weight {W:P0})",
                    name, descriptor.Metrics?.Auc, weight);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to load consensus-momentum model '{Name}'", name);
            }
        }

        if (result.Count < 2)
            logger.LogInformation(
                "ConsensusMomentumContributor: only {Count}/6 models loaded — contributor disabled until at least 2 are trained",
                result.Count);

        return result;
    }
}
