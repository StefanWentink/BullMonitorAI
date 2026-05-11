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
/// Low-weight market-relative regime overlay using <c>market_relative_28d_16pct</c>.
/// Answers: "does this stock look likely to outperform SPY by ≥16% over 28 days?"
/// Deliberately narrow threshold (16%) keeps the positive rate low (7%) and signal clean.
/// <para>
/// Weight is intentionally small (configurable, default 0.05): this is a tiebreaker /
/// regime filter, not a primary signal. When the model is untrained the contributor
/// returns <see langword="null"/> and the engine re-normalises weights over the rest.
/// </para>
/// <para>
/// Long-term improvement: once <c>SpyReturn20d</c> and <c>SectorReturn20d</c> are added
/// to <see cref="MlFeatureVector"/>, retrain and switch to <c>sector_relative_28d_16pct</c>
/// which will then be genuinely sector-aware.
/// </para>
/// </summary>
public sealed class MarketRelativeMlContributor : IScoreContributor
{
    private const string ModelName = "market_relative_28d_16pct";

    private readonly PredictionEngine<MlFeatureVector, MlPrediction>? _engine;
    private readonly ILogger<MarketRelativeMlContributor> _logger;

    public string Name   => "MarketRelativeRegime";
    public double Weight { get; }
    public bool   IsLoaded => _engine is not null;

    public MarketRelativeMlContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<MarketRelativeMlContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.MarketRelativeWeight;
        _engine = LoadEngine(registry, options.Value.InferenceMinAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engine is null)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);
        var prediction = _engine.Predict(features);
        var score = (double)prediction.Probability * 100.0;
        return Task.FromResult<ScoreResult?>(new ScoreResult(score));
    }

    private static PredictionEngine<MlFeatureVector, MlPrediction>? LoadEngine(
        MlModelRegistry registry,
        double minAuc,
        ILogger logger)
    {
        var descriptor = registry.Get(ModelName);
        if (descriptor is null || !descriptor.ModelExists)
        {
            logger.LogInformation(
                "Market-relative model '{Name}' not found — contributor will return null until trained", ModelName);
            return null;
        }

        if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
        {
            logger.LogWarning(
                "Market-relative model '{Name}' AUC {Auc:F3} is below inference threshold {Min:F2} — skipping",
                ModelName, m.Auc, minAuc);
            return null;
        }

        try
        {
            var mlContext = new MLContext();
            var model = mlContext.Model.Load(descriptor.ModelPath, out _);
            logger.LogInformation(
                "Market-relative model '{Name}' loaded (AUC {Auc:F3})", ModelName, descriptor.Metrics?.Auc);
            return mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to load market-relative model '{Name}'", ModelName);
            return null;
        }
    }
}
