using Microsoft.AspNetCore.Http.HttpResults;
using SignalForge.Application.Research;

namespace SignalForge.Portal.Api.Endpoints;

internal static class ResearchEndpoints
{
    internal static void MapResearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/research/tracks", GetTracks)
            .WithName("GetResearchTracks")
            .WithSummary("Returns the manually curated research tracks and their limitations.");
    }

    private static Ok<IReadOnlyList<ResearchTrack>> GetTracks()
        => TypedResults.Ok(GetResearchTracks.Execute());
}
