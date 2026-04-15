using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

public abstract class RatingImportServiceBase<TData, TEntity>(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<TData>> ExternalDataProvider,
    IRatingQueryService<TEntity> RatingQueryService,
    IEntityRepositoryService<TEntity> RatingRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<RatingImportServiceBase<TData, TEntity>> Logger,
    SyncProgressService SyncProgress)
    where TData : class
    where TEntity : class
{
    protected abstract TEntity ToEntity(TData data, int stockId, DateOnly date);

    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var stocks = await StockQuery.GetAllActive(cancellationToken);
        var provider = ExternalDataProvider.ProviderName;
        var progressKey = SyncProgressService.KeyFor(provider);

        var availabilities = await AvailabilityService.GetAllAvailabilities(provider, cancellationToken);
        Logger.LogInformation("Syncing {Provider} ratings for {Count} active stocks", provider, stocks.Count);

        SyncProgress.Start(progressKey, stocks.Count);

        int imported = 0, skipped = 0, failed = 0;
        foreach (var stock in stocks)
        {
            var availability = availabilities.GetValueOrDefault(stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = provider };
            var (i, s, f) = await SyncOne(stock, availability, cancellationToken);
            imported += i;
            skipped += s;
            failed += f;
            SyncProgress.Tick(progressKey);
        }
        stopwatch.Stop();
        Logger.LogInformation(
            "{Provider} sync completed: {Imported} imported, {Skipped} skipped, {Failed} failed in {Elapsed}",
            provider, imported, skipped, failed, stopwatch.Elapsed);
        SyncProgress.Finish(progressKey, $"{imported} imported, {skipped} skipped in {stopwatch.Elapsed.TotalSeconds:F1}s");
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
        var provider = ExternalDataProvider.ProviderName;
        var availability = await AvailabilityService.GetAvailability(stock.Id, provider, cancellationToken);
        var (imported, skipped, failed) = await SyncOne(stock, availability, cancellationToken);
        stopwatch.Stop();
        return failed > 0
            ? StockImportResult.Failure($"Failed to sync {provider} rating for '{symbol}'")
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
                "Skipping {Provider} rating for {Symbol} — marked as unavailable",
                ExternalDataProvider.ProviderName, stock.Symbol);

            return (0, 1, 0);
        }

        var lastTradingDay = DateTimeProvider.MostRecentTradingDay;

        if (await RatingQueryService.HasRatingOnOrAfter(stock.Id, lastTradingDay, cancellationToken))
        {
            Logger.LogDebug(
                "{Provider} rating already exists for {Symbol} on or after {Date:yyyy-MM-dd} — skipping",
                ExternalDataProvider.ProviderName, stock.Symbol, lastTradingDay);
            return (0, 1, 0);
        }

        var today = DateTimeProvider.Today;

        var ratingResult = await ExternalDataProvider.GetSnapshot(stock.Symbol, cancellationToken);

        if (ratingResult is null || !ratingResult.IsSuccess)
        {
            Logger.LogWarning("Rating data is unsuccessful for {Symbol} — {Message}", stock.Symbol, ratingResult?.ErrorMessage);
            if (ratingResult?.IsNotFound == true)
            {
                Logger.LogWarning("Rating data is unsuccessful for {Symbol} — marking as unavailable", stock.Symbol);
                await AvailabilityService.SetAvailability(availability, false, cancellationToken);
            }
            return (0, 0, 1);
        }

        await AvailabilityService.SetAvailability(availability, true, cancellationToken);

        var entity = ToEntity(ratingResult.Result!, stock.Id, today);

        try
        {
            await RatingRepository.Insert(entity, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Score sync failed for {Provider} {Symbol} — will retry on next run",
                ExternalDataProvider.ProviderName, stock.Symbol);

            if (!(await RatingQueryService.HasRatingOnOrAfter(stock.Id, lastTradingDay, cancellationToken)))
            {
                throw;
            }
        }

        Logger.LogDebug(
            "Saved {ProviderName} rating for {Symbol}",
            ExternalDataProvider.ProviderName.ToString(), stock.Symbol);

        try
        {
            await AlsoSyncOne(ratingResult.Result!, stock.Id, today, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Time-series sync failed for {Provider} {Symbol} — will retry on next run",
                ExternalDataProvider.ProviderName, stock.Symbol);
        }

        return (1, 0, 0);
    }

    protected virtual Task AlsoSyncOne(
        TData data,
        int stockId,
        DateOnly date,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
