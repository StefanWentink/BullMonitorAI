using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Api.Extensions;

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
            .WithSummary("Fire-and-forget: downloads all new FINRA consolidatedShortInterest settlement dates and stores records for every stock in the active universe.");

        group.MapGet("/progress", GetProgressAsync)
            .WithName("GetSyncProgress")
            .WithSummary("Poll the current progress of all running (or recently completed) sync operations.");
    }

    private static IResult SyncZacksAllAsync(
        IZacksSnapshotImportService importService,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(importService.SyncAll, "zacks", progressService, lifetime);

    private static async Task<IResult> SyncZacksBySymbolAsync(
        string symbol,
        IZacksSnapshotImportService importService,
        CancellationToken cancellationToken)
    {
        var result = await importService.Sync(symbol, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { result.ItemsImported, result.ItemsSkipped, DurationSeconds = result.Duration.TotalSeconds })
            : Results.Problem(result.ErrorMessage);
    }

    private static IResult SyncTipRanksAllAsync(
        ITipRanksRatingImportService importService,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(importService.SyncAll, "tipranks", progressService, lifetime);

    private static async Task<IResult> SyncTipRanksBySymbolAsync(
        string symbol,
        ITipRanksRatingImportService importService,
        CancellationToken cancellationToken)
    {
        var result = await importService.Sync(symbol, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { result.ItemsImported, result.ItemsSkipped, DurationSeconds = result.Duration.TotalSeconds })
            : Results.Problem(result.ErrorMessage);
    }

    private static IResult SyncPricesAllAsync(
        IPriceImportService priceImportService,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(priceImportService.UpdateAllLatestPrices, "prices", progressService, lifetime);

    private static async Task<IResult> SyncPricesBySymbolAsync(
        string symbol,
        IPriceImportService priceImportService,
        CancellationToken cancellationToken)
    {
        var result = await priceImportService.UpdateLatestPrice(symbol, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { result.ItemsImported, result.ItemsUpdated, DurationSeconds = result.Duration.TotalSeconds })
            : Results.Problem(result.ErrorMessage);
    }

    private static async Task<IResult> SyncMacroAsync(
        IMacroImportService macroService,
        CancellationToken cancellationToken)
    {
        await macroService.SyncAsync(cancellationToken);
        return Results.Ok(new { synced = true });
    }

    private static async Task<IResult> SyncMacroHistoryAsync(
        int years,
        IMacroImportService macroService,
        CancellationToken cancellationToken)
    {
        var clampedYears = Math.Clamp(years == 0 ? 2 : years, 1, 20);
        await macroService.SyncHistoryAsync(clampedYears, cancellationToken);
        return Results.Ok(new { synced = true, years = clampedYears });
    }

    private static async Task<IResult> SyncExchangeRateAsync(
        IExchangeRateImportService rateService,
        CancellationToken cancellationToken)
    {
        var rate = await rateService.SyncTodayAsync(cancellationToken);
        return rate is null
            ? Results.Problem("Exchange rate sync failed")
            : Results.Ok(new { synced = true, date = rate.Date.ToString("yyyy-MM-dd"), rate.UsdToEur });
    }

    private static IResult SyncSectorIndustryAsync(
        ISectorIndustrySyncService syncService,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(syncService.SyncAsync, "sector-industry", progressService, lifetime);

    private static IResult SyncFinraAsync(
        IFinraShortInterestImportService importService,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        SyncEndpointHelper.AcceptAsync(importService.SyncAll, "finra", progressService, lifetime);

    private static IResult GetProgressAsync(SyncProgressService progressService) =>
        Results.Ok(progressService.GetAll());
}
