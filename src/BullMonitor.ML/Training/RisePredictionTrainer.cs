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
    public async Task<bool> TrainAndSaveAsync(
        IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch,
        CancellationToken cancellationToken,
        ILabelStrategy strategy,
        DateOnly? trainingFrom = null,
        DateOnly? trainingTo = null)
    {
        Logger.LogInformation("[{Model}] Assigning labels to {Count} rows", strategy.ModelName, batch.Count);
        strategy.AssignLabels(batch);

        var labeled = batch.Select(x => x.Features).ToList();
        var positives = labeled.Count(f => f.IsTopQuintileRiser28D);
        Logger.LogInformation(
            "Label distribution: {Pos} positive ({Pct:P1}), {Neg} negative",
            positives, (double)positives / labeled.Count, labeled.Count - positives);

        var mlContext = new MLContext(seed: 42);
        var data = mlContext.Data.LoadFromEnumerable(labeled);
        var split = mlContext.Data.TrainTestSplit(data, testFraction: 0.20, seed: 42);

        var opts = Options.Value;
        var pipeline = mlContext.Transforms
            .Concatenate("Features",
                nameof(MlFeatureVector.RankWtdBuyScore7D),
                nameof(MlFeatureVector.RankWtdSellScore7D),
                nameof(MlFeatureVector.RankWtdBuyScore14D),
                nameof(MlFeatureVector.RankWtdSellScore14D),
                nameof(MlFeatureVector.InitiationCount14D),
                nameof(MlFeatureVector.TopInitiationCount14D),
                nameof(MlFeatureVector.ReiterationBuyCount14D),
                nameof(MlFeatureVector.DowngradeCount14D),
                nameof(MlFeatureVector.WtdPtRevisionPct14D),
                nameof(MlFeatureVector.NetUpgradeSentiment14D),
                nameof(MlFeatureVector.HighConvictionScore14D),
                nameof(MlFeatureVector.PtRevisionUpCount30D),
                nameof(MlFeatureVector.AllBuyPctDelta14D),
                nameof(MlFeatureVector.TopBuyPctDelta14D),
                nameof(MlFeatureVector.SmartMoneyDivergence),
                nameof(MlFeatureVector.InformativeBuys30D),
                nameof(MlFeatureVector.InformativeSells30D),
                nameof(MlFeatureVector.NetInsiderSentiment30D),
                nameof(MlFeatureVector.InsiderClusterBuy14D),
                nameof(MlFeatureVector.InformativeBuys90D),
                nameof(MlFeatureVector.NetInsiderSentiment90D),
                nameof(MlFeatureVector.PutCallRatio),
                nameof(MlFeatureVector.PutCallRatioDelta5D),
                nameof(MlFeatureVector.ImpliedVolatility),
                nameof(MlFeatureVector.IvDelta5D),
                nameof(MlFeatureVector.CallVolumeSpike),
                nameof(MlFeatureVector.HedgeFundHolderChangePct),
                nameof(MlFeatureVector.HedgeFundSharesChangePct),
                nameof(MlFeatureVector.IsHedgeFundAccumulating),
                nameof(MlFeatureVector.LastEpsSurprisePct),
                nameof(MlFeatureVector.LastRevSurprisePct),
                nameof(MlFeatureVector.EpsBeatStreak),
                nameof(MlFeatureVector.RevBeatStreak),
                nameof(MlFeatureVector.DaysUntilEarnings),
                nameof(MlFeatureVector.DaysSinceEarnings),
                nameof(MlFeatureVector.DividendYield),
                nameof(MlFeatureVector.DaysToExDate),
                nameof(MlFeatureVector.Return5D),
                nameof(MlFeatureVector.Return10D),
                nameof(MlFeatureVector.Return20D),
                nameof(MlFeatureVector.VolumeSpike),
                nameof(MlFeatureVector.PriceVsSma20),
                nameof(MlFeatureVector.RsRating),
                nameof(MlFeatureVector.RoleWtdInsiderBuyScore30D),
                nameof(MlFeatureVector.RoleWtdInsiderSellScore30D),
                nameof(MlFeatureVector.TotalOptionsVolumeSpike),
                nameof(MlFeatureVector.HfConsecutiveAccumulation),
                nameof(MlFeatureVector.AvgEpsSurprisePct3Q),
                nameof(MlFeatureVector.EarningsBothBeat),
                nameof(MlFeatureVector.DividendRaiseStreak),
                nameof(MlFeatureVector.IsSpecialDividend),
                nameof(MlFeatureVector.Return7D),
                nameof(MlFeatureVector.Return14D),
                nameof(MlFeatureVector.AccDistScore),
                nameof(MlFeatureVector.SiDaysToCover),
                nameof(MlFeatureVector.SiChangePercent),
                nameof(MlFeatureVector.SiMomentum),
                nameof(MlFeatureVector.SiConsecutiveIncreases),
                nameof(MlFeatureVector.SiSqueezeScore))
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
            return false;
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
        return true;
    }
}
