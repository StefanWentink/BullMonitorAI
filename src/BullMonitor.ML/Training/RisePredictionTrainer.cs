using System.Text.Json;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Labels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML;
using Microsoft.ML.Trainers.FastTree;

namespace BullMonitor.ML.Training;

/// <summary>
/// Trains a FastTree binary classifier on <see cref="MlFeatureVector"/> rows
/// and saves the model as a <c>.zip</c> file.
///
/// Call <see cref="TrainAndSaveAsync"/> from a background job or a CLI tool —
/// never from a hot API path.
/// </summary>
public sealed class RisePredictionTrainer(
    IOptions<MlOptions> Options,
    ILogger<RisePredictionTrainer> Logger)
{
    public async Task<TrainingResult> TrainAndSaveAsync(
        IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch,
        CancellationToken cancellationToken,
        ILabelStrategy strategy,
        DateOnly? trainingFrom = null,
        DateOnly? trainingTo = null)
    {
        // Filter to rows this strategy applies to before any label assignment.
        // Strategies such as EarningsCatalyst and SqueezeStrategy intentionally restrict
        // their scope — passing unrelated rows produces near-zero positive rates and
        // causes FastTree to throw "All instances skipped due to missing features".
        var applicable = batch
            .Where(x => strategy.Applies(x.Raw))
            .ToList();

        Logger.LogInformation(
            "[{Model}] Applicable rows: {Count} of {Total} total",
            strategy.ModelName, applicable.Count, batch.Count);

        if (applicable.Count < 200)
        {
            Logger.LogWarning(
                "[{Model}] Only {Count} applicable rows — minimum 200 required for reliable training. Skipping.",
                strategy.ModelName, applicable.Count);
            return new TrainingResult(Saved: false,
                SkipReason: $"Only {applicable.Count} applicable rows (minimum 200 required).",
                ApplicableRows: applicable.Count);
        }

        Logger.LogInformation("[{Model}] Assigning labels to {Count} rows", strategy.ModelName, applicable.Count);
        strategy.AssignLabels(applicable);

        var labeled = applicable.Select(x => x.Features).ToList();
        var positives = labeled.Count(f => f.IsTopQuintileRiser28D);
        var negatives = labeled.Count - positives;

        Logger.LogInformation(
            "Label distribution: {Pos} positive ({Pct:P1}), {Neg} negative",
            positives, (double)positives / labeled.Count, negatives);

        if (positives < 50)
        {
            Logger.LogWarning(
                "[{Model}] Only {Pos} positive examples — minimum 50 required. " +
                "Consider lowering the threshold or extending the training window.",
                strategy.ModelName, positives);
            return new TrainingResult(Saved: false,
                SkipReason: $"Only {positives} positive examples (minimum 50 required).",
                ApplicableRows: applicable.Count, PositiveRows: positives);
        }

        if (negatives < 50)
        {
            Logger.LogWarning(
                "[{Model}] Only {Neg} negative examples — label threshold may be too low.",
                strategy.ModelName, negatives);
            return new TrainingResult(Saved: false,
                SkipReason: $"Only {negatives} negative examples — label threshold may be too low.",
                ApplicableRows: applicable.Count, PositiveRows: positives);
        }

        var mlContext = new MLContext(seed: 42);
        var data = mlContext.Data.LoadFromEnumerable(labeled);
        var split = mlContext.Data.TrainTestSplit(data, testFraction: 0.20, seed: 42);

        var opts = Options.Value;
        var featureColumns = strategy.FeatureColumns ?? FeatureColumns.All;
        var pipeline = mlContext.Transforms
            .Concatenate("Features", featureColumns)
            .Append(mlContext.BinaryClassification.Trainers.FastTree(new FastTreeBinaryTrainer.Options
            {
                NumberOfTrees = opts.NumberOfTrees,
                NumberOfLeaves = opts.NumberOfLeaves,
                MinimumExampleCountPerLeaf = opts.MinDataPointsPerLeaf,
                LearningRate = opts.LearningRate,
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
            }));

        Logger.LogInformation("Training FastTree model on {Count} rows", labeled.Count);
        var model = await Task.Run(() => pipeline.Fit(split.TrainSet), cancellationToken);

        // Evaluate on held-out test set
        var predictions = model.Transform(split.TestSet);
        var metrics = mlContext.BinaryClassification.Evaluate(predictions, labelColumnName: "Label");

        // AUC is the primary quality metric for imbalanced binary classification.
        // Accuracy and F1 are misleading at 20% positive rate with a 0.5 threshold.
        Logger.LogInformation(
            "AUC: {Auc:P2}  Accuracy: {Acc:P2}  F1: {F1:P2}  LogLoss: {LogLoss:F4}  " +
            "(Note: F1 is low by design — model uses probability output, not binary label)",
            metrics.AreaUnderRocCurve, metrics.Accuracy, metrics.F1Score, metrics.LogLoss);

        if (metrics.AreaUnderRocCurve < opts.MinAucThreshold)
        {
            Logger.LogWarning(
                "AUC {Auc:P2} below threshold {Min:P2} — model not saved",
                metrics.AreaUnderRocCurve, opts.MinAucThreshold);
            return new TrainingResult(Saved: false,
                SkipReason: $"AUC {metrics.AreaUnderRocCurve:P2} below threshold {opts.MinAucThreshold:P2}.",
                ApplicableRows: labeled.Count, PositiveRows: positives, Auc: metrics.AreaUnderRocCurve);
        }

        // Each model lives in its own subfolder: models/{modelName}/model.zip
        var baseDir = Path.GetDirectoryName(Path.GetFullPath(opts.ModelPath)) ?? "models";
        var modelPath = Path.Combine(baseDir, strategy.ModelName, "model.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
        await Task.Run(() => mlContext.Model.Save(model, data.Schema, modelPath), cancellationToken);
        Logger.LogInformation("Model saved to {Path}", modelPath);

        var sidecar = new MlModelMetrics(
            TrainedUtc:       DateTime.UtcNow,
            TotalRows:        labeled.Count,
            PositiveRows:     positives,
            PositiveRatePct:  Math.Round((double)positives / labeled.Count * 100, 1),
            TrainingFrom:     trainingFrom ?? DateOnly.MinValue,
            TrainingTo:       trainingTo   ?? DateOnly.MaxValue,
            Accuracy:         Math.Round(metrics.Accuracy,              4),
            Auc:              Math.Round(metrics.AreaUnderRocCurve,     4),
            F1Score:          Math.Round(metrics.F1Score,               4),
            LogLoss:          Math.Round(metrics.LogLoss,               4));

        var sidecarPath = Path.ChangeExtension(modelPath, ".json");
        await File.WriteAllTextAsync(
            sidecarPath,
            JsonSerializer.Serialize(sidecar, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
        Logger.LogInformation(
            "Metrics saved to {Path}  Accuracy={Acc:P2}  AUC={Auc:P2}  F1={F1:P2}",
            sidecarPath, metrics.Accuracy, metrics.AreaUnderRocCurve, metrics.F1Score);
        return new TrainingResult(Saved: true, ApplicableRows: labeled.Count, PositiveRows: positives, Auc: metrics.AreaUnderRocCurve);
    }
}
