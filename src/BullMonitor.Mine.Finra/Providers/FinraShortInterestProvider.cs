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
/// Per-symbol provider for FINRA <c>consolidatedShortInterest</c> and <c>thresholdList</c>.
/// A single <see cref="GetSnapshot"/> call fetches both datasets for one symbol and returns
/// a combined <see cref="FinraData"/> snapshot, allowing <c>FinraShortInterestImportService</c>
/// to inherit <c>RatingImportServiceBase</c> without any bespoke bulk-sync logic.
/// </summary>
internal sealed class FinraShortInterestProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraShortInterestProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IExternalDataProvider<ProviderResult<FinraData>>
{
    private const string ShortInterestDataset = "otcMarket/name/consolidatedShortInterest";
    private const string ThresholdDataset = "otcMarket/name/thresholdList";

    public override ProviderName ProviderName => ProviderName.Finra;

    public async Task<ProviderResult<FinraData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        var siRecords = await FetchDatasetAsync<FinraShortInterestRecordDto, FinraShortInterestData>(
            ShortInterestDataset,
            "symbolCode",
            symbol,
            d => d.ToDomainModel(),
            "consolidatedShortInterest",
            cancellationToken,
            compareType: "equal");

        if (siRecords is null)
            return ProviderResultFactory
                .CreateFailure<ProviderResult<FinraData>>(
                    symbol, ProviderName,
                    $"No consolidatedShortInterest records found for {symbol}",
                    isNotFound: true);

        var tlRecords = await FetchDatasetAsync<FinraThresholdListRecordDto, FinraThresholdListData>(
            ThresholdDataset,
            "issueSymbolIdentifier",
            symbol,
            d => d.ToDomainModel(),
            "thresholdList",
            cancellationToken,
            compareType: "equal");

        return new ProviderResult<FinraData>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            IsNotFound = siRecords is null && tlRecords is null,
            Result = new FinraData
            {
                Symbol = symbol,
                ShortInterests = siRecords ?? [],
                ThresholdLists = tlRecords ?? [],
            },
        };
    }
}
