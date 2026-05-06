using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Api.Services;

/// <summary>
/// Runs once on application startup (after the host is ready) to ensure
/// today's macro observations, exchange rate and FINRA threshold list are
/// persisted, seeding the database for any day the app was not running.
/// </summary>
internal sealed class StartupSyncService(
    IServiceProvider serviceProvider,
    ILogger<StartupSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small delay so the app finishes startup (DB migrations, seeding) before we call external APIs.
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        if (stoppingToken.IsCancellationRequested)
            return;

        await using var scope = serviceProvider.CreateAsyncScope();

        await SyncMacroAsync(scope, stoppingToken);
        await SyncExchangeRateAsync(scope, stoppingToken);
        await PreWarmBaselineCacheAsync(stoppingToken);
        // FINRA thresholdList is OTC/Pink Sheet only — NYSE/Nasdaq stocks never appear there.
        // Removed from startup: the sync matches 0 records for our exchange-listed universe
        // and wastes an API call.  Keep the endpoint for manual use / future OTC expansion.
    }

    private async Task SyncMacroAsync(AsyncServiceScope scope, CancellationToken cancellationToken)
    {
        try
        {
            var macroSvc = scope.ServiceProvider.GetRequiredService<IMacroImportService>();
            logger.LogInformation("Startup: syncing FRED macro indicators");
            await macroSvc.SyncAsync(cancellationToken);

            // If there is insufficient history for trend computation (< 10 observations means
            // this is either a fresh install or the history was never backfilled), run a 2-year
            // backfill now.  SyncHistoryAsync is idempotent — it only inserts missing dates.
            var regime = await macroSvc.GetRegimeAsync(cancellationToken);
            if (regime is null || regime.YieldCurveTrend.Count < 10)
            {
                logger.LogInformation("Startup: macro trend history is sparse — back-filling 2 years from FRED");
                await macroSvc.SyncHistoryAsync(2, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup macro sync failed — will retry on next restart or manual trigger");
        }
    }

    private async Task PreWarmBaselineCacheAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cache = serviceProvider.GetRequiredService<IProviderBaselineCache>();
            logger.LogInformation("Startup: pre-warming provider baseline cache");
            await Task.WhenAll(
                cache.GetAllEarliestTipRanksAsync(cancellationToken),
                cache.GetAllEarliestZacksAsync(cancellationToken),
                cache.GetAllEarliestPricesAsync(cancellationToken),
                cache.GetAllEarliestFinvizAsync(cancellationToken));
            logger.LogInformation("Startup: provider baseline cache warmed");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup baseline cache pre-warm failed — first request will populate on demand");
        }
    }

    private async Task SyncExchangeRateAsync(AsyncServiceScope scope, CancellationToken cancellationToken)
    {
        try
        {
            var rateSvc = scope.ServiceProvider.GetRequiredService<IExchangeRateImportService>();
            logger.LogInformation("Startup: syncing today's USD/EUR exchange rate");
            await rateSvc.SyncTodayAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup exchange rate sync failed — will retry on next restart or manual trigger");
        }
    }
}
