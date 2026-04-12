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
        if (rate is null)
            return Results.Problem("Exchange rate service returned no data");

        var (week1, month1) = await rateService.GetHistoricalAnchorsAsync(cancellationToken);

        // EUR/USD change: positive = EUR strengthened vs USD
        double? eurWeekChange  = week1  is not null ? (double)((rate.EurToUsd - week1.EurToUsd)  / week1.EurToUsd  * 100) : null;
        double? eurMonthChange = month1 is not null ? (double)((rate.EurToUsd - month1.EurToUsd) / month1.EurToUsd * 100) : null;

        return Results.Ok(new
        {
            usdToEur       = rate.UsdToEur,
            eurToUsd       = rate.EurToUsd,
            updatedAt      = rate.Date.ToString("yyyy-MM-dd"),
            eurWeekChange,
            eurMonthChange,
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
