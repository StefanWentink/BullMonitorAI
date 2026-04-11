using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Api.Services;

/// <summary>
/// Runs once on application startup (after the host is ready) to ensure
/// today's macro observations and exchange rate are persisted, seeding the
/// database for any day the app was not running.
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
    }

    private async Task SyncMacroAsync(AsyncServiceScope scope, CancellationToken cancellationToken)
    {
        try
        {
            var macroSvc = scope.ServiceProvider.GetRequiredService<IMacroImportService>();
            logger.LogInformation("Startup: syncing FRED macro indicators");
            await macroSvc.SyncAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup macro sync failed — will retry on next restart or manual trigger");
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
