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
}
