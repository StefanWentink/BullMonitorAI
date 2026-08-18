using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.SyncWorker.Extensions;

namespace BullMonitor.SyncWorker.Endpoints;

internal static class ScoreHistoryEndpoints
{
    internal static void MapScoreHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/score-history");

        group.MapPost("/snapshot", SnapshotTodayAsync)
            .WithName("SnapshotScoreHistoryToday")
            .WithSummary("Scores all active stocks with today's live data and upserts today's StockScoreHistory row.");

        group.MapPost("/backfill", BackfillAsync)
            .WithName("BackfillScoreHistory")
            .WithSummary("Walks [from, to] in weekly steps (Monday-aligned), scoring all active stocks per week. " +
                         "Insert-only by default — pass overwrite=true to recompute existing weeks (e.g. after a gap or algorithm change).");
    }

    private static IResult SnapshotTodayAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IStockScoreSnapshotService>();
                await svc.SnapshotAsync(ct);
            },
            "score-history-snapshot", scopeFactory, progressService);

    private static IResult BackfillAsync(
        DateOnly from,
        DateOnly? to,
        bool overwrite,
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IStockScoreSnapshotService>();
                await svc.BackfillAsync(from, to, ct, overwrite);
            },
            "score-history-backfill", scopeFactory, progressService);
}
