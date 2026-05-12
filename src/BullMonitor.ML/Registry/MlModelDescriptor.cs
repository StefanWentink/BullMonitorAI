using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;

namespace BullMonitor.ML.Registry;

/// <summary>
/// Describes a registered ML model: its identity, location on disk, and quality assessment.
/// Populated by <see cref="MlModelRegistry"/> at startup and on demand.
/// </summary>
public sealed record MlModelDescriptor(
    string Name,
    string Description,
    string ModelPath,
    string SidecarPath,
    bool ModelExists,
    MlModelMetrics? Metrics,
    ScenarioState State = ScenarioState.Enabled)
{
    /// <summary>Plain-language quality assessment based on AUC.</summary>
    public string QualityAssessment => Metrics?.Auc switch
    {
        null               => "Not yet trained — no data to assess.",
        < 0.52             => "⛔ Random noise — AUC near 50%. Do not use for scoring. Investigate data quality.",
        < 0.57             => "⚠️  Weak signal — slight edge over random but unreliable. Consider more data or feature engineering.",
        < 0.62             => "🟡 Moderate signal — useful as one factor among many. Monitor carefully.",
        < 0.67             => "🟢 Good signal — reliable predictor. Current weight is appropriate.",
        < 0.73             => "✅ Strong signal — high confidence. Consider increasing the ScoreWeight.",
        _                  => "🚀 Excellent signal — consider increasing ScoreWeight significantly and investigating what's driving it.",
    };

    /// <summary>Suggested action for the current AUC level.</summary>
    public string SuggestedAction => Metrics?.Auc switch
    {
        null               => "Run POST /api/ml/models/{name}/train to generate the first model.",
        < 0.52             => "Check that training data covers at least 6 months and that key features are not mostly -1 (missing). Retrain after fixing data gaps.",
        < 0.57             => "Add more training data (sync more stocks), check feature availability in /api/ml/predict/{ticker}, then retrain.",
        < 0.62             => "Model is usable. To improve: add sector-relative features or increase NumberOfTrees in appsettings.",
        < 0.67             => "Model is solid. Retrain monthly to keep up with market regime changes.",
        < 0.73             => "Strong model. Consider raising ScoreWeight from 0.05 to 0.08–0.10 after live validation.",
        _                  => "Exceptional. Run live validation for 4+ weeks before significantly increasing weight above 0.15.",
    };

    /// <summary>Whether the model is stale (trained more than 30 days ago).</summary>
    public bool IsStale => Metrics?.TrainedUtc is DateTime t && (DateTime.UtcNow - t).TotalDays > 30;
}
