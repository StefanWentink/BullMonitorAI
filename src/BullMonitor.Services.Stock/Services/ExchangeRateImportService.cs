using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

internal sealed class ExchangeRateImportService(
    IHttpClientFactory httpClientFactory,
    IEntityQuery<ExchangeRateHistory> rateQuery,
    IEntityRepositoryService<ExchangeRateHistory> rateRepository,
    ILogger<ExchangeRateImportService> logger) : IExchangeRateImportService
{
    private const string BaseUrl = "https://open.er-api.com/v6/latest/USD";

    public async Task<ExchangeRateHistory?> SyncTodayAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var command = new QueryCommand<ExchangeRateHistory>();
        command.AddCondition(r => r.Date == today);
        var existing = await rateQuery.Single(command, cancellationToken);

        if (existing is not null)
        {
            logger.LogDebug("Exchange rate for {Date} already in database", today);
            return existing;
        }

        var fetched = await FetchFromApiAsync(cancellationToken);
        if (fetched is null)
            return null;

        fetched.Date = today;
        fetched.CreatedAt = DateTime.UtcNow;

        await rateRepository.Insert(fetched, cancellationToken);
        logger.LogInformation("Inserted exchange rate for {Date}: 1 USD = {Rate} EUR", today, fetched.UsdToEur);
        return fetched;
    }

    public async Task<ExchangeRateHistory?> GetLatestAsync(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<ExchangeRateHistory>();
        command.AddOrder(true, r => r.Date);
        return await rateQuery.First(command, cancellationToken);
    }

    public async Task<(ExchangeRateHistory? Week1, ExchangeRateHistory? Month1)> GetHistoricalAnchorsAsync(
        CancellationToken cancellationToken)
    {
        var target7d  = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7));
        var target30d = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));

        var week1Command = new QueryCommand<ExchangeRateHistory>();
        week1Command.AddCondition(r => r.Date <= target7d);
        week1Command.AddOrder(true, r => r.Date);

        var month1Command = new QueryCommand<ExchangeRateHistory>();
        month1Command.AddCondition(r => r.Date <= target30d);
        month1Command.AddOrder(true, r => r.Date);

        var week1  = await rateQuery.First(week1Command, cancellationToken);
        var month1 = await rateQuery.First(month1Command, cancellationToken);

        return (week1, month1);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<ExchangeRateHistory?> FetchFromApiAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);

        try
        {
            var resp = await client.GetFromJsonAsync<OpenErApiResponse>(BaseUrl, cancellationToken);

            if (resp?.Rates is null)
            {
                logger.LogWarning("Exchange rate API returned no data");
                return null;
            }

            _ = resp.Rates.TryGetValue("EUR", out var eur);
            if (eur <= 0)
            {
                logger.LogWarning("Exchange rate API returned invalid EUR rate: {Rate}", eur);
                return null;
            }

            return new ExchangeRateHistory
            {
                UsdToEur = eur,
                EurToUsd = Math.Round(1m / eur, 6),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch exchange rate from open.er-api.com");
            return null;
        }
    }

    // Local DTO — intentionally not shared with BullMonitor.Api.Contracts
    private sealed class OpenErApiResponse
    {
        [JsonPropertyName("rates")]
        public Dictionary<string, decimal>? Rates { get; init; }

        [JsonPropertyName("time_last_update_utc")]
        public string? TimeLastUpdateUtc { get; init; }
    }
}
