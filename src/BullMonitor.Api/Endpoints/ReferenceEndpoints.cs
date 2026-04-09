using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class ReferenceEndpoints
{
    internal static void MapReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/refs");

        group.MapGet("/sectors", GetSectorsAsync)
            .WithName("GetSectors")
            .WithSummary("Get all sectors (id + name).");

        group.MapGet("/industries", GetIndustriesAsync)
            .WithName("GetIndustries")
            .WithSummary("Get industries, optionally filtered by sectorId.");
    }

    private static async Task<IResult> GetSectorsAsync(
        IEntityQuery<Sector> sectorQuery,
        CancellationToken cancellationToken)
    {
        var sectors = await sectorQuery.Get(
            null,
            s => new { s.Id, s.Name },
            cancellationToken);
        return Results.Ok(sectors.OrderBy(s => s.Name));
    }

    private static async Task<IResult> GetIndustriesAsync(
        int? sectorId,
        IEntityQuery<Industry> industryQuery,
        CancellationToken cancellationToken)
    {
        var industries = sectorId is int sid
            ? await industryQuery.Get(i => i.SectorId == sid, i => new { i.Id, i.Name, i.SectorId }, cancellationToken)
            : await industryQuery.Get(null, i => new { i.Id, i.Name, i.SectorId }, cancellationToken);
        return Results.Ok(industries.OrderBy(i => i.Name));
    }
}
