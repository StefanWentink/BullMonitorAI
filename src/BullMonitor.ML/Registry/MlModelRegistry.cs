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
        // Consolidation: dropped 3 interpolation/gap-fill variants (t20=0.60/t50=0.30, t5=1.75/t10=1.25/t20=0.55, t5=2.00/t50=0.55)
        new ExplosiveGainStrategy { Tier5Threshold = 2.00, Tier10Threshold = 1.25, Tier20Threshold = 0.60, Tier50Threshold = 0.45, MaxPriceFilter = 50 },  // AUC 0.798, pos% 0.6 ← primary (ExplosiveGainsMlContributor w=0.60)
        new ExplosiveGainStrategy { Tier5Threshold = 1.75, Tier10Threshold = 1.00, Tier20Threshold = 0.50, Tier50Threshold = 0.35, MaxPriceFilter = 50 },  // AUC 0.79,  pos% 1.0 ← ensemble pair
        new ExplosiveGainStrategy { Tier5Threshold = 1.50, Tier10Threshold = 0.75, Tier20Threshold = 0.40, Tier50Threshold = 0.40, MaxPriceFilter = 50 },  // AUC 0.782, pos% 1.1 ← backstop (ExplosiveGainsMlContributor w=0.40)

        // ── High-bar extrapolations ──────────────────────────────────────────
        new ExplosiveGainStrategy { Tier5Threshold = 2.25, Tier10Threshold = 1.50, Tier20Threshold = 0.70, Tier50Threshold = 0.45, MaxPriceFilter = 50 },  // expect AUC ~0.81, pos% ~0.5
        new ExplosiveGainStrategy { Tier5Threshold = 2.50, Tier10Threshold = 1.75, Tier20Threshold = 0.80, Tier50Threshold = 0.50, MaxPriceFilter = 50 },  // expect AUC ~0.82, pos% ~0.3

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
        // Consolidation: dropped penny_5to10_50pct (not wired), 3to20_55/65/45pct (interpolations/marginal)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.70), // penny_3to20_70pct   (AUC 0.80, pos% 0.9) ← cleanest signal
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.60), // penny_3to20_60pct   (AUC 0.80, pos% 1.3)
        new PennyCohortStrategy(minPrice: 3m, maxPrice: 20m, threshold: 0.50), // penny_3to20_50pct   (AUC 0.80, pos% 1.9)

        // ── Dropped Groups 4/5/6 (Squeeze AUC 0.761, EarningsMomentum AUC 0.75, ConsensusMomentum AUC 0.77)
        // Too contextual / low AUC / negligible weight — consolidated out.
        // Replaced by new DrawdownRisk and ConvictionDecay models.

        // ── Group 4: Drawdown Risk Predictor ──────────────────────────────────
        new DrawdownRiskStrategy(maxDrawdownThreshold: 0.15, horizonDays: 28, minPrice: 5m),  // NEW — predicts >15% drawdown in 28d

        // ── Group 5: Conviction Decay Predictor ───────────────────────────────
        new ConvictionDecayStrategy(decayThreshold: 10.0, horizonDays: 14, minPrice: 3m),     // NEW — predicts >10pt ConvictionScore drop in 14d

        // ── Group 6: Breakout Detectors (ML-02a/b) ──────────────────────────
        // Results analysis: 3d=5d (both→PriceAt7Days), 10d=15d (both→PriceAt14Days).
        // Duplicates and calm variants removed. Stricter calm gate didn't improve AUC.
        // breakout_5d_35pct dropped (AUC 0.716, below InferenceMinAuc).
        //
        // New: 20d variants (→PriceAt28Days) — features capture conditions 2+ weeks
        // before the breakout, catching signals the 1-week window may miss.

        // Short-window (→ PriceAt7Days)
        new WeeklyBreakoutStrategy(windowDays: 5, thresholdPct: 0.15),                        // AUC 0.805, pos% 2.1 — broadest signal
        new WeeklyBreakoutStrategy(windowDays: 5, thresholdPct: 0.20),                        // AUC 0.812, pos% 1.1 — best short-window
        new WeeklyBreakoutStrategy(windowDays: 5, thresholdPct: 0.25),                        // AUC 0.807, pos% 0.7 — base model

        // Medium-window (→ PriceAt14Days)
        new WeeklyBreakoutStrategy(windowDays: 10, thresholdPct: 0.25),                       // AUC 0.800, pos% 1.5 — sustained broad
        new WeeklyBreakoutStrategy(windowDays: 10, thresholdPct: 0.35),                       // AUC 0.807, pos% 0.7 — sustained breakout
        new WeeklyBreakoutStrategy(windowDays: 10, thresholdPct: 0.50),                       // AUC 0.872, pos% 0.3 — 🚀 flagship model

        // Long-window (→ PriceAt28Days) — features see 2+ weeks before event
        new WeeklyBreakoutStrategy(windowDays: 20, thresholdPct: 0.25),                       // NEW — broad, longer feature lookback
        new WeeklyBreakoutStrategy(windowDays: 20, thresholdPct: 0.35),                       // NEW — sustained, longer feature lookback
        new WeeklyBreakoutStrategy(windowDays: 20, thresholdPct: 0.40, calmDays: 10),         // AUC 0.799, pos% 1.2 — monthly breakout
        new WeeklyBreakoutStrategy(windowDays: 20, thresholdPct: 0.50),                       // NEW — extreme moves with longest lookback

        // ── Group 7: Consecutive-Up-Day Streak (ML-02c) ───────────────────────
        // Only magnitude-gated variants kept (pos% 5-8%). Without magnitude gate
        // pos% was 15-19% — too common to be a meaningful signal.
        // All no-gain and no-magnitude variants removed (AUC 0.617–0.677).
        new ConsecutiveRiseStrategy(streakLength: 6, minCumulativeGainPct: 0.08),              // AUC 0.736, pos% 8.0
        new ConsecutiveRiseStrategy(streakLength: 8, minCumulativeGainPct: 0.15),              // AUC 0.741, pos% 5.2 — best streak model
    ];

    private static readonly JsonSerializerOptions _jsonOpts =
        new() { PropertyNameCaseInsensitive = true };

    /// <summary>Returns the lifecycle state of a model (Enabled, Frozen, or Disabled).</summary>
    public ScenarioState GetState(string modelName) => Options.Value.GetState(modelName);

    /// <summary>Returns a descriptor (path + loaded metrics + lifecycle state) for every registered model.</summary>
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
            Metrics: metrics,
            State: GetState(modelName));
    }
}
