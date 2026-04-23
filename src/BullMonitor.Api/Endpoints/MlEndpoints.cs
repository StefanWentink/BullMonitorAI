using BullMonitor.ML.Features;
using BullMonitor.ML.Queries;
using BullMonitor.ML.Training;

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
        var months = configuration.GetValue<int>("ML:TrainingMonths", 14);
        var to = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30); // need 30d forward window
        var from = to.AddMonths(-months);

        _ = Task.Run(async () =>
        {
            try
            {
                logger.LogInformation("ML training started: {From} to {To}", from, to);
                var rows = await query.GetTrainingRowsAsync(from, to, CancellationToken.None);
                var batch = rows
                    .Where(r => !r.HasDrugPipeline)
                    .Select(r => (Raw: r, Vec: FeatureBuilder.Build(r, computeLabel: false)))
                    .ToList();
                LabelAssigner.Assign(batch);
                var saved = await trainer.TrainAndSaveAsync(batch, CancellationToken.None);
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

        return Results.Accepted("/api/ml/status", new { message = $"Training started for {from}\u20132026." });
    }

    private static IResult StatusAsync(IConfiguration configuration)
    {
        var modelPath = configuration.GetValue<string>("ML:ModelPath") ?? "models/rise-predictor.zip";
        var exists = File.Exists(modelPath);
        var modified = exists ? File.GetLastWriteTimeUtc(modelPath) : (DateTime?)null;

        return Results.Ok(new
        {
            modelExists = exists,
            modelPath,
            lastTrainedUtc = modified,
        });
    }
}
