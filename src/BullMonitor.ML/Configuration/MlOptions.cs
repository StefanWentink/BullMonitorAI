using System.Text.Json.Serialization;

namespace BullMonitor.ML.Configuration;

public sealed class MlOptions
{
    public const string SectionName = "ML";

    /// <summary>Path to the trained model .zip file. Relative to content root.</summary>
    public string ModelPath { get; set; } = "models/rise-predictor.zip";

    /// <summary>
    /// Minimum AUC (area under ROC curve) before the model is saved.
    /// AUC is the correct acceptance metric for imbalanced binary classification.
    /// 0.5 = random; 0.65 = decent signal; 0.75+ = strong.
    /// </summary>
    public double MinAucThreshold { get; set; } = 0.60;

    /// <summary>
    /// Minimum model validation accuracy before the model is loaded for inference.
    /// Kept for backwards compatibility but MinAucThreshold is the primary gate.
    /// </summary>
    public double MinAccuracyThreshold { get; set; } = 0.55;

    /// <summary>
    /// Weight of the ML signal in the overall scoring engine.
    /// Start low (0.05) and increase only after cross-validation confirms predictive power.
    /// </summary>
    public double ScoreWeight { get; set; } = 0.05;

    /// <summary>
    /// Weight of the outperformer ensemble contributor dimension.
    /// Combines 28d/14d/7d outperformer models into a single forward-return probability signal.
    /// </summary>
    public double OutperformerWeight { get; set; } = 0.12;

    /// <summary>
    /// Weight of the market-relative regime overlay contributor.
    /// Uses market_relative_28d_16pct as a low-weight regime filter.
    /// </summary>
    public double MarketRelativeWeight { get; set; } = 0.05;

    /// <summary>
    /// Weight of the consensus-momentum ensemble contributor.
    /// Uses the six best consensus-momentum models (18/20/22% × 14d/28d, AUC 0.76–0.77).
    /// Keep low — this supplements AnalystConviction rather than replacing it.
    /// </summary>
    public double ConsensusMomentumWeight { get; set; } = 0.05;

    /// <summary>
    /// Combined forward-momentum leaf: Outperformer ensemble + MarketRelative + ConsensusMomentum.
    /// Replaces three separate contributors with a single well-calibrated forward-return score.
    /// Ten underlying models; AUC range 0.76–0.84.
    /// </summary>
    public double MlForwardMomentumWeight { get; set; } = 0.15;

    /// <summary>
    /// Weight of the explosive-gains ensemble contributor.
    /// Fires only for stocks priced below $50. Returns null (re-normalises) for larger stocks.
    /// Uses two-model ensemble: primary AUC 0.798 (pos% 0.6) + backstop AUC 0.782 (pos% 1.1).
    /// </summary>
    public double ExplosiveGainsWeight { get; set; } = 0.08;

    /// <summary>
    /// Weight of the penny-cohort badge contributor.
    /// Fires only for stocks priced $1–$20. Each engine is gated to its trained price tier.
    /// Best model: penny_8to20_50pct (AUC 0.826). Returns null for stocks above $20.
    /// </summary>
    public double PennyCohortWeight { get; set; } = 0.08;

    /// <summary>
    /// Weight of the defensive-overlay contributor (Idea 5: short-interest filter).
    /// Single-model gate designed to dampen high-short, low-conviction picks.
    /// PoC: +5.47% avg 28D return (AUC 0.9366, 59.1% win rate).
    /// Keep low (0.02) — acts as insurance overlay, not a primary upside engine.
    /// Status: PROXY IMPLEMENTATION (uses DaysToCover as short-interest proxy).
    /// Next: Real FINRA borrow-cost curves + Altman Z-score (E-3X-Idea5-Implementation).
    /// </summary>
    public double DefensiveOverlayWeight { get; set; } = 0.02;

    /// <summary>
    /// Minimum AUC a loaded model must have in its sidecar metrics before it is used for
    /// inference. Models with AUC below this threshold are skipped gracefully.
    /// </summary>
    public double InferenceMinAuc { get; set; } = 0.72;

    /// <summary>Number of training months to include when retraining. Default: 18 months.</summary>
    public int TrainingMonths { get; set; } = 18;

    /// <summary>Number of trees in the FastTree ensemble.</summary>
    public int NumberOfTrees { get; set; } = 200;

    /// <summary>Number of leaves per tree.</summary>
    public int NumberOfLeaves { get; set; } = 20;

    /// <summary>Minimum data points per leaf (prevents overfitting on small groups).</summary>
    public int MinDataPointsPerLeaf { get; set; } = 10;

    /// <summary>Learning rate.</summary>
    public double LearningRate { get; set; } = 0.1;

    // ── Phase 5 additions ─────────────────────────────────────────────────────

    /// <summary>
    /// Path to the trained ring-outcome model .zip file, relative to content root.
    /// Trained offline using Factor Ring pillar/bridge scores + EDGAR/Finviz features.
    /// </summary>
    public string RingOutcomeModelPath { get; set; } = "models/ring-outcome.zip";

    /// <summary>
    /// Weight of the ring-outcome contributor in the overall scoring blend.
    /// Returns null when the model file is absent — engine re-normalises.
    /// </summary>
    public double RingOutcomeWeight { get; set; } = 0.10;

    /// <summary>
    /// Number of historical score snapshots to include in the anomaly-detection window.
    /// Minimum 30 days needed for SrCnn to produce reliable results.
    /// </summary>
    public int AnomalyWindowDays { get; set; } = 90;

    /// <summary>
    /// Weight of the score-anomaly contributor in the overall scoring blend.
    /// High anomaly score (stock deviating from its own history) counts as a caution signal;
    /// keep low so it supplements rather than dominates the engine.
    /// </summary>
    public double AnomalyWeight { get; set; } = 0.05;

    /// <summary>
    /// SrCnn anomaly detection sensitivity (0.0–1.0).
    /// Higher values detect more anomalies; lower values only flag extreme deviations.
    /// </summary>
    public double AnomalySensitivity { get; set; } = 0.35;

    // ── Training improvements ─────────────────────────────────────────────────

    /// <summary>
    /// Use LightGBM instead of FastTree for training. LightGBM often achieves 5–10% better AUC
    /// on financial tabular data due to histogram binning and leaf-wise growth.
    /// </summary>
    public bool UseLightGbm { get; set; } = true;

    /// <summary>
    /// Recency weighting half-life in days. A row from this many days ago gets 50% the weight
    /// of the most recent row. Set to 0 to disable recency weighting.
    /// </summary>
    public int RecencyHalfLifeDays { get; set; } = 90;

    /// <summary>
    /// Number of monthly walk-forward checkpoints to retain for ensemble blending (#7).
    /// The inference pipeline averages probabilities across the last N checkpoints.
    /// Set to 1 to disable ensemble (use only the latest model).
    /// </summary>
    public int EnsembleCheckpoints { get; set; } = 3;

    // ── Scenario lifecycle ─────────────────────────────────────────────────

    /// <summary>
    /// Scenarios listed here are completely disabled — skipped during both training and inference.
    /// Their model files and metrics remain on disk. Use for stale or experimental strategies.
    /// Values are <see cref="ILabelStrategy.ModelName"/> strings.
    /// </summary>
    public List<string> DisabledScenarios { get; set; } = [];

    /// <summary>
    /// Scenarios listed here are frozen — skipped during training but still used for inference.
    /// Use when a model works well and you don't want retraining to regress it while developing others.
    /// Values are <see cref="ILabelStrategy.ModelName"/> strings.
    /// </summary>
    public List<string> FrozenScenarios { get; set; } = [];

    /// <summary>Returns the lifecycle state of a scenario by its <see cref="ILabelStrategy.ModelName"/>.</summary>
    public ScenarioState GetState(string modelName)
    {
        if (DisabledScenarios.Contains(modelName, StringComparer.OrdinalIgnoreCase))
            return ScenarioState.Disabled;
        if (FrozenScenarios.Contains(modelName, StringComparer.OrdinalIgnoreCase))
            return ScenarioState.Frozen;
        return ScenarioState.Enabled;
    }
}

/// <summary>
/// Lifecycle state of an ML scenario.
/// <list type="bullet">
///   <item><term>Enabled</term><description>Active — trained and used for inference.</description></item>
///   <item><term>Frozen</term><description>Locked — not retrained, but existing model is used for inference.</description></item>
///   <item><term>Disabled</term><description>Off — skipped for both training and inference. Model files preserved.</description></item>
/// </list>
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ScenarioState
{
    Enabled,
    Frozen,
    Disabled,
}
