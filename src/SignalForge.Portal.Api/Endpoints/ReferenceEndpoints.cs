using Microsoft.AspNetCore.Http.HttpResults;
using SignalForge.Application.Reference;

namespace SignalForge.Portal.Api.Endpoints;

internal static class ReferenceEndpoints
{
    internal static void MapReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/reference/securities", ListSecurities)
            .WithName("ListReferenceSecurities")
            .WithTags("Reference")
            .WithSummary("Lists up to 50 securities and their attributed reference evidence.")
            .WithDescription("Evidence may be unconfirmed, conflicting, or have unknown dates; the response is not a verified historical universe.");
    }

    private static async Task<Ok<ReferenceCatalogPage>> ListSecurities(IReferenceCatalogQueries queries, CancellationToken cancellationToken, Guid? securityId = null) =>
        TypedResults.Ok(await queries.ListAsync(securityId, cancellationToken));
}
