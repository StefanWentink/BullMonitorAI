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
using Microsoft.ML.Trainers.FastTree;

namespace BullMonitor.ML.Training;

/// <summary>
/// Trains a FastTree binary classifier on <see cref="MlRingFeatureVector"/> rows
/// (Factor Ring pillar/bridge scores + EDGAR + Finviz features) and saves the model as a
/// <c>.zip</c> file at the path configured by <see cref="MlOptions.RingOutcomeModelPath"/>.
///
/// Label: <c>IsWinner = true</c> when the stock's OverallScore is higher 60 calendar
/// days after the snapshot date — "did holding for 60 days improve the thesis score?"
///
/// Call <see cref="TrainAndSaveAsync"/> from an offline job or the admin train endpoint.
/// Never call from a hot API path.
///
/// Minimum requirements: 200 applicable rows, ≥50 positive labels, AUC ≥ MinAucThreshold.
/// In practice this requires ≥12 months of <c>StockScoreHistory</c> across ≥200 stocks.
/// </summary>
public sealed class RingOutcomeTrainer(
    IOptions<MlOptions> Options,
    ILogger<RingOutcomeTrainer> Logger)
{
    private const int MinRows     = 200;
    private const int MinPositive = 50;
    private const int LookaheadDays = 60;

    /// <summary>
    /// Trains and persists the ring-outcome model.
    /// </summary>
    /// <param name="historyRows">
    /// Each element is a <c>(snapshot, data, ring)</c> triple where
    /// <c>snapshot</c> is the historical score record used to look up the future score,
    /// <c>data</c> is the analysis snapshot at that date (for EDGAR/Finviz/velocity),
    /// <c>ring</c> is the pre-computed ring result at that date.
    /// The caller is responsible for assembling this from <c>StockScoreHistory</c>
    /// joined with the appropriate <c>StockAnalysisData</c>.
    /// </param>
    /// <param name="futureScores">
    /// Maps <c>StockId → score ~60 days later</c>.  Rows without a matching future score
    /// are skipped (treated as insufficient lookahead data).
    /// </param>
    public async Task<TrainingResult> TrainAndSaveAsync(
        IReadOnlyList<(StockScoreHistory Snapshot, StockAnalysisData Data, RingScoreResult Ring)> historyRows,
        IReadOnlyDictionary<(int StockId, DateOnly FutureDate), double> futureScores,
        CancellationToken cancellationToken)
    {
        var opts = Options.Value;

        // Build feature vectors with labels
        var labeled = new List<MlRingFeatureVector>(historyRows.Count);
        foreach (var (snap, data, ring) in historyRows)
        {
            var futureDate = snap.SnapshotDate.AddDays(LookaheadDays);
            if (!futureScores.TryGetValue((snap.StockId, futureDate), out var futureScore))
                continue;

            var vec = RingFeatureBuilder.Build(data, ring);
            vec.IsWinner = futureScore > (snap.OverallScore ?? 0);
            labeled.Add(vec);
        }

        Logger.LogInformation("[RingOutcome] Labeled rows: {Count} of {Total} total", labeled.Count, historyRows.Count);

        if (labeled.Count < MinRows)
        {
            Logger.LogWarning("[RingOutcome] Only {Count} rows — minimum {Min} required. Skipping.", labeled.Count, MinRows);
            return new TrainingResult(Saved: false,
                SkipReason: $"Only {labeled.Count} labeled rows (minimum {MinRows} required).",
                ApplicableRows: labeled.Count);
        }

        var positives = labeled.Count(v => v.IsWinner);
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

        var mlContext = new MLContext(seed: 42);
        var mlData = mlContext.Data.LoadFromEnumerable(labeled);
        var split = mlContext.Data.TrainTestSplit(mlData, testFraction: 0.20, seed: 42);

        var pipeline = mlContext.Transforms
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

        Logger.LogInformation("[RingOutcome] Training FastTree on {Count} rows", labeled.Count);
        var model = await Task.Run(() => pipeline.Fit(split.TrainSet), cancellationToken);

        var predictions = model.Transform(split.TestSet);
        var metrics = mlContext.BinaryClassification.Evaluate(predictions, labelColumnName: "Label");

        Logger.LogInformation(
            "[RingOutcome] AUC: {Auc:P2}  Accuracy: {Acc:P2}  F1: {F1:P2}  LogLoss: {LogLoss:F4}",
            metrics.AreaUnderRocCurve, metrics.Accuracy, metrics.F1Score, metrics.LogLoss);

        if (metrics.AreaUnderRocCurve < opts.MinAucThreshold)
        {
            Logger.LogWarning("[RingOutcome] AUC {Auc:P2} below threshold {Min:P2} — model not saved.",
                metrics.AreaUnderRocCurve, opts.MinAucThreshold);
            return new TrainingResult(Saved: false,
                SkipReason: $"AUC {metrics.AreaUnderRocCurve:P2} below threshold {opts.MinAucThreshold:P2}.",
                ApplicableRows: labeled.Count, PositiveRows: positives, Auc: metrics.AreaUnderRocCurve);
        }

        var modelPath = Path.GetFullPath(opts.RingOutcomeModelPath);
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
        await Task.Run(() => mlContext.Model.Save(model, mlData.Schema, modelPath), cancellationToken);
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
