using System.Globalization;
using System.Net.Http.Json;
using BullMonitor.Mine.Abstractions.Fred;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Fred.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Fred.Providers;

/// <summary>
/// Fetches the latest observation for the three key FRED macro series
/// (T10Y2Y, FEDFUNDS, VIXCLS) and computes a market-regime label.
/// </summary>
internal sealed class FredProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<FredOptions> options,
    ILogger<FredProvider> logger) : IMacroDataProvider
{
    internal const string ClientName = "Fred";

    private static readonly string[] SeriesIds = ["T10Y2Y", "FEDFUNDS", "VIXCLS"];

    public async Task<MacroRegimeResult?> GetLatestAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            logger.LogWarning("FRED API key is not configured — skipping macro fetch");
            return null;
        }

        using var client = httpClientFactory.CreateClient(ClientName);
        var observations = new Dictionary<string, FredObservation?>(SeriesIds.Length);

        foreach (var seriesId in SeriesIds)
        {
            observations[seriesId] = await FetchLatest(client, seriesId, cancellationToken);
        }

        return BuildRegime(observations);
    }

    public async Task<IReadOnlyList<FredObservation>> FetchSeriesAsync(
        string seriesId,
        DateOnly startDate,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            logger.LogWarning("FRED API key is not configured — skipping historical fetch for {SeriesId}", seriesId);
            return [];
        }

        using var client = httpClientFactory.CreateClient(ClientName);
        var start = startDate.ToString("yyyy-MM-dd");
        var url = $"series/observations?series_id={seriesId}&api_key={options.Value.ApiKey}" +
                  $"&file_type=json&sort_order=asc&limit=10000&observation_start={start}";

        try
        {
            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("FRED returned {Status} for historical series {SeriesId}", response.StatusCode, seriesId);
                return [];
            }

            var dto = await response.Content.ReadFromJsonAsync<FredObservationsDto>(cancellationToken: cancellationToken);

            if (dto?.Observations is null)
                return [];

            return dto.Observations
                .Where(o => double.TryParse(o.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                .Select(o => new FredObservation
                {
                    SeriesId = seriesId,
                    Date = DateOnly.ParseExact(o.Date!, "yyyy-MM-dd"),
                    Value = double.Parse(o.Value!, CultureInfo.InvariantCulture),
                })
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching historical FRED series {SeriesId}", seriesId);
            return [];
        }
    }

    private async Task<FredObservation?> FetchLatest(
        HttpClient client,
        string seriesId,
        CancellationToken cancellationToken)
    {
        // observation_start 90d ago ensures we pick up the latest published value even
        // when FRED has a short publication lag (e.g. FEDFUNDS posts ~1 week behind).
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)).ToString("yyyy-MM-dd");
        var url = $"series/observations?series_id={seriesId}&api_key={options.Value.ApiKey}" +
                  $"&file_type=json&sort_order=desc&limit=5&observation_start={start}";

        try
        {
            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("FRED returned {Status} for series {SeriesId}", response.StatusCode, seriesId);
                return null;
            }

            var dto = await response.Content.ReadFromJsonAsync<FredObservationsDto>(cancellationToken: cancellationToken);

            // Walk back from the most-recent observation until we find a real value
            // ("." means data not yet published for that date).
            var obs = dto?.Observations?
                .Where(o => double.TryParse(o.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                .MaxBy(o => o.Date);

            if (obs is null)
            {
                logger.LogDebug("No numeric observation found for FRED series {SeriesId}", seriesId);
                return null;
            }

            return new FredObservation
            {
                SeriesId = seriesId,
                Date = DateOnly.ParseExact(obs.Date!, "yyyy-MM-dd"),
                Value = double.Parse(obs.Value!, CultureInfo.InvariantCulture)
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching FRED series {SeriesId}", seriesId);
            return null;
        }
    }

    private static MacroRegimeResult BuildRegime(Dictionary<string, FredObservation?> obs)
    {
        var yc  = obs.GetValueOrDefault("T10Y2Y");
        var ff  = obs.GetValueOrDefault("FEDFUNDS");
        var vix = obs.GetValueOrDefault("VIXCLS");

        int bearish = 0;
        if (yc?.Value  <  0)    bearish++;   // inverted yield curve
        if (ff?.Value  > 5.0)   bearish++;   // high Fed rate headwind
        if (vix?.Value > 30.0)  bearish++;   // elevated fear

        return new MacroRegimeResult
        {
            RegimeLabel       = bearish >= 2 ? "Red" : bearish == 1 ? "Amber" : "Green",
            BearishSignalCount = bearish,
            YieldCurveSpread  = yc?.Value,
            YieldCurveDate    = yc?.Date,
            FedFundsRate      = ff?.Value,
            FedFundsDate      = ff?.Date,
            VixClose          = vix?.Value,
            VixDate           = vix?.Date,
        };
    }
}
