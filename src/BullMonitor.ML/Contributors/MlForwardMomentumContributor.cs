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
/// Single forward-return momentum leaf combining three signal families:
/// Outperformer ensemble, Market-relative overlay, and Consensus-momentum ensemble.
///
/// All three answer the same core question: "will this stock generate an above-average
/// forward return?" — merging them into one leaf keeps the scoring panel readable and
/// gives one well-calibrated forward-return score rather than three near-duplicate dimensions.
///
/// <para><b>Outperformer (50 % of ensemble)</b></para>
/// <list type="bullet">
///   <item><term>outperformer_28d_28pct</term><description>25 % — best long-window signal  (AUC 0.83)</description></item>
///   <item><term>outperformer_14d_18pct</term><description>15 % — mid-window signal         (AUC 0.83)</description></item>
///   <item><term>outperformer_7d_12pct</term> <description>10 % — short-window signal       (AUC 0.84)</description></item>
/// </list>
///
/// <para><b>Market-relative overlay (20 % of ensemble)</b></para>
/// <list type="bullet">
///   <item><term>market_relative_28d_16pct</term><description>20 % — beats SPY by ≥16 % over 28d (AUC 0.77)</description></item>
/// </list>
///
/// <para><b>Consensus-momentum (30 % of ensemble)</b></para>
/// <list type="bullet">
///   <item><term>consensus_momentum_28d_22pct / 14d_22pct</term><description>7 % each — strongest threshold (AUC 0.77)</description></item>
///   <item><term>consensus_momentum_28d_20pct / 14d_20pct</term><description>6 % each — mid threshold      (AUC 0.76)</description></item>
///   <item><term>consensus_momentum_28d_18pct / 14d_18pct</term><description>2 % each — baseline           (AUC 0.75–0.76)</description></item>
/// </list>
///
/// Requires at least 2 models loaded; otherwise returns <see langword="null"/> (engine re-normalises).
/// </summary>
public sealed class MlForwardMomentumContributor : IScoreContributor
{
    // Ensemble weights must sum to 1.0.
    // Groups: Outperformer 50%, MarketRelative 20%, ConsensusMomentum 30%.
    private static readonly (string Name, double Weight)[] ModelSlots =
    [
        // Outperformer
        ("outperformer_28d_28pct",         0.25),
        ("outperformer_14d_18pct",         0.15),
        ("outperformer_7d_12pct",          0.10),
        // Market-relative overlay
        ("market_relative_28d_16pct",      0.20),
        // Consensus-momentum
        ("consensus_momentum_28d_22pct",   0.07),
        ("consensus_momentum_14d_22pct",   0.07),
        ("consensus_momentum_28d_20pct",   0.06),
        ("consensus_momentum_14d_20pct",   0.06),
        ("consensus_momentum_28d_18pct",   0.02),
        ("consensus_momentum_14d_18pct",   0.02),
    ];

    // Sub-score groups shown in the detail page.
    // Each entry: (GroupName, HumanLabel, Description, modelName prefixes that belong to it)
    private static readonly (string Name, string Label, string Description, string Prefix)[] Groups =
    [
        ("Outperformer",       "Outperformer",        "Probability of an absolute return beat (7–28d windows). Weight: 50%.",  "outperformer_"),
        ("MarketRelative",     "Market Relative",     "Probability of beating SPY by ≥16% over 28 days. Weight: 20%.",         "market_relative_"),
        ("ConsensusMomentum",  "Consensus Momentum",  "Probability of sustained analyst consensus shift (14–28d). Weight: 30%.", "consensus_momentum_"),
    ];

    private readonly IReadOnlyList<(string Name, double Weight, PredictionEngine<MlFeatureVector, MlPrediction> Engine)> _engines;
    private readonly ILogger<MlForwardMomentumContributor> _logger;

    public string Name     => "MlForwardMomentum";
    public double Weight   { get; }
    public bool   IsLoaded => _engines.Count >= 2;

    public MlForwardMomentumContributor(
        MlModelRegistry registry,
        IOptions<MlOptions> options,
        ILogger<MlForwardMomentumContributor> logger)
    {
        _logger = logger;
        Weight  = options.Value.MlForwardMomentumWeight;
        _engines = LoadEngines(registry, options.Value.InferenceMinAuc, logger);
    }

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        if (_engines.Count < 2)
            return Task.FromResult<ScoreResult?>(null);

        var raw = InferenceRowAdapter.FromAnalysisData(data);
        if (raw is null)
            return Task.FromResult<ScoreResult?>(null);

        var features = FeatureBuilder.Build(raw, computeLabel: false);

        // Accumulate per-model predictions, grouped for sub-score breakdown.
        // groupScores: prefix → (weightedProbSum, weightSum)
        var groupScores = new Dictionary<string, (double WeightedProb, double WeightSum)>(Groups.Length);
        foreach (var (_, _, _, prefix) in Groups)
            groupScores[prefix] = (0, 0);

        double totalWeightSum = 0, totalScoreSum = 0;

        foreach (var (name, weight, engine) in _engines)
        {
            var prob = (double)engine.Predict(features).Probability;
            totalScoreSum  += prob * weight;
            totalWeightSum += weight;

            var prefix = Groups.FirstOrDefault(g => name.StartsWith(g.Prefix, StringComparison.Ordinal)).Prefix;
            if (prefix is not null && groupScores.TryGetValue(prefix, out var g))
                groupScores[prefix] = (g.WeightedProb + prob * weight, g.WeightSum + weight);
        }

        if (totalWeightSum < double.Epsilon)
            return Task.FromResult<ScoreResult?>(null);

        var compositeScore = (totalScoreSum / totalWeightSum) * 100.0;

        // Build one ScoreSubResult per group (only include groups with at least one loaded engine).
        var subScores = Groups
            .Select(grp =>
            {
                var (wProb, wSum) = groupScores[grp.Prefix];
                if (wSum < double.Epsilon) return null;
                return new ScoreSubResult(
                    Name:   grp.Name,
                    Label:  grp.Label,
                    Score:  Math.Round((wProb / wSum) * 100.0, 1),
                    Weight: wSum / totalWeightSum);
            })
            .OfType<ScoreSubResult>()
            .ToList();

        return Task.FromResult<ScoreResult?>(new ScoreResult(Math.Round(compositeScore, 1), subScores));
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
                logger.LogWarning("Forward-momentum model '{Name}' not found in registry — skipping", name);
                continue;
            }

            if (descriptor.State == Configuration.ScenarioState.Disabled)
            {
                logger.LogInformation(
                    "Forward-momentum model '{Name}' is disabled — skipping inference", name);
                continue;
            }

            if (!descriptor.ModelExists)
            {
                logger.LogInformation(
                    "Forward-momentum model '{Name}' not yet trained at {Path} — skipping until trained",
                    name, descriptor.ModelPath);
                continue;
            }

            if (descriptor.Metrics is { Auc: < 1.0 } m && m.Auc < minAuc)
            {
                logger.LogWarning(
                    "Forward-momentum model '{Name}' AUC {Auc:F3} below inference threshold {Min:F2} — skipping",
                    name, m.Auc, minAuc);
                continue;
            }

            try
            {
                var model  = mlContext.Model.Load(descriptor.ModelPath, out _);
                var engine = mlContext.Model.CreatePredictionEngine<MlFeatureVector, MlPrediction>(model);
                result.Add((name, weight, engine));
                logger.LogInformation("Forward-momentum model '{Name}' loaded (AUC {Auc:F3})",
                    name, descriptor.Metrics?.Auc ?? 0);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to load forward-momentum model '{Name}'", name);
            }
        }

        return result;
    }
}
