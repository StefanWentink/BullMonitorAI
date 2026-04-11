using BullMonitor.Services.Stock.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class RateEndpoints
{
    internal static void MapRateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/rates");

        group.MapGet("/usdeur", GetUsdEurRateAsync)
            .WithName("GetUsdEurRate")
            .WithSummary("Returns today's USD/EUR rate — from the database if already synced, otherwise fetches and stores it.");

        group.MapGet("/usdeur/latest", GetLatestStoredRateAsync)
            .WithName("GetLatestStoredRate")
            .WithSummary("Returns the most recently stored USD/EUR rate from the database.");
    }

    private static async Task<IResult> GetUsdEurRateAsync(
        IExchangeRateImportService rateService,
        CancellationToken cancellationToken)
    {
        var rate = await rateService.SyncTodayAsync(cancellationToken);
        return rate is null
            ? Results.Problem("Exchange rate service returned no data")
            : Results.Ok(new
            {
                usdToEur = rate.UsdToEur,
                eurToUsd = rate.EurToUsd,
                updatedAt = rate.Date.ToString("yyyy-MM-dd"),
            });
    }

    private static async Task<IResult> GetLatestStoredRateAsync(
        IExchangeRateImportService rateService,
        CancellationToken cancellationToken)
    {
        var rate = await rateService.GetLatestAsync(cancellationToken);
        return rate is null
            ? Results.NotFound("No exchange rate data stored yet")
            : Results.Ok(new
            {
                usdToEur = rate.UsdToEur,
                eurToUsd = rate.EurToUsd,
                updatedAt = rate.Date.ToString("yyyy-MM-dd"),
            });
    }
}
