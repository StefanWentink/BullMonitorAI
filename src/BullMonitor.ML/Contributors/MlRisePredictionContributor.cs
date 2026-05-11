using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML;

namespace BullMonitor.ML.Contributors;

/// <summary>
/// Plugs the trained rise-prediction model into the scoring engine as an
/// <see cref="IScoreContributor"/>. Returns <c>null</c> when the model is
/// not loaded (file missing, accuracy below threshold) so the scoring engine
/// re-normalises weights over the remaining contributors gracefully.
/// </summary>
public sealed class MlRisePredictionContributor(
    IOptions<MlOptions> Options,
    ILogger<MlRisePredictionContributor> Logger) : IScoreContributor
{
    private readonly PredictionEngine<MlFeatureVector, MlPrediction>? _engine = LoadEngine(Options.Value, Logger);

    public string Name   => "MlRisePredictor";
    public double Weight => Options.Value.ScoreWeight;
    public bool   IsLoaded => _engine is not null;

    /// <summary>
    /// Returns the raw prediction for an already-built feature vector, or null when no model is loaded.
    /// </summary>
    public MlPrediction? Predict(MlFeatureVector features)
        => _engine?.Predict(features);

    /// <summary>
    /// Builds the inference row from <paramref name="data"/> and returns the full prediction,
    /// or null when the model is not loaded or the data is insufficient.
    /// </summary>
    public (MlPrediction Prediction, MlFeatureVector Features)? Predict(StockAnalysisData data)
    {
        if (_engine is null) return null;
        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null) return null;
        var features = FeatureBuilder.Build(raw, computeLabel: false);
        return (_engine.Predict(features), features);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engine is null)
            return Task.FromResult<ScoreResult?>(null);

        // Build a lightweight inference row from the already-loaded StockAnalysisData.
        // No DB round-trip — data was already fetched by the analysis query.
        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);
        var prediction = _engine.Predict(features);

        // Map probability 0–1 → score 0–100.
        var score = (double)prediction.Probability * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static PredictionEngine<MlFeatureVector, MlPrediction>? LoadEngine(
        MlOptions opts,
        ILogger logger)
    {
        var modelPath = Path.GetFullPath(opts.ModelPath);
        if (!File.Exists(modelPath))
        {
            logger.LogInformation(
                "ML model not found at {Path} — MlRisePredictionContributor will return null until trained",
                modelPath);
            return null;
        }

        try
        {
            var mlContext = new MLContext();
            var model = mlContext.Model.Load(modelPath, out _);
            return mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to load ML model from {Path}", modelPath);
            return null;
        }
    }
}
