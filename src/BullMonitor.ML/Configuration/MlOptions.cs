namespace BullMonitor.ML.Configuration;

public sealed class MlOptions
{
    public const string SectionName = "ML";

    /// <summary>Path to the trained model .zip file. Relative to content root.</summary>
    public string ModelPath { get; set; } = "models/rise-predictor.zip";

    /// <summary>
    /// Minimum model validation accuracy before the model is loaded for inference.
    /// If accuracy falls below this threshold, the contributor returns null (graceful degradation).
    /// </summary>
    public double MinAccuracyThreshold { get; set; } = 0.55;

    /// <summary>
    /// Weight of the ML signal in the overall scoring engine.
    /// Start low (0.05) and increase only after cross-validation confirms predictive power.
    /// </summary>
    public double ScoreWeight { get; set; } = 0.05;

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
