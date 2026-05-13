using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Labels;
using BullMonitor.ML.Queries;
using BullMonitor.ML.Registry;
using BullMonitor.ML.Training;
using Microsoft.AspNetCore.Mvc;

namespace BullMonitor.MlWorker.Endpoints;

internal static class MlTrainingEndpoints
{
    internal static void MapMlTrainingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ml");

        group.MapPost("/train", TrainAsync)
            .WithName("MlTrain")
            .WithSummary("(Re)train the general rise-prediction model.");

        group.MapPost("/models/{modelName}/train", TrainModelAsync)
            .WithName("MlTrainModel")
            .WithSummary("(Re)train a specific model by name.");

        group.MapPost("/models/train-all", TrainAllAsync)
            .WithName("MlTrainAll")
            .WithSummary("(Re)train every registered model sequentially.");

        group.MapGet("/models/train-status", GetTrainStatusAsync)
            .WithName("MlGetTrainStatus")
            .WithSummary("Returns the current (or last) train-all session status.");

        group.MapGet("/models", GetModelsAsync)
            .WithName("MlGetModels")
            .WithSummary("Lists all registered models with their status and quality assessment.");
    }

    private static IResult TrainAsync(
        RisePredictionTrainer trainer,
        IMlTrainingDataQuery query,
        ILogger<RisePredictionTrainer> logger)
    {
        var strategy = new CrossSectionalRiseStrategy(days: 28);
        var (from, to) = TrainingWindow(strategy);
        _ = FireTrainingAsync(trainer, query, logger, strategy, from, to);
        return Results.Accepted("/api/ml/models/train-status", new { message = $"Training started: {from} to {to}." });
    }

    private static IResult TrainAllAsync(
        [FromServices] RisePredictionTrainer trainer,
        [FromServices] IMlTrainingDataQuery query,
        [FromServices] MlModelRegistry registry,
        [FromServices] ILogger<RisePredictionTrainer> logger,
        [FromServices] MlTrainingSession session)
    {
        var allStrategies = MlModelRegistry.AllStrategies;

        var strategies = allStrategies
            .Where(s => registry.GetState(s.ModelName) == ScenarioState.Enabled)
            .ToList();

        var skippedCount = allStrategies.Count - strategies.Count;
        if (skippedCount > 0)
            logger.LogInformation("[TrainAll] Skipping {Count} disabled/frozen scenarios", skippedCount);

        session.Begin(strategies.Select(s => s.ModelName));

        _ = Task.Run(async () =>
        {
            logger.LogInformation("[TrainAll] Starting — {Count} models", strategies.Count);

            var windows = strategies
                .GroupBy(s => TrainingWindow(s))
                .ToList();

            logger.LogInformation("[TrainAll] {WindowCount} unique training windows", windows.Count);

            var trained = 0;
            var skipped = 0;

            foreach (var window in windows)
            {
                var (from, to) = window.Key;
                logger.LogInformation(
                    "[TrainAll] Loading data for window {From} → {To} ({Count} models)",
                    from, to, window.Count());

                foreach (var s in window)
                    session.SetLoading(s.ModelName);

                List<MlRawTrainingRow> rows;
                try
                {
                    rows = await query.GetTrainingRowsAsync(from, to, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "[TrainAll] Data load failed for window {From} → {To}", from, to);
                    foreach (var s in window)
                        session.SetFailed(s.ModelName, $"Data load failed: {ex.Message}");
                    skipped += window.Count();
                    continue;
                }

                foreach (var strategy in window)
                {
                    var saved = await FireTrainingAsync(trainer, rows, logger, strategy, from, to, session);
                    if (saved) trained++; else skipped++;
                }
            }

            session.Complete();
            logger.LogInformation("[TrainAll] Finished — {Trained} saved, {Skipped} skipped/failed", trained, skipped);
        });

        return Results.Accepted("/api/ml/models/train-status",
            new { message = $"Training all {strategies.Count} models started. Poll /api/ml/models/train-status for live progress." });
    }

    private static IResult TrainModelAsync(
        string modelName,
        [FromServices] RisePredictionTrainer trainer,
        [FromServices] IMlTrainingDataQuery query,
        [FromServices] MlModelRegistry registry,
        [FromServices] ILogger<RisePredictionTrainer> logger)
    {
        var strategy = registry.GetStrategy(modelName);
        if (strategy is null)
            return Results.NotFound(new { error = $"Unknown model '{modelName}'." });

        var state = registry.GetState(modelName);
        if (state == ScenarioState.Disabled)
            return Results.BadRequest(new { error = $"Model '{modelName}' is disabled." });

        if (state == ScenarioState.Frozen)
            logger.LogWarning("[{Model}] Explicitly training a frozen model — this overrides the freeze", modelName);

        var (from, to) = TrainingWindow(strategy);
        _ = FireTrainingAsync(trainer, query, logger, strategy, from, to);
        return Results.Accepted("/api/ml/models/train-status",
            new { message = $"Training '{modelName}' started: {from} to {to}." });
    }

    private static Task<bool> FireTrainingAsync(
        RisePredictionTrainer trainer,
        IMlTrainingDataQuery query,
        ILogger logger,
        ILabelStrategy strategy,
        DateOnly from,
        DateOnly to)
        => Task.Run(async () =>
        {
            try
            {
                var rows = await query.GetTrainingRowsAsync(from, to, CancellationToken.None);
                return await FireTrainingAsync(trainer, rows, logger, strategy, from, to);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{Model}] Training failed", strategy.ModelName);
                return false;
            }
        });

    private static async Task<bool> FireTrainingAsync(
        RisePredictionTrainer trainer,
        List<MlRawTrainingRow> rows,
        ILogger logger,
        ILabelStrategy strategy,
        DateOnly from,
        DateOnly to,
        MlTrainingSession? session = null)
    {
        session?.SetTraining(strategy.ModelName);
        try
        {
            logger.LogInformation("[{Model}] Training started: {From} to {To} ({Days}d window)",
                strategy.ModelName, from, to, strategy.TrainingWindowDays);

            var batch = rows
                .Where(strategy.Applies)
                .Select(r => (Raw: r, Vec: FeatureBuilder.Build(r, computeLabel: false)))
                .ToList();

            var result = await trainer.TrainAndSaveAsync(
                batch, CancellationToken.None, strategy, from, to);

            if (result.Saved)
            {
                session?.SetSaved(strategy.ModelName, result.ApplicableRows, result.PositiveRows, result.Auc ?? 0);
                logger.LogInformation("[{Model}] Saved — {Count} rows", strategy.ModelName, batch.Count);
            }
            else
            {
                session?.SetSkipped(strategy.ModelName, result.SkipReason, result.ApplicableRows, result.PositiveRows, result.Auc);
            }

            return result.Saved;
        }
        catch (Exception ex)
        {
            session?.SetFailed(strategy.ModelName, ex.Message);
            logger.LogError(ex, "[{Model}] Training failed", strategy.ModelName);
            return false;
        }
    }

    private static IResult GetModelsAsync([FromServices] MlModelRegistry registry)
        => Results.Ok(registry.GetAll());

    private static IResult GetTrainStatusAsync([FromServices] MlTrainingSession session)
        => Results.Ok(new
        {
            runStatus = session.RunStatus.ToString(),
            startedUtc = session.StartedUtc,
            finishedUtc = session.FinishedUtc,
            results = session.Results.Select(r => new
            {
                modelName = r.ModelName,
                status = r.Status.ToString(),
                startedUtc = r.StartedUtc,
                finishedUtc = r.FinishedUtc,
                reason = r.Reason,
                applicableRows = r.ApplicableRows,
                positiveRows = r.PositiveRows,
                auc = r.Auc,
            }),
        });

    private static (DateOnly From, DateOnly To) TrainingWindow(ILabelStrategy strategy)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var to = today.AddDays(-30);
        var fromRaw = FirstMondayOnOrAfter(today.AddDays(-strategy.TrainingWindowDays));
        var from = fromRaw > strategy.DataAvailableFrom ? fromRaw : strategy.DataAvailableFrom;
        return (from, to);
    }

    private static DateOnly FirstMondayOnOrAfter(DateOnly date)
    {
        var daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(daysUntilMonday);
    }
}
