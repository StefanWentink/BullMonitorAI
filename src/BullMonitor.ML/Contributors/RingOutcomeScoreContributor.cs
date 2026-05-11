using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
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
/// <see cref="IScoreContributor"/> backed by the ring-outcome FastTree model.
/// Answers: "does this stock's current Factor Ring profile predict a higher overall score in 60 days?"
///
/// Features: Factor Ring pillar/bridge scores, ForwardMomentumScore, ConvictionScore,
/// ScoreVelocity, RsRating, Finviz RSI/short-float/institutional ownership, EDGAR FCF/ROE.
///
/// Model is trained offline by <c>RingOutcomeTrainer</c> and saved at
/// <see cref="MlOptions.RingOutcomeModelPath"/>.  Returns <see langword="null"/>
/// gracefully when the model file is absent — the engine re-normalises over
/// the remaining contributors.
///
/// Requires an injected <see cref="IStockScoringEngine"/> so the ring scores are
/// computed on-demand for each stock during inference.
/// </summary>
public sealed class RingOutcomeScoreContributor : IScoreContributor
{
    private readonly PredictionEngine<MlRingFeatureVector, MlPrediction>? _engine;
    private readonly IStockScoringEngine _scoringEngine;
    private readonly StockAnalysisOptions _analysisOptions;
    private readonly ILogger<RingOutcomeScoreContributor> _logger;

    public string Name     => "RingOutcome";
    public double Weight   { get; }
    public bool   IsLoaded => _engine is not null;

    public RingOutcomeScoreContributor(
        IStockScoringEngine scoringEngine,
        IOptions<MlOptions> options,
        IOptions<StockAnalysisOptions> analysisOptions,
        ILogger<RingOutcomeScoreContributor> logger)
    {
        _scoringEngine   = scoringEngine;
        _analysisOptions = analysisOptions.Value;
        _logger          = logger;
        Weight           = options.Value.RingOutcomeWeight;
        _engine          = LoadEngine(options.Value.RingOutcomeModelPath, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engine is null)
            return Task.FromResult<ScoreResult?>(null);

        // Compute the ring result so RingFeatureBuilder has pillar/bridge scores available.
        var ringResult = _scoringEngine.ComputeRing(data, _analysisOptions);
        if (ringResult is null)
            return Task.FromResult<ScoreResult?>(null);

        var features    = RingFeatureBuilder.Build(data, ringResult);
        var prediction  = _engine.Predict(features);
        var probability = (double)prediction.Probability;
        var score       = Math.Round(probability * 100.0, 1);

        var subScores = new List<ScoreSubResult>
        {
            new("RingQuality",   "Ring Quality",   Math.Round((double)(features.OverallRingScore   == MlMissing.Value ? 0f : features.OverallRingScore)   * 100, 1), 0.50),
            new("ForwardSignal", "Forward Signal",  Math.Round((double)(features.ForwardMomentumScore == MlMissing.Value ? 0f : features.ForwardMomentumScore) * 100, 1), 0.50),
        };

        return Task.FromResult<ScoreResult?>(new ScoreResult(score, subScores));
    }

    private static PredictionEngine<MlRingFeatureVector, MlPrediction>? LoadEngine(
        string modelPath,
        ILogger logger)
    {
        var fullPath = Path.GetFullPath(modelPath);
        if (!File.Exists(fullPath))
        {
            logger.LogInformation(
                "RingOutcome model not found at {Path} — contributor inactive until trained",
                fullPath);
            return null;
        }

        try
        {
            var mlContext = new MLContext();
            var model     = mlContext.Model.Load(fullPath, out _);
            logger.LogInformation("RingOutcome model loaded from {Path}", fullPath);
            return mlContext.Model.CreatePredictionEngine<MlRingFeatureVector, MlPrediction>(model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load RingOutcome model from {Path}", fullPath);
            return null;
        }
    }
}
