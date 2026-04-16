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
/// Per-symbol provider for FINRA <c>consolidatedShortInterest</c>.
/// Fetches all settlement dates for one symbol since a fixed cutoff and returns a
/// <see cref="FinraData"/> snapshot for <c>FinraShortInterestImportService</c>.
/// Returns <see langword="null"/> when the symbol is not present in FINRA (NoContent).
/// </summary>
internal sealed class FinraShortInterestProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraShortInterestProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IExternalDataProvider<ProviderResult<FinraData>>
{
    private const string ShortInterestDataset = "otcMarket/name/consolidatedShortInterest";

    public override ProviderName ProviderName => ProviderName.Finra;

    public async Task<ProviderResult<FinraData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        // paginate:false — single call; null return signals symbol absent from FINRA.
        var siRecords = await FetchAsync<FinraShortInterestRecordDto, FinraShortInterestData>(
            ShortInterestDataset,
            [
                FinraCompareFilter.Equal("symbolCode", symbol),
                FinraCompareFilter.GreaterThan("accountingYearMonthNumber", "20250101"),
            ],
            d => d.ToDomainModel(),
            "consolidatedShortInterest",
            pageSize: 10_000,
            paginate: false,
            cancellationToken);

        if (siRecords is null)
            return ProviderResultFactory
                .CreateFailure<ProviderResult<FinraData>>(
                    symbol, ProviderName,
                    $"No consolidatedShortInterest records found for {symbol}",
                    isNotFound: true);

        return new ProviderResult<FinraData>
        {
            Symbol       = symbol,
            ProviderName = ProviderName,
            IsNotFound   = false,
            Result       = new FinraData
            {
                Symbol         = symbol,
                ShortInterests = siRecords,
                ThresholdLists = [],
            },
        };
    }
}
