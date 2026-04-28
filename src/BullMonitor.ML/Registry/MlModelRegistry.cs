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
        // ── Group 0: Explosive gains (small-cap / penny, capped $50) ─────────
        // Retained: AUC ≥ 0.78 from last retrain. Dropped 7 variants with AUC ≤ 0.77 / pos% ≥ 1.9%.
        // Pattern: raising all tiers proportionally lifts AUC; t50 acts as quality gate.
        // Target pos% zone: 0.5–1.3% — cleaner signal, lower false-positive rate.

        // ── Retained top performers ───────────────────────────────────────────
        new ExplosiveGainStrategy { Tier5Threshold = 2.00, Tier10Threshold = 1.25, Tier20Threshold = 0.60, Tier50Threshold = 0.45, MaxPriceFilter = 50 },  // AUC 0.798, pos% 0.6 ← primary (ExplosiveGainsMlContributor w=0.60)
        new ExplosiveGainStrategy { Tier5Threshold = 1.75, Tier10Threshold = 1.00, Tier20Threshold = 0.50, Tier50Threshold = 0.35, MaxPriceFilter = 50 },  // AUC 0.79,  pos% 1.0 ← ensemble pair
        new ExplosiveGainStrategy { Tier5Threshold = 1.50, Tier10Threshold = 0.75, Tier20Threshold = 0.40, Tier50Threshold = 0.40, MaxPriceFilter = 50 },  // AUC 0.782, pos% 1.1 ← backstop (ExplosiveGainsMlContributor w=0.40)
        // scrapped: t5150_t1075_t2040_t5035 (AUC 0.78) — redundant, t50 only −0.05 from backstop above; covered by new t5200_t5045 variant
        new ExplosiveGainStrategy { Tier5Threshold = 1.50, Tier10Threshold = 0.75, Tier20Threshold = 0.60, Tier50Threshold = 0.30, MaxPriceFilter = 50 },  // AUC 0.78, pos% 1.2 — high t20 distinct signal
        // scrapped: t5150_t1075_t2050_t5030 (AUC 0.78) — interpolates backstop and high-t20; no differentiation

        // ── New variants — extrapolate winning direction (higher, proportionally scaled) ──
        // Hypothesis: AUC ceiling not yet reached; each row tightens the bar by ~12-15%.
        new ExplosiveGainStrategy { Tier5Threshold = 2.25, Tier10Threshold = 1.50, Tier20Threshold = 0.70, Tier50Threshold = 0.45, MaxPriceFilter = 50 },  // NEW — expect AUC ~0.81, pos% ~0.5
        new ExplosiveGainStrategy { Tier5Threshold = 2.50, Tier10Threshold = 1.75, Tier20Threshold = 0.80, Tier50Threshold = 0.50, MaxPriceFilter = 50 },  // NEW — expect AUC ~0.82, pos% ~0.3
        new ExplosiveGainStrategy { Tier5Threshold = 1.75, Tier10Threshold = 1.25, Tier20Threshold = 0.55, Tier50Threshold = 0.40, MaxPriceFilter = 50 },  // NEW — fills gap between rank-1 and rank-2
        new ExplosiveGainStrategy { Tier5Threshold = 2.00, Tier10Threshold = 1.25, Tier20Threshold = 0.60, Tier50Threshold = 0.55, MaxPriceFilter = 50 },  // NEW — raised t50 cap on best config (0.45→0.55)

        // ── Group 1: Outperformer ensemble (beats absolute return threshold) ──
        // Weights: 7d_12pct 20%, 14d_18pct 30%, 28d_28pct 50%
        new AbsoluteReturnStrategy(days:  7, threshold: 0.12, minPrice: 10m),  // outperformer_7d_12pct  (AUC 0.838) ← ensemble 20%
        new AbsoluteReturnStrategy(days: 14, threshold: 0.18, minPrice:  8m),  // outperformer_14d_18pct (AUC 0.826) ← ensemble 30%
        new AbsoluteReturnStrategy(days: 28, threshold: 0.28, minPrice:  5m),  // outperformer_28d_28pct (AUC 0.822) ← ensemble 50%

        // ── Group 2: Market-relative regime overlay ───────────────────────────
        new MarketRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),      // market_relative_28d_16pct (AUC 0.775) ← MarketRelativeMlContributor

        // ── Group 3: Penny cohort badges ──────────────────────────────────────
        // Used as flags/badges only — not in the weighted score.
        // Surprise finding: $3–$20 cohort trains as a valid "breakout stock" tier — not contaminated.
        // penny_1to10_200pct AUC dropped 0.80→0.77 this run due to very sparse positives (775/331K, pos% 0.2%);
        // high between-run variance — demoted to watch list, kept for ultra-low-priced coverage only.
        new PennyCohortStrategy(minPrice: 1m, maxPrice: 10m, threshold: 2.00), // penny_1to10_200pct  (AUC 0.798, pos% 0.2) ← PennyCohortMlContributor w=0.20 — ultra-low-price signal
        new PennyCohortStrategy(minPrice: 3m, maxPrice:  8m, threshold: 0.75), // penny_3to8_75pct    (AUC 0.783, pos% 1.3) ← PennyCohortMlContributor w=0.30 — near-penny breakout
        new PennyCohortStrategy(minPrice: 8m, maxPrice: 20m, threshold: 0.50), // penny_8to20_50pct   (AUC 0.826, pos% 1.3) ← PennyCohortMlContributor w=0.50 — best penny model
        new PennyCohortStrategy(minPrice: 5m, maxPrice: 10m, threshold: 0.50), // penny_5to10_50pct   (AUC 0.78,  pos% 2.2) ← reference / not wired
        // penny_3to20: originally feared cohort contamination — retrain proved it valid (AUC 0.79–0.80).
        // Dropped 40pct (AUC 0.78, pos% 3.0% — too noisy). Kept 45–70pct.
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.70), // penny_3to20_70pct   (AUC 0.80, pos% 0.9) ← cleanest signal
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.65), // penny_3to20_65pct   (AUC 0.80, pos% 1.1)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.60), // penny_3to20_60pct   (AUC 0.80, pos% 1.3)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.55), // penny_3to20_55pct   (AUC 0.80, pos% 1.6)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.50), // penny_3to20_50pct   (AUC 0.80, pos% 1.9)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.45), // penny_3to20_45pct   (AUC 0.79, pos% 2.4) ← marginal, watch
        // dropped penny_3to20_40pct (AUC 0.78, pos% 3.0%) — noisy
        // deferred penny_3to8_* and penny_8to20_* — not needed, 3to20 cohort is sufficient

        // ── Group 4: Short-squeeze detector ──────────────────────────────────
        new SqueezeStrategy(threshold: 0.18, minDaysToCover: 3m),              // squeeze_14d_18pct (AUC 0.761)

        // ── Group 5: Pre-earnings price-momentum ─────────────────────────────
        // Hypothesis: the N-day price move BEFORE an earnings event predicts the 28d post-event return.
        // Only the two highest-AUC threshold variants are kept per lookback (AUC 0.74-0.75).
        // EarningsMomentum models are contextual (badge-only: fires when DaysUntilEarnings ≤ 21).
        // 28-day lookback — sweet spot threshold: 22–24%
        new EarningsMomentumStrategy(threshold: 0.24, lookbackDays: 28),  // earnings_momentum_26d_24pct (AUC 0.75) ← best 28d

        // ── Group 6: Consensus-momentum ───────────────────────────────────────
        // Hypothesis: a sustained shift in analyst consensus over N days precedes above-average returns.
        // Cut: 12–16% variants (AUC 0.74–0.75, positive rate ≥ 8% — too noisy).
        // Keep: 18–22% variants (AUC 0.76–0.77, positive rate 5–7% — clean signal).
        // Wire as ConsensusMomentumMlContributor (ensemble, weight ≈ 0.05).
        new ConsensusMomentumStrategy(threshold: 0.22, lookbackDays: 28), // consensus_momentum_28d_22pct (AUC 0.77)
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
