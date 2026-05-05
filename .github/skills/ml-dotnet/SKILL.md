---
name: ml-dotnet
description: >-
  IScoreContributor injection, ML.NET pipeline, PredictionEnginePool usage
---

# ML.NET & Scoring Intelligence — BullMonitor Reference

## When ML makes sense here

The scoring engine is currently a **hand-crafted weighted formula**. ML becomes valuable when:
1. You have enough historical data to train on (price outcomes vs past scores).
2. You want the system to **learn** which signals actually predicted gains, rather than using your domain assumptions.
3. You want features like **anomaly detection** (detect stocks behaving unlike their historical pattern).

Prerequisites before ML:
- `StockScoringEngine` must be injectable (not static)
- At least 12 months of `StockRating` + `StockPrice` history for training data
- Application layer in place (ML models injected as `IScoreContributor`)

---

## Injection point — IScoreContributor

Design the scoring engine to accept plug-in score contributors:

```csharp
// BullMonitor.Data.Abstractions/Interfaces/IScoreContributor.cs
public interface IScoreContributor
{
    string Name { get; }
    double Weight { get; }
    Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken ct);
}
```

`StockScoringEngine` (once injectable) collects all `IScoreContributor` from DI:

```csharp
public sealed class StockScoringEngine(
    IEnumerable<IScoreContributor> contributors,
    IOptions<StockAnalysisOptions> options)
{
    public async Task<ScoringResult> ComputeAsync(StockAnalysisData data, CancellationToken ct)
    {
        var scores = await Task.WhenAll(contributors.Select(c => c.ComputeAsync(data, ct)));
        return WeightedScore(scores.Where(s => s is not null).ToList()!, options.Value);
    }
}
```

Existing dimension computers become `IScoreContributor` implementations.
ML models are additional contributors that can be injected without touching the engine.

---

## ML.NET — recommended approach

```xml
<PackageReference Include="Microsoft.ML" Version="3.*" />
<PackageReference Include="Microsoft.ML.FastTree" Version="3.*" />  <!-- gradient boosting -->
<PackageReference Include="Microsoft.ML.TimeSeries" Version="3.*" /> <!-- anomaly detection -->
```

### Use case 1: Price outcome prediction (supervised)

Train a model on: `StockRating features → 3-month forward return bucket (positive/flat/negative)`.

```csharp
public sealed class MlOutcomeScoreContributor(IOptions<MlOptions> opts) : IScoreContributor
{
    private readonly PredictionEngine<MlFeatureVector, MlPrediction>? _engine = LoadEngine(opts);

    public string Name => "MlOutcome";
    public double Weight => 0.10; // start low until validated

    public Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken ct)
    {
        if (_engine is null) return Task.FromResult<ScoreResult?>(null); // graceful degradation

        var features = data.ToMlFeatureVector();
        if (features is null) return Task.FromResult<ScoreResult?>(null);

        var prediction = _engine.Predict(features);
        return Task.FromResult<ScoreResult?>(new ScoreResult(prediction.PositiveProbability * 100));
    }
}
```

### Use case 2: Anomaly detection (unsupervised)

Detect when a stock's scoring profile deviates unusually from its own history — a potential signal of data quality issues or unusual market conditions.

```csharp
// Uses ML.NET's SrCnn anomaly detection on time-series score sequences
builder.Services.AddSingleton<IAnomalyDetector, SrCnnAnomalyDetector>();
```

---

## Training data schema

```csharp
public sealed class MlFeatureVector
{
    // Scoring inputs (normalised to 0–1)
    [LoadColumn(0)] public float AnalystConviction { get; set; }
    [LoadColumn(1)] public float Momentum { get; set; }
    [LoadColumn(2)] public float Fundamental { get; set; }
    [LoadColumn(3)] public float Growth { get; set; }
    [LoadColumn(4)] public float RsRating { get; set; }
    [LoadColumn(5)] public float ShortInterest { get; set; }
    [LoadColumn(6)] public float EarningsBeatStreak { get; set; }
    // Label: was the stock up > 10% in the next 90 days?
    [LoadColumn(7), ColumnName("Label")] public bool WasWinner { get; set; }
}

public sealed class MlPrediction
{
    [ColumnName("PredictedLabel")] public bool IsWinner { get; set; }
    public float PositiveProbability { get; set; }
}
```

---

## Model lifecycle

| Phase | Description |
|---|---|
| **Training** | Offline job — reads `StockRating` + `StockPrice` history → trains binary classifier → saves `.zip` model file |
| **Loading** | On application startup, load model from file path (configurable) |
| **Inference** | `PredictionEngine<T,P>` — thread-safe singleton via `PredictionEnginePool<T,P>` |
| **Retraining** | Monthly job (Aspire SyncWorker) — retrain on latest 18 months of data |

```csharp
// Thread-safe prediction engine pool (required — PredictionEngine is NOT thread-safe)
builder.Services.AddPredictionEnginePool<MlFeatureVector, MlPrediction>()
    .FromFile(opts.ModelPath, watchForChanges: true);
```

---

## Scoring contribution rules (applies to ML too)

- ML signal weight starts at `0.05–0.10` — never dominant on day one.
- If `_engine` is null (model not loaded), return `null` — coverage penalty handles it.
- Never hard-code an ML score to 0 — `null` means "no data", 0 means "bearish signal".
- ML model file path is configuration, not hardcoded.
- Model accuracy threshold gate: if model accuracy falls below 55% on validation set, don't load.

---

## References
- [ML.NET overview](https://learn.microsoft.com/dotnet/machine-learning/how-does-mldotnet-work)
- [ML.NET binary classification tutorial](https://learn.microsoft.com/dotnet/machine-learning/tutorials/sentiment-analysis)
- [PredictionEnginePool (thread-safe)](https://learn.microsoft.com/dotnet/machine-learning/how-to-guides/serve-model-web-api-ml-net#register-predictionenginepool-for-use-in-the-application)
- [ML.NET time series anomaly detection](https://learn.microsoft.com/dotnet/machine-learning/tutorials/phone-calls-anomaly-detection)

