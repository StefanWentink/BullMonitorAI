using BullMonitor.Api.Contracts;

namespace BullMonitor.Api.Endpoints;

internal static class RateEndpoints
{
    internal static void MapRateEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/rates")
            .MapGet("/usdeur", GetUsdEurRateAsync)
            .WithName("GetUsdEurRate")
            .WithSummary("Get current USD/EUR exchange rate (proxied from open.er-api.com, no key required).");
    }

    private static async Task<IResult> GetUsdEurRateAsync(
        IHttpClientFactory httpFactory,
        CancellationToken cancellationToken)
    {
        using var client = httpFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        try
        {
            var resp = await client.GetFromJsonAsync<OpenErApiResponse>(
                "https://open.er-api.com/v6/latest/USD", cancellationToken);

            if (resp?.Rates is null)
                return Results.Problem("Exchange rate service returned no data");

            _ = resp.Rates.TryGetValue("EUR", out var eur);
            return Results.Ok(new
            {
                usdToEur = eur,
                eurToUsd = eur > 0 ? Math.Round(1m / eur, 4) : (decimal?)null,
                updatedAt = resp.TimeLastUpdateUtc
            });
        }
        catch (Exception ex)
        {
            return Results.Problem($"Failed to fetch exchange rate: {ex.Message}");
        }
    }
}
