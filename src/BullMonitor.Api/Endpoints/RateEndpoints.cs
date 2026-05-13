using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class RateEndpoints
{
    internal static void MapRateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/rates");

        group.MapGet("/usdeur", GetUsdEurRateAsync)
            .WithName("GetUsdEurRate")
            .WithSummary("Returns today's USD/EUR rate from the database, or the latest available if not yet synced today.");

        group.MapGet("/usdeur/latest", GetLatestStoredRateAsync)
            .WithName("GetLatestStoredRate")
            .WithSummary("Returns the most recently stored USD/EUR rate from the database.");
    }

    private static async Task<IResult> GetUsdEurRateAsync(
        IExchangeRateQueryService rateQueryService,
        CancellationToken cancellationToken)
    {
        // Try today's rate first, fall back to latest available.
        var rate = await rateQueryService.GetTodayAsync(cancellationToken)
                ?? await rateQueryService.GetLatestAsync(cancellationToken);

        if (rate is null)
            return Results.NotFound("No exchange rate data stored yet — SyncWorker must run first.");

        var (week1, month1) = await rateQueryService.GetHistoricalAnchorsAsync(cancellationToken);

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
        IExchangeRateQueryService rateQueryService,
        CancellationToken cancellationToken)
    {
        var rate = await rateQueryService.GetLatestAsync(cancellationToken);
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
