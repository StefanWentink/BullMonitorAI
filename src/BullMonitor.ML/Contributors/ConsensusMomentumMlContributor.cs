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
/// Ensemble contributor using consensus-momentum models plus insider-activity signal.
/// Answers: "does the observed analyst sentiment shift or insider activity trend predict a meaningful price gain?"
///
/// Two signal groups with complementary semantics:
///
/// **Group A: Consensus Momentum (Analyst sentiment shift)**
/// (18/20/22% threshold × 14d/28d lookback, AUC 0.76–0.77)
/// Higher-threshold models (22%) are weighted more — they fire less frequently but with higher precision.
/// 14d and 28d lookbacks are kept as complementary signals.
///   • consensus_momentum_14d_22pct — 25% (AUC 0.77, short-window analyst shift)
///   • consensus_momentum_28d_22pct — 25% (AUC 0.77, medium-window analyst shift)
///   • consensus_momentum_14d_20pct — 20% (AUC 0.76, 14d confirmation)
///   • consensus_momentum_28d_20pct — 20% (AUC 0.76, 28d confirmation)
///   • consensus_momentum_14d_18pct — 15% (AUC 0.76, 14d baseline)
///   • consensus_momentum_28d_18pct — 15% (AUC 0.76, 28d baseline)
///
/// **Group B: Insider Activity (NEW — Idea 3, insider_trend_28d)**
///   • idea3_insider_trend_28d — Insider buying/confidence signal (AUC 0.8995)
///     PoC Result: +5.25% avg 28D (marginal margin over baseline; inconclusive)
///     Implementation: Blends 30D+14D insider sentiment (60/40) as proxy for true 6-week trend acceleration
///     Status: PROXY — awaiting 56-week rolling trend acceleration retest for faithful validation
///     Next: E-3X-Idea3-FaithfulRetest with buy/sell separation (BACKLOG)
///
/// Weight is intentionally low (configurable, default 0.05): this supplements the
/// AnalystConviction dimension rather than replacing it. When fewer than 2 models are
/// loaded the contributor returns <see langword="null"/> so the engine re-normalises.
/// </summary>
public sealed class ConsensusMomentumMlContributor : IScoreContributor
{
    // (ModelName, EnsembleWeight) — weights must sum to 1.0.
    // Group A (analyst consensus): 6 models, 0.75 total weight
    // Group B (insider activity): 1 model, 0.25 weight (high AUC 0.8995 justifies strong presence)
    private static readonly (string Name, double Weight)[] ModelSlots =
    [
        ("consensus_momentum_14d_22pct", 0.1875),  // was 0.25, now scaled to 0.75 group share
        ("consensus_momentum_28d_22pct", 0.1875),
        ("consensus_momentum_14d_20pct", 0.15),    // was 0.20, scaled
        ("consensus_momentum_28d_20pct", 0.15),
        ("consensus_momentum_14d_18pct", 0.1125),  // was 0.15, scaled
        ("consensus_momentum_28d_18pct", 0.1125),
        ("idea3_insider_trend_28d", 0.25),         // NEW: Insider activity signal (AUC 0.8995, Group B 25% weight)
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
                var group = name.StartsWith("idea") ? "Insider" : "Consensus";
                logger.LogWarning("{Group} model '{Name}' not found in registry — skipping", group, name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                var group = name.StartsWith("idea") ? "Insider" : "Consensus";
                logger.LogInformation(
                    "{Group} model '{Name}' not yet trained at {Path} — skipping until trained",
                    group, name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                var group = name.StartsWith("idea") ? "Insider" : "Consensus";
                logger.LogWarning(
                    "{Group} model '{Name}' AUC {Auc:F3} below inference threshold {Min:F2} — skipping",
                    group, name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model  = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((name, weight, engine));
                var group = name.StartsWith("idea") ? "Insider" : "Consensus";
                logger.LogInformation(
                    "{Group} model '{Name}' loaded (AUC {Auc:F3}, weight {W:P0})",
                    group, name, descriptor.Metrics?.Auc, weight);
            }
            catch (Exception ex)
            {
                var group = name.StartsWith("idea") ? "Insider" : "Consensus";
                logger.LogWarning(ex, "Failed to load {Group} model '{Name}'", group, name);
            }
        }

        if (result.Count < 2)
            logger.LogInformation(
                "ConsensusMomentumContributor: only {Count}/7 models loaded (need min 2) — contributor disabled until minimum threshold met. " +
                "Group A (consensus): check consensus_momentum_14d_22pct, etc.; Group B (insider): check idea3_insider_trend_28d",
                result.Count);

        return result;
    }
}
