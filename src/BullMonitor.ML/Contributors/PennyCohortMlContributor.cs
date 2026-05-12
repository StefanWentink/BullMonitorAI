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
/// Three-model penny-cohort contributor for stocks priced $1–$20.
/// Each engine is gated to the price tier it was trained on — running a model outside
/// its training distribution produces garbage predictions (out-of-distribution).
///
/// <list type="bullet">
///   <item><term>penny_8to20_50pct</term> <description>50 % — best model (AUC 0.826, pos% 1.3) — $8–$20 small-cap tier</description></item>
///   <item><term>penny_3to8_75pct</term>  <description>30 % — near-penny tier (AUC 0.783, pos% 1.3) — $3–$8</description></item>
///   <item><term>penny_1to10_200pct</term><description>20 % — ultra-low-price signal (AUC 0.798, pos% 0.2) — $1–$10, very sparse</description></item>
/// </list>
///
/// For any given stock only the engines covering that stock's price range are used;
/// their weights are re-normalised to sum to 1.0.  Returns <see langword="null"/>
/// for stocks outside $1–$20 (engine re-normalises the dimension).
/// </summary>
public sealed class PennyCohortMlContributor : IScoreContributor
{
    // (ModelName, MinPrice inclusive, MaxPrice exclusive, EnsembleWeight)
    private static readonly (string Name, decimal MinPrice, decimal MaxPrice, double Weight)[] ModelSlots =
    [
        ("penny_8to20_50pct",  8m, 20m, 0.50),
        ("penny_3to8_75pct",   3m,  8m, 0.30),
        ("penny_1to10_200pct", 1m, 10m, 0.20),
    ];

    private readonly IReadOnlyList<(decimal MinPrice, decimal MaxPrice, double Weight, PredictionEngine<MlFeatureVector, MlPrediction> Engine)> _engines;
    private readonly ILogger<PennyCohortMlContributor> _logger;

    public string Name     => "PennyCohort";
    public double Weight   { get; }
    public bool   IsLoaded => _engines.Count >= 1;

    public PennyCohortMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<PennyCohortMlContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.PennyCohortWeight;
        _engines = LoadEngines(registry, options.Value.InferenceMinAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engines.Count == 0)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw?.PriceAtSnapshot is null)
            return Task.FromResult<ScoreResult?>(null);

        var price = raw.PriceAtSnapshot.Value;
        var features = FeatureBuilder.Build(raw, computeLabel: false);

        // Only run engines whose training price tier covers this stock.
        double weightSum = 0, scoreSum = 0;
        foreach (var (minPrice, maxPrice, weight, engine) in _engines)
        {
            if (price < minPrice || price >= maxPrice)
                continue;

            var prediction = engine.Predict(features);
            scoreSum  += (double)prediction.Probability * weight;
            weightSum += weight;
        }

        // No engine applied — stock is outside the $1–$20 penny universe.
        if (weightSum < double.Epsilon)
            return Task.FromResult<ScoreResult?>(null);

        var score = (scoreSum / weightSum) * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static IReadOnlyList<(decimal, decimal, double, PredictionEngine<MlFeatureVector, MlPrediction>)> LoadEngines(
        MlModelRegistry registry,
        double minAuc,
        ILogger logger)
    {
        var mlContext = new MLContext();
        var result = new List<(decimal, decimal, double, PredictionEngine<MlFeatureVector, MlPrediction>)>(ModelSlots.Length);

        foreach (var (name, minPrice, maxPrice, weight) in ModelSlots)
        {
            var descriptor = registry.Get(name);
            if (descriptor is null)
            {
                logger.LogWarning("Penny-cohort model '{Name}' not found in registry — skipping", name);
                continue;
            }

            if (descriptor.State == Configuration.ScenarioState.Disabled)
            {
                logger.LogInformation(
                    "Penny-cohort model '{Name}' is disabled — skipping inference", name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                logger.LogInformation(
                    "Penny-cohort model '{Name}' not yet trained at {Path} — skipping until trained",
                    name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                logger.LogWarning(
                    "Penny-cohort model '{Name}' AUC {Auc:F3} below inference threshold {Min:F2} — skipping",
                    name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model  = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((minPrice, maxPrice, weight, engine));
                logger.LogInformation("Penny-cohort model '{Name}' loaded (AUC {Auc:F3}, tier ${Min}–${Max})",
                    name, descriptor.Metrics?.Auc ?? 0, minPrice, maxPrice);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to load penny-cohort model '{Name}'", name);
            }
        }

        return result;
    }
}
