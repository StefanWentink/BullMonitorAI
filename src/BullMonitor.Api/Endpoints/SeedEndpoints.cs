using BullMonitor.Api.Extensions;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;

namespace BullMonitor.Api.Endpoints;

internal static class SeedEndpoints
{
    internal static void MapSeedEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/seed");

        group.MapPost("/benchmarks", SeedBenchmarksAsync)
            .WithName("SeedBenchmarks")
            .WithSummary("Re-seeds SPY and SPDR sector ETFs and fetches their price history.")
            .WithDescription("""
                Idempotent — skips symbols that already exist.
                Benchmarks are also seeded automatically on startup (SeedAll).
                Use this endpoint to force a re-seed or to immediately trigger a price fetch
                after a fresh database setup.
                Poll GET /api/sync/progress (key: seed-benchmarks) to track completion.
                """);
    }

    private static IResult SeedBenchmarksAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var seeder = sp.GetRequiredService<IDatabaseSeederService>();
                await seeder.SeedBenchmarks(ct);

                // Immediately fetch price history for any newly inserted benchmarks.
                // SyncAll is idempotent — already-loaded symbols are skipped by date range.
                var priceImport = sp.GetRequiredService<IPriceImportService>();
                await priceImport.UpdateAllLatestPrices(ct);
            },
            "seed-benchmarks",
            scopeFactory,
            progressService,
            lifetime);
}
