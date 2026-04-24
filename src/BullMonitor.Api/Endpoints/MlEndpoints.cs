using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.ML.Contributors;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Labels;
using BullMonitor.ML.Queries;
using BullMonitor.ML.Registry;
using BullMonitor.ML.Training;
using Microsoft.AspNetCore.Mvc;

namespace BullMonitor.Api.Endpoints;

internal static class MlEndpoints
{
    internal static void MapMlEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ml");

        group.MapPost("/train", TrainAsync)
            .WithName("MlTrain")
            .WithSummary("(Re)train the general rise-prediction model.");

        group.MapPost("/models/{modelName}/train", TrainModelAsync)
            .WithName("MlTrainModel")
            .WithSummary("(Re)train a specific model by name (rise_prediction, explosive_gains, drug_pipeline).");

        group.MapGet("/models", GetModelsAsync)
            .WithName("MlGetModels")
            .WithSummary("Lists all registered models with their status and quality assessment.");

        group.MapGet("/predict/{ticker}", PredictAsync)
            .WithName("MlPredict")
            .WithSummary("Returns the standalone ML rise-probability for a single ticker.")
            .WithDescription("""
                Loads the latest StockAnalysisData for the given ticker, runs it through
                the trained FastTree model and returns the raw probability, score (0-100),
                and the feature vector so you can see exactly what the model saw.
                Returns 404 when the ticker is unknown, 503 when no model is loaded.
                """);

        group.MapGet("/status", StatusAsync)
            .WithName("MlStatus")
            .WithSummary("Returns whether a trained model exists and when it was last saved.");
    }

    private static IResult TrainAsync(
        RisePredictionTrainer trainer,
        IMlTrainingDataQuery query,
        ILogger<RisePredictionTrainer> logger)
    {
        var strategy = new CrossSectionalRiseStrategy(days: 28);
        var (from, to) = TrainingWindow(strategy);
        _ = FireTrainingAsync(trainer, query, logger, strategy, from, to);
        return Results.Accepted("/api/ml/status", new { message = $"Training started: {from} to {to}." });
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
            return Results.NotFound(new { error = $"Unknown model '{modelName}'. Known: {string.Join(", ", MlModelRegistry.AllStrategies.Select(s => s.ModelName))}" });

        var (from, to) = TrainingWindow(strategy);

        _ = FireTrainingAsync(trainer, query, logger, strategy, from, to);
        return Results.Accepted($"/api/ml/models",
            new { message = $"Training '{modelName}' started: {from} to {to} ({strategy.TrainingWindowDays}d window)." });
    }

    private static Task FireTrainingAsync(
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
                logger.LogInformation("[{Model}] Training started: {From} to {To} ({Days}d window)",
                    strategy.ModelName, from, to, strategy.TrainingWindowDays);
                var rows = await query.GetTrainingRowsAsync(from, to, CancellationToken.None);
                var batch = rows
                    .Where(strategy.Applies)
                    .Select(r => (Raw: r, Vec: FeatureBuilder.Build(r, computeLabel: false)))
                    .ToList();

                var saved = await trainer.TrainAndSaveAsync(
                    batch, CancellationToken.None, strategy, from, to);

                logger.LogInformation(saved
                    ? "[{Model}] Training completed: {Count} rows, model saved"
                    : "[{Model}] Training completed: {Count} rows, below AUC threshold — not saved",
                    strategy.ModelName, batch.Count);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{Model}] Training failed", strategy.ModelName);
            }
        });

    private static IResult GetModelsAsync([FromServices] MlModelRegistry registry)
        => Results.Ok(registry.GetAll());

    private static async Task<IResult> PredictAsync(
        string ticker,
        [FromServices] MlRisePredictionContributor contributor,
        [FromServices] IStockAnalysisQuery analysisQuery,
        CancellationToken ct)
    {
        if (!contributor.IsLoaded)
            return Results.Problem(
                detail: "No trained model found. POST /api/ml/train first.",
                statusCode: 503);

        var today  = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(-30);

        var data = await analysisQuery.GetWithLatestData(ticker.ToUpperInvariant(), today, cutoff, ct);
        if (data is null)
            return Results.NotFound(new { ticker, error = "Ticker not found or no recent data." });

        var result = contributor.Predict(data);
        if (result is null)
            return Results.Problem(
                detail: "Could not build inference row — insufficient data for this ticker.",
                statusCode: 422);

        var (prediction, features) = result.Value;
        var score = Math.Round((double)prediction.Probability * 100.0, 2);

        return Results.Ok(new
        {
            ticker        = data.Stock.Symbol,
            name          = data.Stock.Name,
            snapshotDate  = today,
            probability   = Math.Round((double)prediction.Probability, 4),
            score,
            predictedRise = prediction.IsTopQuintileRiser,
            features,
        });
    }


    private static (DateOnly From, DateOnly To) TrainingWindow(ILabelStrategy strategy)
    {
        var today   = DateOnly.FromDateTime(DateTime.UtcNow);
        var to      = today.AddDays(-30);
        var fromRaw = FirstMondayOnOrAfter(today.AddDays(-strategy.TrainingWindowDays));
        var from    = fromRaw > strategy.DataAvailableFrom ? fromRaw : strategy.DataAvailableFrom;
        return (from, to);
    }

    private static DateOnly FirstMondayOnOrAfter(DateOnly date)
    {
        var daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(daysUntilMonday);
    }

    private static async Task<IResult> StatusAsync(IConfiguration configuration)
    {
        var modelPath = Path.GetFullPath(
            configuration.GetValue<string>("ML:ModelPath") ?? "models/rise-predictor.zip");
        var exists = File.Exists(modelPath);

        MlModelMetrics? metrics = null;
        var sidecarPath = Path.ChangeExtension(modelPath, ".json");
        if (File.Exists(sidecarPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(sidecarPath);
                metrics = System.Text.Json.JsonSerializer.Deserialize<MlModelMetrics>(json,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch { /* corrupt sidecar — ignore */ }
        }

        return Results.Ok(new
        {
            modelExists  = exists,
            modelPath,
            lastTrainedUtc = metrics?.TrainedUtc,
            metrics,
        });
    }
}
