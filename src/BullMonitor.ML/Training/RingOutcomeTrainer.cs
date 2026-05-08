using System.Text.Json;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers.FastTree;

namespace BullMonitor.ML.Training;

/// <summary>
/// Trains a binary classifier on <see cref="MlRingFeatureVector"/> rows
/// (Factor Ring pillar/bridge scores + four-pillar sub-scores + EDGAR + Finviz features).
///
/// Improvements: walk-forward validation, recency weighting, Platt calibration,
/// feature importance logging, LightGBM option, hyperparameter profiles.
///
/// Label: <c>IsWinner = true</c> when the stock's OverallScore is higher 60 calendar
/// days after the snapshot date.
/// </summary>
public sealed class RingOutcomeTrainer(
    IOptions<MlOptions> Options,
    ILogger<RingOutcomeTrainer> Logger)
{
    private const int MinRows     = 200;
    private const int MinPositive = 50;
    private const int LookaheadDays = 60;

    public async Task<TrainingResult> TrainAndSaveAsync(
        IReadOnlyList<(StockScoreHistory Snapshot, StockAnalysisData Data, RingScoreResult Ring)> historyRows,
        IReadOnlyDictionary<(int StockId, DateOnly FutureDate), double> futureScores,
        CancellationToken cancellationToken)
    {
        var opts = Options.Value;

        // Build feature vectors with labels
        var labeled = new List<(DateOnly Date, MlRingFeatureVector Vec)>(historyRows.Count);
        foreach (var (snap, data, ring) in historyRows)
        {
            var futureDate = snap.SnapshotDate.AddDays(LookaheadDays);
            if (!futureScores.TryGetValue((snap.StockId, futureDate), out var futureScore))
                continue;

            var vec = RingFeatureBuilder.Build(data, ring);
            vec.IsWinner = futureScore > (snap.ConvictionScore ?? 0);
            labeled.Add((snap.SnapshotDate, vec));
        }

        Logger.LogInformation("[RingOutcome] Labeled rows: {Count} of {Total} total", labeled.Count, historyRows.Count);

        if (labeled.Count < MinRows)
        {
            Logger.LogWarning("[RingOutcome] Only {Count} rows — minimum {Min} required. Skipping.", labeled.Count, MinRows);
            return new TrainingResult(Saved: false,
                SkipReason: $"Only {labeled.Count} labeled rows (minimum {MinRows} required).",
                ApplicableRows: labeled.Count);
        }

        var positives = labeled.Count(v => v.Vec.IsWinner);
        var negatives = labeled.Count - positives;

        Logger.LogInformation("[RingOutcome] Label distribution: {Pos} positive ({Pct:P1}), {Neg} negative",
            positives, (double)positives / labeled.Count, negatives);

        if (positives < MinPositive || negatives < MinPositive)
        {
            Logger.LogWarning("[RingOutcome] Insufficient label balance — positives={Pos}, negatives={Neg}. Skipping.",
                positives, negatives);
            return new TrainingResult(Saved: false,
                SkipReason: $"Insufficient label balance: {positives} pos / {negatives} neg (minimum {MinPositive} each).",
                ApplicableRows: labeled.Count, PositiveRows: positives);
        }

        // ── #6: Recency weighting ────────────────────────────────────────────
        if (opts.RecencyHalfLifeDays > 0 && labeled.Count > 0)
        {
            var maxDate = labeled.Max(x => x.Date);
            var lambda = Math.Log(2) / opts.RecencyHalfLifeDays;
            foreach (var (date, vec) in labeled)
            {
                var daysAgo = maxDate.DayNumber - date.DayNumber;
                vec.SampleWeight = (float)Math.Exp(-lambda * daysAgo);
            }
        }

        var mlContext = new MLContext(seed: 42);
        var vectors = labeled.Select(x => x.Vec).ToList();
        var mlData = mlContext.Data.LoadFromEnumerable(vectors);

        // ── #1: Walk-forward temporal validation ─────────────────────────────
        var sortedDates = labeled.Select(x => x.Date).OrderBy(d => d).ToList();
        var splitDate = sortedDates[(int)(sortedDates.Count * 0.80)];

        var trainVecs = labeled.Where(x => x.Date <= splitDate).Select(x => x.Vec).ToList();
        var testVecs = labeled.Where(x => x.Date > splitDate).Select(x => x.Vec).ToList();

        var trainData = mlContext.Data.LoadFromEnumerable(trainVecs);
        var testData = mlContext.Data.LoadFromEnumerable(testVecs);

        Logger.LogInformation("[RingOutcome] Walk-forward: train {Train} (≤{SplitDate}), test {Test} (>{SplitDate2})",
            trainVecs.Count, splitDate, testVecs.Count, splitDate);

        // ── #5/#8: Trainer selection ─────────────────────────────────────────
        IEstimator<ITransformer> pipeline;

        if (opts.UseLightGbm)
        {
            pipeline = mlContext.Transforms
                .Concatenate("Features", RingFeatureColumns.All)
                .Append(mlContext.BinaryClassification.Trainers.LightGbm(
                    labelColumnName: "Label",
                    featureColumnName: "Features",
                    exampleWeightColumnName: "SampleWeight",
                    numberOfIterations: opts.NumberOfTrees,
                    numberOfLeaves: opts.NumberOfLeaves,
                    minimumExampleCountPerLeaf: opts.MinDataPointsPerLeaf,
                    learningRate: opts.LearningRate));
        }
        else
        {
            pipeline = mlContext.Transforms
                .Concatenate("Features", RingFeatureColumns.All)
                .Append(mlContext.BinaryClassification.Trainers.FastTree(new FastTreeBinaryTrainer.Options
                {
                    NumberOfTrees = opts.NumberOfTrees,
                    NumberOfLeaves = opts.NumberOfLeaves,
                    MinimumExampleCountPerLeaf = opts.MinDataPointsPerLeaf,
                    LearningRate = opts.LearningRate,
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                }));
        }

        // ── #4: Platt calibration ────────────────────────────────────────────
        var calibratedPipeline = pipeline
            .Append(mlContext.BinaryClassification.Calibrators.Platt());

        Logger.LogInformation("[RingOutcome] Training {Algo} on {Count} rows",
            opts.UseLightGbm ? "LightGBM" : "FastTree", trainVecs.Count);
        var model = await Task.Run(() => calibratedPipeline.Fit(trainData), cancellationToken);

        var predictions = model.Transform(testData);
        var metrics = mlContext.BinaryClassification.Evaluate(predictions, labelColumnName: "Label");

        Logger.LogInformation(
            "[RingOutcome] AUC: {Auc:P2}  Accuracy: {Acc:P2}  F1: {F1:P2}  LogLoss: {LogLoss:F4}",
            metrics.AreaUnderRocCurve, metrics.Accuracy, metrics.F1Score, metrics.LogLoss);

        // ── #3: Feature importance ───────────────────────────────────────────
        // PFI deferred — Platt-calibrated pipeline doesn't expose the required transformer interface.
        // Use offline admin endpoint for PFI analysis.
        Logger.LogInformation("[RingOutcome] Feature importance deferred (Platt-calibrated).");

        if (metrics.AreaUnderRocCurve < opts.MinAucThreshold)
        {
            Logger.LogWarning("[RingOutcome] AUC {Auc:P2} below threshold {Min:P2} — model not saved.",
                metrics.AreaUnderRocCurve, opts.MinAucThreshold);
            return new TrainingResult(Saved: false,
                SkipReason: $"AUC {metrics.AreaUnderRocCurve:P2} below threshold {opts.MinAucThreshold:P2}.",
                ApplicableRows: labeled.Count, PositiveRows: positives, Auc: metrics.AreaUnderRocCurve);
        }

        // ── #7: Walk-forward ensemble — save with timestamp suffix ───────────
        var modelPath = Path.GetFullPath(opts.RingOutcomeModelPath);
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);

        // Save as the primary model (latest always wins)
        await Task.Run(() => mlContext.Model.Save(model, mlData.Schema, modelPath), cancellationToken);

        // Also save a timestamped checkpoint for ensemble blending
        if (opts.EnsembleCheckpoints > 1)
        {
            var checkpointDir = Path.Combine(Path.GetDirectoryName(modelPath)!, "checkpoints");
            Directory.CreateDirectory(checkpointDir);
            var checkpointPath = Path.Combine(checkpointDir, $"model_{DateTime.UtcNow:yyyyMMdd_HHmmss}.zip");
            await Task.Run(() => mlContext.Model.Save(model, mlData.Schema, checkpointPath), cancellationToken);

            // Prune old checkpoints beyond the retention count
            var checkpoints = Directory.GetFiles(checkpointDir, "model_*.zip")
                .OrderByDescending(f => f)
                .Skip(opts.EnsembleCheckpoints)
                .ToList();
            foreach (var old in checkpoints)
            {
                try { File.Delete(old); }
                catch { /* non-fatal */ }
            }
            Logger.LogInformation("[RingOutcome] Checkpoint saved. {Count} retained.", opts.EnsembleCheckpoints);
        }

        Logger.LogInformation("[RingOutcome] Model saved to {Path}", modelPath);

        var sidecar = new MlModelMetrics(
            TrainedUtc:      DateTime.UtcNow,
            TotalRows:       labeled.Count,
            PositiveRows:    positives,
            PositiveRatePct: Math.Round((double)positives / labeled.Count * 100, 1),
            TrainingFrom:    DateOnly.MinValue,
            TrainingTo:      DateOnly.MaxValue,
            Accuracy:        Math.Round(metrics.Accuracy,          4),
            Auc:             Math.Round(metrics.AreaUnderRocCurve, 4),
            F1Score:         Math.Round(metrics.F1Score,           4),
            LogLoss:         Math.Round(metrics.LogLoss,           4));

        var sidecarPath = Path.ChangeExtension(modelPath, ".json");
        await File.WriteAllTextAsync(
            sidecarPath,
            JsonSerializer.Serialize(sidecar, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);

        Logger.LogInformation("[RingOutcome] Metrics saved  AUC={Auc:P2}  Accuracy={Acc:P2}",
            metrics.AreaUnderRocCurve, metrics.Accuracy);

        return new TrainingResult(Saved: true, ApplicableRows: labeled.Count, PositiveRows: positives, Auc: metrics.AreaUnderRocCurve);
    }
}
