using BullMonitor.Api.Extensions;
using BullMonitor.Data.Seeding.SeedData;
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
            .WithSummary("Fetches the latest price history for SPY + SPDR sector ETFs via Yahoo Finance.")
            .WithDescription("""
                Fetches prices only — use GET /api/seed/benchmarks to seed the Stock rows first (done automatically on startup).
                Goes directly to Yahoo Finance — these ETFs are not available on TipRanks.
                Only the 12 benchmark symbols are synced, not the full stock universe.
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
                // Seeding is handled automatically at startup (SeedAll).
                // This endpoint only fetches prices for the 12 benchmark symbols
                // via Yahoo Finance directly — bypassing TipRanks entirely.
                var priceImport = sp.GetRequiredService<IPriceImportService>();
                foreach (var (symbol, _) in BenchmarkSeedData.GetBenchmarks())
                    await priceImport.UpdateLatestBenchmarkPrice(symbol, ct);
            },
            "seed-benchmarks",
            scopeFactory,
            progressService,
            lifetime);
}
