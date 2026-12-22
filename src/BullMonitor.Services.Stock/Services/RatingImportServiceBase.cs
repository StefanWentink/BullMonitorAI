using System.Globalization;
using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

internal abstract class RatingImportServiceBase<TData, TEntity>(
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
    protected abstract TEntity? ToEntity(TData data, int stockId, DateOnly date);

    /// <summary>
    /// Builds the <see cref="ExternalApiRequest"/> for a specific stock.
    /// Each derived import service must implement this to control which datasets are fetched,
    /// pagination, and the start date. The implementation may query the database to decide
    /// which datasets are still needed.
    /// <para>
    /// Return <see langword="null"/> when no API call is needed (e.g. data is already fresh).
    /// </para>
    /// </summary>
    protected abstract Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId,
        string symbol,
        CancellationToken cancellationToken);

    /// <summary>
    /// Helper that checks whether the injected <see cref="IRatingQueryService{TEntity}"/>
    /// already has a rating on or after <see cref="MinFreshDate"/>.
    /// Use in <see cref="BuildRequestAsync"/> implementations for simple freshness checks.
    /// </summary>
    protected Task<bool> IsFresh(int stockId, CancellationToken cancellationToken)
        => RatingQueryService.HasRatingOnOrAfter(stockId, MinFreshDate, cancellationToken);

    /// <summary>
    /// The freshness threshold used to detect "already synced recently enough".
    /// Default: most recent trading day (sync once per trading day).
    /// Override for providers that only need infrequent syncs, e.g.
    /// <c>DateTimeProvider.Today.AddDays(-14)</c> for FINRA short-interest data.
    /// </summary>
    protected virtual DateOnly MinFreshDate => DateTimeProvider.MostRecentTradingDayAfterTwo;

    /// <summary>
    /// Returns the set of stock IDs that <see cref="SyncAll"/> should skip without calling
    /// <see cref="BuildRequestAsync"/>.  The default uses a single bulk query against
    /// <see cref="IRatingQueryService{TEntity}"/> to pre-filter already-synced stocks.
    /// <para>
    /// Override to return an empty set when freshness is checked per-dataset inside
    /// <see cref="BuildRequestAsync"/> (e.g. FINRA, where SI and SVR have different windows).
    /// </para>
    /// </summary>
    protected virtual Task<HashSet<int>> GetAlreadySyncedAsync(CancellationToken cancellationToken)
        => RatingQueryService.GetStockIdsWithRatingOnOrAfter(MinFreshDate, cancellationToken);

    /// <summary>
    /// Maximum number of stocks processed concurrently in <see cref="SyncAll"/>.
    /// Default: 1 (fully serial — safe with any scoped DbContext).
    /// Increase only when all injected services (repository, availability) are safe for
    /// concurrent calls, i.e. each call resolves its own DbContext scope.
    /// </summary>
    protected virtual int MaxDegreeOfParallelism => 1;

    /// <summary>
    /// Compares the incoming entity against the most recently stored snapshot.
    /// When <see langword="true"/>, the insert is skipped (deduplication).
    /// Default: <see langword="false"/> (always insert). Override in derived services
    /// to compare signal fields and skip when unchanged.
    /// </summary>
    protected virtual bool IsEquivalentSnapshot(TEntity? latest, TEntity incoming) => false;

    public virtual async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var stocks = await StockQuery.GetAllActive(cancellationToken);
        var provider = ExternalDataProvider.ProviderName;
        var progressKey = SyncProgressService.KeyFor(provider);

        var availabilities = await AvailabilityService.GetAllAvailabilities(provider, cancellationToken);
        var alreadySynced = await GetAlreadySyncedAsync(cancellationToken);
        Logger.LogInformation(
            "Syncing {Provider} ratings for {Count} active stocks ({AlreadySynced} already synced, MinFreshDate={MinFreshDate})",
            provider, stocks.Count, alreadySynced.Count, MinFreshDate);

        SyncProgress.Start(progressKey, stocks.Count);

        int imported = 0, skipped = 0, failed = 0;
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = MaxDegreeOfParallelism,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(stocks, parallelOptions, async (stock, ct) =>
        {
            if (provider == ProviderName.TipRanks && Volatile.Read(ref failed) > 0)
                return;

            if (alreadySynced.Contains(stock.Id))
            {
                Interlocked.Increment(ref skipped);
                SyncProgress.Tick(progressKey);
                return;
            }

            var availability = availabilities.GetValueOrDefault(stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = provider };

            var (i, s, f) = await SyncOne(stock, availability, ct);

            Interlocked.Add(ref imported, i);
            Interlocked.Add(ref skipped, s);
            Interlocked.Add(ref failed, f);

            SyncProgress.Tick(progressKey);
        });

        stopwatch.Stop();

        Logger.LogInformation(
            "{Provider} sync completed: {Imported} imported, {Skipped} skipped, {Failed} failed in {Elapsed}",
            provider, imported, skipped, failed, stopwatch.Elapsed);

        var summary = $"{imported} imported, {skipped} skipped, {failed} failed in {stopwatch.Elapsed.TotalSeconds:F1}s";
        if (provider == ProviderName.TipRanks && failed > 0)
        {
            var message = $"TipRanks sync stopped after a failure: {summary}";
            SyncProgress.Finish(progressKey, message);
            return new StockImportResult
            {
                IsSuccess = false,
                ErrorMessage = message,
                ItemsImported = imported,
                ItemsSkipped = skipped,
                Duration = stopwatch.Elapsed
            };
        }

        SyncProgress.Finish(progressKey, summary);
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

        var lastTradingDay = MinFreshDate;

        var request = await BuildRequestAsync(stock.Id, stock.Symbol, cancellationToken);

        if (request is null)
        {
            Logger.LogDebug(
                "{Provider} — nothing to fetch for {Symbol} (BuildRequestAsync returned null)",
                ExternalDataProvider.ProviderName, stock.Symbol);
            return (0, 1, 0);
        }

        var today = DateTimeProvider.Today;

        var ratingResult = await ExternalDataProvider.GetSnapshot(request, cancellationToken);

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

        if (entity is not null)
        {
            // Deduplication: skip insert if incoming snapshot has identical signals to the latest stored record
            // AND the latest record is from the same ISO week. Always store at least one snapshot per week
            // to preserve week-over-week delta calculations.
            var latest = await RatingQueryService.GetLatestAsync(stock.Id, cancellationToken);
            var isSameWeek = latest is IStockDateEntity dated
                && ISOWeek.GetYear(today.ToDateTime(default)) == ISOWeek.GetYear(dated.Date.ToDateTime(default))
                && ISOWeek.GetWeekOfYear(today.ToDateTime(default)) == ISOWeek.GetWeekOfYear(dated.Date.ToDateTime(default));

            // When this is the first snapshot of the week, anchor the date to Monday
            // so weekly deltas always compare Monday-to-Monday regardless of actual sync day.
            if (!isSameWeek && entity is IStockDateEntity weeklyEntity)
            {
                var monday = DateOnly.FromDateTime(
                    ISOWeek.ToDateTime(ISOWeek.GetYear(today.ToDateTime(default)), ISOWeek.GetWeekOfYear(today.ToDateTime(default)), DayOfWeek.Monday));
                weeklyEntity.Date = monday;
            }

            if (isSameWeek && IsEquivalentSnapshot(latest, entity))
            {
                // Data unchanged — stamp LastCheckedOn so same-day re-runs skip this stock
                if (latest is IDailySnapshotEntity snapshot && snapshot.LastCheckedOn != today)
                {
                    snapshot.LastCheckedOn = today;
                    await RatingRepository.Update(latest, cancellationToken);
                }

                Logger.LogDebug(
                    "{Provider} rating for {Symbol} is unchanged this week — skipping insert (dedup)",
                    ExternalDataProvider.ProviderName, stock.Symbol);
            }
            // Guard against concurrent sync runs: skip if a record for today was already
            // inserted by a parallel invocation that started before this one finished.
            else if (await RatingQueryService.HasRatingOnOrAfter(stock.Id, today, cancellationToken))
            {
                Logger.LogDebug(
                    "{Provider} rating for {Symbol} already exists for today — skipping duplicate insert",
                    ExternalDataProvider.ProviderName, stock.Symbol);
            }
            else
            {
                // Stamp LastCheckedOn on new inserts too
                if (entity is IDailySnapshotEntity snapshot)
                    snapshot.LastCheckedOn = today;

                try
                {
                    await RatingRepository.Insert(entity, cancellationToken);
                }
                catch (Exception ex)
                {
                    // Last-resort catch: a concurrent sync may have inserted between our check and insert.
                    // Swallow silently if a fresh record now exists; otherwise re-throw.
                    if (await RatingQueryService.HasRatingOnOrAfter(stock.Id, lastTradingDay, cancellationToken))
                        Logger.LogDebug(ex, "Duplicate insert race for {Provider} {Symbol} — already handled", ExternalDataProvider.ProviderName, stock.Symbol);
                    else
                        throw;
                }

                Logger.LogDebug(
                    "Saved {ProviderName} rating for {Symbol}",
                    ExternalDataProvider.ProviderName.ToString(), stock.Symbol);
            }
        }

        try
        {
            await AlsoSync(ratingResult.Result!, stock.Id, stock.Symbol, today, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Time-series sync failed for {Provider} {Symbol} — will retry on next run",
                ExternalDataProvider.ProviderName, stock.Symbol);
        }

        return (1, 0, 0);
    }

    protected virtual Task AlsoSync(
        TData data,
        int stockId,
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
