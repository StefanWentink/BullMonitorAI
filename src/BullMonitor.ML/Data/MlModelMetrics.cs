namespace BullMonitor.ML.Data;

/// <summary>
/// Training statistics persisted alongside the model zip as a JSON sidecar.
/// Saved to &lt;ModelPath&gt;.json (e.g. models/rise_prediction.json).
/// </summary>
public sealed record MlModelMetrics(
    DateTime TrainedUtc,
    int TotalRows,
    int PositiveRows,
    double PositiveRatePct,
    DateOnly TrainingFrom,
    DateOnly TrainingTo,
    double Accuracy,
    double Auc,
    double F1Score,
    double LogLoss);
