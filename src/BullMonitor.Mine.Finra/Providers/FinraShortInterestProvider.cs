using System.Text.Json;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Bulk provider for FINRA <c>consolidatedShortInterest</c>.
/// One POST per call returns ≈5 500 rows for all NYSE/NASD exchange stocks.
/// </summary>
internal sealed class FinraShortInterestProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraShortInterestProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IFinraBulkProvider
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private const string ShortInterestDataset = "otcMarket/name/consolidatedShortInterest";
    private const string ThresholdDataset     = "otcMarket/name/thresholdList";

    public async Task<IReadOnlyList<FinraShortInterestData>> GetShortInterestSince(
        string sinceAccountingDate,
        CancellationToken cancellationToken)
    {
        Logger.LogInformation(
            "Fetching FINRA consolidatedShortInterest since accountingYearMonthNumber > {Since}",
            sinceAccountingDate);

        var requestBody = new
        {
            limit  = 10_000,
            offset = 0,
            compareFilters = new[]
            {
                new { fieldName = "accountingYearMonthNumber", compareType = "greater", fieldValue = sinceAccountingDate }
            }
        };

        var response = await PostFinraAsync(
            $"{Config.BaseUrl}/data/group/{ShortInterestDataset}", requestBody, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning(
                "FINRA API returned {StatusCode} for consolidatedShortInterest. Body: {Body}",
                (int)response.StatusCode, error[..Math.Min(300, error.Length)]);
            return [];
        }

        var body   = await response.Content.ReadAsStringAsync(cancellationToken);
        var dtos   = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(body, _jsonOptions);

        if (dtos is null || dtos.Count == 0)
        {
            Logger.LogInformation("FINRA returned 0 records for accountingYearMonthNumber > {Since}", sinceAccountingDate);
            return [];
        }

        var results = dtos
            .Select(d => d.ToDomainModel())
            .Where(d => d is not null)
            .Select(d => d!)
            .ToList();

        Logger.LogInformation(
            "FINRA: parsed {Parsed} / {Total} records for accountingYearMonthNumber > {Since}",
            results.Count, dtos.Count, sinceAccountingDate);

        return results;
    }

    public async Task<IReadOnlyList<FinraThresholdListData>> GetThresholdListSince(
        string sinceTradeDate,
        CancellationToken cancellationToken)
    {
        Logger.LogInformation(
            "Fetching FINRA thresholdList since tradeDate > {Since}", sinceTradeDate);

        var requestBody = new
        {
            limit  = 10_000,
            offset = 0,
            compareFilters = new[]
            {
                new { fieldName = "tradeDate", compareType = "greater", fieldValue = sinceTradeDate }
            }
        };

        var response = await PostFinraAsync(
            $"{Config.BaseUrl}/data/group/{ThresholdDataset}", requestBody, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning(
                "FINRA API returned {StatusCode} for thresholdList. Body: {Body}",
                (int)response.StatusCode, error[..Math.Min(300, error.Length)]);
            return [];
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraThresholdListRecordDto>>(body, _jsonOptions);

        if (dtos is null || dtos.Count == 0)
        {
            Logger.LogInformation("FINRA returned 0 threshold records for tradeDate > {Since}", sinceTradeDate);
            return [];
        }

        var results = dtos
            .Select(d => d.ToDomainModel())
            .Where(d => d is not null)
            .Select(d => d!)
            .ToList();

        Logger.LogInformation(
            "FINRA thresholdList: parsed {Parsed} / {Total} records for tradeDate > {Since}",
            results.Count, dtos.Count, sinceTradeDate);

        return results;
    }
}
