using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.ML.Contributors;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using BullMonitor.ML.Registry;

namespace BullMonitor.Api.Endpoints;

/// <summary>
/// ML inference endpoints — read-only model listing, prediction, and status.
/// Training endpoints are served by <c>BullMonitor.MlWorker</c>.
/// </summary>
internal static class MlEndpoints
{
    internal static void MapMlEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ml");

        group.MapGet("/models", GetModelsAsync)
            .WithName("MlGetModels")
            .WithSummary("Lists all registered models with their status and quality assessment.");

        group.MapGet("/predict/{ticker}", PredictAsync)
            .WithName("MlPredict")
            .WithSummary("Returns the standalone ML rise-probability for a single ticker.");

        group.MapGet("/status", StatusAsync)
            .WithName("MlStatus")
            .WithSummary("Returns whether a trained model exists and when it was last saved.");
    }

    private static IResult GetModelsAsync(MlModelRegistry registry)
        => Results.Ok(registry.GetAll());

    private static async Task<IResult> PredictAsync(
        string ticker,
        MlRisePredictionContributor contributor,
        IStockAnalysisQuery analysisQuery,
        CancellationToken cancellationToken)
    {
        if (!contributor.IsLoaded)
            return Results.Problem(
                detail: "No trained model found. Train via MlWorker first.",
                statusCode: 503);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(-30);

        var data = await analysisQuery.GetWithLatestData(ticker.ToUpperInvariant(), today, cutoff, cancellationToken);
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
            ticker = data.Stock.Symbol,
            name = data.Stock.Name,
            snapshotDate = today,
            probability = Math.Round((double)prediction.Probability, 4),
            score,
            predictedRise = prediction.IsTopQuintileRiser,
            features,
        });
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
            modelExists = exists,
            modelPath,
            lastTrainedUtc = metrics?.TrainedUtc,
            metrics,
        });
    }
}
