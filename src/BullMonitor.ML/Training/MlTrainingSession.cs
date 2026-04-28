namespace BullMonitor.ML.Training;

public enum TrainingRunStatus { Idle, Running, Completed }

public enum ModelTrainingStatus { Queued, Loading, Training, Saved, Skipped, Failed }

/// <summary>Outcome of a single model's training run.</summary>
public sealed record TrainingResult(
    bool Saved,
    string SkipReason = "",
    int ApplicableRows = 0,
    int PositiveRows = 0,
    double? Auc = null);

/// <summary>Outcome per-model within a train-all session.</summary>
public sealed record ModelTrainingResult(
    string ModelName,
    ModelTrainingStatus Status,
    DateTime? StartedUtc,
    DateTime? FinishedUtc,
    string? Reason,
    int ApplicableRows = 0,
    int PositiveRows = 0,
    double? Auc = null);

/// <summary>
/// In-memory singleton tracking the active train-all session.
/// Updated by the training endpoint as each model starts and finishes.
/// Frontend polls GET /api/ml/models/train-status to display live progress.
/// </summary>
public sealed class MlTrainingSession
{
    private readonly object _lock = new();
    private List<ModelTrainingResult> _results = [];

    public TrainingRunStatus RunStatus { get; private set; } = TrainingRunStatus.Idle;
    public DateTime? StartedUtc { get; private set; }
    public DateTime? FinishedUtc { get; private set; }

    public IReadOnlyList<ModelTrainingResult> Results
    {
        get { lock (_lock) return [.. _results]; }
    }

    public void Begin(IEnumerable<string> modelNames)
    {
        lock (_lock)
        {
            RunStatus   = TrainingRunStatus.Running;
            StartedUtc  = DateTime.UtcNow;
            FinishedUtc = null;
            _results    = [.. modelNames.Select(n =>
                new ModelTrainingResult(n, ModelTrainingStatus.Queued, null, null, null))];
        }
    }

    public void SetLoading(string name)
        => Mutate(name, r => r with { Status = ModelTrainingStatus.Loading });

    public void SetTraining(string name)
        => Mutate(name, r => r with { Status = ModelTrainingStatus.Training, StartedUtc = DateTime.UtcNow });

    public void SetSaved(string name, int applicableRows, int positiveRows, double auc)
        => Mutate(name, r => r with { Status = ModelTrainingStatus.Saved, FinishedUtc = DateTime.UtcNow, ApplicableRows = applicableRows, PositiveRows = positiveRows, Auc = auc });

    public void SetSkipped(string name, string reason, int applicableRows = 0, int positiveRows = 0, double? auc = null)
        => Mutate(name, r => r with { Status = ModelTrainingStatus.Skipped, FinishedUtc = DateTime.UtcNow, Reason = reason, ApplicableRows = applicableRows, PositiveRows = positiveRows, Auc = auc });

    public void SetFailed(string name, string reason, int applicableRows = 0)
        => Mutate(name, r => r with { Status = ModelTrainingStatus.Failed, FinishedUtc = DateTime.UtcNow, Reason = reason, ApplicableRows = applicableRows });

    public void Complete()
    {
        lock (_lock)
        {
            RunStatus   = TrainingRunStatus.Completed;
            FinishedUtc = DateTime.UtcNow;
        }
    }

    private void Mutate(string name, Func<ModelTrainingResult, ModelTrainingResult> update)
    {
        lock (_lock)
        {
            var idx = _results.FindIndex(r => r.ModelName == name);
            if (idx >= 0) _results[idx] = update(_results[idx]);
        }
    }
}
