using BullMonitor.Api.Extensions;
using BullMonitor.Application.Commands;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;

namespace BullMonitor.Api.Endpoints;

internal static class SyncEndpoints
{
    internal static void MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sync");

        group.MapPost("/zacks", SyncZacksAllAsync)
            .WithName("SyncZacksAll")
            .WithSummary("Fire-and-forget: sync today's Zacks snapshot for all active stocks.");

        group.MapPost("/zacks/{symbol}", SyncZacksBySymbolAsync)
            .WithName("SyncZacksBySymbol")
            .WithSummary("Sync today's Zacks snapshot for a specific stock symbol.");

        group.MapPost("/tipranks", SyncTipRanksAllAsync)
            .WithName("SyncTipRanksAll")
            .WithSummary("Fire-and-forget: sync today's TipRanks rating for all active stocks.");

        group.MapPost("/tipranks/{symbol}", SyncTipRanksBySymbolAsync)
            .WithName("SyncTipRanksBySymbol")
            .WithSummary("Sync today's TipRanks rating for a specific stock symbol.");

        group.MapPost("/prices", SyncPricesAllAsync)
            .WithName("SyncAllLatestPrices")
            .WithSummary("Fire-and-forget: fetches missing daily prices for all active stocks up to today.");

        group.MapPost("/prices/polygon", SyncPricesPolygonAsync)
            .WithName("SyncPricesPolygon")
            .WithSummary("Bulk-fills missing prices for all active stocks using Polygon.io grouped daily bars. One API call per missing trading day.");

        group.MapPost("/prices/{symbol}", SyncPricesBySymbolAsync)
            .WithName("SyncLatestPriceBySymbol")
            .WithSummary("Update today's price for a specific stock symbol.");

        group.MapPost("/macro", SyncMacroAsync)
            .WithName("SyncMacro")
            .WithSummary("Fetches the latest FRED macro observations (T10Y2Y, FEDFUNDS, VIXCLS) and persists any new dates.");

        group.MapPost("/macro/history", SyncMacroHistoryAsync)
            .WithName("SyncMacroHistory")
            .WithSummary("Back-fills historical FRED macro observations. Defaults to 2 years; max 20.");

        group.MapPost("/exchange-rate", SyncExchangeRateAsync)
            .WithName("SyncExchangeRate")
            .WithSummary("Ensures today's USD/EUR rate is stored in the database.");

        group.MapPost("/sector-industry", SyncSectorIndustryAsync)
            .WithName("SyncSectorIndustry")
            .WithSummary("Fire-and-forget: for each active stock with an UNKNOWN sector/industry, fetches TipRanks company data, resolves or creates the matching sector/industry entities, and updates the stock.");

        group.MapPost("/finra", SyncFinraAsync)
            .WithName("SyncFinra")
            .WithSummary("Fire-and-forget: downloads FINRA consolidatedShortInterest and regShoDaily for every active stock. Only datasets that are stale per stock are fetched.");

        group.MapPost("/edgar", SyncEdgarAllAsync)
            .WithName("SyncEdgarAll")
            .WithSummary("Fire-and-forget: sync EDGAR XBRL fundamentals for all active stocks.");

        group.MapPost("/edgar/{symbol}", SyncEdgarBySymbolAsync)
            .WithName("SyncEdgarBySymbol")
            .WithSummary("Sync EDGAR XBRL fundamentals for a specific stock symbol.");

        group.MapPost("/finviz", SyncFinvizAllAsync)
            .WithName("SyncFinvizAll")
            .WithSummary("Fire-and-forget: sync today's Finviz snapshot for all active stocks.");

        group.MapPost("/finviz/{symbol}", SyncFinvizBySymbolAsync)
            .WithName("SyncFinvizBySymbol")
            .WithSummary("Sync today's Finviz snapshot for a specific stock symbol.");

        group.MapPost("/finra/threshold", SyncFinraThresholdAsync)
            .WithName("SyncFinraThreshold")
            .WithSummary("Downloads all new FINRA thresholdList entries since the last stored trade date and matches them against the active stock universe.");

        group.MapGet("/progress", GetProgressAsync)
            .WithName("GetSyncProgress")
            .WithSummary("Poll the current progress of all running (or recently completed) sync operations.");
    }

    private static IResult SyncZacksAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncZacksAllCommand(), "zacks", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncZacksBySymbolAsync(
        string symbol,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncZacksBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncTipRanksAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncTipRanksAllCommand(), "tipranks", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncTipRanksBySymbolAsync(
        string symbol,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncTipRanksBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncPricesAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncPricesAllCommand(), "prices", scopeFactory, progressService, lifetime);

    private static IResult SyncPricesPolygonAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IPriceImportService>();
                await svc.BulkFillFromPolygon(ct);
            },
            "polygon-prices", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncPricesBySymbolAsync(
        string symbol,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncPricesBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static async Task<IResult> SyncMacroAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SyncMacroCommand(), cancellationToken);
        return Results.Ok(new { synced = true });
    }

    private static async Task<IResult> SyncMacroHistoryAsync(
        int years = 2,
        ISender sender = default!,
        CancellationToken cancellationToken = default)
    {
        var clampedYears = Math.Clamp(years, 1, 20);
        await sender.Send(new SyncMacroHistoryCommand(clampedYears), cancellationToken);
        return Results.Ok(new { synced = true, years = clampedYears });
    }

    private static async Task<IResult> SyncExchangeRateAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var rate = await sender.Send(new SyncExchangeRateCommand(), cancellationToken);
        return rate is null
            ? Results.Problem("Exchange rate sync failed")
            : Results.Ok(new { synced = true, date = rate.Date.ToString("yyyy-MM-dd"), rate.UsdToEur });
    }

    private static IResult SyncSectorIndustryAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncSectorIndustryAllCommand(), "sector-industry", scopeFactory, progressService, lifetime);

    private static IResult SyncEdgarAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncEdgarAllCommand(), "edgar", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncEdgarBySymbolAsync(
        string symbol,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncEdgarBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncFinvizAllAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncFinvizAllCommand(), "finviz", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncFinvizBySymbolAsync(
        string symbol,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncFinvizBySymbolCommand(symbol), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult SyncFinraAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptCommand(new SyncFinraAllCommand(), "finra", scopeFactory, progressService, lifetime);

    private static async Task<IResult> SyncFinraThresholdAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncFinraThresholdCommand(), cancellationToken);
        return result.ToApiResult();
    }

    private static IResult GetProgressAsync(SyncProgressService progressService) =>
        Results.Ok(progressService.GetAll());
}
