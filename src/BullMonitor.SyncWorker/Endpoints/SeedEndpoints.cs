using BullMonitor.Data.Seeding.SeedData;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.SyncWorker.Extensions;

namespace BullMonitor.SyncWorker.Endpoints;

internal static class SeedEndpoints
{
    internal static void MapSeedEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/seed");

        group.MapPost("/benchmarks", SeedBenchmarksAsync)
            .WithName("SeedBenchmarks")
            .WithSummary("Fetches the latest price history for SPY + SPDR sector ETFs via Yahoo Finance.");
    }

    private static IResult SeedBenchmarksAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var priceImport = sp.GetRequiredService<IPriceImportService>();
                foreach (var (symbol, _) in BenchmarkSeedData.GetBenchmarks())
                    await priceImport.UpdateLatestBenchmarkPrice(symbol, ct);
            },
            "benchmark-prices", scopeFactory, progressService, lifetime);
}
