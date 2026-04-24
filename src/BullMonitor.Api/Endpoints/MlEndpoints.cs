using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.ML.Contributors;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Queries;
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
            .WithSummary("(Re)train the rise-prediction model on the last N months of data.")
            .WithDescription("""
                Loads raw training rows, builds feature vectors, assigns cross-sectional
                labels (top-20% 30-day relative return per date), trains a FastTree binary
                classifier, and saves the model to disk.
                Returns 202 Accepted immediately; training runs fire-and-forget.
                Drug-pipeline stocks are excluded from the general model.
                """);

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
        IConfiguration configuration,
        ILogger<RisePredictionTrainer> logger,
        CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var to = today.AddDays(-30);                             // need 30-day forward window
        var from = FirstMondayOnOrAfter(today.AddDays(-365));

        _ = Task.Run(async () =>
        {
            try
            {
                logger.LogInformation("ML training started: {From} to {To}", from, to);
                var rows = await query.GetTrainingRowsAsync(from, to, CancellationToken.None);
                var batch = rows
                    .Where(r => !r.HasDrugPipeline)
                    .Where(r => r.Earnings.NextExpectedDate is null
                             || r.Earnings.NextExpectedDate.Value > r.SnapshotDate.AddDays(28))
                    .Select(r => (Raw: r, Vec: FeatureBuilder.Build(r, computeLabel: false)))
                    .ToList();
                LabelAssigner.Assign(batch);
                var saved = await trainer.TrainAndSaveAsync(batch, CancellationToken.None, from, to);
                logger.LogInformation(saved
                    ? "ML training completed: {Count} rows, model saved"
                    : "ML training completed: {Count} rows, model below accuracy threshold — not saved",
                    batch.Count);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "ML training failed");
            }
        }, CancellationToken.None);

        return Results.Accepted("/api/ml/status", new { message = $"Training started: {from} – {to}." });
    }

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
