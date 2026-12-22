using BullMonitor.Application.Commands;
using BullMonitor.Application.Mediator.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.SyncWorker.Extensions;

namespace BullMonitor.SyncWorker.Endpoints;

internal static class SyncEndpoints
{
    internal static void MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sync");

        group.MapPost("/zacks", SyncZacksAllAsync)
            .WithName("SyncZacksAll")
            .WithSummary("Fire-and-forget: sync today's Zacks snapshot for all active stocks.");

        group.MapPost("/zacks/{symbol}", SyncZacksBySymbolAsync)
            .WithName("SyncZacksBySymbol");

        group.MapPost("/tipranks", SyncTipRanksAllAsync)
            .WithName("SyncTipRanksAll")
            .WithSummary("Fire-and-forget: sync today's TipRanks rating for all active stocks.");

        group.MapPost("/tipranks/{symbol}", SyncTipRanksBySymbolAsync)
            .WithName("SyncTipRanksBySymbol");

        group.MapPost("/prices", SyncPricesAllAsync)
            .WithName("SyncAllLatestPrices")
            .WithSummary("Fire-and-forget: fetches missing daily prices for all active stocks up to today.");

        group.MapPost("/prices/polygon", SyncPricesPolygonAsync)
            .WithName("SyncPricesPolygon")
            .WithSummary("Bulk-fills missing prices using Polygon.io grouped daily bars.");

        group.MapPost("/prices/{symbol}", SyncPricesBySymbolAsync)
            .WithName("SyncLatestPriceBySymbol");

        group.MapPost("/macro", SyncMacroAsync)
            .WithName("SyncMacro");

        group.MapPost("/macro/history", SyncMacroHistoryAsync)
            .WithName("SyncMacroHistory");

        group.MapPost("/exchange-rate", SyncExchangeRateAsync)
            .WithName("SyncExchangeRate");

        group.MapPost("/sector-industry", SyncSectorIndustryAsync)
            .WithName("SyncSectorIndustry");

        group.MapPost("/finra", SyncFinraAsync)
            .WithName("SyncFinra");

        group.MapPost("/edgar", SyncEdgarAllAsync)
            .WithName("SyncEdgarAll");

        group.MapPost("/edgar/{symbol}", SyncEdgarBySymbolAsync)
            .WithName("SyncEdgarBySymbol");

        group.MapPost("/finviz", SyncFinvizAllAsync)
            .WithName("SyncFinvizAll");

        group.MapPost("/finviz/{symbol}", SyncFinvizBySymbolAsync)
            .WithName("SyncFinvizBySymbol");

        group.MapPost("/finra/threshold", SyncFinraThresholdAsync)
            .WithName("SyncFinraThreshold");

        group.MapGet("/progress", GetProgressAsync)
            .WithName("GetSyncProgress");

        group.MapDelete("/{key}/cancel", CancelSyncAsync)
            .WithName("CancelSync")
            .WithSummary("Cancels a running sync topic by its progress key (e.g. zacks, tipranks, prices).");
    }

    private static IResult SyncZacksAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncZacksAllCommand(), "zacks", scopeFactory, progressService);

    private static async Task<IResult> SyncZacksBySymbolAsync(
        string symbol, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncZacksBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncTipRanksAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncTipRanksAllCommand(), "tipranks", scopeFactory, progressService);

    private static async Task<IResult> SyncTipRanksBySymbolAsync(
        string symbol, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncTipRanksBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncPricesAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncPricesAllCommand(), "prices", scopeFactory, progressService);

    private static IResult SyncPricesPolygonAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IPriceImportService>();
                var result = await svc.BulkFillFromPolygon(ct);
                if (!result.IsSuccess)
                    throw new InvalidOperationException(result.ErrorMessage ?? "Polygon price sync failed");
            },
            "polygon-prices", scopeFactory, progressService);

    private static async Task<IResult> SyncPricesBySymbolAsync(
        string symbol, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncPricesBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static async Task<IResult> SyncMacroAsync(
        ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new SyncMacroCommand(), cancellationToken);
        return Results.Ok(new { synced = true });
    }

    private static async Task<IResult> SyncMacroHistoryAsync(
        int years = 2, ISender sender = default!, CancellationToken cancellationToken = default)
    {
        var clampedYears = Math.Clamp(years, 1, 20);
        await sender.Send(new SyncMacroHistoryCommand(clampedYears), cancellationToken);
        return Results.Ok(new { synced = true, years = clampedYears });
    }

    private static async Task<IResult> SyncExchangeRateAsync(
        ISender sender, CancellationToken cancellationToken)
    {
        var rate = await sender.Send(new SyncExchangeRateCommand(), cancellationToken);
        return rate is null
            ? Results.Problem("Exchange rate sync failed")
            : Results.Ok(new { synced = true, date = rate.Date.ToString("yyyy-MM-dd"), rate.UsdToEur });
    }

    private static IResult SyncSectorIndustryAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncSectorIndustryAllCommand(), "sector-industry", scopeFactory, progressService);

    private static IResult SyncEdgarAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncEdgarAllCommand(), "edgar", scopeFactory, progressService);

    private static async Task<IResult> SyncEdgarBySymbolAsync(
        string symbol, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncEdgarBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncFinvizAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncFinvizAllCommand(), "finviz", scopeFactory, progressService);

    private static async Task<IResult> SyncFinvizBySymbolAsync(
        string symbol, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncFinvizBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncFinraAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        SyncEndpointHelper.AcceptCommand(new SyncFinraAllCommand(), "finra", scopeFactory, progressService);

    private static async Task<IResult> SyncFinraThresholdAsync(
        ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncFinraThresholdCommand(), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult GetProgressAsync(SyncProgressService progressService) =>
        Results.Ok(progressService.GetAll());

    private static IResult CancelSyncAsync(string key, SyncProgressService progressService) =>
        progressService.Cancel(key)
            ? Results.Accepted($"/api/sync/progress", new { cancelled = true, key })
            : Results.NotFound(new { cancelled = false, key, reason = "Not running" });
}
