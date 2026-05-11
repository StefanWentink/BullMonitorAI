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
/// Ensemble of the three best outperformer models, weighted by time-horizon confidence:
/// <list type="bullet">
///   <item><term>outperformer_28d_28pct</term><description>50 % — primary 28-day signal (AUC 0.80)</description></item>
///   <item><term>outperformer_14d_18pct</term><description>30 % — 14-day confirmation signal (AUC 0.79)</description></item>
///   <item><term>outperformer_7d_12pct</term><description>20 % — short-term momentum signal (AUC 0.79)</description></item>
/// </list>
/// Returns <see langword="null"/> when no models are loaded so the scoring engine
/// re-normalises remaining dimensions gracefully.
/// </summary>
public sealed class OutperformerMlContributor : IScoreContributor
{
    // (ModelName, EnsembleWeight) — weights must sum to 1.0.
    private static readonly (string Name, double Weight)[] ModelSlots =
    [
        ("outperformer_28d_28pct", 0.50),
        ("outperformer_14d_18pct", 0.30),
        ("outperformer_7d_12pct",  0.20),
    ];

    private readonly IReadOnlyList<(string Name, double Weight, PredictionEngine<MlFeatureVector, MlPrediction> Engine)> _engines;
    private readonly ILogger<OutperformerMlContributor> _logger;
    private readonly double _weight;

    public string Name    => "OutperformerEnsemble";
    public double Weight  => _weight;
    public bool   IsLoaded => _engines.Count > 0;

    public OutperformerMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<OutperformerMlContributor> logger)
    {
        _logger = logger;
        _weight = options.Value.OutperformerWeight;
        var minAuc = options.Value.InferenceMinAuc;

        _engines = LoadEngines(registry, minAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engines.Count == 0)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);

        // Weighted average probability across loaded models.
        double weightSum = 0, scoreSum = 0;
        foreach (var (_, weight, engine) in _engines)
        {
            var prediction = engine.Predict(features);
            scoreSum  += prediction.Probability * weight;
            weightSum += weight;
        }

        if (weightSum == 0)
            return Task.FromResult<ScoreResult?>(null);

        // Re-normalise in case some models failed to load (partial ensemble).
        var score = (scoreSum / weightSum) * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static IReadOnlyList<(string, double, PredictionEngine<MlFeatureVector, MlPrediction>)> LoadEngines(
        MlModelRegistry registry,
        double minAuc,
        ILogger logger)
    {
        var mlContext = new MLContext();
        var result = new List<(string, double, PredictionEngine<MlFeatureVector, MlPrediction>)>();

        foreach (var (name, weight) in ModelSlots)
        {
            var descriptor = registry.Get(name);
            if (descriptor is null)
            {
                logger.LogWarning("Outperformer model '{Name}' not found in registry — skipping", name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                logger.LogInformation(
                    "Outperformer model '{Name}' has no trained file at {Path} — skipping until trained",
                    name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                logger.LogWarning(
                    "Outperformer model '{Name}' AUC {Auc:F3} is below inference threshold {Min:F2} — skipping",
                    name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((name, weight, engine));
                logger.LogInformation(
                    "Outperformer model '{Name}' loaded (AUC {Auc:F3}, ensemble weight {Weight:P0})",
                    name, descriptor.Metrics?.Auc, weight);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to load outperformer model '{Name}' — skipping", name);
            }
        }

        return result;
    }
}
