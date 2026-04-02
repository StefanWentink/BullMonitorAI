using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

public abstract class SnapshotImportServiceBase<TData, TSnapshot, TEntity>(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<TData>> SnapshotProvider,
    ISnapshotService<TEntity> SnapshotQuery,
    IEntityRepositoryService<TEntity> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<SnapshotImportServiceBase<TData, TSnapshot, TEntity>> Logger)
    where TData : class, IProviderData<TSnapshot>
    where TSnapshot : class
    where TEntity : class
{
    protected abstract TEntity ToEntity(TData data, TSnapshot snapshot, int stockId, DateTime date);

    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var stocks = await StockQuery.GetAllActive(cancellationToken);
        var provider = SnapshotProvider.ProviderName;

        var availabilities = await AvailabilityService.GetAllAvailabilities(provider, cancellationToken);
        Logger.LogInformation("Syncing {Provider} snapshots for {Count} active stocks", provider, stocks.Count);

        int imported = 0, skipped = 0, failed = 0;
        foreach (var stock in stocks)
        {
            var availability = availabilities.GetValueOrDefault(stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = provider };
            var (i, s, f) = await SyncOne(stock, availability, cancellationToken);
            imported += i;
            skipped += s;
            failed += f;
        }
        stopwatch.Stop();
        Logger.LogInformation(
            "{Provider} sync completed: {Imported} imported, {Skipped} skipped, {Failed} failed in {Elapsed}",
            provider, imported, skipped, failed, stopwatch.Elapsed);
        return StockImportResult.Success(imported, skipped, 0, stopwatch.Elapsed);
    }

    public async Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var stock = await StockQuery.GetBySymbol(symbol, cancellationToken);
        if (stock is null)
        {
            Logger.LogWarning("Stock {Symbol} not found in database", symbol);
            return StockImportResult.Failure($"Stock '{symbol}' not found");
        }
        var provider = SnapshotProvider.ProviderName;
        var availability = await AvailabilityService.GetAvailability(stock.Id, provider, cancellationToken);
        var (imported, skipped, failed) = await SyncOne(stock, availability, cancellationToken);
        stopwatch.Stop();
        return failed > 0
            ? StockImportResult.Failure($"Failed to sync {provider} snapshot for '{symbol}'")
            : StockImportResult.Success(imported, skipped, 0, stopwatch.Elapsed);
    }

    protected async Task<(int Imported, int Skipped, int Failed)> SyncOne(
        StockEntity stock,
        ProviderAvailabilityStatus availability,
        CancellationToken cancellationToken)
    {
        if (!availability.IsKnown)
        {
            Logger.LogDebug(
                "Skipping {Provider} snapshot for {Symbol} — marked as unavailable",
                SnapshotProvider.ProviderName, stock.Symbol);
            return (0, 1, 0);
        }

        var lastTradingDay = DateTimeProvider.MostRecentWorkingDay;
        var lastTradingDayDateTime = lastTradingDay.ToDateTime(TimeOnly.MinValue);

        if (await SnapshotQuery.HasSnapshotOnOrAfter(stock.Id, lastTradingDayDateTime, cancellationToken))
        {
            Logger.LogDebug(
                "{Provider} snapshot already exists for {Symbol} on or after {Date:yyyy-MM-dd} — skipping",
                SnapshotProvider.ProviderName, stock.Symbol, lastTradingDay);
            return (0, 1, 0);
        }

        var today = DateTimeProvider.Today.ToDateTime(TimeOnly.MinValue);

        var snapshotResult = await SnapshotProvider.GetSnapshot(stock.Symbol, cancellationToken);

        if (snapshotResult is null || !snapshotResult.IsSuccess)
        {
            Logger.LogWarning("Snapshot data is unsuccessful for {Symbol} — {Message}", stock.Symbol, snapshotResult?.ErrorMessage);
            if (snapshotResult?.IsNotFound == true)
            {
                Logger.LogWarning("Snapshot data is unsuccessful for {Symbol} — marking as unavailable", stock.Symbol);
                await AvailabilityService.SetAvailability(availability, false, cancellationToken);
            }
            return (0, 0, 1);
        }

        var snapshot = snapshotResult.Result!.Snapshot;
        if (snapshot is null)
        {
            Logger.LogWarning("No snapshot data returned for {Symbol}", stock.Symbol);
            return (0, 0, 1);
        }

        await AvailabilityService.SetAvailability(availability, true, cancellationToken);

        var entity = ToEntity(snapshotResult.Result!, snapshot, stock.Id, today);

        await SnapshotRepository.Insert(entity, cancellationToken);

        Logger.LogDebug(
            "Saved {ProviderName} snapshot for {Symbol}",
            SnapshotProvider.ProviderName.ToString(), stock.Symbol);

        await AlsoSyncOne(snapshotResult.Result!, stock.Id, today, cancellationToken);

        return (1, 0, 0);
    }

    protected virtual Task AlsoSyncOne(
        TData data,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
