using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Enums;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Unified FINRA provider that can fetch <c>consolidatedShortInterest</c> and/or
/// <c>regShoDaily</c> in a single <see cref="GetSnapshot"/> call, controlled by
/// <see cref="DataSetCall"/> entries in the <see cref="ExternalApiRequest"/>.
/// <para>
/// When no datasets are specified the provider fetches both datasets using built-in defaults.
/// When one or more <see cref="FinraDataSet"/> entries are present, only the requested
/// datasets are fetched.
/// </para>
/// </summary>
internal sealed class FinraShortProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraShortProvider> Logger)
    : FinraProviderBase(HttpClientFactory, Options, Logger)
    , IExternalDataProvider<ProviderResult<FinraData>>
    , IFinraShortInterestBulkProvider
{
    private const string ShortInterestDataset = "otcMarket/name/consolidatedShortInterest";
    private const string ShortDailyVolumeDataset = "otcMarket/name/regShoDaily";
    private const int ShortInterestBulkPageSize = 5_000;

    private static DateOnly DefaultSiSince => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-365));

    public override ProviderName ProviderName => ProviderName.Finra;

    // ── IFinraShortInterestBulkProvider ───────────────────────────────────────

    public Task<IReadOnlyList<FinraShortInterestData>> FetchSinceAsync(
        DateOnly fromDate,
        CancellationToken cancellationToken) =>
        FetchAsync<FinraShortInterestRecordDto, FinraShortInterestData>(
            ShortInterestDataset,
            [FinraCompareFilter.GreaterThan("accountingYearMonthNumber", fromDate.ToString("yyyyMMdd"))],
            dto => dto.ToDomainModel(),
            "consolidatedShortInterest/bulk",
            ShortInterestBulkPageSize,
            paginate: true,
            cancellationToken)!;

    public async Task<ProviderResult<FinraData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
    {
        var wantShortInterest = request.IsEmpty || request.CallFor(FinraDataSet.ConsolidatedShortInterest) is not null;
        var wantShortVolumeDaily = request.IsEmpty || request.CallFor(FinraDataSet.ShortVolumeDaily) is not null;

        var shortInterestCall = request.CallFor(FinraDataSet.ConsolidatedShortInterest);
        var shortVolumeDailyCall = request.CallFor(FinraDataSet.ShortVolumeDaily);

        // Fire both sub-calls concurrently when requested.
        var shortInterestTask = wantShortInterest
            ? FetchShortInterestAsync(request.Symbol, shortInterestCall, cancellationToken)
            : Task.FromResult<IReadOnlyList<FinraShortInterestData>?>(null);

        var shortVolumeDailyTask = wantShortVolumeDaily
            ? FetchShortVolumeAsync(request.Symbol, shortVolumeDailyCall, cancellationToken)
            : Task.FromResult<IReadOnlyList<FinraShortVolumeDailyData>?>(null);

        var shortInterestRecords = await shortInterestTask;
        var shortVolumeDailyRecords = await shortVolumeDailyTask;

        // Both null → symbol absent from FINRA entirely.
        if (shortInterestRecords is null && shortVolumeDailyRecords is null)
            return ProviderResultFactory
                .CreateFailure<ProviderResult<FinraData>>(
                    request.Symbol, ProviderName,
                    $"No FINRA records found for {request.Symbol}",
                    isNotFound: true);

        return new ProviderResult<FinraData>
        {
            Symbol = request.Symbol,
            ProviderName = ProviderName,
            IsNotFound = false,
            Result = new FinraData
            {
                Symbol = request.Symbol,
                ShortInterests = shortInterestRecords ?? [],
                ThresholdLists = [],
                ShortVolumeDaily = shortVolumeDailyRecords ?? [],
            },
        };
    }

    // ── SI sub-call ───────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<FinraShortInterestData>?> FetchShortInterestAsync(
        string symbol,
        DataSetCall? call,
        CancellationToken cancellationToken)
    {
        var since = (call?.Since ?? DefaultSiSince).ToString("yyyyMMdd");
        var paginate = call?.Paginate ?? false;

        return await FetchAsync<FinraShortInterestRecordDto, FinraShortInterestData>(
            ShortInterestDataset,
            [
                FinraCompareFilter.Equal("symbolCode", symbol),
                FinraCompareFilter.GreaterThan("accountingYearMonthNumber", since),
            ],
            d => d.ToDomainModel(),
            "consolidatedShortInterest",
            pageSize: 10_000,
            paginate: paginate,
            cancellationToken);
    }

    // ── SVR sub-call ──────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<FinraShortVolumeDailyData>?> FetchShortVolumeAsync(
        string symbol,
        DataSetCall? call,
        CancellationToken cancellationToken)
    {
        var fromDate = (call?.Since ?? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-12))).ToString("yyyy-MM-dd");
        var paginate = call?.Paginate ?? true;

        var rawRows = await FetchAsync<FinraShortVolumeDailyRecordDto, FinraShortVolumeDailyData>(
            ShortDailyVolumeDataset,
            [
                FinraCompareFilter.Equal("securitiesInformationProcessorSymbolIdentifier", symbol),
                FinraCompareFilter.GreaterThan("tradeReportDate", fromDate),
            ],
            dto => dto.ToDomainModel(),
            "regShoDaily",
            pageSize: 10_000,
            paginate: paginate,
            cancellationToken);

        if (rawRows is null)
            return null;

        // Aggregate per-venue rows → one entry per trade date.
        return rawRows
            .GroupBy(r => r.TradeDate)
            .Select(g =>
            {
                var shortQty = g.Sum(r => r.ShortParQuantity);
                var totalQty = g.Sum(r => r.TotalParQuantity);
                return new FinraShortVolumeDailyData
                {
                    TradeDate = g.Key,
                    ShortParQuantity = shortQty,
                    TotalParQuantity = totalQty,
                    ShortVolumeRatio = totalQty > 0 ? Math.Round((decimal)shortQty / totalQty, 6) : 0m,
                };
            })
            .OrderByDescending(r => r.TradeDate)
            .ToList();
    }
}
