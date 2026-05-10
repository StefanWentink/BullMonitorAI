using BullMonitor.Api.Contracts;
using BullMonitor.Data.Abstractions.Commands;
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
        var command = new QueryCommand<Sector, SectorProjection>
        {
            Projection = s => new SectorProjection(s.Id, s.Name)
        };
        var sectors = await sectorQuery.Get(command, cancellationToken);
        return Results.Ok(sectors.OrderBy(s => s.Name));
    }

    private static async Task<IResult> GetIndustriesAsync(
        int? sectorId,
        IEntityQuery<Industry> industryQuery,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<Industry, IndustryProjection>
        {
            Projection = i => new IndustryProjection(i.Id, i.Name, i.SectorId)
        };
        if (sectorId is int sid)
            command.AddCondition(i => i.SectorId == sid);
        var industries = await industryQuery.Get(command, cancellationToken);
        return Results.Ok(industries.OrderBy(i => i.Name));
    }
}
