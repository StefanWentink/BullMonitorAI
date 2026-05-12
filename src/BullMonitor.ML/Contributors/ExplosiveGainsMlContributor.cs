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
/// Two-model ensemble contributor targeting explosive short-term moves in small-cap stocks.
/// Answers: "is this sub-$50 stock set up for an explosive percentage gain?"
///
/// <list type="bullet">
///   <item><term>explosive_gains_t1500_t5200_t10125_t2060_t5045</term><description>60 % — primary signal (AUC 0.798, pos% 0.6 — high-precision, rare)</description></item>
///   <item><term>explosive_gains_t1500_t5150_t1075_t2040_t5040</term> <description>40 % — backstop  (AUC 0.782, pos% 1.1 — wider coverage)</description></item>
/// </list>
///
/// Price gate: returns <see langword="null"/> for stocks at or above $50 so the scoring
/// engine re-normalises weights over the remaining dimensions.  Both models were trained
/// exclusively on stocks below $50, so feeding large-cap stocks produces out-of-distribution
/// predictions that degrade accuracy.
/// </summary>
public sealed class ExplosiveGainsMlContributor : IScoreContributor
{
    private const decimal MaxPrice = 50m;

    // (ModelName, EnsembleWeight) — weights must sum to 1.0.
    private static readonly (string Name, double Weight)[] ModelSlots =
    [
        ("explosive_gains_t1500_t5200_t10125_t2060_t5045", 0.60),
        ("explosive_gains_t1500_t5150_t1075_t2040_t5040",  0.40),
    ];

    private readonly IReadOnlyList<(string Name, double Weight, PredictionEngine<MlFeatureVector, MlPrediction> Engine)> _engines;
    private readonly ILogger<ExplosiveGainsMlContributor> _logger;

    public string Name     => "ExplosiveGains";
    public double Weight   { get; }
    public bool   IsLoaded => _engines.Count >= 1;

    public ExplosiveGainsMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<ExplosiveGainsMlContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.ExplosiveGainsWeight;
        _engines = LoadEngines(registry, options.Value.InferenceMinAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engines.Count == 0)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        // Price gate: explosive-gain models were trained on sub-$50 stocks only.
        if (raw.PriceAtSnapshot is null or >= MaxPrice)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);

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
                logger.LogWarning("Explosive-gains model '{Name}' not found in registry — skipping", name);
                continue;
            }

            if (descriptor.State == Configuration.ScenarioState.Disabled)
            {
                logger.LogInformation(
                    "Explosive-gains model '{Name}' is disabled — skipping inference", name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                logger.LogInformation(
                    "Explosive-gains model '{Name}' not yet trained at {Path} — skipping until trained",
                    name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                logger.LogWarning(
                    "Explosive-gains model '{Name}' AUC {Auc:F3} below inference threshold {Min:F2} — skipping",
                    name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model  = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((name, weight, engine));
                logger.LogInformation("Explosive-gains model '{Name}' loaded (AUC {Auc:F3})",
                    name, descriptor.Metrics?.Auc ?? 0);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to load explosive-gains model '{Name}'", name);
            }
        }

        return result;
    }
}
