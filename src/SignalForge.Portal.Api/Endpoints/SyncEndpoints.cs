using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SignalForge.Application.Sync;

namespace SignalForge.Portal.Api.Endpoints;

internal static class SyncEndpoints
{
    internal static void MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sync")
            .WithTags("Sync");
        group.MapGet("/sources", () => TypedResults.Ok(SyncSources.All))
            .WithName("GetSyncSources")
            .WithSummary("Lists the data sources that can be synchronized.");
        group.MapGet("/jobs", ListJobs)
            .WithName("ListSyncJobs")
            .WithSummary("Lists the most recent sync jobs with their durable progress.");
        group.MapGet("/jobs/{id:guid}", GetJob)
            .WithName("GetSyncJob")
            .WithSummary("Returns one sync job.");
        group.MapPost("/preview", PreviewJob)
            .WithName("PreviewSyncJob")
            .WithSummary("Previews stored and missing dates without contacting the source.");
        group.MapPost("/snapshot-plan", BuildSnapshotPlan)
            .WithName("BuildSnapshotCheckPlan")
            .WithSummary("Builds a read-only freshness plan for exact requested snapshot scopes.")
            .WithDescription("Reads local snapshot coverage only; this endpoint does not claim scopes or contact data providers.")
            .Produces<SnapshotCheckPlan>()
            .ProducesValidationProblem();
        group.MapPost("/jobs", SubmitJob)
            .WithName("SubmitSyncJob")
            .WithSummary("Queues a sync job; the separate worker executes it.");
        group.MapPost("/jobs/{id:guid}/cancel", CancelJob)
            .WithName("CancelSyncJob")
            .WithSummary("Cancels a queued job or asks a running job to stop.");
    }

    private static async Task<Ok<IReadOnlyList<SyncJobView>>> ListJobs(
        ISyncJobQueries service,
        CancellationToken cancellationToken,
        int limit = 20)
        => TypedResults.Ok(await service.ListRecentAsync(limit, cancellationToken));

    private static async Task<Results<Ok<SyncJobView>, NotFound>> GetJob(
        Guid id,
        ISyncJobQueries service,
        CancellationToken cancellationToken)
        => await service.GetAsync(id, cancellationToken) is { } job ? TypedResults.Ok(job) : TypedResults.NotFound();

    private static async Task<Results<Ok<SyncPreview>, ValidationProblem>> PreviewJob(
        SubmitSyncJobRequest request,
        ISyncPreviewService service,
        CancellationToken cancellationToken)
    {
        var result = await service.PreviewAsync(request, cancellationToken);
        return result.Preview is { } preview
            ? TypedResults.Ok(preview)
            : TypedResults.ValidationProblem(result.Errors.ToDictionary(pair => pair.Key, pair => pair.Value));
    }

    private static async Task<Results<Ok<SnapshotCheckPlan>, ValidationProblem>> BuildSnapshotPlan(
        SnapshotCheckPlanRequest request,
        SnapshotCheckPlanRequestService service,
        CancellationToken cancellationToken)
    {
        var result = await service.BuildAsync(request, cancellationToken);
        return result.Plan is { } plan
            ? TypedResults.Ok(plan)
            : TypedResults.ValidationProblem(result.Errors);
    }

    private static async Task<Results<Accepted<SyncJobView>, ValidationProblem, Conflict<ProblemDetails>>> SubmitJob(
        SubmitSyncJobRequest request,
        ISyncJobCommands service,
        CancellationToken cancellationToken)
    {
        var result = await service.SubmitAsync(request, cancellationToken);
        return result.Outcome switch
        {
            SubmitSyncJobOutcome.Accepted => TypedResults.Accepted($"/api/sync/jobs/{result.Job!.Id}", result.Job),
            SubmitSyncJobOutcome.Conflict => TypedResults.Conflict(new ProblemDetails
            {
                Title = "A job for this source is already active.",
                Status = StatusCodes.Status409Conflict
            }),
            _ => TypedResults.ValidationProblem(result.Errors.ToDictionary(pair => pair.Key, pair => pair.Value))
        };
    }

    private static async Task<Results<Accepted, NotFound, Conflict<ProblemDetails>>> CancelJob(
        Guid id,
        ISyncJobCommands service,
        CancellationToken cancellationToken)
        => await service.RequestCancellationAsync(id, cancellationToken) switch
        {
            CancelSyncJobOutcome.Requested => TypedResults.Accepted(new Uri($"/api/sync/jobs/{id}", UriKind.Relative)),
            CancelSyncJobOutcome.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Conflict(new ProblemDetails { Title = "The job has already finished.", Status = StatusCodes.Status409Conflict })
        };
}
