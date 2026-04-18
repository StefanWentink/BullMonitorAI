using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Bulk provider for the FINRA <c>otcMarket/name/thresholdList</c> dataset.
/// <para>
/// ⚠️ <b>OTC/Pink Sheet stocks only.</b> The FINRA Query API exposes Reg SHO threshold
/// data only for OTC securities under the <c>otcMarket</c> group. Exchange-listed stocks
/// (NYSE, Nasdaq) are <em>not</em> available via this API — their threshold lists are
/// published as flat files on the individual exchange websites and are not queryable
/// through the FINRA Query API.
/// </para>
/// <para>
/// For the BullMonitor exchange-listed universe the Reg SHO flag will therefore always
/// be <c>false</c> unless a stock is also traded OTC. Short-squeeze pressure for listed
/// stocks is instead inferred from FINRA consolidated short-interest
/// (<c>DaysToCoverQuantity</c>) and the short-volume ratio signals.
/// </para>
/// </summary>
internal sealed class FinraThresholdListProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraThresholdListProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IFinraThresholdListProvider
{
    private const string Dataset = "otcMarket/name/thresholdList";
    private const int PageSize = 500;

    public override ProviderName ProviderName => ProviderName.Finra;

    public Task<IReadOnlyList<FinraThresholdListData>> FetchSinceAsync(
        DateOnly fromDate,
        CancellationToken cancellationToken) =>
        FetchAsync<FinraThresholdListRecordDto, FinraThresholdListData>(
            Dataset,
            [FinraCompareFilter.GreaterThan("tradeDate", fromDate.ToString("yyyy-MM-dd"))],
            dto => dto.ToDomainModel(),
            "thresholdList",
            PageSize,
            paginate: true,
            cancellationToken)!;
}
