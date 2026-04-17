using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Per-symbol provider for the FINRA <c>regShoDaily</c> dataset.
/// Fetches all trade dates for one symbol over a rolling 6-month window, aggregates
/// per-venue (B / Q / N) rows into one entry per trade date, and returns a
/// <see cref="FinraShortVolumeResult"/> snapshot for <c>FinraShortVolumeDailyImportService</c>.
/// Returns a not-found failure when the symbol has no records in the dataset.
/// </summary>
internal sealed class FinraShortVolumeDailyProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraShortVolumeDailyProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IExternalDataProvider<ProviderResult<FinraShortVolumeResult>>
{
    private const string RegShoDailyDataset = "otcMarket/name/regShoDaily";

    public override ProviderName ProviderName => ProviderName.FinraShortVolume;

    public async Task<ProviderResult<FinraShortVolumeResult>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        // Rolling 6-month window — gives enough history for SVR5 / SVR20 computation.
        var fromDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-6)).ToString("yyyyMMdd");

        // paginate: true — date-range queries can span hundreds of rows across B/Q/N venues.
        var rawRows = await FetchAsync<FinraShortVolumeDailyRecordDto, FinraShortVolumeDailyData>(
            RegShoDailyDataset,
            [
                FinraCompareFilter.Equal("securitiesInformationProcessorSymbolIdentifier", symbol),
                FinraCompareFilter.GreaterThan("tradeReportDate", fromDate),
            ],
            dto => dto.ToDomainModel(),
            "regShoDaily",
            pageSize: 10_000,
            paginate: true,
            cancellationToken);

        if (rawRows is null)
            return ProviderResultFactory
                .CreateFailure<ProviderResult<FinraShortVolumeResult>>(
                    symbol, ProviderName,
                    $"No regShoDaily records found for {symbol}",
                    isNotFound: true);

        // Aggregate per-venue rows → one entry per trade date.
        var aggregated = rawRows
            .GroupBy(r => r.TradeDate)
            .Select(g =>
            {
                var shortQty = g.Sum(r => r.ShortParQuantity);
                var totalQty = g.Sum(r => r.TotalParQuantity);
                return new FinraShortVolumeDailyData
                {
                    TradeDate        = g.Key,
                    ShortParQuantity = shortQty,
                    TotalParQuantity = totalQty,
                    ShortVolumeRatio = totalQty > 0 ? Math.Round((decimal)shortQty / totalQty, 6) : 0m,
                };
            })
            .OrderByDescending(r => r.TradeDate)
            .ToList();

        return new ProviderResult<FinraShortVolumeResult>
        {
            Symbol       = symbol,
            ProviderName = ProviderName,
            IsNotFound   = false,
            Result       = new FinraShortVolumeResult
            {
                Symbol  = symbol,
                Records = aggregated,
            },
        };
    }
}
