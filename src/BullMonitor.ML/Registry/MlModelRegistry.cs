using System.Text.Json;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Labels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.ML.Registry;

/// <summary>
/// Knows about every registered ML model variant.
/// Resolves model paths, loads sidecar metrics, and exposes descriptors
/// for the admin API and Angular admin page.
/// </summary>
public sealed class MlModelRegistry(
    IOptions<MlOptions> Options,
    ILogger<MlModelRegistry> Logger)
{
    // Fail fast at startup if any two strategies share a ModelName.
    // Duplicates cause silent model overwrites and wrong strategy lookups.
    static MlModelRegistry()
    {
        var duplicates = AllStrategies
            .GroupBy(s => s.ModelName)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
            throw new InvalidOperationException(
                $"Duplicate ModelName(s) in MlModelRegistry.AllStrategies: {string.Join(", ", duplicates)}. " +
                "Each strategy must have a unique ModelName.");
    }
    // ── All registered strategies ─────────────────────────────────────────────
    // THIS LIST is the single registration point for every model.
    // A strategy class that is not listed here is invisible to:
    //   • the training pipeline (TrainEndpoints)
    //   • the inference pipeline (MlRisePredictionContributor)
    //   • the Angular admin page
    // When you add or rename a strategy class, add/update the entry here.
    // Duplicate ModelName values are caught at startup — see the constructor validation.
    public static readonly IReadOnlyList<ILabelStrategy> AllStrategies =
    [
        // ── Group 0: General cross-sectional ─────────────────────────────────
        new ExplosiveGainStrategy(),  // explosive_gains (AUC 0.757)

        // ── Group 1: Outperformer ensemble (beats absolute return threshold) ──
        // Weights: 7d_12pct 20%, 14d_18pct 30%, 28d_28pct 50%
        new AbsoluteReturnStrategy(days:  7, threshold: 0.12, minPrice: 10m),  // outperformer_7d_12pct  (AUC 0.838) ← ensemble 20%
        new AbsoluteReturnStrategy(days: 14, threshold: 0.18, minPrice:  8m),  // outperformer_14d_18pct (AUC 0.826) ← ensemble 30%
        new AbsoluteReturnStrategy(days: 28, threshold: 0.28, minPrice:  5m),  // outperformer_28d_28pct (AUC 0.822) ← ensemble 50%

        // ── Group 2: Market-relative regime overlay ───────────────────────────
        new MarketRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),      // market_relative_28d_16pct (AUC 0.775) ← MarketRelativeMlContributor

        // ── Group 3: Penny cohort badges ──────────────────────────────────────
        // Used as flags/badges only — not in the weighted score.
        new PennyCohortStrategy(minPrice: 1m, maxPrice: 10m, threshold: 2.00), // penny_1to10_200pct (AUC 0.812) — broad penny breakout
        new PennyCohortStrategy(minPrice: 5m, maxPrice: 10m, threshold: 0.50), // penny_5to10_50pct  (AUC 0.780) — near-penny conservative flag

        // ── Group 4: Short-squeeze detector ──────────────────────────────────
        new SqueezeStrategy(threshold: 0.18, minDaysToCover: 3m),              // squeeze_14d_18pct (AUC 0.761)

        // ── Group 5: Pre-earnings price-momentum ─────────────────────────────
        // Hypothesis: the N-day price move BEFORE an earnings event predicts the 28d post-event return.
        // 14-day lookback variants (short pre-earnings momentum window)
        new EarningsMomentumStrategy(threshold: 0.12, lookbackDays: 14),  // earnings_momentum_14d_12pct
        new EarningsMomentumStrategy(threshold: 0.14, lookbackDays: 14),  // earnings_momentum_14d_14pct
        new EarningsMomentumStrategy(threshold: 0.16, lookbackDays: 14),  // earnings_momentum_14d_16pct
        new EarningsMomentumStrategy(threshold: 0.18, lookbackDays: 14),  // earnings_momentum_14d_18pct
        new EarningsMomentumStrategy(threshold: 0.20, lookbackDays: 14),  // earnings_momentum_14d_20pct
        new EarningsMomentumStrategy(threshold: 0.22, lookbackDays: 14),  // earnings_momentum_14d_22pct
        new EarningsMomentumStrategy(threshold: 0.24, lookbackDays: 14),  // earnings_momentum_14d_24pct
        // 28-day lookback variants (medium pre-earnings momentum window)
        new EarningsMomentumStrategy(threshold: 0.12, lookbackDays: 28),  // earnings_momentum_28d_12pct
        new EarningsMomentumStrategy(threshold: 0.14, lookbackDays: 28),  // earnings_momentum_28d_14pct
        new EarningsMomentumStrategy(threshold: 0.16, lookbackDays: 28),  // earnings_momentum_28d_16pct
        new EarningsMomentumStrategy(threshold: 0.18, lookbackDays: 28),  // earnings_momentum_28d_18pct
        new EarningsMomentumStrategy(threshold: 0.20, lookbackDays: 28),  // earnings_momentum_28d_20pct
        new EarningsMomentumStrategy(threshold: 0.22, lookbackDays: 28),  // earnings_momentum_28d_22pct
        new EarningsMomentumStrategy(threshold: 0.24, lookbackDays: 28),  // earnings_momentum_28d_24pct

        // ── Group 6: Consensus-momentum ───────────────────────────────────────
        // Hypothesis: a sustained shift in analyst consensus over N days precedes above-average returns.
        // 14-day shift variants (short analyst sentiment velocity)
        new ConsensusMomentumStrategy(threshold: 0.12, lookbackDays: 14), // consensus_momentum_14d_12pct
        new ConsensusMomentumStrategy(threshold: 0.14, lookbackDays: 14), // consensus_momentum_14d_14pct
        new ConsensusMomentumStrategy(threshold: 0.16, lookbackDays: 14), // consensus_momentum_14d_16pct
        new ConsensusMomentumStrategy(threshold: 0.18, lookbackDays: 14), // consensus_momentum_14d_18pct
        new ConsensusMomentumStrategy(threshold: 0.20, lookbackDays: 14), // consensus_momentum_14d_20pct
        new ConsensusMomentumStrategy(threshold: 0.22, lookbackDays: 14), // consensus_momentum_14d_22pct
        new ConsensusMomentumStrategy(threshold: 0.24, lookbackDays: 14), // consensus_momentum_14d_24pct
        // 28-day shift variants (medium analyst sentiment velocity)
        new ConsensusMomentumStrategy(threshold: 0.12, lookbackDays: 28), // consensus_momentum_28d_12pct
        new ConsensusMomentumStrategy(threshold: 0.14, lookbackDays: 28), // consensus_momentum_28d_14pct
        new ConsensusMomentumStrategy(threshold: 0.16, lookbackDays: 28), // consensus_momentum_28d_16pct
        new ConsensusMomentumStrategy(threshold: 0.18, lookbackDays: 28), // consensus_momentum_28d_18pct
        new ConsensusMomentumStrategy(threshold: 0.20, lookbackDays: 28), // consensus_momentum_28d_20pct
        new ConsensusMomentumStrategy(threshold: 0.22, lookbackDays: 28), // consensus_momentum_28d_22pct
        new ConsensusMomentumStrategy(threshold: 0.24, lookbackDays: 28), // consensus_momentum_28d_24pct
    ];

    private static readonly JsonSerializerOptions _jsonOpts =
        new() { PropertyNameCaseInsensitive = true };

    /// <summary>Returns a descriptor (path + loaded metrics) for every registered model.</summary>
    public IReadOnlyList<MlModelDescriptor> GetAll()
        => AllStrategies.Select(s => Describe(s.ModelName)).ToList();

    /// <summary>Returns the descriptor for a single model by name, or null if unknown.</summary>
    public MlModelDescriptor? Get(string modelName)
    {
        var exists = AllStrategies.Any(s => s.ModelName == modelName);
        return exists ? Describe(modelName) : null;
    }

    /// <summary>Returns the label strategy for the given model name, or null.</summary>
    public ILabelStrategy? GetStrategy(string modelName)
        => AllStrategies.FirstOrDefault(s => s.ModelName == modelName);

    /// <summary>Resolves the absolute .zip path for a model.</summary>
    public string ModelPath(string modelName)
    {
        var baseDir = Path.GetDirectoryName(Path.GetFullPath(Options.Value.ModelPath))
                      ?? "models";
        return Path.Combine(baseDir, modelName, "model.zip");
    }

    /// <summary>Resolves the sidecar .json path for a model.</summary>
    public string SidecarPath(string modelName)
        => Path.ChangeExtension(ModelPath(modelName), ".json");

    private MlModelDescriptor Describe(string modelName)
    {
        var strategy = AllStrategies.First(s => s.ModelName == modelName);
        var modelPath = ModelPath(modelName);
        var sidecarPath = SidecarPath(modelName);

        MlModelMetrics? metrics = null;
        if (File.Exists(sidecarPath))
        {
            try
            {
                var json = File.ReadAllText(sidecarPath);
                metrics = JsonSerializer.Deserialize<MlModelMetrics>(json, _jsonOpts);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Failed to read sidecar for model {Name}", modelName);
            }
        }

        return new MlModelDescriptor(
            Name: modelName,
            Description: strategy.Description,
            ModelPath: modelPath,
            SidecarPath: sidecarPath,
            ModelExists: File.Exists(modelPath),
            Metrics: metrics);
    }
}
