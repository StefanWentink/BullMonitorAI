using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.SyncWorker.Extensions;

namespace BullMonitor.SyncWorker.Endpoints;

internal static class MaintenanceEndpoints
{
    internal static void MapMaintenanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/maintenance");

        group.MapPost("/compact-snapshots", CompactPreviousWeekAsync)
            .WithName("CompactSnapshotsPreviousWeek")
            .WithSummary("Compacts last week's rating snapshots to one per stock per week (dated Monday).");

        group.MapPost("/compact-snapshots/all", CompactAllSnapshotsAsync)
            .WithName("CompactSnapshotsAll")
            .WithSummary("One-time: compacts all historical rating snapshots to weekly granularity.");
    }

    private static IResult CompactPreviousWeekAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<ISnapshotCompactionService>();
                await svc.CompactPreviousWeek(ct);
            },
            "compact-snapshots", scopeFactory, progressService, lifetime);

    private static IResult CompactAllSnapshotsAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<ISnapshotCompactionService>();
                await svc.CompactAll(ct);
            },
            "compact-snapshots-all", scopeFactory, progressService, lifetime);
}
