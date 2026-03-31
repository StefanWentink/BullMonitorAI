using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

public abstract class SnapshotImportServiceBase<TExternal, TEntity>(
    IStockQuery StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<TExternal> SnapshotProvider,
    ISnapshotQuery<TEntity> SnapshotQuery,
    IEntityRepositoryService<TEntity> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<SnapshotImportServiceBase<TExternal, TEntity>> Logger)
    where TExternal : class
    where TEntity : class
{
    protected abstract TEntity ToEntity(TExternal value, int stockId, DateTime date);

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
                "Skipping Zacks snapshot for {Symbol} — marked as unavailable",
                stock.Symbol);
            return (0, 1, 0);
        }

        var lastTradingDay = DateTimeProvider.MostRecentWorkingDay;
        var lastTradingDayDateTime = lastTradingDay.ToDateTime(TimeOnly.MinValue);

        if (await SnapshotQuery.HasSnapshotOnOrAfter(stock.Id, lastTradingDayDateTime, cancellationToken))
        {
            Logger.LogDebug(
                "Zacks snapshot already exists for {Symbol} on or after {Date:yyyy-MM-dd} — skipping",
                stock.Symbol, lastTradingDay);
            return (0, 1, 0);
        }

        var today = DateTimeProvider.Today.ToDateTime(TimeOnly.MinValue);

        var snapshot = await SnapshotProvider.GetSnapshot(stock.Symbol, cancellationToken);

        if (snapshot is null)
        {
            Logger.LogWarning("No Zacks data returned for {Symbol} — marking as unavailable", stock.Symbol);
            await AvailabilityService.SetAvailability(availability, false, cancellationToken);
            return (0, 0, 1);
        }

        await AvailabilityService.SetAvailability(availability, true, cancellationToken);

        var entity = ToEntity(snapshot, stock.Id, today);

        await SnapshotRepository.Insert(entity, cancellationToken);

        Logger.LogDebug(
            "Saved {ProviderName} snapshot for {Symbol}",
            SnapshotProvider.ProviderName.ToString(), stock.Symbol);

        await AlsoSyncOne(snapshot, stock.Id, today, cancellationToken);

        return (1, 0, 0);
    }

    protected virtual Task AlsoSyncOne(
        TExternal external,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
