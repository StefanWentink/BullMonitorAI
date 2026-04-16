using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Bulk provider for the FINRA <c>thresholdList</c> dataset.
/// <para>
/// ⚠️ <b>OTC/Pink Sheet stocks only.</b>  This dataset is published under the
/// <c>otcMarket</c> group and covers only OTC Bulletin Board and Pink Sheet securities.
/// NYSE/Nasdaq exchange-listed stocks are <em>never</em> present here — their Reg SHO
/// threshold lists are published separately by each exchange.
/// </para>
/// <para>
/// Fetches all entries since a given date in pages of 500 without a per-symbol filter.
/// The import service matches results against the local stock universe and inserts any
/// that overlap (currently zero for an exchange-listed universe).
/// Kept as infrastructure for potential future OTC stock tracking.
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
            cancellationToken)!;  // paginate:true never returns null
}
